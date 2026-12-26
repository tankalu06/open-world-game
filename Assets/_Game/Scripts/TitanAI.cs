using UnityEngine;

/// <summary>
/// Titan brain: wanders, notices the player by sight and sound, chases, and attacks with
/// swipes, grabs (mash to escape), stomps and full body-slams. Reacts to limb cuts:
/// slower with a leg cut, helpless when kneeling, can't use a severed arm, and hunts by sound when blind.
///
/// Put it on the same GameObject as TitanBody. It takes over movement from the test walk.
/// </summary>
[RequireComponent(typeof(TitanBody))]
[DefaultExecutionOrder(-10)] // sets pose overrides before TitanBody animates
public class TitanAI : MonoBehaviour
{
    public enum State { Wander, Investigate, Chase, Attack, Holding, Slammed, Down, Dead }
    enum AttackKind { None, Swipe, Grab, Stomp, Slam }

    [Header("Senses")]
    public float sightRange = 95f;
    [Tooltip("Half-angle of its vision cone in degrees")]
    public float sightHalfAngle = 65f;
    [Tooltip("How far it hears gas boosts and hooks firing")]
    public float hearingRange = 65f;
    [Tooltip("Seconds after losing the player before it gives up")]
    public float loseInterestTime = 8f;
    [Tooltip("Delay between first noticing you and reacting")]
    public float reactionTime = 0.5f;

    [Header("Movement (for a 9 m titan; scales with size, capped at maxSpeed)")]
    public float wanderSpeed = 1.3f;
    public float chaseSpeed = 8f;
    [Tooltip("Degrees per second")]
    public float turnRate = 75f;
    public float wanderRadius = 60f;
    [Tooltip("Never wander further than this from the centre of the city")]
    public float cityRadius = 150f;
    /// <summary>Outside the city (expeditions): the ground's height at a point, and the box titans keep inside.</summary>
    public static System.Func<Vector3, float> GroundAt;
    public static Vector3 AreaCentre; public static Vector2 AreaHalfSize;
    [Tooltip("Top speed in m/s, whatever the size or burst")]
    public float maxSpeed = 30f;

    [Header("Personality (0..1, randomised per titan unless set)")]
    [Range(0f, 1f)] public float aggression = -1f;
    [Range(0f, 1f)] public float grabPreference = -1f;

    [Header("Attacks")]
    public float attackCooldown = 1.4f;
    public float swipeWindup = 0.7f;
    public float swipeStrike = 0.35f;
    public float swipeDamage = 35f;
    public float swipeKnockback = 22f;
    public float grabWindup = 0.9f;
    [Tooltip("Seconds you have to cut free before it eats you")]
    public float holdTime = 3.2f;
    public float stompWindup = 1.0f;
    public float stompDamage = 40f;
    public float slamWindup = 0.8f;
    public float slamDuration = 0.6f;
    public float slamDamage = 80f;
    [Tooltip("How long it lies on the ground after a body slam (nape exposed!)")]
    public float slamLieTime = 2.5f;
    public float getUpTime = 1.6f;
    [Tooltip("Minimum seconds between body slams (they're exhausting)")]
    public float slamCooldown = 12f;

    [Header("Debug")]
    public bool showAlertIcons = true;
    [Tooltip("Write state changes and attacks to the Console (for testing)")]
    public bool logDecisions = true;

    // ---- For other scripts ----
    public State CurrentState { get; private set; } = State.Wander;
    public bool IsAware => CurrentState == State.Chase || CurrentState == State.Attack || CurrentState == State.Holding;

    TitanBody body;
    Rigidbody rb;
    PlayerController player;
    PlayerHealth health;
    GasThrusters thrusters;
    GrappleHook[] playerHooks;
    Transform[] hands = new Transform[2];
    float scale;          // height / 9
    float senseScale;     // bigger titans see and hear a bit further (capped)
    float groundY;
    Vector3 home;

    // perception
    Vector3 lastKnownPosition;
    float lastSenseTime = -100f;
    float noticeTimer;
    float alertIconTimer;
    string alertIcon = "";
    float senseTick;
    bool seesPlayer;
    // Big buffers: a titan's own body parts (20+ colliders) also show up in these queries.
    readonly RaycastHit[] rayHits = new RaycastHit[64];
    readonly Collider[] overlap = new Collider[96];

    // movement
    Vector3 moveTarget;
    float desiredSpeed;
    float idleTimer;
    float wanderTimer;
    float avoidTimer;
    Vector3 avoidDirection;
    float lungeSpeed;

    // attacks
    AttackKind attack = AttackKind.None;
    int attackSide = 1;
    float attackTimer;
    float cooldownTimer;
    float eatTimer = -1f, nextChew;
    float slamReadyTime;
    bool attackHitDone;
    Vector3 strikeTarget;
    Quaternion windupPose, followPose;

    // look
    float headTilt;
    bool erratic;
    FavouriteAttack favourite = FavouriteAttack.Swipe;
    float headWeightTarget;
    bool wasDead;

