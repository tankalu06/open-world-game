using UnityEngine;

/// <summary>
/// One grapple hook. Add TWO of these to the Player: one with Side = Left (Q), one with Side = Right (E).
/// Left click fires both.
///
/// Physics: the rope is a hard distance limit, not a spring. If you are at or past the rope's length,
/// any velocity moving away from the anchor is removed and you are pulled back onto the rope.
/// Gravity does the rest, which gives a true pendulum swing that keeps its momentum.
/// While held, the gear also winds you in at autoReelSpeed.
/// </summary>
[DefaultExecutionOrder(50)] // after PlayerController has applied gravity and movement
public class GrappleHook : MonoBehaviour
{
    public enum Side { Left = -1, Right = 1 }
    public enum State { Idle, Flying, Attached, Retracting }

    [Header("Setup")]
    public Side side = Side.Left;
    public GrappleSettings settings;

    [Header("References (auto-filled if left empty)")]
    public PlayerController player;
    public InputReader input;
    public Camera aimCamera;

    // ---- Read by other scripts ----
    public State CurrentState { get; private set; } = State.Idle;
    /// <summary>While true (e.g. the player is held by a titan) the hook lets go and can't be fired.</summary>
    public bool Locked { get; set; }
    [Tooltip("Upward help while swinging below the anchor (m/s per second). Higher = swings arc up more")]
    public float swingLift = 32f;
    [Tooltip("Upward speed you pop off the ground with when a hook pulls you")]
    public float groundPop = 8f;
    [Tooltip("Speed you're snapped towards the anchor the moment the hook bites")]
    public float attachYank = 20f;
    [Tooltip("How much of gravity the gear cancels while hooked (m/s per second). Gravity is 25, so 14 leaves it light but still swinging")]
    public float gravityAssist = 18f;
    bool yankPending;
    [Tooltip("Minimum reel-in speed while hooked (m/s), whatever the settings asset says")]
    public float minReelSpeed = 16f;
    [Tooltip("Letting go mid-swing flings you forward: speed multiplier and extra lift")]
    public float releaseFling = 1.12f;
    public float releaseLift = 1.8f;

    [Header("Swing feel")]
    [Tooltip("0 = direct pull (you fly straight at the anchor), 1 = pure pendulum like a web swing. In between mixes the two. Shift still reels you in fast either way.")]
    [Range(0f, 1f)] public float swingStyle = 0.7f;
    [Tooltip("Speed you build along the arc while swinging through the bottom of it (m/s per second), scaled by swing style")]
    public float swingPump = 11f;
    [Tooltip("Top speed a swing can build up to on its own (m/s)")]
    public float maxSwingSpeed = 42f;
    public bool IsAttached => CurrentState == State.Attached;
    [Tooltip("How quickly unwanted sideways swing dies away (1/s). Higher = tighter, more controlled.")]
    public float sideDamping = 1.8f;
    [Tooltip("Top speed sprinting along the ground behind a low rope (m/s)")]
    public float groundRunMaxSpeed = 17f;
    /// <summary>On your feet, being pulled along the ground by this rope.</summary>
    public bool GroundRunning { get; private set; }
    /// <summary>This hook was fired from a standstill: reel straight in rather than swing.</summary>
    bool directPull;
    /// <summary>What the hook is stuck in (null for a miss).</summary>
    public Transform AnchorObject => anchorTransform;
    /// <summary>The launcher on the character's hip that this wire fires from (drawn from here). Set by PlayerAvatar.</summary>
    [System.NonSerialized] public Transform launcher;
    public float RopeLength { get; private set; }
    public Vector3 AnchorPoint => anchorTransform != null ? anchorTransform.TransformPoint(anchorLocal) : anchorWorld;

    Transform anchorTransform;   // what we hooked into (so the anchor moves with it, e.g. a titan later)
    Vector3 anchorLocal;         // hit point in that object's local space
    Vector3 anchorWorld;
    Vector3 missTarget;
    bool targetIsMiss;
    bool hadAnchorObject;
    Vector3 tipPosition;
    bool wasHeld;

