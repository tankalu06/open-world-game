using UnityEngine;

/// <summary>
/// M5, the first Primal Titan boss: THE TIDE (brief: "Hunched and heavy, with ridged shoulders.
/// Ground-slam shockwaves that knock you out of the air. Weakness: stay high; cut its knees between
/// slams"). Pattern:
///  - It stalks you, then rears up (a clear, loud wind-up) and slams both fists into the ground.
///  - A shockwave ring races outwards. Anyone below rooftop height when it passes is thrown and hurt;
///    anyone above it is safe.
///  - After a slam it stays hunched for a few seconds, legs braced: that's the window to cut its knees.
///  - With both knees cut it drops to the ground and its hardened nape opens. Cut it.
///  - It takes three nape cuts. After each one it regrows faster and slams more often.
/// Added and started by MissionDirector.
/// </summary>
public class TideBoss : MonoBehaviour
{
    public const string MissionName = "Primal Titan: The Tide";
    public const string BossName = "THE TIDE";

    public enum Phase { Intro, Stalk, Windup, Slam, Recover, Kneeling, Dead }

    [Header("Fight tuning")]
    public float height = 17f;
    public int napeCutsNeeded = 3;
    public float windupTime = 1.4f;
    [Tooltip("Seconds it stays hunched after a slam. Long enough for two lock-on strikes (the lock-on recharges in 6 s).")]
    public float recoverTime = 7.5f;
    public float kneelTime = 7f;
    [Tooltip("Shockwave ring speed (m/s) and how far it travels")]
    public float waveSpeed = 34f, waveRange = 80f;
    [Tooltip("Height above the ground that is safe from the shockwave")]
    public float safeHeight = 9f;
    public float waveDamage = 40f;

    public Phase CurrentPhase { get; private set; } = Phase.Intro;
    public int NapeCuts { get; private set; }
    public TitanBody Body => body;
    public float WaveRadius => waveRadius;
    public Vector3 WaveCentre => waveCentre;

    MissionDirector md;
    PlayerController player;
    PlayerHealth health;
    TitanBody body;
    Rigidbody rb;
    float timer, slamCooldown = 4f;
    float waveRadius = -1f;
    Vector3 waveCentre;
    bool waveHitPlayer;
    float groundY;
    /// <summary>Act 2-3: the fight is out at the Old Outpost, beyond the wall (the fort, its tower and the forest edge are the high ground).</summary>
    public static bool Frontier;
    public static Vector3 FrontierSpawn => global::Frontier.Origin + new Vector3(-40f, 0f, 935f);
    float G(Vector3 p) => Frontier ? global::Frontier.Height(p) : groundY;
    float rage;                      // 0..1, rises with each nape cut
    float hudFlash;
    string lastLog = "";

    public void Begin(MissionDirector director, PlayerController p)
    {
        height = Mathf.Min(height * TitanBody.SizeScale, TitanBody.MaxHeight);   // the realistic pass: titans twice as big
        md = director;
        player = p;
        health = p != null ? p.GetComponent<PlayerHealth>() : null;
        float R = GreyboxCity.Radius > 0f ? GreyboxCity.Radius : 240f;

        // The fight is on the open ground inside the gate: the avenue, the warehouses and the meadows.
        Vector3 spawn = new Vector3(0f, 0f, -(R - 30f));
        if (p != null) p.SetSpawn(new Vector3(0f, 1f, -(R - 105f)));
        var cam = FindAnyObjectByType<PlayerCamera>();
        if (cam != null) cam.SetYaw(180f, 4f);
        if (Frontier)
        {
            spawn = FrontierSpawn; spawn.y = global::Frontier.Height(spawn);
            if (p != null) p.SetSpawn(global::Frontier.SignalFire + new Vector3(-2.5f, 0.2f, -2.5f));
            if (cam != null) cam.SetYaw(-20f, 4f);
        }
        body = SpawnTide(spawn);
        rb = body.GetComponent<Rigidbody>();
        groundY = spawn.y;
        body.NapeHitHandler = OnNapeHit;
        body.Died += _ => { CurrentPhase = Phase.Dead; Log("defeated"); Invoke(nameof(Victory), body.fallDuration + 1.5f); };
        md.TrackerText = "";   // the boss bar at the top says it all
        Cutscene.Play(StoryBosses.TideIntro(), spawn + Vector3.up * height * 0.6f, () => { CurrentPhase = Phase.Stalk; timer = 0f; slamCooldown = 3f; Log("fight starts"); });
    }

