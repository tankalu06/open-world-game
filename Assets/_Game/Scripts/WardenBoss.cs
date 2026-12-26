using UnityEngine;

/// <summary>
/// M5, the sixth Primal Titan boss: THE WARDEN (brief: "Broad, with shield-like forearms. Blocks hooks
/// and blades with its arms. Weakness: bait a block, then hit the exposed nape").
/// Pattern:
///  - GUARD: it keeps turning to face you, shield-arms raised. Hooks bounce off the shields, blades clang
///    off its forearms, and a lock-on strike at it gets blocked.
///  - BLOCK (the bait): any strike, slash or hook at it makes it brace into a heavy block. It's planted
///    and can't turn while it holds it, so its nape is open from behind for a few seconds.
///  - BASH: if you don't punish the block, it ends with a shield bash at whatever's in front of it.
///  - SLAM: hang about close in front of it and it raises both shields and brings them down on you.
///  - Three nape cuts. Each one makes it turn quicker and shortens the block.
/// Added and started by MissionDirector.
/// </summary>
public class WardenBoss : MonoBehaviour
{
    public const string MissionName = "Primal Titan: The Warden";
    public const string BossName = "THE WARDEN";

    public enum Phase { Intro, Guard, Block, Bash, SlamWindup, Slam, Stagger, Dead }

    [Header("Fight tuning")]
    public float height = 16f;
    public int napeCutsNeeded = 3;
    public float blockTime = 5f;
    public float guardTurn = 100f;
    public float bashDamage = 30f;
    public float slamDamage = 36f;

    public Phase CurrentPhase { get; private set; } = Phase.Intro;
    public int NapeCuts { get; private set; }
    public int Blocks { get; private set; }
    public int HooksBlocked { get; private set; }
    public int BladesBlocked { get; private set; }
    public int StrikesBlocked { get; private set; }
    public int Bashes { get; private set; }
    public int BashHits { get; private set; }
    public int SlamHits { get; private set; }
    public int Counters { get; private set; }
    /// <summary>Shields glowing red, held low: bait it now and it counters instead of blocking.</summary>
    public bool CounterStance { get; private set; }
    public TitanBody Body => body;
    /// <summary>Which way it braced for the block (its nape is open on the other side).</summary>
    public Vector3 BlockFacing { get; private set; }

    MissionDirector md;
    PlayerController player;
    PlayerHealth health;
    NapeStrike strike;
    Blades blades;
    TitanBody body;
    Rigidbody rb;
    float timer, rage, closeTimer, groundY, crushTimer, stanceTimer = 4f;
    Material plateMat;
    static readonly Color PlateColour = new Color(0.82f, 0.76f, 0.62f);
    static readonly Color CounterColour = new Color(0.95f, 0.32f, 0.22f);
    bool hitDone;
    string lastLog = "";
    static readonly Collider[] crushHits = new Collider[64];

    public void Begin(MissionDirector director, PlayerController p)
    {
        height = Mathf.Min(height * TitanBody.SizeScale, TitanBody.MaxHeight);   // the realistic pass: titans twice as big
        md = director;
        player = p;
        health = p != null ? p.GetComponent<PlayerHealth>() : null;
        strike = p != null ? p.GetComponent<NapeStrike>() : null;
        blades = p != null ? p.GetComponent<Blades>() : null;
        Vector3 spawn = new Vector3(0f, 0f, -120f);   // planted in the avenue, between you and the market
        if (p != null) p.SetSpawn(new Vector3(0f, 1f, -185f));
        var cam = FindAnyObjectByType<PlayerCamera>();
        if (cam != null) cam.SetYaw(0f, 8f);
        body = SpawnWarden(spawn);
        rb = body.GetComponent<Rigidbody>();
        groundY = spawn.y;
        body.NapeHitHandler = OnNapeHit;
        body.PartCutGuard = OnPartCut;
        body.NapeHardened = true;
        body.Died += _ => { CurrentPhase = Phase.Dead; Log("defeated"); Invoke(nameof(Victory), body.fallDuration + 1.5f); };
        md.TrackerText = "";
        CrushAround(spawn);
        Cutscene.Play(StoryBosses.WardenIntro(), spawn + Vector3.up * height * 0.7f, () => { Enter(Phase.Guard); Log("fight starts"); });
    }

