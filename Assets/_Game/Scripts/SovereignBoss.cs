using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// M5, the ninth and last Primal Titan boss: THE SOVEREIGN (brief: "Towering and robed in hardened skin
/// folds, with a resonant throat-sac. A deep tone summons and steers every lesser titan nearby, turning a
/// district into a coordinated swarm. Weakness: cut the throat-sac to break its hold, then deal with the swarm").
/// Pattern:
///  - COMMAND: it stands over the district while its titans hunt you as one. Close in and it swats at you.
///  - TONE (the tell): its throat-sac swells and glows, a rising drone. Then the tone booms out: more
///    titans pour in and every titan nearby is turned on you.
///  - Once the tone has sounded the sac hangs swollen for a few seconds, and it can be cut.
///    The rest of the time it's folded under hardened skin.
///  - HOLD BROKEN: the sac bursts, every titan loses the thread and wanders, slow and lost, and the
///    Sovereign reels. Cut down the lost swarm: when its last servant falls it sinks to its knees,
///    nape open. Too slow, and it recovers and calls them again. Each round the swarm is bigger.
///  - Three nape cuts. When it dies, every titan it held collapses with it.
/// Added and started by MissionDirector.
/// </summary>
public class SovereignBoss : MonoBehaviour
{
    public const string MissionName = "Primal Titan: The Sovereign";
    public const string BossName = "THE SOVEREIGN";

    public enum Phase { Intro, Command, Tone, Ringing, Swat, Shaken, Kneel, Dead, Flee }

    [Header("Fight tuning")]
    public float height = 26f;
    public int napeCutsNeeded = 3;
    public float commandTime = 8f;
    public float toneWindup = 2.4f;
    public float ringTime = 4f;
    public float kneelTime = 10f;
    [Tooltip("After its sac is cut you get this long to clear the lost swarm, plus shakenPerTitan for each titan in it (capped at shakenMax)")]
    public float shakenTime = 15f;
    public float shakenPerTitan = 8f;
    public float shakenMax = 55f;
    /// <summary>How long this round's lost swarm has before it recovers.</summary>
    public float ShakenLimit { get; private set; }
    [Tooltip("Swarm size for the first round; one more after its first nape cut")]
    public int swarmCap = 3;
    public float swatDamage = 45f;
    public float toneBlastRadius = 30f;
    public float toneBlastDamage = 22f;

    public Phase CurrentPhase { get; private set; } = Phase.Intro;

    // ---- story placements (set by the mission before Begin; cleared when the fight ends) ----
    /// <summary>Act 4-2: it wakes here (in the Bonefields) instead of the Outer Ward market.</summary>
    public static Vector3? Lair;
    /// <summary>Lines for its entrance instead of the boss-rush intro.</summary>
    public static List<Cutscene.Line> IntroOverride;
    /// <summary>Act 4-2: the first deep cut is enough: it tears free and runs (it dies in Act 5).</summary>
    public static bool BreaksAway;
    /// <summary>Called when it has run off (BreaksAway) or instead of the boss-rush outro once it's dead.</summary>
    public static System.Action Finished;
    /// <summary>Which way to run from here (Act 4-2: out between two ribs, then north). Null: straight north, away from you.</summary>
    public static System.Func<Vector3, Vector3> FleeRoute;
    public bool Fled { get; private set; }
    Vector3 fleeDir;
    public int NapeCuts { get; private set; }
    public int Tones { get; private set; }
    public int SacCuts { get; private set; }
    public int Summoned { get; private set; }
    public int SwatHits { get; private set; }
    public int ToneHits { get; private set; }
    public TitanBody Body => body;
    public TitanPart Sac => sacPart;
    /// <summary>The sac can be cut right now (swollen with the tone).</summary>
    public bool SacExposed => CurrentPhase == Phase.Ringing;
    public bool HoldBroken => CurrentPhase == Phase.Shaken || CurrentPhase == Phase.Kneel;
    public IReadOnlyList<TitanBody> Swarm => swarm;