    TitanBody SpawnTide(Vector3 pos)
    {
        var go = new GameObject("Primal_TheTide");
        go.SetActive(false);
        go.transform.position = pos;
        go.transform.rotation = Quaternion.LookRotation(Vector3.forward);
        TitanTraits t = TitanTraits.Random(TitanType.Brute, 4711);
        t.height = height;
        t.build = Build.Hunched;
        t.hunch = 16f;
        t.hair = HairStyle.Bald;
        t.marks = SkinMarks.Blotches;
        t.skin = new Color(0.58f, 0.60f, 0.66f);   // ashen, blue-grey
        t.archetype = Archetype.Blank;
        t.quirk = Quirk.KnuckleDrag;
        t.chestSize = 1.45f;
        t.limbThickness = 1.35f;
        var b = go.AddComponent<TitanBody>();
        b.modelName = "PrimalTide";   // its lifelike body
        b.traits = t;
        b.height = height;
        b.randomiseLook = false;
        b.testWalkInCircle = false;
        b.respawnAfterDeath = false;
        b.legRegenTime = 15f;          // knees grow back before the next window: cut both inside one
        b.armRegenTime = 8f;
        b.ExternalDrive = true;
        go.SetActive(true);
        AddRidges(b);
        return b;
    }

    /// <summary>The Tide's ridged shoulders: rows of hardened plates over the shoulders and down the spine.</summary>
    static void AddRidges(TitanBody b)
    {
        Shader shader = Shader.Find("TitanGame/Toon");
        var mat = new Material(shader != null ? shader : Shader.Find("Universal Render Pipeline/Lit"));
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", new Color(0.30f, 0.33f, 0.40f));
        if (b.Chest == null) return;
        for (int s = -1; s <= 1; s += 2)
            for (int i = 0; i < 4; i++)
            {
                var plate = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.Destroy(plate.GetComponent<Collider>());
                plate.name = "Ridge";
                plate.transform.SetParent(b.Chest, false);
                plate.transform.localPosition = new Vector3(s * (0.07f + i * 0.035f), 0.085f - i * 0.012f, -0.02f - i * 0.01f);
                plate.transform.localRotation = Quaternion.Euler(-20f, 0f, -s * (25f + i * 12f));
                plate.transform.localScale = new Vector3(0.035f, 0.085f - i * 0.01f, 0.11f);
                plate.GetComponent<MeshRenderer>().sharedMaterial = mat;
            }
        for (int i = 0; i < 5; i++)
        {
            var spine = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(spine.GetComponent<Collider>());
            spine.name = "Ridge";
            spine.transform.SetParent(b.Chest, false);
            spine.transform.localPosition = new Vector3(0f, 0.04f - i * 0.04f, -0.075f);
            spine.transform.localRotation = Quaternion.Euler(-35f, 0f, 0f);
            spine.transform.localScale = new Vector3(0.03f, 0.07f, 0.08f);
            spine.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }
    }

    void Log(string s) { if (s == lastLog) return; lastLog = s; Debug.Log($"[Tide] {s}"); }

    // ------------------------------------------------------------------ the pattern