    LineRenderer line;
    Transform tipVisual;
    GrappleHook[] allHooks;
    GasTank gas;
    static readonly RaycastHit[] hitBuffer = new RaycastHit[16];

    void Awake()
    {
        if (player == null) player = GetComponentInParent<PlayerController>();
        if (player == null) player = FindFirstObjectByType<PlayerController>();
        if (input == null) input = FindFirstObjectByType<InputReader>();
        if (aimCamera == null) aimCamera = Camera.main;
        if (settings == null) settings = ScriptableObject.CreateInstance<GrappleSettings>();
        allHooks = player.GetComponentsInChildren<GrappleHook>();
        gas = player.GetComponent<GasTank>();
        BuildVisuals();
    }

    void OnDestroy()
    {
        if (tipVisual != null) Destroy(tipVisual.gameObject);
    }

    // ------------------------------------------------------------------ input + visuals (every frame)

    void Update()
    {
        if (input == null || player == null) return;

        bool held = !Locked && (side == Side.Left ? input.HookLeftHeld : input.HookRightHeld);
        if (held && !wasHeld && (CurrentState == State.Idle || CurrentState == State.Retracting)) Fire();
        if (!held && wasHeld && (CurrentState == State.Flying || CurrentState == State.Attached)) Release();
        wasHeld = held;

        UpdateTip(Time.deltaTime);
        DrawRope();
    }

    /// <summary>Auto-test hook: bite straight into this point (keep the hook button held, or it lets go).</summary>
    public void TestAttachAt(Collider c, Vector3 point)
    {
        anchorTransform = c.transform; anchorLocal = anchorTransform.InverseTransformPoint(point); anchorWorld = point;
        hadAnchorObject = true; targetIsMiss = false; tipPosition = point; wasHeld = true;
        CurrentState = State.Attached; yankPending = true;
        RopeLength = Vector3.Distance(Origin(true), AnchorPoint);
        directPull = player.Grounded || player.Body.linearVelocity.magnitude < 8f;
    }

    void Fire()
    {
        Vector3 origin = Origin(false);
        tipPosition = origin;

        float bias = (int)side * settings.sideAimOffset;
        if (AimAssist.FindAnchor(aimCamera, player.Body, origin, settings, bias, out AimAssist.Result hit))
        {
            anchorTransform = hit.collider.transform;
            anchorLocal = anchorTransform.InverseTransformPoint(hit.point);
            anchorWorld = hit.point;
            hadAnchorObject = true;
            targetIsMiss = false;
        }
        else
        {
            // Nothing in range: the hook flies out to full length and winds back.
            Ray ray = aimCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            missTarget = origin + ray.direction * settings.maxRange;
            anchorTransform = null;
            hadAnchorObject = false;
            targetIsMiss = true;
        }
        CurrentState = State.Flying;
    }

    public void Release()
    {
        if (CurrentState == State.Idle) return;
        // Letting go of the last rope mid-swing flings you on with your momentum, so swings chain together.
        if (CurrentState == State.Attached && !Locked && player != null && !player.Body.isKinematic)
        {
            bool otherAttached = false;
            foreach (GrappleHook h in allHooks) if (h != this && h != null && h.IsAttached) otherAttached = true;
            Vector3 v = player.Body.linearVelocity;
            // Let go on the up-swing and you sail on up and over, like a web swing.
            float lift = releaseLift + (v.y > 0f ? 1.8f * swingStyle : 0f);
            if (!otherAttached && v.magnitude > 8f) player.Body.linearVelocity = v * releaseFling + Vector3.up * lift;
        }
        CurrentState = State.Retracting;
    }