    MissionDirector md;
    PlayerController player;
    PlayerHealth health;
    TitanBody body;
    Rigidbody rb;
    TitanPart sacPart;
    Transform sac;
    Material sacMat;
    Light sacGlow;
    AudioSource drone;
    float timer, rage, swatCooldown, groundY, commandHeld;
    bool hitDone;
    string lastLog = "";
    readonly List<TitanBody> swarm = new List<TitanBody>();
    static readonly Color SacColour = new Color(0.78f, 0.45f, 0.48f);

    public void Begin(MissionDirector director, PlayerController p)
    {
        height = Mathf.Min(height * TitanBody.SizeScale, TitanBody.MaxHeight);   // the realistic pass: titans twice as big
        toneBlastRadius *= TitanBody.SizeScale;
        md = director;
        player = p;
        health = p != null ? p.GetComponent<PlayerHealth>() : null;
        Vector3 spawn = new Vector3(0f, 0f, 18f);   // the market, at the heart of the ward
        if (Lair.HasValue) spawn = Lair.Value;
        else if (p != null) p.SetSpawn(new Vector3(0f, 1f, -90f));
        var cam = FindAnyObjectByType<PlayerCamera>();
        if (cam != null && !Lair.HasValue) cam.SetYaw(0f, 12f);
        body = SpawnSovereign(spawn);
        rb = body.GetComponent<Rigidbody>();
        groundY = spawn.y;
        body.NapeHitHandler = OnNapeHit;
        body.PartCutGuard = OnPartCut;
        body.NapeHardened = true;
        body.Died += _ => OnDied();
        md.TrackerText = "";
        var dn = FindFirstObjectByType<DayNightCycle>();
        if (dn != null && !Lair.HasValue) dn.SetHour(18.4f);   // the last light of the day
        Cutscene.Play(IntroOverride ?? StoryBosses.SovereignIntro(), spawn + Vector3.up * height * 0.75f, () => { Enter(Phase.Command); timer = commandTime - 2f; Log("fight starts"); });
    }

    TitanBody SpawnSovereign(Vector3 pos)
    {
        var go = new GameObject("Primal_TheSovereign");
        go.SetActive(false);
        go.transform.position = pos;
        go.transform.rotation = Quaternion.LookRotation(Vector3.back);
        TitanTraits t = TitanTraits.Random(TitanType.Wanderer, 9999);
        t.height = height;
        t.build = Build.Stocky;
        t.width = 1.25f; t.chestSize = 1.3f; t.armLength = 1.15f;
        t.hunch = 4f;
        t.hair = HairStyle.LongLank;
        t.hairColour = new Color(0.85f, 0.85f, 0.82f);
        t.marks = SkinMarks.Wrinkles;
        t.skin = new Color(0.62f, 0.52f, 0.5f);
        t.eyeShape = EyeShape.Hooded;
        t.archetype = Archetype.Elder;
        t.quirk = Quirk.SlowBlink;
        var b = go.AddComponent<TitanBody>();
        b.modelName = "PrimalSovereign";   // its lifelike body
        b.traits = t;
        b.height = height;
        b.randomiseLook = false;
        b.testWalkInCircle = false;
        b.respawnAfterDeath = false;
        b.ExternalDrive = true;
        go.SetActive(true);
        AddRobe(b);
        AddSac(b);
        return b;
    }