    void Update()
    {
        if (body != null) body.NapeHardened = CurrentPhase != Phase.Kneeling && CurrentPhase != Phase.Dead;
        if (body == null || CurrentPhase == Phase.Intro || CurrentPhase == Phase.Dead || Cutscene.Playing) return;
        float dt = Time.deltaTime;
        timer += dt;
        hudFlash -= dt;
        UpdateWave(dt);

        // Both knees cut at any point: it goes down.
        if (body.BothLegsCut && CurrentPhase != Phase.Kneeling)
        {
            EnterKneel();
            return;
        }

        switch (CurrentPhase)
        {
            case Phase.Stalk:
                ClearPose();
                slamCooldown -= dt;
                float d = FlatDistance(body.transform.position, Target());
                body.CurrentSpeed = d > height * 0.9f ? Mathf.Lerp(1.6f, 2.6f, rage) * body.SpeedMultiplier : 0f;
                if (slamCooldown <= 0f && d < height * 4f) { CurrentPhase = Phase.Windup; timer = 0f; Log("winds up"); SoundFX.Play(SoundFX.Clip.Roar, body.Head.position, 1f, 0.55f); CameraShake.Add(0.2f); }
                break;
            case Phase.Windup:
            {
                body.CurrentSpeed = 0f;
                float t = Mathf.Clamp01(timer / windupTime);
                body.crouchWeight = Mathf.SmoothStep(0f, 0.7f, t);
                for (int i = 0; i < 2; i++)
                {
                    body.armWeight[i] = Mathf.SmoothStep(0f, 1f, t);
                    body.shoulderPose[i] = Quaternion.FromToRotation(Vector3.down, new Vector3(i == 0 ? -0.25f : 0.25f, 1f, 0.35f).normalized);
                    body.elbowPose[i] = Quaternion.identity;
                }
                body.jawOpen = t;
                if (timer >= windupTime) { CurrentPhase = Phase.Slam; timer = 0f; }
                break;
            }
            case Phase.Slam:
            {
                float t = Mathf.Clamp01(timer / 0.22f);
                body.crouchWeight = Mathf.Lerp(0.7f, 1f, t);
                for (int i = 0; i < 2; i++)
                {
                    body.armWeight[i] = 1f;
                    body.shoulderPose[i] = Quaternion.Slerp(Quaternion.FromToRotation(Vector3.down, new Vector3(i == 0 ? -0.25f : 0.25f, 1f, 0.35f).normalized),
                                                            Quaternion.FromToRotation(Vector3.down, new Vector3(i == 0 ? -0.15f : 0.15f, -0.55f, 1f).normalized), t);
                }
                if (t >= 1f && waveRadius < 0f) StartWave();
                if (timer >= 0.5f) { CurrentPhase = Phase.Recover; timer = 0f; Log("recovering (knees exposed)"); }
                break;
            }
            case Phase.Recover:
                body.CurrentSpeed = 0f;
                body.jawOpen = Mathf.MoveTowards(body.jawOpen, 0.2f, dt);
                for (int i = 0; i < 2; i++) body.armWeight[i] = Mathf.MoveTowards(body.armWeight[i], 0.6f, dt);
                if (timer >= recoverTime * Mathf.Lerp(1f, 0.9f, rage))
                {
                    CurrentPhase = Phase.Stalk; timer = 0f;
                    slamCooldown = Mathf.Lerp(6.5f, 3.5f, rage);
                    Log("stalks");
                }
                break;
            case Phase.Kneeling:
                body.CurrentSpeed = 0f;
                ClearPose();
                body.jawOpen = 0.6f;
                if (timer >= kneelTime || !body.BothLegsCut)
                {
                    // Gets back up: the window has closed.
                    CurrentPhase = Phase.Stalk; timer = 0f; slamCooldown = 2f;
                    Log("gets back up");
                }
                break;
        }
    }

    void EnterKneel()
    {
        CurrentPhase = Phase.Kneeling;
        timer = 0f;
        ClearPose();
        hudFlash = 2f;
        Log("down on its knees: nape open");
        SoundFX.Play(SoundFX.Clip.BigImpact, body.transform.position, 1f, 0.7f);
        CameraShake.Add(0.35f);
    }