    void UpdateTip(float dt)
    {
        Vector3 origin = Origin(false);
        switch (CurrentState)
        {
            case State.Flying:
            {
                Vector3 target = targetIsMiss ? missTarget : AnchorPoint;
                tipPosition = Vector3.MoveTowards(tipPosition, target, settings.hookTravelSpeed * dt);
                if ((tipPosition - target).sqrMagnitude < 0.0001f)
                {
                    if (targetIsMiss)
                    {
                        CurrentState = State.Retracting;
                    }
                    else if (anchorTransform != null && anchorTransform.GetComponent<IHookDeflector>() is IHookDeflector deflector && deflector.DeflectHook(this, AnchorPoint))
                    {
                        // Bounced off (a Warden's shield): nothing to hold.
                        CurrentState = State.Retracting;
                    }
                    else
                    {
                        CurrentState = State.Attached;
                        yankPending = true;
                        RopeLength = Vector3.Distance(Origin(true), AnchorPoint);
                        // Fired from a standstill: it reels you straight in to the anchor, no big pendulum.
                        directPull = player.Grounded || player.Body.linearVelocity.magnitude < 8f;
                    }
                }
                break;
            }
            case State.Attached:
                tipPosition = AnchorPoint;
                break;
            case State.Retracting:
                tipPosition = Vector3.MoveTowards(tipPosition, origin, settings.retractSpeed * dt);
                if ((tipPosition - origin).sqrMagnitude < 0.01f) CurrentState = State.Idle;
                break;
        }

        // If what we hooked into gets destroyed, let go.
        if (CurrentState == State.Attached && hadAnchorObject && anchorTransform == null) Release();
    }

    // ------------------------------------------------------------------ rope physics (fixed rate)