    TitanBody SpawnWarden(Vector3 pos)
    {
        var go = new GameObject("Primal_TheWarden");
        go.SetActive(false);
        go.transform.position = pos;
        go.transform.rotation = Quaternion.LookRotation(Vector3.back);
        TitanTraits t = TitanTraits.Random(TitanType.Wanderer, 6631);
        t.height = height;
        t.build = Build.Muscular;
        t.width = 1.45f; t.chestSize = 1.35f; t.limbThickness = 1.35f; t.belly = 0.9f;
        t.hunch = 0.8f;
        t.hair = HairStyle.Cropped;
        t.marks = SkinMarks.Wrinkles;
        t.skin = new Color(0.72f, 0.56f, 0.46f);
        t.archetype = Archetype.Elder;
        t.quirk = Quirk.SlowBlink;
        var b = go.AddComponent<TitanBody>();
        b.modelName = "PrimalWarden";   // its lifelike body
        b.traits = t;
        b.height = height;
        b.randomiseLook = false;
        b.testWalkInCircle = false;
        b.respawnAfterDeath = false;
        b.ExternalDrive = true;
        go.SetActive(true);
        AddShields(b);
        return b;
    }

    /// <summary>Great plates of hardened skin grown along each forearm, wider than the arm itself.</summary>
    void AddShields(TitanBody b)
    {
        Shader shader = Shader.Find("TitanGame/Toon");
        var mat = new Material(shader != null ? shader : Shader.Find("Universal Render Pipeline/Lit")) { name = "WardenPlate" };
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", PlateColour);
        plateMat = mat;
        foreach (var elbow in new[] { b.ElbowLeft, b.ElbowRight })
        {
            if (elbow == null) continue;
            var plate = GameObject.CreatePrimitive(PrimitiveType.Cube);
            plate.name = "ShieldPlate";
            plate.transform.SetParent(elbow, false);
            plate.transform.localPosition = new Vector3(0f, -0.12f, -0.03f);
            plate.transform.localScale = new Vector3(0.2f, 0.28f, 0.04f);
            plate.GetComponent<MeshRenderer>().sharedMaterial = mat;
            plate.AddComponent<WardenShield>().owner = this;
            // A ridge down the middle of each plate.
            var ridge = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(ridge.GetComponent<Collider>());
            ridge.name = "ShieldRidge";
            ridge.transform.SetParent(plate.transform, false);
            ridge.transform.localPosition = new Vector3(0f, 0f, -0.6f);
            ridge.transform.localScale = new Vector3(0.18f, 0.95f, 0.6f);
            ridge.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }
    }

    void Log(string s) { if (s == lastLog) return; lastLog = s; Debug.Log($"[Warden] {s}"); }
    void Enter(Phase p) { CurrentPhase = p; timer = 0f; hitDone = false; }

    // ------------------------------------------------------------------ the pattern