    void ClearPose()
    {
        body.crouchWeight = Mathf.MoveTowards(body.crouchWeight, 0f, Time.deltaTime * 2f);
        for (int i = 0; i < 2; i++) body.armWeight[i] = Mathf.MoveTowards(body.armWeight[i], 0f, Time.deltaTime * 2f);
        body.jawOpen = Mathf.MoveTowards(body.jawOpen, 0f, Time.deltaTime);
    }

    void FixedUpdate()
    {
        if (body == null || rb == null || body.IsDead || CurrentPhase == Phase.Intro || Cutscene.Playing) return;
        if (CurrentPhase != Phase.Stalk) return;
        float dt = Time.fixedDeltaTime;
        Vector3 to = Target() - rb.position; to.y = 0f;
        if (to.sqrMagnitude > 0.01f)
        {
            Quaternion want = Quaternion.LookRotation(to.normalized);
            rb.MoveRotation(Quaternion.RotateTowards(rb.rotation, want, Mathf.Lerp(50f, 90f, rage) * dt));
        }
        float speed = body.CurrentSpeed * (height / 9f);
        if (speed > 0.05f)
        {
            Vector3 next = rb.position + body.transform.forward * speed * dt;
            next.y = G(next);
            rb.MovePosition(next);
        }
    }

    Vector3 Target() => player != null ? player.transform.position : body.transform.position;

    // ------------------------------------------------------------------ shockwave

    void StartWave()
    {
        waveCentre = body.transform.position + body.transform.forward * height * 0.35f;
        waveCentre.y = G(waveCentre);
        waveRadius = 0f;
        waveHitPlayer = false;
        SoundFX.Play(SoundFX.Clip.BigImpact, waveCentre, 1f, 0.5f);
        SoundFX.Play(SoundFX.Clip.Thud, waveCentre, 1f, 0.4f);
        CameraShake.Add(0.7f);
        SteamFX.Burst(waveCentre, height * 0.4f, 80);
        Log("SLAM");
    }

    float waveFxTick;

    void UpdateWave(float dt)
    {
        if (waveRadius < 0f) return;
        float before = waveRadius;
        waveRadius += waveSpeed * dt;
        // Dust kicked up along the ring as it travels.
        waveFxTick -= dt;
        if (waveFxTick <= 0f)
        {
            waveFxTick = 0.06f;
            int puffs = Mathf.Clamp(Mathf.RoundToInt(waveRadius * 0.35f), 6, 28);
            for (int i = 0; i < puffs; i++)
            {
                float a = (i + Random.value * 0.5f) / puffs * Mathf.PI * 2f;
                SteamFX.Burst(waveCentre + new Vector3(Mathf.Sin(a), 0.3f, Mathf.Cos(a)) * waveRadius, 1.6f, 3);
            }
        }
        // Did the ring pass under (or through) the player this frame?
        if (!waveHitPlayer && player != null && health != null)
        {
            Vector3 p = player.transform.position;
            float d = FlatDistance(waveCentre, p);
            if (d >= before - 1f && d <= waveRadius + 1f)
            {
                waveHitPlayer = true;   // only once per wave
                float above = p.y - (Frontier ? global::Frontier.Height(p) : groundY);
                if (above < safeHeight)
                {
                    Vector3 away = p - waveCentre; away.y = 0f;
                    away = away.sqrMagnitude > 0.01f ? away.normalized : Vector3.forward;
                    float falloff = Mathf.Lerp(1f, 0.5f, d / waveRange);
                    health.TakeHit(waveDamage * falloff, (away * 1.2f + Vector3.up * 0.9f).normalized * 26f, "Swept away by the Tide.");
                    // Knocked out of the air: hooks let go.
                    foreach (var h in player.GetComponentsInChildren<GrappleHook>()) h.Release();
                    Log($"wave HIT the player ({above:0.0} m up)");
                }
                else
                {
                    Log($"wave passed under the player ({above:0.0} m up)");
                    CameraShake.Add(0.15f);
                }
            }
        }
        if (waveRadius > waveRange) waveRadius = -1f;
    }