    void Start()
    {
        body = GetComponent<TitanBody>();
        rb = GetComponent<Rigidbody>();
        body.ExternalDrive = true;
        player = FindFirstObjectByType<PlayerController>();
        if (player != null)
        {
            health = player.GetComponent<PlayerHealth>();
            if (health == null) health = player.gameObject.AddComponent<PlayerHealth>();
            thrusters = player.GetComponent<GasThrusters>();
            playerHooks = player.GetComponentsInChildren<GrappleHook>();
        }
        hands[0] = body.ElbowLeft.Find("HandLeft");
        hands[1] = body.ElbowRight.Find("HandRight");

        ApplyType(body.traits != null ? body.traits.type : TitanType.Wanderer);
        wanderSpeed *= Profile.TitanSpeed; chaseSpeed *= Profile.TitanSpeed;   // difficulty
        if (body.traits != null && body.traits.seed != 0)
        {
            // Per-titan behaviour from its traits (brief: walk speed, reaction time, aggression and favourite attack vary).
            TitanTraits t = body.traits;
            wanderSpeed *= t.walkSpeed; chaseSpeed *= t.walkSpeed;
            if (!erratic) reactionTime = t.reactionTime;
            if (aggression < 0f) aggression = t.aggression;
            favourite = t.favouriteAttack;
            if (grabPreference < 0f) grabPreference = favourite == FavouriteAttack.Grab ? 0.75f : favourite == FavouriteAttack.Swipe ? 0.25f : 0.5f;
        }
        if (aggression < 0f) aggression = Random.Range(0.3f, 1f);
        if (grabPreference < 0f) grabPreference = Random.Range(0.2f, 0.8f);
        headTilt = Random.Range(-18f, 18f);

        scale = body.height / 9f;
        senseScale = Mathf.Clamp(body.height / 15f, 1f, 1.6f);
        if (GreyboxCity.Radius > 0f) cityRadius = GreyboxCity.Radius * 0.9f;
        groundY = transform.position.y;
        home = transform.position;
        PickWanderTarget();
    }

    /// <summary>
    /// Behaviour by type. Wanderer: the standard, plodding titan. Erratic: twitchy, fast, unpredictable,
    /// sprints in bursts and loves body-slams. Brute: huge and slow, but every hit lands like a truck.
    /// </summary>
    public void ApplyType(TitanType type)
    {
        switch (type)
        {
            case TitanType.Erratic:
                erratic = true;
                wanderSpeed *= 1.8f; chaseSpeed *= 1.7f; turnRate *= 1.6f;
                reactionTime = 0.15f; aggression = 1f; grabPreference = 0.3f;
                slamCooldown *= 0.5f; attackCooldown *= 0.7f;
                break;
            case TitanType.Brute:
                wanderSpeed *= 0.8f; chaseSpeed *= 0.75f; turnRate *= 0.7f;
                stompDamage *= 1.5f; slamDamage *= 1.3f; swipeDamage *= 1.4f; swipeKnockback *= 1.4f;
                swipeWindup *= 1.25f; grabWindup *= 1.2f; holdTime *= 0.8f;
                break;
        }
    }

    // ================================================================== main loop

    float staggerTimer;
    /// <summary>Dazed for a moment (a shifter's roar): stands swaying, no attacks.</summary>
    public void Stagger(float seconds) { staggerTimer = Mathf.Max(staggerTimer, seconds); }

    void Update()
    {
        if (player == null) return;
        float dt = Time.deltaTime;
        if (staggerTimer > 0f && !body.IsDead)
        {
            staggerTimer -= dt;
            body.CurrentSpeed = 0f;
            body.headWeight = 1f; body.headPose = Quaternion.Euler(Mathf.Sin(Time.time * 3f) * 12f, Mathf.Sin(Time.time * 1.7f) * 20f, 0f);
            body.armWeight[0] = body.armWeight[1] = 0f;
            if (staggerTimer <= 0f) body.headWeight = 0f;
            return;
        }
        alertIconTimer -= dt;

        if (body.IsDead)
        {
            if (CurrentState == State.Holding) ReleasePlayer(Vector3.up * 3f);
            EnterState(State.Dead);
            wasDead = true;
            ClearPoses();
            return;
        }
        if (wasDead)
        {
            // Practice respawn: start fresh.
            wasDead = false;
            groundY = transform.position.y;
            EnterState(State.Wander);
            PickWanderTarget();
        }

        Sense(dt);
        cooldownTimer -= dt;

        // Both legs cut: it's down on its knees and can only stare.
        if (body.BothLegsCut && CurrentState != State.Slammed)
        {
            if (CurrentState == State.Holding) ReleasePlayer(Vector3.up * 4f);
            if (CurrentState != State.Down) { EnterState(State.Down); attack = AttackKind.None; }
        }
        else if (CurrentState == State.Down) EnterState(State.Chase);

        switch (CurrentState)
        {
            case State.Wander: UpdateWander(dt); break;
            case State.Investigate: UpdateInvestigate(dt); break;
            case State.Chase: UpdateChase(dt); break;
            case State.Attack: UpdateAttack(dt); break;
            case State.Holding: UpdateHolding(dt); break;
            case State.Slammed: UpdateSlammed(dt); break;
            case State.Down: desiredSpeed = 0f; break;
        }

        CrushBuildings(dt);
        UpdateHead(dt);
        body.CurrentSpeed = CurrentState == State.Slammed ? 0f : desiredSpeed * body.SpeedMultiplier;
    }