    void Update()
    {
        if (body == null) return;
        body.NapeHardened = CurrentPhase != Phase.Block && CurrentPhase != Phase.Dead;
        if (CurrentPhase == Phase.Intro || CurrentPhase == Phase.Dead || Cutscene.Playing) return;
        float dt = Time.deltaTime;
        timer += dt;
        Vector3 me = Target();
        Vector3 rel = me - body.transform.position;
        float flat = Flat(rel).magnitude;
        bool inFront = Vector3.Dot(Flat(body.transform.forward).normalized, Flat(rel).normalized) > 0.2f;

        // A lock-on strike at it while it's guarding: it blocks (the bait), or counters if it's in that stance.
        if (strike != null && strike.IsStriking && strike.LockedTitan == body && CurrentPhase == Phase.Guard)
        {
            StrikesBlocked++;
            if (CounterStance) { strike.Deflect("COUNTERED!  Wait for its shields to stop glowing"); Counter(); }
            else
            {
                strike.Deflect("BLOCKED!  Now get behind it!");
                Knockback(14f);
                StartBlock(Flat(rel), "lock-on strike");
            }
        }

        switch (CurrentPhase)
        {
            case Phase.Guard:
            {
                // Once it's been cut it learns: now and then it settles into a counter stance.
                if (NapeCuts >= 1)
                {
                    stanceTimer -= dt;
                    if (stanceTimer <= 0f)
                    {
                        CounterStance = !CounterStance;
                        stanceTimer = CounterStance ? Random.Range(2f, 3f) + rage : Random.Range(2.5f, 4f) - rage;
                        Log(CounterStance ? "settles into a counter stance (shields red)" : "back to its blocking guard");
                    }
                }
                SetPlateColour(CounterStance ? CounterColour : PlateColour, dt);
                if (CounterStance) Pose(new Vector3(0.5f, 0.1f, 0.85f), 1f, dt);   // shields low and ready
                else Pose(new Vector3(-0.14f, 0.72f, 0.68f), 1f, dt);   // cross guard: forearms up and crossed, plates a wall before its face
                body.crouchWeight = Mathf.MoveTowards(body.crouchWeight, 0.12f, dt);
                body.CurrentSpeed = flat > 34f ? 1.8f * body.SpeedMultiplier : 0f;
                if (body.CurrentSpeed > 0f) { crushTimer -= dt; if (crushTimer <= 0f) { crushTimer = 0.35f; CrushAround(body.transform.position); } }
                // Loitering close in front: it brings both shields down.
                closeTimer = flat < height * 0.9f && inFront && rel.y < height * 1.1f ? closeTimer + dt : 0f;
                if (closeTimer > 1.4f) { closeTimer = 0f; Enter(Phase.SlamWindup); Log("raises both shields to slam"); }
                break;
            }
            case Phase.Block:
            {
                // Braced hard towards where the attack came from. Planted: it can't turn.
                Pose(new Vector3(-0.06f, 0.5f, 0.86f), 1f, dt * 3f);   // braced: plates shoved forward
                body.crouchWeight = Mathf.MoveTowards(body.crouchWeight, 0.35f, dt * 3f);
                body.CurrentSpeed = 0f;
                if (timer >= blockTime * Mathf.Lerp(1f, 0.78f, rage)) { Enter(Phase.Bash); Bashes++; Log("shield bash"); }
                break;
            }
            case Phase.Bash:
            {
                float k = Mathf.Clamp01(timer / 0.35f);
                Pose(Vector3.Lerp(new Vector3(0.3f, 0.3f, 0.9f), new Vector3(0.55f, -0.05f, 1f), k), 1f, dt * 10f);
                if (!hitDone && k >= 1f)
                {
                    hitDone = true;
                    SoundFX.Play(SoundFX.Clip.BigImpact, body.transform.position + body.transform.forward * height * 0.4f + Vector3.up * height * 0.5f, 1f, 0.9f);
                    if (health != null && !health.IsDead && flat < height * 1.05f && inFront && rel.y < height * 1.1f)
                    {
                        BashHits++;
                        health.TakeHit(bashDamage, (Flat(rel).normalized * 1.4f + Vector3.up * 0.6f).normalized * 26f, "Smashed by the Warden's shield.");
                        Log("bash hits the player");
                    }
                }
                if (timer >= 0.9f) Enter(Phase.Guard);
                break;
            }
            case Phase.SlamWindup:
            {
                Pose(new Vector3(0.25f, 1f, 0.15f), 1f, dt * 4f);   // both shields high overhead
                body.crouchWeight = Mathf.MoveTowards(body.crouchWeight, 0f, dt * 2f);
                if (timer >= 0.85f) Enter(Phase.Slam);
                break;
            }
            case Phase.Slam:
            {
                float k = Mathf.Clamp01(timer / 0.25f);
                Pose(Vector3.Lerp(new Vector3(0.25f, 1f, 0.15f), new Vector3(0.2f, -0.6f, 0.8f), k), 1f, dt * 14f);
                body.crouchWeight = 0.4f * k;
                if (!hitDone && k >= 1f)
                {
                    hitDone = true;
                    Vector3 impact = body.transform.position + body.transform.forward * height * 0.55f;
                    SoundFX.Play(SoundFX.Clip.BigImpact, impact, 1f, 0.7f);
                    SteamFX.Burst(impact, height * 0.3f, 50, new Color(0.7f, 0.62f, 0.5f));
                    CameraShake.Add(0.4f);
                    CrushAround(impact);
                    Vector3 r2 = me - impact;
                    if (health != null && !health.IsDead && Flat(r2).magnitude < height * 0.55f && r2.y < height * 0.75f)
                    {
                        SlamHits++;
                        health.TakeHit(slamDamage, (Flat(r2).normalized + Vector3.up * 0.8f).normalized * 22f, "Crushed under the Warden's shields.");
                        Log("slam hits the player");
                    }
                }
                if (timer >= 1.1f) Enter(Phase.Guard);
                break;
            }
            case Phase.Stagger:
                body.CurrentSpeed = 0f;
                Pose(new Vector3(0.6f, -0.3f, 0.2f), 1f, dt * 3f);
                if (timer >= 1.6f) Enter(Phase.Guard);
                break;
        }
    }