    /// <summary>Folds of hardened skin hanging from its shoulders to the ground like a robe.</summary>
    void AddRobe(TitanBody b)
    {
        Shader shader = Shader.Find("TitanGame/Toon");
        var mat = new Material(shader != null ? shader : Shader.Find("Universal Render Pipeline/Lit")) { name = "SkinFolds" };
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", new Color(0.45f, 0.36f, 0.34f));
        var robe = new GameObject("Robe").transform;
        robe.SetParent(b.transform, false);
        // One heavy skirt of hardened skin from the waist to the ash: flared, hanging in deep vertical folds that get
        // deeper towards a ragged hem (a lathe mesh, smooth-shaded, both sides so it never shows a hole from inside).
        var skirt = new GameObject("RobeSkirt");
        skirt.transform.SetParent(robe, false);
        skirt.AddComponent<MeshFilter>().sharedMesh = RobeMesh();
        skirt.AddComponent<MeshRenderer>().sharedMaterial = mat;
        // A heavy collar of folds round its shoulders, framing the throat.
        if (b.Chest != null)
            for (int layer = 0; layer < 2; layer++)
                for (int f = 0; f < 9; f++)
                {
                    // overlapping plates of hardened skin, like scales, sloping off the shoulders; smooth, not boxes
                    var fold = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    Destroy(fold.GetComponent<Collider>());
                    fold.name = "CollarFold";
                    fold.transform.SetParent(b.Chest, false);
                    float a = -130f + f * 32.5f + layer * 16f;
                    Vector3 dir = Quaternion.Euler(0f, a + 180f, 0f) * Vector3.forward;
                    float rr = 0.1f + layer * 0.025f;
                    fold.transform.localPosition = new Vector3(dir.x * rr * 1.1f, 0.05f - layer * 0.03f, dir.z * rr * 0.8f);
                    fold.transform.localRotation = Quaternion.Euler(-30f - layer * 15f, a + 180f, 0f);
                    fold.transform.localScale = new Vector3(0.065f, 0.028f, 0.05f);
                    fold.GetComponent<MeshRenderer>().sharedMaterial = mat;
                }
    }

    /// <summary>The throat-sac: a fleshy pouch under the jaw that swells and glows when it sounds its tone.</summary>
    void AddSac(TitanBody b)
    {
        Transform parent = b.Neck != null ? b.Neck : b.Head;
        if (parent == null) return;
        var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = "ThroatSac";
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(0f, 0.01f, 0.05f);
        go.transform.localScale = Vector3.one * 0.06f;
        Shader shader = Shader.Find("TitanGame/Toon");
        sacMat = new Material(shader != null ? shader : Shader.Find("Universal Render Pipeline/Lit")) { name = "ThroatSac" };
        if (sacMat.HasProperty("_BaseColor")) sacMat.SetColor("_BaseColor", SacColour);
        go.GetComponent<MeshRenderer>().sharedMaterial = sacMat;
        sacPart = go.AddComponent<TitanPart>();
        sacPart.type = TitanPart.PartType.ThroatSac;
        sacPart.titan = b;
        sacPart.maxLockRange = 40f * TitanBody.SizeScale;   // wait just outside the blast (30 m), then strike the moment it booms
        b.extraLockTargets.Add(sacPart);
        sac = go.transform;
        var lg = new GameObject("SacGlow");
        lg.transform.SetParent(sac, false);
        sacGlow = lg.AddComponent<Light>();
        sacGlow.type = LightType.Point;
        sacGlow.color = new Color(1f, 0.55f, 0.45f);
        sacGlow.range = height * 1.5f;
        sacGlow.intensity = 0f;
        sacGlow.shadows = LightShadows.None;
        drone = SoundFX.CreateLoop(SoundFX.Clip.Drone, sac);
        if (drone != null) { drone.volume = 0f; drone.Play(); }
    }