    void FixedUpdate()
    {
        if (body == null || body.IsDead || player == null || staggerTimer > 0f) return;
        float dt = Time.fixedDeltaTime;

        if (lungeSpeed > 0f)
        {
            rb.MovePosition(rb.position + transform.forward * lungeSpeed * dt);
            return;
        }

        bool canTurn = CurrentState != State.Slammed && CurrentState != State.Down && CurrentState != State.Holding;
        Vector3 to = moveTarget - rb.position;
        to.y = 0f;

        // Face the player while attacking; otherwise face where it's walking.
        Vector3 faceDir = to;
        if (CurrentState == State.Attack || (CurrentState == State.Chase && desiredSpeed < 0.1f))
        {
            faceDir = player.transform.position - rb.position;
            faceDir.y = 0f;
        }

        // Brief: titans slow down and grow sluggish at night.
        float nightSlow = Mathf.Lerp(1f, 0.55f, DayNightCycle.Night);
        float hold = commanded ? 1.35f : confused ? 0.15f : 1f;   // lost: staggering on the spot, dazed
        float speed = Mathf.Min(desiredSpeed * body.SpeedMultiplier * scale * nightSlow * hold, maxSpeed);
        Vector3 walkDir = to.sqrMagnitude > 0.01f ? to.normalized : transform.forward;
        if (speed > 0.05f) walkDir = AvoidObstacles(walkDir, speed, dt);
        if (speed > 0.05f && CurrentState != State.Attack) faceDir = walkDir;

        if (canTurn && faceDir.sqrMagnitude > 0.01f)
        {
            float rate = turnRate * (CurrentState == State.Attack ? 0.6f : CurrentState == State.Chase ? 1.6f : 1f) * Mathf.Max(0.3f, body.SpeedMultiplier);
            Quaternion want = Quaternion.LookRotation(faceDir.normalized, Vector3.up);
            rb.MoveRotation(Quaternion.RotateTowards(rb.rotation, want, rate * dt));
        }

        // Close to the player but a building is in the way: stand and wait rather than shuffling against walls.
        if (CurrentState == State.Chase && speed > 0.05f && FlatDistance(rb.position, player.transform.position) < body.height * 1.2f && Blocked(walkDir, speed))
            speed = 0f;

        Vector3 next = rb.position;
        if (speed > 0.05f)
        {
            // Walk mostly the way it's facing (giants don't strafe), so turns look heavy.
            Vector3 fwd = transform.forward;
            float align = Mathf.Clamp01(Vector3.Dot(fwd, walkDir) * 0.5f + 0.5f);
            next = rb.position + fwd * speed * align * dt;
        }
        if (GroundAt != null) groundY = GroundAt(next);
        next.y = groundY;
        next += PushOutOfBuildings(next);
        if ((next - rb.position).sqrMagnitude > 0.000001f) rb.MovePosition(next);
    }

    void EnterState(State s)
    {
        if (CurrentState == s) return;
        CurrentState = s;
        if (logDecisions) Debug.Log($"[TitanAI] {name}: -> {s}  (player {FlatDistance(transform.position, player.transform.position):0.0} m away)");
        if (s == State.Chase && alertIconTimer < 0f) { alertIcon = "!"; alertIconTimer = 1.5f; }
        if (s == State.Investigate) { alertIcon = "?"; alertIconTimer = 1.5f; }
    }

    // ================================================================== senses

    Vector3 PlayerCentre => player.transform.position + Vector3.up * 0.9f;

    /// <summary>The Sovereign's hold: commanded titans always know where you are and come fast; confused ones stagger about, dazed and barely moving.</summary>
    [System.NonSerialized] public bool commanded, confused;

    void Sense(float dt)
    {
        if (health != null && health.IsDead) { seesPlayer = false; if (IsAware) EnterState(State.Wander); return; }
        if (confused) { seesPlayer = false; if (CurrentState == State.Chase || CurrentState == State.Investigate) EnterState(State.Wander); return; }
        if (commanded)
        {
            seesPlayer = true;
            lastKnownPosition = player.transform.position;
            lastSenseTime = Time.time;
            if (CurrentState == State.Wander || CurrentState == State.Investigate) EnterState(State.Chase);
            return;
        }

        senseTick -= dt;
        if (senseTick <= 0f)
        {
            senseTick = 0.15f;
            seesPlayer = CanSee();
            bool hooked = HookedIntoMe();
            bool heard = Hears();

            if (seesPlayer || hooked)
            {
                lastKnownPosition = player.transform.position;
                lastSenseTime = Time.time;
            }
            else if (heard && !IsAware)
            {
                lastKnownPosition = player.transform.position + Random.insideUnitSphere * 6f;
                lastSenseTime = Time.time;
                if (CurrentState == State.Wander) EnterState(State.Investigate);
            }
            else if (heard && body.IsBlind)
            {
                // Blind: hunts by sound, a bit off target.
                lastKnownPosition = player.transform.position + Random.insideUnitSphere * 4f;
                lastSenseTime = Time.time;
            }

            if ((seesPlayer || hooked) && (CurrentState == State.Wander || CurrentState == State.Investigate))
            {
                noticeTimer += 0.15f;
                if (noticeTimer >= reactionTime * (1f + DayNightCycle.Night) || hooked) { EnterState(State.Chase); noticeTimer = 0f; }
            }
            else if (!seesPlayer) noticeTimer = 0f;
        }

        if ((CurrentState == State.Chase) && Time.time - lastSenseTime > loseInterestTime)
            EnterState(State.Wander);
    }