    void FixedUpdate()
    {
        if (body == null || rb == null || body.IsDead || CurrentPhase == Phase.Intro || Cutscene.Playing) return;
        float dt = Time.fixedDeltaTime;
        if (CurrentPhase == Phase.Guard || CurrentPhase == Phase.SlamWindup)
        {
            // Always squaring up to you.
            Vector3 to = Flat(Target() - rb.position);
            float turn = CurrentPhase == Phase.Guard ? guardTurn * Mathf.Lerp(1f, 1.5f, rage) : 40f;
            if (to.sqrMagnitude > 0.01f) rb.MoveRotation(Quaternion.RotateTowards(rb.rotation, Quaternion.LookRotation(to.normalized), turn * dt));
        }
        float speed = body.CurrentSpeed * (height / 9f);
        if (speed > 0.05f)
        {
            Vector3 next = rb.position + body.transform.forward * speed * dt;
            next.y = groundY;
            rb.MovePosition(next);
        }
    }

    /// <summary>Both arms to a pose: 'dir' is the right arm's direction (mirrored for the left).</summary>
    void Pose(Vector3 dir, float weight, float rate)
    {
        for (int i = 0; i < 2; i++)
        {
            Vector3 d = new Vector3(i == 0 ? -dir.x : dir.x, dir.y, dir.z).normalized;
            body.armWeight[i] = Mathf.MoveTowards(body.armWeight[i], weight, rate * 4f);
            body.shoulderPose[i] = Quaternion.Slerp(body.shoulderPose[i], Quaternion.FromToRotation(Vector3.down, d), Mathf.Clamp01(rate * 6f));
        }
    }

    /// <summary>A bait while it's in its counter stance: no block, an instant bash back at you.</summary>
    void Counter()
    {
        Counters++;
        Vector3 to = Flat(Target() - body.transform.position);
        if (to.sqrMagnitude > 0.01f && rb != null) { rb.rotation = Quaternion.LookRotation(to.normalized); body.transform.rotation = rb.rotation; }
        Enter(Phase.Bash);
        Bashes++;
        Knockback(18f);
        SoundFX.Play(SoundFX.Clip.Roar, body.Head.position, 0.8f, 1.1f);
        Log("COUNTERS the bait");
    }