    static Mesh RobeMesh()
    {
        const int seg = 64, rings = 16; const float top = 0.53f;
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
        for (int j = 0; j < rings; j++)
        {
            float t = j / (float)(rings - 1);
            for (int i = 0; i <= seg; i++)
            {
                float th = i / (float)seg * Mathf.PI * 2f;
                float baseR = Mathf.Lerp(0.115f, 0.25f, Mathf.Pow(t, 1.25f));
                float amp = 0.02f + 0.11f * t;
                float fold = 0.6f * Mathf.Sin(9f * th + 1.3f) + 0.3f * Mathf.Sin(17f * th + 0.7f) + 0.1f * Mathf.Sin(31f * th);
                float r = baseR * (1f + amp * fold);
                float y = top * (1f - t);
                if (j == rings - 1) y = 0.012f * (1f + Mathf.Sin(7f * th + 2f) * Mathf.Sin(3f * th));   // ragged hem, just off the ground
                v.Add(new Vector3(Mathf.Sin(th) * r, y, Mathf.Cos(th) * r * 0.85f - 0.01f));
                uv.Add(new Vector2(i / (float)seg * 6f, t * 3f));
            }
        }
        int row = seg + 1;
        for (int j = 0; j < rings - 1; j++)
            for (int i = 0; i < seg; i++)
            {
                int a = j * row + i, b = a + 1, c = a + row, d = c + 1;
                tri.AddRange(new[] { a, b, c, b, d, c });
            }
        // the inside: the same skin facing in (separate vertices so the normals point inward)
        int n = v.Count;
        for (int k = 0; k < n; k++) { v.Add(v[k] * 0.995f + new Vector3(0f, 0f, -0.01f * 0.005f)); uv.Add(uv[k]); }
        for (int j = 0; j < rings - 1; j++)
            for (int i = 0; i < seg; i++)
            {
                int a = n + j * row + i, b = a + 1, c = a + row, d = c + 1;
                tri.AddRange(new[] { a, c, b, b, c, d });
            }
        var m = new Mesh { name = "SovereignRobe" };
        m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tri, 0);
        m.RecalculateNormals(); m.RecalculateBounds();
        // the seam at theta = 0 / 2pi: average its normals so no crease shows
        var nr = m.normals;
        for (int side = 0; side < 2; side++)
            for (int j = 0; j < rings; j++) { int a = side * n + j * row, b = a + seg; Vector3 av = (nr[a] + nr[b]).normalized; nr[a] = av; nr[b] = av; }
        m.normals = nr;
        return m;
    }

    void Log(string s) { if (s == lastLog) return; lastLog = s; Debug.Log($"[Sovereign] {s}"); }
    void Enter(Phase p) { CurrentPhase = p; timer = 0f; hitDone = false; }

    // ------------------------------------------------------------------ the pattern

    void Update()
    {
        if (body == null) return;
        body.NapeHardened = CurrentPhase != Phase.Kneel && CurrentPhase != Phase.Dead;
        if (Fled) return;
        swarm.RemoveAll(t => t == null || t.IsDead);
        UpdateHold();
        if (CurrentPhase == Phase.Intro || CurrentPhase == Phase.Dead || Cutscene.Playing) return;
        float dt = Time.deltaTime;
        timer += dt;
        swatCooldown -= dt;
        Vector3 me = Target();
        Vector3 rel = me - body.transform.position;

        switch (CurrentPhase)
        {
            case Phase.Command:
                SetSac(1f, 0f, dt);
                body.CurrentSpeed = 0f;
                for (int i = 0; i < 2; i++) body.armWeight[i] = Mathf.MoveTowards(body.armWeight[i], 0f, dt);
                body.crouchWeight = Mathf.MoveTowards(body.crouchWeight, 0f, dt);
                if (Flat(rel).magnitude < height * 0.9f && rel.y < height * 1.05f && swatCooldown <= 0f && InFront(rel)) { commandHeld = timer; Enter(Phase.Swat); Log("swats at the player"); break; }
                if (timer >= commandTime * Mathf.Lerp(1f, 0.7f, rage)) { Enter(Phase.Tone); Log("throat-sac swelling: the tone is coming"); }
                break;
            case Phase.Tone:
            {
                // The sac swells and glows; the drone climbs. Its head tips back.
                float k = Mathf.Clamp01(timer / (toneWindup * Mathf.Lerp(1f, 0.8f, rage)));
                SetSac(1f + 1.4f * k, k, dt * 6f);
                body.jawOpen = 0.3f * k;
                for (int i = 0; i < 2; i++) { body.armWeight[i] = k; body.shoulderPose[i] = Quaternion.FromToRotation(Vector3.down, new Vector3(i == 0 ? -0.9f : 0.9f, 0.25f, 0.2f).normalized); }
                if (timer % 0.4f < dt) CameraShake.Add(0.04f + 0.1f * k);
                if (k >= 1f) SoundTone();
                break;
            }
            case Phase.Ringing:
                SetSac(2.2f, 0.8f, dt * 4f);
                body.jawOpen = Mathf.MoveTowards(body.jawOpen, 0.6f, dt);
                if (timer >= ringTime) { Enter(Phase.Command); Log("the tone fades; the sac folds away"); }
                break;
            case Phase.Swat:
            {
                float k = timer / 1f;
                int arm = Vector3.Dot(rel, body.transform.right) >= 0f ? 1 : 0;
                body.armWeight[arm] = 1f;
                body.shoulderPose[arm] = Quaternion.FromToRotation(Vector3.down, k < 1f ? new Vector3(arm == 0 ? -1f : 1f, 0.5f, -0.2f).normalized : new Vector3(arm == 0 ? 0.3f : -0.3f, 0.1f, 1f).normalized);
                if (!hitDone && k >= 1f)
                {
                    hitDone = true;
                    SoundFX.Play(SoundFX.Clip.Whoosh, body.transform.position + body.transform.forward * height * 0.4f + Vector3.up * height * 0.5f, 1f, 0.5f);
                    if (health != null && !health.IsDead && Flat(rel).magnitude < height * 0.95f && rel.y < height * 1.05f && InFront(rel))
                    {
                        SwatHits++;
                        health.TakeHit(swatDamage, (Flat(rel).normalized * 1.3f + Vector3.up * 0.6f).normalized * 30f, "Swatted aside by the Sovereign.");
                        Log("swat hits the player");
                    }
                }
                if (timer >= 1.6f) { swatCooldown = 4f; Enter(Phase.Command); timer = commandHeld + 1.6f; }   // a swat doesn't put off the tone
                break;
            }
            case Phase.Shaken:
            {
                // Reeling, its sac torn: the swarm is lost. Clear it and it falls to its knees.
                SetSac(0.4f, 0f, dt * 3f);
                body.crouchWeight = Mathf.MoveTowards(body.crouchWeight, 0.3f, dt);
                for (int i = 0; i < 2; i++) { body.armWeight[i] = 0.6f; body.shoulderPose[i] = Quaternion.FromToRotation(Vector3.down, new Vector3(i == 0 ? -0.3f : 0.3f, 0.6f, 0.7f).normalized); }   // hands at its throat
                if (swarm.Count == 0) { Enter(Phase.Kneel); body.NapeHardened = false; Log("its last servant has fallen: it kneels, nape open"); break; }
                if (timer >= ShakenLimit) { body.crouchWeight = 0f; Enter(Phase.Tone); timer = toneWindup * 0.4f; Log("recovers before the swarm is cleared: calling them back"); }
                break;
            }
            case Phase.Flee:
            {
                // up out of its knees and away across the ash, trailing steam; it doesn't look back
                SetSac(0.4f, 0f, dt * 3f);
                body.crouchWeight = Mathf.MoveTowards(body.crouchWeight, 0f, dt);
                body.slamWeight = Mathf.MoveTowards(body.slamWeight, 0f, dt);
                for (int i = 0; i < 2; i++) body.armWeight[i] = Mathf.MoveTowards(body.armWeight[i], 0f, dt);
                if (timer > 1.2f)
                {
                    if (FleeRoute != null) { Vector3 fr = Flat(FleeRoute(rb.position)); if (fr.sqrMagnitude > 0.01f) fleeDir = fr.normalized; }
                    float speed = Mathf.Min(timer - 1.2f, 1f) * height * 0.35f;
                    body.CurrentSpeed = speed / (height / 9f);
                    Vector3 next = rb.position + fleeDir * speed * dt;
                    next = Squeeze(next);
                    next.y = TitanAI.GroundAt != null ? TitanAI.GroundAt(next) : groundY;
                    rb.MovePosition(next);
                    rb.MoveRotation(Quaternion.RotateTowards(rb.rotation, Quaternion.LookRotation(fleeDir), 60f * dt));
                }
                if (timer % 0.5f < dt && body.NapeTransform != null) SteamFX.Burst(body.NapeTransform.position, height * 0.1f, 12);
                if (timer > 9f && !Fled) { Fled = true; Log("gone: it has run north"); Finished?.Invoke(); }
                break;
            }
            case Phase.Kneel:
                SetSac(0.4f, 0f, dt * 3f);
                body.crouchWeight = Mathf.MoveTowards(body.crouchWeight, 0.75f, dt * 2f);
                body.slamWeight = Mathf.MoveTowards(body.slamWeight, 0.25f, dt);
                for (int i = 0; i < 2; i++) body.armWeight[i] = Mathf.MoveTowards(body.armWeight[i], 0f, dt);
                if (timer >= kneelTime * Mathf.Lerp(1f, 0.8f, rage))
                {
                    body.crouchWeight = 0f; body.slamWeight = 0f;
                    Enter(Phase.Command);
                    timer = commandTime * 0.5f;
                    Log("rises, the sac growing back");
                }
                break;
        }
    }

    void FixedUpdate()
    {
        if (body == null || rb == null || body.IsDead || CurrentPhase == Phase.Intro || Cutscene.Playing) return;
        if (CurrentPhase != Phase.Command && CurrentPhase != Phase.Tone) return;
        Vector3 to = Flat(Target() - rb.position);
        if (to.sqrMagnitude > 0.01f) rb.MoveRotation(Quaternion.RotateTowards(rb.rotation, Quaternion.LookRotation(to.normalized), 35f * Time.fixedDeltaTime));
    }

    void SetSac(float size, float glowK, float rate)
    {
        if (sac == null) return;
        float s = Mathf.Lerp(sac.localScale.x, 0.06f * size, Mathf.Clamp01(rate * 3f));
        if (CurrentPhase == Phase.Tone || CurrentPhase == Phase.Ringing) s *= 1f + 0.05f * Mathf.Sin(Time.time * 18f);
        sac.localScale = Vector3.one * s;
        if (sacGlow != null) sacGlow.intensity = Mathf.Lerp(sacGlow.intensity, 14f * glowK, Mathf.Clamp01(rate * 3f));
        if (sacMat != null && sacMat.HasProperty("_BaseColor")) sacMat.SetColor("_BaseColor", Color.Lerp(SacColour, new Color(1f, 0.6f, 0.45f), glowK));
        if (drone != null) { drone.volume = Mathf.Lerp(drone.volume, 0.15f + 0.8f * glowK, Mathf.Clamp01(rate)); drone.pitch = 0.35f + 0.25f * glowK; }
    }

    /// <summary>The tone booms out: titans pour in and every titan nearby is turned on you.</summary>
    void SoundTone()
    {
        Tones++;
        Enter(Phase.Ringing);
        SoundFX.Play(SoundFX.Clip.Roar, sac != null ? sac.position : body.Head.position, 1f, 0.35f, false);
        SoundFX.Play(SoundFX.Clip.BigImpact, body.transform.position, 1f, 0.4f, false);
        CameraShake.Add(0.6f);
        SteamFX.Burst(sac != null ? sac.position : body.Head.position, height * 0.25f, 60, new Color(1f, 0.75f, 0.65f));
        // The boom itself throws back anyone too close: come in after it, not before.
        if (player != null && health != null && !health.IsDead)
        {
            Vector3 away = player.transform.position - (sac != null ? sac.position : body.Head.position);
            if (away.magnitude < toneBlastRadius)
            {
                ToneHits++;
                health.TakeHit(toneBlastDamage, (away.normalized + Vector3.up * 0.3f).normalized * 32f, "Blown away by the Sovereign's tone.");
                foreach (var h in player.GetComponentsInChildren<GrappleHook>()) h.Release();
                Log("the tone's blast hits the player");
            }
        }
        int cap = swarmCap + Mathf.Min(NapeCuts, 1);   // 3, then 4 once it's been cut
        int want = Mathf.Min(cap, swarm.Count + 2 + NapeCuts);
        int spawned = 0;
        while (swarm.Count < want)
        {
            var t = md.SpawnTitanForBoss(body.transform.position, 35f, 85f);   // out of the side streets round it
            if (t == null) break;
            swarm.Add(t);
            Summoned++;
            spawned++;
        }
        foreach (var t in FindObjectsByType<TitanAI>(FindObjectsSortMode.None))
        {
            var tb = t.GetComponent<TitanBody>();
            if (tb == null || tb == body || tb.IsDead) continue;
            if (!swarm.Contains(tb)) swarm.Add(tb);
        }
        Log($"THE TONE: {spawned} titans called, {swarm.Count} in the swarm, all turned on the player");
    }

    void UpdateHold()
    {
        bool broken = HoldBroken;
        bool commanding = !broken && CurrentPhase != Phase.Intro && CurrentPhase != Phase.Dead && Tones > 0;
        foreach (var t in swarm)
        {
            if (t == null) continue;
            var ai = t.GetComponent<TitanAI>();
            if (ai == null) continue;
            ai.commanded = commanding;
            ai.confused = broken;
        }
    }

    string OnPartCut(TitanPart.PartType type)
    {
        if (type != TitanPart.PartType.ThroatSac) return null;
        if (!SacExposed)
        {
            SoundFX.Play(SoundFX.Clip.Clank, sac != null ? sac.position : body.Head.position, 1f, 0.8f);
            Log("sac cut turned aside (folded under hardened skin)");
            return "FOLDED AWAY!  Cut the sac right after it sounds its tone";
        }
        SacCuts++;
        SteamFX.Burst(sac.position, height * 0.12f, 70, new Color(0.8f, 0.2f, 0.2f));
        SoundFX.Play(SoundFX.Clip.Hurt, sac.position, 1f, 0.4f);
        SoundFX.Play(SoundFX.Clip.Roar, body.Head.position, 1f, 0.55f);
        CameraShake.Add(0.4f);
        Enter(Phase.Shaken);
        ShakenLimit = Mathf.Min(shakenMax, shakenTime + shakenPerTitan * swarm.Count);
        UpdateHold();
        Log($"THROAT-SAC CUT: hold broken, the swarm of {swarm.Count} is lost ({ShakenLimit:0} s to clear it)");
        return swarm.Count > 0 ? $"THROAT-SAC CUT!  Its hold is broken: cut down the lost swarm ({swarm.Count})" : "THROAT-SAC CUT!  It's alone: get ready for the nape";
    }

    void OnDied()
    {
        CurrentPhase = Phase.Dead;
        if (drone != null) drone.Stop();
        Log("defeated");
        // The hold dies with it: every titan it held collapses.
        foreach (var t in swarm) if (t != null && !t.IsDead) t.Kill(Vector3.down);
        Invoke(nameof(Victory), body.fallDuration + 2f);
    }

    bool InFront(Vector3 rel) => Vector3.Dot(Flat(body.transform.forward).normalized, Flat(rel).normalized) > 0.2f;

    // ------------------------------------------------------------------ nape

    string OnNapeHit(int grade, Vector3 direction)
    {
        if (CurrentPhase == Phase.Flee) return "HARDENED FOLDS!  Let it go";
        if (CurrentPhase != Phase.Kneel) { Log("nape cut turned by skin folds"); return CurrentPhase == Phase.Shaken ? $"HARDENED FOLDS!  Cut down its lost swarm first ({swarm.Count} left)" : "HARDENED FOLDS!  Cut its throat-sac to bring it down"; }
        NapeCuts++;
        Log($"nape cut {NapeCuts}/{napeCutsNeeded}");
        if (BreaksAway)
        {
            // Act 4-2: hurt badly enough to stop it calling; it tears free of the ribs and runs for Halvard
            Enter(Phase.Flee);
            body.NapeHardened = true;
            Vector3 away = Flat(body.transform.position - Target()); if (away.sqrMagnitude < 1f) away = Vector3.forward;
            fleeDir = (Vector3.forward * 2f + away.normalized).normalized;   // north, and away from you
            SteamFX.Burst(body.NapeTransform.position, height * 0.3f, 120);
            SoundFX.Play(SoundFX.Clip.Roar, body.Head.position, 1f, 0.4f, false);
            CameraShake.Add(0.8f);
            foreach (var t in swarm) if (t != null && !t.IsDead) { var ai = t.GetComponent<TitanAI>(); if (ai != null) ai.Stagger(6f); }
            return "DEEP CUT!  It tears itself free and runs!";
        }
        if (NapeCuts >= napeCutsNeeded) return null;
        rage = NapeCuts / (float)(napeCutsNeeded - 1);
        SteamFX.Burst(body.NapeTransform.position, height * 0.25f, 90);
        SoundFX.Play(SoundFX.Clip.Roar, body.Head.position, 1f, 0.5f);
        body.HealAllLimbs();
        body.crouchWeight = 0f; body.slamWeight = 0f;
        Enter(Phase.Command);
        timer = commandTime * 0.6f;
        return $"DEEP CUT  {NapeCuts}/{napeCutsNeeded}  It's calling more of them!";
    }

    void Victory()
    {
        if (Finished != null) { Finished(); return; }
        Cutscene.Play(StoryBosses.SovereignOutro(), body != null ? body.transform.position : Vector3.zero, () => md.CompleteScripted(true, ""));
    }

    /// <summary>Running off through the ribs: it shoulders between them rather than through them.</summary>
    Vector3 Squeeze(Vector3 next)
    {
        if (Physics.CheckSphere(next + Vector3.up * height * 0.35f, height * 0.12f, ~(1 << 2), QueryTriggerInteraction.Ignore))
        {
            foreach (var c in Physics.OverlapSphere(next + Vector3.up * height * 0.35f, height * 0.12f, ~(1 << 2), QueryTriggerInteraction.Ignore))
            {
                if (c.attachedRigidbody != null || c.GetComponentInParent<TitanBody>() != null) continue;
                Vector3 push = Flat(next - c.ClosestPoint(next + Vector3.up * height * 0.35f));
                if (push.sqrMagnitude > 0.01f) next += push.normalized * 0.5f;
            }
        }
        return next;
    }


    Vector3 Target() => player != null ? player.transform.position : body.transform.position;
    static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

    /// <summary>Auto-test hooks.</summary>
    public void TestToneNow() { Enter(Phase.Tone); timer = toneWindup * 0.5f; }
    public void TestKneelNow() { Enter(Phase.Kneel); body.NapeHardened = false; }
    public void TestShakenTimeout() { if (CurrentPhase == Phase.Shaken) timer = ShakenLimit; }

    // ------------------------------------------------------------------ HUD

    void OnGUI()
    {
        if (body == null || CurrentPhase == Phase.Intro || Cutscene.Playing) return;
        float w = Screen.width;
        float bw = Mathf.Min(620f, w - 80f), bx = (w - bw) * 0.5f, by = 22f;
        GUI.color = new Color(0f, 0f, 0f, 0.65f);
        GUI.DrawTexture(new Rect(bx - 4f, by - 4f, bw + 8f, 44f), Texture2D.whiteTexture);
        GUI.color = new Color(1f, 0.82f, 0.75f);
        string swarmText = swarm.Count > 0 ? $"   ·   swarm {swarm.Count}{(HoldBroken ? " (lost)" : "")}" : "";
        GUI.Label(new Rect(bx, by - 2f, bw, 22f), BossName + "   ·   Primal Titan" + swarmText, new GUIStyle(GUI.skin.label) { fontSize = 15, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter });
        float seg = (bw - 8f) / napeCutsNeeded;
        for (int i = 0; i < napeCutsNeeded; i++)
        {
            GUI.color = i < NapeCuts ? new Color(0.25f, 0.25f, 0.25f, 0.9f) : new Color(0.75f, 0.2f, 0.18f, 0.95f);
            GUI.DrawTexture(new Rect(bx + i * (seg + 4f), by + 22f, seg, 12f), Texture2D.whiteTexture);
        }
        string tip = CurrentPhase == Phase.Tone ? "THE TONE IS COMING: STAY BACK, THEN DIVE IN AND CUT THE SAC"
                   : CurrentPhase == Phase.Ringing ? "THE SAC HANGS SWOLLEN: CUT IT NOW!"
                   : CurrentPhase == Phase.Kneel ? "IT'S ALONE AND ON ITS KNEES: THE NAPE!"
                   : CurrentPhase == Phase.Shaken ? $"THE SWARM IS LOST: CUT THEM DOWN ({swarm.Count} left, {Mathf.Max(0f, ShakenLimit - timer):0}s)"
                   : "Its titans hunt you as one. Wait for the sac to swell.";
        GUI.color = CurrentPhase == Phase.Command && !HoldBroken ? Color.white : new Color(1f, 0.8f, 0.3f);
        GUI.Label(new Rect(0f, by + 40f, w, 24f), tip, new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false, clipping = TextClipping.Overflow });
        GUI.color = Color.white;
    }

    void OnDestroy()
    {
        Lair = null; IntroOverride = null; BreaksAway = false; Finished = null; FleeRoute = null;
        foreach (var t in swarm)
        {
            if (t == null) continue;
            var ai = t.GetComponent<TitanAI>();
            if (ai != null) { ai.commanded = false; ai.confused = false; }
        }
    }
}