    static float FlatDistance(Vector3 a, Vector3 b) { a.y = 0f; b.y = 0f; return Vector3.Distance(a, b); }

    // ------------------------------------------------------------------ nape

    /// <summary>Called by Blades on a nape cut. Null lets the cut kill it.</summary>
    string OnNapeHit(int grade, Vector3 direction)
    {
        if (CurrentPhase != Phase.Kneeling) { Log("nape cut blocked (hardened)"); return "HARDENED!  Bring it down first: cut both knees"; }
        NapeCuts++;
        Log($"nape cut {NapeCuts}/{napeCutsNeeded}");
        if (NapeCuts >= napeCutsNeeded) return null;          // the last cut kills it
        // Not yet: it roars, the wound steams shut and it comes back angrier.
        rage = NapeCuts / (float)(napeCutsNeeded - 1);
        SteamFX.Burst(body.NapeTransform.position, height * 0.25f, 90);
        SoundFX.Play(SoundFX.Clip.Roar, body.Head.position, 1f, 0.5f);
        CameraShake.Add(0.5f);
        body.HealAllLimbs();
        CurrentPhase = Phase.Stalk; timer = 0f; slamCooldown = 1.5f;
        hudFlash = 2f;
        return $"DEEP CUT  {NapeCuts}/{napeCutsNeeded}  It's regrowing. Again!";
    }

    void Victory() => Cutscene.Play(StoryBosses.TideOutro(), body != null ? body.transform.position : Vector3.zero, () => md.CompleteScripted(true, ""));

    /// <summary>Auto-test hooks.</summary>
    public void TestForceSlamNow() { CurrentPhase = Phase.Slam; timer = 0.22f; StartWave(); }
    public void TestSkipIntro() { if (CurrentPhase == Phase.Intro) { CurrentPhase = Phase.Stalk; timer = 0f; } }

    // ------------------------------------------------------------------ HUD

    void OnGUI()
    {
        if (body == null || CurrentPhase == Phase.Intro || Cutscene.Playing) return;
        float w = Screen.width;
        float bw = Mathf.Min(560f, w - 80f), bx = (w - bw) * 0.5f, by = 22f;
        GUI.color = new Color(0f, 0f, 0f, 0.6f);
        GUI.DrawTexture(new Rect(bx - 4f, by - 4f, bw + 8f, 44f), Texture2D.whiteTexture);
        GUI.color = new Color(0.85f, 0.85f, 0.95f);
        GUI.Label(new Rect(bx, by - 2f, bw, 22f), BossName + "   ·   Primal Titan", new GUIStyle(GUI.skin.label) { fontSize = 15, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter });
        float seg = (bw - 8f) / napeCutsNeeded;
        for (int i = 0; i < napeCutsNeeded; i++)
        {
            bool gone = i < NapeCuts;
            GUI.color = gone ? new Color(0.25f, 0.25f, 0.25f, 0.9f) : new Color(0.75f, 0.2f, 0.18f, 0.95f);
            GUI.DrawTexture(new Rect(bx + i * (seg + 4f), by + 22f, seg, 12f), Texture2D.whiteTexture);
        }
        string tip = CurrentPhase == Phase.Kneeling ? "IT'S DOWN!  CUT THE NAPE"
                   : CurrentPhase == Phase.Windup ? "IT'S WINDING UP: GET HIGH!"
                   : CurrentPhase == Phase.Recover ? "NOW: CUT BOTH KNEES"
                   : "Stay above the rooftops. Wait for the slam.";
        GUI.color = CurrentPhase == Phase.Kneeling || CurrentPhase == Phase.Windup ? new Color(1f, 0.8f, 0.3f) : Color.white;
        GUI.Label(new Rect(0f, by + 40f, w, 24f), tip, new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false, clipping = TextClipping.Overflow });
        GUI.color = Color.white;
    }
}