    void SetPlateColour(Color c, float dt)
    {
        if (plateMat == null || !plateMat.HasProperty("_BaseColor")) return;
        plateMat.SetColor("_BaseColor", Color.Lerp(plateMat.GetColor("_BaseColor"), c, Mathf.Clamp01(dt * 6f)));
    }

    void StartBlock(Vector3 from, string why)
    {
        if (CurrentPhase != Phase.Guard) return;
        if (CounterStance) { Counter(); return; }
        Blocks++;
        BlockFacing = from.sqrMagnitude > 0.01f ? from.normalized : Flat(body.transform.forward).normalized;
        if (rb != null) { rb.rotation = Quaternion.LookRotation(BlockFacing); body.transform.rotation = rb.rotation; }
        Enter(Phase.Block);
        SoundFX.Play(SoundFX.Clip.Clank, body.transform.position + Vector3.up * height * 0.6f + BlockFacing * height * 0.3f, 1f, 0.6f);
        SteamFX.Burst(body.transform.position + Vector3.up * height * 0.6f + BlockFacing * height * 0.35f, height * 0.06f, 20, new Color(1f, 0.8f, 0.4f));
        Log($"blocks ({why}): planted, nape open from behind");
    }

    void Knockback(float speed)
    {
        if (player == null || player.Body.isKinematic) return;
        Vector3 away = Flat(player.transform.position - body.transform.position).normalized;
        player.Body.linearVelocity = away * speed + Vector3.up * speed * 0.4f;
    }

    /// <summary>Called by a shield when a hook bites into it: it bounces off, and the Warden braces.</summary>
    public void OnHookBlocked(GrappleHook hook, Vector3 point)
    {
        HooksBlocked++;
        SteamFX.Burst(point, height * 0.03f, 10, new Color(1f, 0.8f, 0.4f));
        SoundFX.Play(SoundFX.Clip.Clank, point, 1f, 1.4f);
        if (CurrentPhase == Phase.Guard) StartBlock(Flat(Target() - body.transform.position), "hook");
        Log("a hook bounces off its shield");
    }

    /// <summary>Its forearms are armour: they can't be cut. A slash at it while it guards makes it block.</summary>
    string OnPartCut(TitanPart.PartType type)
    {
        bool arm = type == TitanPart.PartType.ArmLeft || type == TitanPart.PartType.ArmRight;
        if (arm || CurrentPhase == Phase.Guard)
        {
            BladesBlocked++;
            SoundFX.Play(SoundFX.Clip.Clank, body.transform.position + Vector3.up * height * 0.6f, 1f, 1.2f);
            if (CurrentPhase == Phase.Guard) StartBlock(Flat(Target() - body.transform.position), "blades");
            Log($"blades clang off ({type})");
            return "CLANG!  Its shields turn the blade";
        }
        return null;   // a leg or an eye while it's committed to a block: that lands
    }

    void CrushAround(Vector3 p)
    {
        int n = Physics.OverlapCapsuleNonAlloc(p + Vector3.up * height * 0.1f, p + Vector3.up * height * 0.55f, height * 0.2f, crushHits, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var c = crushHits[i].GetComponentInParent<Crushable>();
            if (c != null && !c.Crushed) c.Crush(p);
        }
    }

    // ------------------------------------------------------------------ nape