    bool CanSee()
    {
        if (body.IsBlind) return false;
        Vector3 eye = body.Head.position;
        Vector3 to = PlayerCentre - eye;
        float d = to.magnitude;
        if (d > sightRange * senseScale) return false;

        Vector3 flatTo = new Vector3(to.x, 0f, to.z);
        bool veryClose = flatTo.magnitude < body.height * 0.8f;   // right next to or under it: it feels you
        if (!veryClose && Vector3.Angle(transform.forward, flatTo) > sightHalfAngle) return false;

        // Line of sight: the first thing hit that isn't part of this titan must be the player.
        int n = Physics.RaycastNonAlloc(eye, to / d, rayHits, d, ~0, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue; Collider first = null;
        for (int i = 0; i < n; i++)
        {
            var part = rayHits[i].collider.GetComponent<TitanPart>();
            if (part != null && part.titan == body) continue;
            if (rayHits[i].distance < best) { best = rayHits[i].distance; first = rayHits[i].collider; }
        }
        return first == null || first.attachedRigidbody == player.Body;
    }

    bool Hears()
    {
        float d = Vector3.Distance(player.transform.position, transform.position);
        bool boosting = thrusters != null && thrusters.IsBoosting;
        bool hookFiring = false;
        if (playerHooks != null)
            foreach (GrappleHook h in playerHooks) if (h.CurrentState == GrappleHook.State.Flying) hookFiring = true;
        float range = 0f;
        if (boosting) range = hearingRange;
        else if (hookFiring) range = hearingRange * 0.7f;
        else if (player.Speed > 22f) range = hearingRange * 0.4f;
        return d < range * senseScale;
    }

    bool HookedIntoMe()
    {
        if (playerHooks == null) return false;
        foreach (GrappleHook h in playerHooks)
        {
            if (!h.IsAttached) continue;
            int n = Physics.OverlapSphereNonAlloc(h.AnchorPoint, 0.4f, overlap, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var part = overlap[i].GetComponent<TitanPart>();
                if (part != null && part.titan == body) return true;
            }
        }
        return false;
    }

    // ================================================================== behaviours

    void UpdateWander(float dt)
    {
        headWeightTarget = 0.3f;
        if (idleTimer > 0f)
        {
            idleTimer -= dt;
            desiredSpeed = 0f;
            if (idleTimer <= 0f) PickWanderTarget();
            return;
        }
        desiredSpeed = wanderSpeed;
        wanderTimer -= dt;
        // Not getting anywhere (walking into the cliff or a church): give up on this spot sooner.
        wanderCheckTimer -= dt;
        if (wanderCheckTimer <= 0f)
        {
            if ((transform.position - wanderCheckPos).sqrMagnitude < 1f) wanderTimer = 0f;
            wanderCheckPos = transform.position;
            wanderCheckTimer = 2.5f;
        }
        if (FlatDistance(transform.position, moveTarget) < 3f * scale || wanderTimer <= 0f)
            idleTimer = Random.Range(1.5f, 4.5f);
    }

    float wanderCheckTimer = 4f;
    Vector3 wanderCheckPos;

    void PickWanderTarget()
    {
        Vector2 r = Random.insideUnitCircle * wanderRadius;
        Vector3 t = home + new Vector3(r.x, 0f, r.y);
        Vector3 flat = new Vector3(t.x, 0f, t.z);
        if (AreaHalfSize.x > 0f)
        {
            t.x = Mathf.Clamp(t.x, AreaCentre.x - AreaHalfSize.x, AreaCentre.x + AreaHalfSize.x);
            t.z = Mathf.Clamp(t.z, AreaCentre.z - AreaHalfSize.y, AreaCentre.z + AreaHalfSize.y);
            if (GroundAt != null) t.y = GroundAt(t);
            moveTarget = t; wanderTimer = 18f; return;
        }
        if (flat.magnitude > cityRadius) t = flat.normalized * cityRadius + Vector3.up * groundY;
        // Never aim into the Sunder Bulwark cliff: push the target out to its edge.
        Vector3 fromCliff = new Vector3(t.x - OuterWard.CliffCentre.x, 0f, t.z - OuterWard.CliffCentre.z);
        float keepOut = OuterWard.CliffRadius + 12f;
        if (OuterWard.CliffRadius > 0f && fromCliff.magnitude < keepOut)
            t = new Vector3(OuterWard.CliffCentre.x, groundY, OuterWard.CliffCentre.z) + (fromCliff.sqrMagnitude > 0.01f ? fromCliff.normalized : Vector3.back) * keepOut;
        moveTarget = t;
        wanderTimer = 18f;
    }

    void UpdateInvestigate(float dt)
    {
        headWeightTarget = 0.8f;
        moveTarget = lastKnownPosition;
        desiredSpeed = (wanderSpeed + chaseSpeed) * 0.5f;
        if (FlatDistance(transform.position, moveTarget) < 4f * scale || Time.time - lastSenseTime > loseInterestTime)
        {
            EnterState(State.Wander);
            idleTimer = Random.Range(2f, 4f);
        }
    }

    void UpdateChase(float dt)
    {
        headWeightTarget = 1f;
        Vector3 target = seesPlayer ? player.transform.position : lastKnownPosition;
        moveTarget = target;

        float flatDist = FlatDistance(transform.position, player.transform.position);
        float reachDist = body.height * 0.5f;
        desiredSpeed = flatDist > reachDist ? chaseSpeed * Mathf.Lerp(0.8f, 1.15f, aggression) : 0f;
        if (erratic && desiredSpeed > 0f)
        {
            // Lurching bursts: freezes, then bolts.
            float n = Mathf.PerlinNoise(Time.time * 0.9f, headTilt);
            desiredSpeed *= n < 0.3f ? 0.1f : Mathf.Lerp(0.8f, 1.9f, n);
        }

        if (cooldownTimer <= 0f && (seesPlayer || body.IsBlind) && health != null && !health.IsHeld)
            TryStartAttack(flatDist);
    }

    // ================================================================== attacks

    void TryStartAttack(float flatDist)
    {
        float h = body.height;
        float rel = (player.transform.position.y - groundY) / h;   // player height as a fraction of the titan's
        Vector3 local = transform.InverseTransformPoint(player.transform.position);
        bool inFront = local.z > -h * 0.1f;

        int side = local.x >= 0f ? 1 : 0;
        if (!body.CanUseArm(side)) side = 1 - side;
        bool armOk = body.CanUseArm(side);
        bool oneLeg = body.IsLegCut(0) || body.IsLegCut(1);

        float armLen = h * 0.46f;
        Transform shoulder = side == 0 ? body.ShoulderLeft : body.ShoulderRight;
        float toShoulder = Vector3.Distance(shoulder.position, PlayerCentre);

        // Low and close: reach down and grab (its favourite, per the brief), stomp, or now and then body-slam.
        if (rel < 0.2f && flatDist < h * 0.55f && inFront)
        {
            if (armOk && Random.value < 0.35f + grabPreference * 0.4f && player.Speed < 45f) { StartAttack(AttackKind.Grab, side); return; }
            float slamChance = 0.05f + 0.15f * aggression + (favourite == FavouriteAttack.BodySlam ? 0.25f : 0f);
            if (!oneLeg && Time.time >= slamReadyTime && Random.value < slamChance) { StartAttack(AttackKind.Slam, side); return; }
            if (!oneLeg) { StartAttack(AttackKind.Stomp, local.x >= 0f ? 1 : 0); return; }
        }

        // Right underneath it but behind or beside: stomp.
        if (rel < 0.2f && flatDist < h * 0.3f && !oneLeg) { StartAttack(AttackKind.Stomp, local.x >= 0f ? 1 : 0); return; }

        // In arm's reach (with a lean): swipe or grab.
        if (armOk && inFront && toShoulder < armLen * 1.6f)
        {
            bool grab = Random.value < grabPreference + 0.15f && player.Speed < 45f;
            StartAttack(grab ? AttackKind.Grab : AttackKind.Swipe, side);
            return;
        }

        // A little further out but low: lunge with a body slam.
        if (!oneLeg && Time.time >= slamReadyTime && rel < 0.35f && flatDist < h * 0.8f && inFront && Random.value < 0.15f * aggression)
            StartAttack(AttackKind.Slam, side);
    }

    void StartAttack(AttackKind kind, int side)
    {
        if (logDecisions) Debug.Log($"[TitanAI] {name}: attack {kind} with {(side == 0 ? "left" : "right")} side");
        attack = kind;
        attackSide = side;
        attackTimer = 0f;
        attackHitDone = false;
        desiredSpeed = 0f;
        strikeTarget = PlayerCentre;
        if (body.IsBlind) strikeTarget += Random.insideUnitSphere * 3f;
        float s = side == 0 ? -1f : 1f;
        windupPose = Quaternion.Euler(35f, 0f, s * 115f);   // arm drawn back and out
        followPose = Quaternion.Euler(-60f, 0f, -s * 45f);  // swept across the body
        if (kind == AttackKind.Stomp) body.stompSide = side;
        if (kind == AttackKind.Slam) slamReadyTime = Time.time + slamCooldown;
        EnterState(State.Attack);
    }

    void EndAttack(float extraCooldown = 0f)
    {
        attack = AttackKind.None;
        lungeSpeed = 0f;
        cooldownTimer = attackCooldown * Mathf.Lerp(1.4f, 0.7f, aggression) + extraCooldown;
        if (CurrentState == State.Attack) EnterState(State.Chase);
    }

    void UpdateAttack(float dt)
    {
        headWeightTarget = 1f;
        desiredSpeed = 0f;
        attackTimer += dt;
        switch (attack)
        {
            case AttackKind.Swipe: UpdateSwipe(); break;
            case AttackKind.Grab: UpdateGrab(); break;
            case AttackKind.Stomp: UpdateStomp(); break;
            case AttackKind.Slam: UpdateSlam(); break;
            default: EndAttack(); break;
        }
        if (attack != AttackKind.None && (attackSide >= 0) &&
            (attack == AttackKind.Swipe || attack == AttackKind.Grab) && !body.CanUseArm(attackSide))
        {
            // Arm cut off mid-attack.
            body.armWeight[attackSide] = 0f;
            EndAttack(1f);
        }
    }

    void UpdateSwipe()
    {
        int i = attackSide;
        // Track the player during the wind-up, then commit.
        if (attackTimer < swipeWindup) strikeTarget = Vector3.Lerp(strikeTarget, PlayerCentre, Time.deltaTime * 4f);
        Quaternion aim = AimArm(i, strikeTarget);

        if (attackTimer < swipeWindup)
        {
            float t = attackTimer / swipeWindup;
            body.armWeight[i] = Mathf.SmoothStep(0f, 1f, t);
            body.shoulderPose[i] = windupPose;
            body.elbowPose[i] = Quaternion.Euler(-35f, 0f, 0f);
            body.crouchWeight = Mathf.Lerp(0f, LowTargetCrouch(), t);
        }
        else if (attackTimer < swipeWindup + swipeStrike)
        {
            float t = (attackTimer - swipeWindup) / swipeStrike;
            body.armWeight[i] = 1f;
            body.shoulderPose[i] = t < 0.5f ? Quaternion.Slerp(windupPose, aim, t * 2f) : Quaternion.Slerp(aim, followPose, (t - 0.5f) * 2f);
            body.elbowPose[i] = Quaternion.Euler(-8f, 0f, 0f);
            if (!attackHitDone && ArmTouchesPlayer(i, body.height * 0.07f + 1.1f))
            {
                attackHitDone = true;
                Vector3 away = player.transform.position - transform.position; away.y = 0f;
                Vector3 sweep = transform.right * (i == 0 ? 1f : -1f);
                Vector3 kb = (away.normalized * 0.6f + sweep * 0.6f + Vector3.up * 0.5f).normalized * swipeKnockback;
                if (health.TakeHit(swipeDamage, kb, "Swatted out of the sky.")) CameraShake.Add(0.6f);
            }
        }
        else
        {
            float t = (attackTimer - swipeWindup - swipeStrike) / 0.6f;
            body.armWeight[i] = Mathf.Lerp(1f, 0f, t);
            body.crouchWeight = Mathf.Lerp(body.crouchWeight, 0f, t);
            if (t >= 1f) EndAttack();
        }
    }

    void UpdateGrab()
    {
        int i = attackSide;
        strikeTarget = Vector3.Lerp(strikeTarget, PlayerCentre, Time.deltaTime * (body.IsBlind ? 1f : 5f));
        Quaternion aim = AimArm(i, strikeTarget);
        float reachTime = grabWindup + 0.3f;

        if (attackTimer < grabWindup)
        {
            float t = attackTimer / grabWindup;
            body.armWeight[i] = Mathf.SmoothStep(0f, 0.85f, t);
            body.shoulderPose[i] = aim;
            body.elbowPose[i] = Quaternion.Euler(-45f, 0f, 0f);
            body.crouchWeight = Mathf.Lerp(0f, LowTargetCrouch(), t);
        }
        else if (attackTimer < reachTime)
        {
            // The snatch: arm straightens fast at the target.
            body.armWeight[i] = 1f;
            body.shoulderPose[i] = aim;
            body.elbowPose[i] = Quaternion.Euler(-5f, 0f, 0f);
            if (!attackHitDone && ArmTouchesPlayer(i, body.height * 0.06f + 1.2f, handOnly: true))
            {
                attackHitDone = true;
                if (health.TryGrab(this, hands[i]))
                {
                    attack = AttackKind.None;
                    attackTimer = 0f;
                    EnterState(State.Holding);
                    return;
                }
            }
        }
        else
        {
            float t = (attackTimer - reachTime) / 0.7f;
            body.armWeight[i] = Mathf.Lerp(1f, 0f, t);
            body.crouchWeight = Mathf.Lerp(body.crouchWeight, 0f, t);
            if (t >= 1f) EndAttack();
        }
    }

    void UpdateHolding(float dt)
    {
        int i = attackSide;
        attackTimer += dt;
        desiredSpeed = 0f;
        headWeightTarget = 1f;

        if (health == null || !health.IsHeld) { EndHold(); return; }
        if (!body.CanUseArm(i) && eatTimer < 0f) { ReleasePlayer(Vector3.down * 2f); EndHold(); return; }

        float s = i == 0 ? -1f : 1f;
        float lift = Mathf.Clamp01(attackTimer / 0.8f);                                    // raise the fist
        float toMouth = Mathf.Clamp01((attackTimer - (holdTime - 1f)) / 1f);                // last second: bring it to the face
        Quaternion raised = Quaternion.Euler(-95f, 0f, -s * 15f);
        Quaternion mouth = Quaternion.Euler(-150f, 0f, -s * 32f);
        body.armWeight[i] = 1f;
        body.shoulderPose[i] = Quaternion.Slerp(Quaternion.Slerp(body.shoulderPose[i], raised, lift), mouth, toMouth);
        body.elbowPose[i] = Quaternion.Slerp(Quaternion.Euler(-40f, 0f, 0f), Quaternion.Euler(-115f, 0f, 0f), toMouth);
        body.crouchWeight = Mathf.MoveTowards(body.crouchWeight, 0f, dt);

        // The mouth opens as the fist comes up (an expression that never changes, on a mouth that does).
        body.jawOpen = eatTimer < 0f ? toMouth : body.jawOpen;

        if (attackTimer >= holdTime)
        {
            if (!GameSettings.BloodAndGore)
            {
                SoundFX.Play(SoundFX.Clip.Crunch, body.Head.position, 0.9f, 1f / Mathf.Sqrt(scale));
                health.Devoured();
                SteamFX.Burst(body.Head.position, body.height * 0.05f, 25);
                body.jawOpen = 0f;
                EndHold(2.5f);
                return;
            }

            // Blood & Gore: it bites down, then chews, all in the close-up, before the cut to black.
            if (eatTimer < 0f)
            {
                eatTimer = 0f;
                health.Consume();
                SoundFX.Play(SoundFX.Clip.Crunch, body.MouthPosition, 1f, 1f / Mathf.Sqrt(scale));
                BloodFX.Spray(body.MouthPosition, -body.Head.up + body.Head.forward * 0.6f, 1.6f * Mathf.Sqrt(scale), 120, false);
                nextChew = 0.35f;
            }
            eatTimer += dt;
            body.jawOpen = 0.15f + 0.45f * Mathf.Abs(Mathf.Sin(eatTimer * 5.5f));   // chewing
            body.shoulderPose[i] = Quaternion.Slerp(body.shoulderPose[i], Quaternion.Euler(-80f, 0f, -s * 15f), dt * 3f); // hand drops away
            if (eatTimer >= nextChew)
            {
                nextChew += 0.55f;
                SoundFX.Play(SoundFX.Clip.Crunch, body.MouthPosition, 0.7f, Random.Range(0.85f, 1.1f) / Mathf.Sqrt(scale));
                BloodFX.Spray(body.MouthPosition, -body.Head.up, 0.8f * Mathf.Sqrt(scale), 40, false);
                health.SplatterScreen(5, 1.2f);
            }
            if (eatTimer >= 2.2f)
            {
                health.Devoured();
                body.jawOpen = 0f;
                eatTimer = -1f;
                EndHold(2.5f);
            }
        }
    }

    /// <summary>Let go of the player, unless they've already been bitten (then it's too late).</summary>
    void ReleasePlayer(Vector3 velocity)
    {
        if (health == null) return;
        if (health.IsConsumed) health.Devoured();
        else health.ReleaseHold(velocity);
    }

    /// <summary>Called by PlayerHealth when the player cuts free: the hand is cut through.</summary>
    public void OnPlayerEscaped()
    {
        if (CurrentState != State.Holding) return;
        body.CutPart(attackSide == 0 ? TitanPart.PartType.ArmLeft : TitanPart.PartType.ArmRight);
        EndHold(1.5f);
    }

    void EndHold(float extraCooldown = 0f)
    {
        body.armWeight[attackSide] = 0f;
        body.jawOpen = 0f;
        eatTimer = -1f;
        attack = AttackKind.None;
        cooldownTimer = attackCooldown + extraCooldown;
        EnterState(State.Chase);
    }

    void UpdateStomp()
    {
        float down = 0.15f;
        if (attackTimer < stompWindup)
        {
            body.stompWeight = Mathf.SmoothStep(0f, 1f, attackTimer / stompWindup);
        }
        else if (attackTimer < stompWindup + down)
        {
            body.stompWeight = 1f - (attackTimer - stompWindup) / down;
        }
        else
        {
            body.stompWeight = 0f;
            if (!attackHitDone)
            {
                attackHitDone = true;
                Transform knee = body.stompSide == 0 ? body.KneeLeft : body.KneeRight;
                Vector3 foot = knee.position; foot.y = groundY;
                Shockwave(foot, body.height * 0.45f, stompDamage, 14f, 0.25f, "Stamped flat.");
            }
            if (attackTimer > stompWindup + down + 0.7f) EndAttack();
        }
    }

    void UpdateSlam()
    {
        float h = body.height;
        if (attackTimer < slamWindup)
        {
            body.crouchWeight = Mathf.SmoothStep(0f, 1f, attackTimer / slamWindup);   // coil
            lungeSpeed = 0f;
        }
        else if (attackTimer < slamWindup + slamDuration)
        {
            float t = (attackTimer - slamWindup) / slamDuration;
            body.crouchWeight = 1f - t;
            body.slamWeight = t * t;                                  // topples forward, faster and faster
            lungeSpeed = h * 0.7f / slamDuration;                     // throws itself forward
        }
        else
        {
            lungeSpeed = 0f;
            body.slamWeight = 1f;
            body.crouchWeight = 0f;
            Vector3 impact = transform.position + transform.forward * h * 0.55f;
            impact.y = groundY;
            Shockwave(impact, h * 0.5f, slamDamage, 18f, 0.4f, "Crushed under a falling titan.");
            attack = AttackKind.None;
            attackTimer = 0f;
            EnterState(State.Slammed);
        }
    }

    void UpdateSlammed(float dt)
    {
        attackTimer += dt;
        desiredSpeed = 0f;
        lungeSpeed = 0f;
        if (attackTimer < slamLieTime) { body.slamWeight = 1f; return; }   // lying flat: nape is low and exposed
        float t = (attackTimer - slamLieTime) / getUpTime;
        body.slamWeight = 1f - Mathf.SmoothStep(0f, 1f, t);
        if (t >= 1f)
        {
            body.slamWeight = 0f;
            cooldownTimer = attackCooldown;
            EnterState(State.Chase);
        }
    }

    void Shockwave(Vector3 centre, float radius, float damage, float knockback, float maxHeightFraction, string cause)
    {
        SteamFX.Burst(centre, radius * 0.5f, 60);
        Vector3 p = player.transform.position;
        float d = FlatDistance(centre, p);
        float shakeDist = Vector3.Distance(centre, p);
        CameraShake.Add(Mathf.Clamp01(1.2f - shakeDist / (radius * 4f)));
        if (d < radius && p.y - groundY < body.height * maxHeightFraction && health != null)
        {
            float falloff = 1f - d / radius * 0.5f;
            Vector3 away = p - centre; away.y = 0f;
            away = away.sqrMagnitude > 0.01f ? away.normalized : transform.forward;
            health.TakeHit(damage * falloff, (away + Vector3.up).normalized * knockback, cause);
        }
    }

    // ================================================================== helpers

    void ClearPoses()
    {
        body.armWeight[0] = body.armWeight[1] = 0f;
        body.stompWeight = 0f;
        body.crouchWeight = 0f;
        if (CurrentState != State.Slammed) body.slamWeight = 0f;
        body.headWeight = 0f;
        lungeSpeed = 0f;
        desiredSpeed = 0f;
    }

    /// <summary>Lean down more when the player is low.</summary>
    float LowTargetCrouch()
    {
        float rel = (strikeTarget.y - groundY) / body.height;
        return Mathf.Clamp01(1f - rel * 1.6f);
    }

    /// <summary>Rotation for a shoulder joint that points the arm (which hangs along -Y) at a world point.</summary>
    Quaternion AimArm(int side, Vector3 worldTarget)
    {
        Transform shoulder = side == 0 ? body.ShoulderLeft : body.ShoulderRight;
        Vector3 local = body.Chest.InverseTransformDirection(worldTarget - shoulder.position);
        if (local.sqrMagnitude < 0.0001f) return Quaternion.identity;
        return Quaternion.FromToRotation(Vector3.down, local.normalized);
    }

    bool ArmTouchesPlayer(int side, float radius, bool handOnly = false)
    {
        Transform elbow = side == 0 ? body.ElbowLeft : body.ElbowRight;
        Transform hand = hands[side];
        if (hand == null) return false;
        Vector3 tip = hand.position + (hand.position - elbow.position).normalized * body.height * 0.05f;
        Vector3 start = handOnly ? hand.position : elbow.position;
        return DistanceToSegment(PlayerCentre, start, tip) < radius;
    }

    static float DistanceToSegment(Vector3 p, Vector3 a, Vector3 b)
    {
        Vector3 ab = b - a;
        float t = ab.sqrMagnitude > 0f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
        return Vector3.Distance(p, a + ab * t);
    }

    static float FlatDistance(Vector3 a, Vector3 b)
    {
        a.y = 0f; b.y = 0f;
        return Vector3.Distance(a, b);
    }

    /// <summary>
    /// Titans can't stand inside solid buildings: anything tall (not a crushable house) that overlaps the
    /// lower body pushes the titan back out, so it never jitters half inside a wall.
    /// </summary>
    Vector3 PushOutOfBuildings(Vector3 at)
    {
        float h = body.height, r = h * 0.14f;
        Vector3 a = at + Vector3.up * (h * 0.12f + r), b = at + Vector3.up * h * 0.5f;
        int n = Physics.OverlapCapsuleNonAlloc(a, b, r, overlap, ~0, QueryTriggerInteraction.Ignore);
        Vector3 push = Vector3.zero;
        Vector3 centre = at + Vector3.up * h * 0.3f;
        for (int i = 0; i < n; i++)
        {
            Collider c = overlap[i];
            if (c.attachedRigidbody != null) continue;                 // titans, player, limbs
            if (c.GetComponent<TitanPart>() != null) continue;
            var crushable = c.GetComponentInParent<Crushable>();
            if (crushable != null && crushable.WorldBounds.max.y < groundY + h * 0.95f) continue; // it walks through low houses
            if (c.bounds.max.y < groundY + h * 0.3f) continue;          // knee-high clutter: steps over it
            if (c is MeshCollider mc && !mc.convex) continue;
            Vector3 closest = c.ClosestPoint(centre);
            Vector3 away = centre - closest; away.y = 0f;
            float d = away.magnitude;
            if (d < 0.001f)
            {
                // Centre is inside the collider: push out along the nearest side of its bounds.
                Vector3 local = centre - c.bounds.center;
                away = Mathf.Abs(local.x) / Mathf.Max(0.01f, c.bounds.extents.x) > Mathf.Abs(local.z) / Mathf.Max(0.01f, c.bounds.extents.z)
                    ? new Vector3(Mathf.Sign(local.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(local.z));
                d = 0f;
            }
            else away /= d;
            if (d < r) push += away * (r - d);
        }
        return Vector3.ClampMagnitude(push, h * 0.05f);
    }

    Vector3 AvoidObstacles(Vector3 dir, float speed, float dt)
    {
        avoidTimer -= dt;
        if (avoidTimer > 0f) return avoidDirection;
        if (!Blocked(dir, speed)) return dir;

        float[] angles = { 35f, -35f, 70f, -70f, 110f, -110f, 160f };
        foreach (float a in angles)
        {
            Vector3 d = Quaternion.Euler(0f, a, 0f) * dir;
            if (!Blocked(d, speed)) { avoidDirection = d; avoidTimer = 1.2f; return d; }
        }
        return dir;
    }

    bool Blocked(Vector3 dir, float speed)
    {
        float h = body.height;
        Vector3 origin = rb.position + Vector3.up * h * 0.35f;
        float len = Mathf.Max(5f, speed * 2.5f) + h * 0.2f;
        int n = Physics.SphereCastNonAlloc(origin, h * 0.15f, dir, rayHits, len, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            Collider c = rayHits[i].collider;
            if (c.attachedRigidbody == player.Body) continue;
            if (c.GetComponent<TitanPart>() != null) continue;   // other titans (and itself) don't block
            var crushable = c.GetComponentInParent<Crushable>();
            if (crushable != null && crushable.WorldBounds.max.y < groundY + h * 0.95f) continue; // low houses: walks through them
            if (c.bounds.max.y < groundY + h * 0.3f) continue;  // stalls, carts, walls below its knees: steps over them
            if (rayHits[i].distance <= 0f) continue;             // started inside (e.g. ground contact)
            if (Vector3.Dot(rayHits[i].normal, Vector3.up) > 0.7f) continue; // floor
            return true;
        }
        return false;
    }

    float crushTick;

    /// <summary>Low houses in its path collapse under it.</summary>
    void CrushBuildings(float dt)
    {
        crushTick -= dt;
        if (crushTick > 0f) return;
        crushTick = 0.25f;
        float h = body.height;
        Vector3 c = transform.position + Vector3.up * h * 0.25f + transform.forward * h * 0.05f;
        Vector3 half = new Vector3(h * 0.13f, h * 0.25f, h * 0.13f);
        if (CurrentState == State.Slammed) { c += transform.forward * h * 0.45f; half.z = h * 0.4f; half.x = h * 0.2f; }
        int n = Physics.OverlapBoxNonAlloc(c, half, overlap, transform.rotation, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var crushable = overlap[i].GetComponentInParent<Crushable>();
            if (crushable != null && !crushable.Crushed && crushable.WorldBounds.max.y < groundY + h * 0.95f)
                crushable.Crush(transform.position);
        }
    }

    void UpdateHead(float dt)
    {
        // An unsettling, unblinking stare: the head tracks the player with a slight tilt.
        float targetWeight = CurrentState == State.Wander ? 0f : headWeightTarget;
        if (CurrentState == State.Dead || CurrentState == State.Slammed) targetWeight = 0f;
        body.headWeight = Mathf.MoveTowards(body.headWeight, targetWeight, dt * 1.5f);

        Vector3 look = CurrentState == State.Investigate ? lastKnownPosition : PlayerCentre;
        if (CurrentState == State.Holding) look = hands[attackSide] != null ? hands[attackSide].position : look;
        Vector3 local = body.Neck.InverseTransformDirection(look - body.Head.position);
        float yaw = Mathf.Clamp(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, -75f, 75f);
        float pitch = Mathf.Clamp(-Mathf.Atan2(local.y, new Vector2(local.x, local.z).magnitude) * Mathf.Rad2Deg, -55f, 60f);
        float roll = headTilt + Mathf.Sin(Time.time * 0.7f + headTilt) * 4f;
        body.headPose = Quaternion.Euler(pitch, yaw, roll);
    }

    void OnGUI()
    {
        if (!showAlertIcons || alertIconTimer <= 0f || body == null || Camera.main == null) return;
        Vector3 p = body.Head.position + Vector3.up * body.height * 0.15f;
        Vector3 sp = Camera.main.WorldToScreenPoint(p);
        if (sp.z < 0f) return;
        var style = new GUIStyle(GUI.skin.label) { fontSize = 34, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        GUI.color = alertIcon == "!" ? new Color(1f, 0.25f, 0.15f) : new Color(1f, 0.9f, 0.3f);
        GUI.Label(new Rect(sp.x - 25f, Screen.height - sp.y - 25f, 50f, 50f), alertIcon, style);
        GUI.color = Color.white;
    }
}