    void FixedUpdate()
    {
        if (player == null) return;

        // While any hook is attached, the player's normal ground/air movement steps aside.
        int attachedCount = 0;
        foreach (GrappleHook h in allHooks) if (h != null && h.IsAttached) attachedCount++;
        player.ExternalControl = attachedCount > 0;

        if (!IsAttached) { GroundRunning = false; return; }

        float dt = Time.fixedDeltaTime;
        Rigidbody rb = player.Body;
        Vector3 origin = Origin(true);
        Vector3 toAnchor = AnchorPoint - origin;
        float dist = toAnchor.magnitude;
        if (dist < 0.001f) return;
        Vector3 dir = toAnchor / dist; // unit vector from player to anchor

        // A rope can only get shorter on its own, never longer.
        RopeLength = Mathf.Min(RopeLength, dist);

        // Normal reel while held: with a pendulum swing style it barely winds in, so you arc rather than
        // fly straight at the anchor. Off the ground it winds in hard to get you up into the swing.
        // Shift winds in much faster and uses a little gas.
        float directReel = Mathf.Max(settings.autoReelSpeed, minReelSpeed);
        float reel = Mathf.Lerp(directReel, 6f, swingStyle);
        if (player.Grounded || directPull) reel = directReel;
        bool boosting = false;
        if (input != null && input.ReelHeld)
        {
            if (gas == null) { reel = settings.boostReelSpeed * 0.8f; boosting = true; }
            else if (gas.TryUse(settings.boostReelGasPerSecond * dt / attachedCount)) { reel = settings.boostReelSpeed * 0.8f; boosting = true; }
        }
        if (RopeLength <= settings.minRopeLength) reel = 0f;

        Vector3 v = rb.linearVelocity;

        // WASD steering while hanging (shared between attached hooks so two hooks don't double it),
        // mostly across the rope so it steers the arc instead of fighting it.
        Vector3 steer = player.WishDirection;
        steer = Vector3.Lerp(steer, Vector3.ProjectOnPlane(steer, dir), swingStyle);
        v += steer * (settings.swingSteerAcceleration * dt / attachedCount);

        // You fly the gear, not the other way round: sideways swing (across the way you're looking) dies
        // away unless you're steering into it, so a hook off to one side curves you round instead of
        // flinging you out wide and back like a wrecking ball.
        if (aimCamera != null)
        {
            Vector3 camRight = aimCamera.transform.right; camRight.y = 0f;
            if (camRight.sqrMagnitude > 0.01f)
            {
                camRight.Normalize();
                float sideV = Vector3.Dot(v, camRight);
                float steerSide = Vector3.Dot(player.WishDirection, camRight);
                if (sideV * steerSide < 0.1f) v -= camRight * sideV * (1f - Mathf.Exp(-sideDamping * dt)) / attachedCount;
            }
        }

        bool taut = dist >= RopeLength - 0.01f;
        if (taut)
        {
            // Velocity along the rope (positive = towards anchor). Remove any outward part,
            // and make sure we move in at least at reel speed. Sideways velocity is untouched,
            // which is what keeps the swing's momentum.
            float radial = Vector3.Dot(v, dir);
            if (radial < reel) v += dir * (reel - radial);

            // If we drifted past the rope length, pull the position back onto it.
            float excess = dist - RopeLength;
            if (excess > 0f) rb.position += dir * (excess * settings.constraintStiffness);
        }

        RopeLength = Mathf.Max(settings.minRopeLength, RopeLength - reel * dt);
        // The moment the hook bites: a sharp yank towards the anchor, so you're flung, not dragged.
        // Slow or standing: a full yank to get you going. Already flying: keep your momentum and just swing.
        if (yankPending)
        {
            yankPending = false;
            float speedNow = v.magnitude;
            float yank = Mathf.Lerp(attachYank, 12f, swingStyle * Mathf.Clamp01((speedNow - 4f) / 10f));
            float radialNow = Vector3.Dot(v, dir);
            if (radialNow < yank) v += dir * (yank - radialNow);
        }

        // While hooked the gear carries part of your weight. Less of it in a pendulum swing, so gravity
        // drives the arc: you drop, pick up speed at the bottom and climb the other side.
        float carried = Mathf.Lerp(gravityAssist, 5.5f, swingStyle);   // less carried: you feel your weight
        // Fired from a standstill, the gear carries all of you: a straight pull to the anchor, not a dip to the street.
        if (directPull && player.tuning != null) carried = Mathf.Max(carried, player.tuning.gravity);
        v.y += carried * dt / attachedCount;

        // Swing assist: below the anchor you're lifted towards its height (so you don't skim the floor)...
        float below = AnchorPoint.y - origin.y;
        if (below > 1f) v.y += Mathf.Lerp(swingLift, 6f, swingStyle) * Mathf.Clamp01(below / 6f) * dt / attachedCount;
        // ...and swinging through the bottom of the arc pumps you along it, building speed swing to swing.
        if (taut && dir.y > 0.2f)
        {
            Vector3 along = v - dir * Vector3.Dot(v, dir);
            if (along.sqrMagnitude > 4f) v += along.normalized * (swingPump * swingStyle * Mathf.Clamp01(dir.y) * dt / attachedCount);
        }
        if (!boosting && v.magnitude > maxSwingSpeed) v = v.normalized * Mathf.Lerp(v.magnitude, maxSwingSpeed, 0.1f);
        // On the ground: with the anchor high above (or Space held) the gear lifts you off. With the rope
        // running out low and level you stay on your feet and sprint along behind it, pulled faster
        // than you could run.
        GroundRunning = false;
        if (player.Grounded && !player.Launching)
        {
            // Only a slide you came in with carries on along the street; otherwise the gear lifts you off.
            bool liftOff = dir.y > 0.55f || (input != null && input.JumpHeld) || !player.IsSliding;
            if (liftOff) { if (dir.y > -0.3f && v.y < groundPop * 0.5f) v.y = groundPop; }
            else
            {
                Vector3 flatV = new Vector3(v.x, 0f, v.z);
                float cap = boosting ? groundRunMaxSpeed * 1.3f : groundRunMaxSpeed;
                if (flatV.magnitude > cap) flatV = flatV.normalized * cap;
                v = flatV + Vector3.up * Mathf.Min(v.y, 0f);
                GroundRunning = true;
            }
        }
        rb.linearVelocity = v;
    }

    // ------------------------------------------------------------------ helpers

    /// <summary>Where the wire leaves the gear: hip height, offset left or right.</summary>
    Vector3 Origin(bool physics)
    {
        Vector3 right = aimCamera != null ? aimCamera.transform.right : Vector3.right;
        right.y = 0f;
        if (right.sqrMagnitude < 0.0001f) right = Vector3.right;
        right.Normalize();
        Vector3 basePos = physics ? player.Body.position : player.transform.position;
        return basePos + Vector3.up * 1.0f + right * ((int)side * 0.25f);
    }