    string OnNapeHit(int grade, Vector3 direction)
    {
        bool fromBehind = Vector3.Dot(Flat(direction).normalized, Flat(body.transform.forward).normalized) > 0.1f;
        if (CurrentPhase != Phase.Block)
        {
            BladesBlocked++;
            if (CurrentPhase == Phase.Guard) StartBlock(Flat(Target() - body.transform.position), "nape attempt");
            Log("nape attempt blocked");
            return "BLOCKED!  Bait a block, then get behind it";
        }
        if (!fromBehind) { Log("nape cut from the front: blocked"); return "From BEHIND! Its shields cover the front"; }
        NapeCuts++;
        Log($"nape cut {NapeCuts}/{napeCutsNeeded}");
        if (NapeCuts >= napeCutsNeeded) return null;
        rage = NapeCuts / (float)(napeCutsNeeded - 1);
        SteamFX.Burst(body.NapeTransform.position, height * 0.25f, 90);
        SoundFX.Play(SoundFX.Clip.Roar, body.Head.position, 1f, 0.7f);
        body.HealAllLimbs();
        Enter(Phase.Stagger);
        body.NapeHardened = true;   // it staggers, but its guard closes over the nape at once
        return $"DEEP CUT  {NapeCuts}/{napeCutsNeeded}  It's raising its guard!";
    }

    void Victory() => Cutscene.Play(StoryBosses.WardenOutro(), body != null ? body.transform.position : Vector3.zero, () => md.CompleteScripted(true, ""));

    Vector3 Target() => player != null ? player.transform.position : body.transform.position;
    static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

    /// <summary>Auto-test hooks.</summary>
    public void TestBlockNow() { if (CurrentPhase != Phase.Guard) Enter(Phase.Guard); CounterStance = false; stanceTimer = 99f; StartBlock(Flat(Target() - body.transform.position), "test"); }
    public void TestCounterStance() { if (CurrentPhase != Phase.Guard) Enter(Phase.Guard); CounterStance = true; stanceTimer = 99f; }

    // ------------------------------------------------------------------ HUD

    void OnGUI()
    {
        if (body == null || CurrentPhase == Phase.Intro || Cutscene.Playing) return;
        float w = Screen.width;
        float bw = Mathf.Min(560f, w - 80f), bx = (w - bw) * 0.5f, by = 22f;
        GUI.color = new Color(0f, 0f, 0f, 0.6f);
        GUI.DrawTexture(new Rect(bx - 4f, by - 4f, bw + 8f, 44f), Texture2D.whiteTexture);
        GUI.color = new Color(1f, 0.88f, 0.7f);
        GUI.Label(new Rect(bx, by - 2f, bw, 22f), BossName + "   ·   Primal Titan", new GUIStyle(GUI.skin.label) { fontSize = 15, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter });
        float seg = (bw - 8f) / napeCutsNeeded;
        for (int i = 0; i < napeCutsNeeded; i++)
        {
            GUI.color = i < NapeCuts ? new Color(0.25f, 0.25f, 0.25f, 0.9f) : new Color(0.75f, 0.2f, 0.18f, 0.95f);
            GUI.DrawTexture(new Rect(bx + i * (seg + 4f), by + 22f, seg, 12f), Texture2D.whiteTexture);
        }
        string tip = CurrentPhase == Phase.Block ? "IT'S BLOCKING AND CAN'T TURN: GET BEHIND IT, HIT THE NAPE!"
                   : CurrentPhase == Phase.SlamWindup ? "SHIELDS UP: GET CLEAR!"
                   : CurrentPhase == Phase.Bash ? "SHIELD BASH!"
                   : CounterStance ? "Its shields are glowing: it will counter. Wait..."
                   : "It blocks everything from the front. Bait a block with a strike or a hook.";
        GUI.color = CurrentPhase == Phase.Guard ? Color.white : new Color(1f, 0.8f, 0.3f);
        GUI.Label(new Rect(0f, by + 40f, w, 24f), tip, new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false, clipping = TextClipping.Overflow });
        GUI.color = Color.white;
    }
}

/// <summary>A Warden's forearm shield: hooks bounce off it.</summary>
public class WardenShield : MonoBehaviour, IHookDeflector
{
    public WardenBoss owner;
    public bool DeflectHook(GrappleHook hook, Vector3 point)
    {
        if (owner != null) owner.OnHookBlocked(hook, point);
        return true;
    }
}