    /// <summary>
    /// Raycast through the centre of the screen. Returns the first thing hit that isn't the player
    /// and is within range of 'from'. Also used by AimReticle.
    /// </summary>
    public static bool TryGetAimPoint(Camera cam, Rigidbody ignore, Vector3 from, float range, out RaycastHit best)
    {
        best = default;
        if (cam == null) return false;

        Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        float extra = Vector3.Distance(cam.transform.position, from);
        int count = Physics.RaycastNonAlloc(ray, hitBuffer, range + extra, ~(1 << 2), QueryTriggerInteraction.Ignore);

        bool found = false;
        float bestDistance = float.MaxValue;
        for (int i = 0; i < count; i++)
        {
            RaycastHit h = hitBuffer[i];
            if (ignore != null && h.collider.attachedRigidbody == ignore) continue;
            if (h.distance < bestDistance)
            {
                bestDistance = h.distance;
                best = h;
                found = true;
            }
        }

        if (found && Vector3.Distance(from, best.point) > range) found = false;
        return found;
    }

    void BuildVisuals()
    {
        // A child object holds the wire (one LineRenderer per object, and we have two hooks).
        var ropeObject = new GameObject($"Rope_{side}");
        ropeObject.transform.SetParent(transform, false);
        line = ropeObject.AddComponent<LineRenderer>();
        line.useWorldSpace = true;
        line.positionCount = settings.ropeSegments;
        line.widthMultiplier = settings.ropeWidth;
        line.numCapVertices = 2;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows = false;

        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        var mat = new Material(shader) { name = "RopeMaterial" };
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", settings.ropeColor);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", settings.ropeColor);
        line.sharedMaterial = mat;
        line.enabled = false;

        // The hook head: a small block that flies out and sticks in.
        GameObject tip = GameObject.CreatePrimitive(PrimitiveType.Cube);
        DestroyImmediate(tip.GetComponent<Collider>());
        tip.name = $"HookTip_{side}";
        tip.transform.localScale = new Vector3(0.12f, 0.12f, 0.3f);
        tipVisual = tip.transform;
        tip.SetActive(false);
    }

    void DrawRope()
    {
        bool visible = CurrentState != State.Idle;
        line.enabled = visible;
        tipVisual.gameObject.SetActive(visible);
        if (!visible) return;

        Vector3 a = launcher != null ? launcher.position : Origin(false);
        Vector3 b = tipPosition;
        Vector3 ab = b - a;
        float dist = ab.magnitude;

        // Sag: slack rope droops, a taut rope is almost straight.
        float slack;
        if (CurrentState == State.Attached) slack = Mathf.Max(0f, RopeLength - dist);
        else if (CurrentState == State.Retracting) slack = 0.5f;
        else slack = 0f;
        float sag = Mathf.Min(slack * settings.slackSag + 0.003f * dist, 4f);

        // A flying wire wobbles a little, like it's being whipped out.
        Vector3 side3 = dist > 0.01f ? Vector3.Cross(ab / dist, Vector3.up) : Vector3.zero;
        if (side3.sqrMagnitude < 0.0001f) side3 = Vector3.right;
        side3.Normalize();
        float wobble = CurrentState == State.Flying ? 0.15f : 0f;

        int n = settings.ropeSegments;
        if (line.positionCount != n) line.positionCount = n;
        line.widthMultiplier = settings.ropeWidth;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)(n - 1);
            Vector3 p = Vector3.Lerp(a, b, t);
            p += Vector3.down * (sag * 4f * t * (1f - t));
            p += side3 * (Mathf.Sin(t * Mathf.PI * 3f + Time.time * 40f) * wobble * (1f - t) * t * 4f);
            line.SetPosition(i, p);
        }

        tipVisual.position = b;
        if (dist > 0.01f) tipVisual.rotation = Quaternion.LookRotation(ab / dist, Vector3.up);
    }
}

/// <summary>Something a hook can't bite into (a Warden's shield): it's told when a hook hits it.</summary>
public interface IHookDeflector
{
    /// <summary>Return true to bounce the hook off.</summary>
    bool DeflectHook(GrappleHook hook, Vector3 point);
}
