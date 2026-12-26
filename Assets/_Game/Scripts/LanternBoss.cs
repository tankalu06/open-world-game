using UnityEngine;

/// <summary>
/// M5, the third Primal Titan boss: THE LANTERN (brief: "Pale, eyeless, a glowing core in its chest.
/// Blinding flare bursts that stun gear users. Weakness: approach from behind during its recharge").
/// Pattern:
///  - It stalks you, always turning to face you. Its core brightens (a clear warning, with a rising hum).
///  - FLARE: anyone in front of it with a clear line of sight is blinded and stunned for a few seconds
///    (hooks let go, no gas, no blades). Get behind it, or behind a building, before it goes off.
///  - After a flare its core goes dark and it recharges for a few seconds, turning slowly. That's the
///    window: hit the nape from behind. From the front it sees you coming, even blind.
///  - Three nape cuts. Each time it flares more often and turns faster.
/// Added and started by MissionDirector.
/// </summary>
public class LanternBoss : MonoBehaviour
{
    public const string MissionName = "Primal Titan: The Lantern";
    public const string BossName = "THE LANTERN";

    public enum Phase { Intro, Stalk, Charge, Flare, Recharge, Dead }

    [Header("Fight tuning")]
    public float height = 16f;
    public int napeCutsNeeded = 3;
    public float stalkTime = 4f;
    public float chargeTime = 1.8f;
    public float rechargeTime = 7f;
    public float flareRange = 90f;
    public float stunTime = 2.8f;
    public float flareDamage = 18f;
    public float stompDamage = 30f;

    public Phase CurrentPhase { get; private set; } = Phase.Intro;
    public int NapeCuts { get; private set; }
    public int Flares { get; private set; }
    public int PlayerStuns { get; private set; }
    public TitanBody Body => body;

    MissionDirector md;
    PlayerController player;
    PlayerHealth health;
    TitanBody body;
    Rigidbody rb;
    Transform core;
    Material coreMat;
    Light coreLight;
    float timer, rage, groundY, flash, hitCooldown;
    string lastLog = "";
    AudioSource hum;

    public void Begin(MissionDirector director, PlayerController p)
    {
        height = Mathf.Min(height * Mathf.Min(TitanBody.SizeScale, 1.4f), TitanBody.MaxHeight);   // bigger, but still low enough that roofs hide you from its flare
        md = director;
        player = p;
        health = p != null ? p.GetComponent<PlayerHealth>() : null;
        float R = GreyboxCity.Radius > 0f ? GreyboxCity.Radius : 240f;
        Vector3 spawn = new Vector3(0f, 0f, -110f);
        if (p != null) p.SetSpawn(new Vector3(0f, 1f, -(R - 50f)));
        var cam = FindAnyObjectByType<PlayerCamera>();
        if (cam != null) cam.SetYaw(0f, 4f);
        body = SpawnLantern(spawn);
        rb = body.GetComponent<Rigidbody>();
        groundY = spawn.y;
        body.NapeHitHandler = OnNapeHit;
        body.Died += _ => { CurrentPhase = Phase.Dead; SetCore(0f); Log("defeated"); Invoke(nameof(Victory), body.fallDuration + 1.5f); };
        md.TrackerText = "";
        Cutscene.Play(StoryBosses.LanternIntro(), spawn + Vector3.up * height * 0.6f, () => { Enter(Phase.Stalk); Log("fight starts"); });
    }

    TitanBody SpawnLantern(Vector3 pos)
    {
        var go = new GameObject("Primal_TheLantern");
        go.SetActive(false);
        go.transform.position = pos;
        go.transform.rotation = Quaternion.LookRotation(Vector3.back);
        TitanTraits t = TitanTraits.Random(TitanType.Wanderer, 9091);
        t.height = height;
        t.build = Build.Lanky;
        t.hunch = 2f;
        t.hair = HairStyle.Bald;
        t.marks = SkinMarks.None;
        t.skin = new Color(0.93f, 0.92f, 0.88f);   // pale
        t.archetype = Archetype.Blank;
        t.quirk = Quirk.Sways;
        var b = go.AddComponent<TitanBody>();
        b.modelName = "PrimalLantern";   // its lifelike body
        b.traits = t;
        b.height = height;
        b.randomiseLook = false;
        b.testWalkInCircle = false;
        b.respawnAfterDeath = false;
        b.ExternalDrive = true;
        go.SetActive(true);
        MakeEyeless(b);
        AddCore(b);
        return b;
    }

    /// <summary>No eyes: the eye shapes are hidden under smooth skin.</summary>
    static void MakeEyeless(TitanBody b)
    {
        foreach (var part in b.GetComponentsInChildren<TitanPart>())
        {
            if (part.type != TitanPart.PartType.EyeLeft && part.type != TitanPart.PartType.EyeRight) continue;
            foreach (var r in part.GetComponentsInChildren<Renderer>()) r.enabled = false;
            var col = part.GetComponent<Collider>();
            if (col != null) col.enabled = false;   // nothing to blind
        }
    }

    void AddCore(TitanBody b)
    {
        if (b.Chest == null) return;
        var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Destroy(go.GetComponent<Collider>());
        go.name = "LanternCore";
        core = go.transform;
        core.SetParent(b.Chest, false);
        core.localPosition = new Vector3(0f, 0.02f, 0.06f);
        core.localScale = Vector3.one * 0.07f;
        Shader shader = Shader.Find("TitanGame/Toon");
        coreMat = new Material(shader != null ? shader : Shader.Find("Universal Render Pipeline/Lit"));
        if (coreMat.HasProperty("_BaseColor")) coreMat.SetColor("_BaseColor", new Color(1f, 0.95f, 0.7f));
        go.GetComponent<MeshRenderer>().sharedMaterial = coreMat;
        var lg = new GameObject("CoreLight");
        lg.transform.SetParent(core, false);
        coreLight = lg.AddComponent<Light>();
        coreLight.type = LightType.Point;
        coreLight.color = new Color(1f, 0.92f, 0.65f);
        coreLight.range = height * 2.5f;
        coreLight.shadows = LightShadows.None;
        hum = SoundFX.CreateLoop(SoundFX.Clip.Hum, core);
        if (hum != null) hum.Play();
        SetCore(0.3f);
    }

    void SetCore(float k)
    {
        if (coreMat != null && coreMat.HasProperty("_EmissionColor")) coreMat.SetColor("_EmissionColor", new Color(1.6f, 1.3f, 0.7f) * (0.2f + 4f * k));
        if (coreLight != null) coreLight.intensity = 1f + 18f * k;
        if (hum != null) { hum.volume = 0.15f + 0.6f * k; hum.pitch = 0.6f + 0.8f * k; }
    }

    void Log(string s) { if (s == lastLog) return; lastLog = s; Debug.Log($"[Lantern] {s}"); }
    void Enter(Phase p) { CurrentPhase = p; timer = 0f; }

    // ------------------------------------------------------------------ the pattern

    void Update()
    {
        flash = Mathf.MoveTowards(flash, 0f, Time.unscaledDeltaTime / 1.6f);
        if (body != null) body.NapeHardened = CurrentPhase != Phase.Recharge && CurrentPhase != Phase.Dead;
        if (body == null || CurrentPhase == Phase.Intro || CurrentPhase == Phase.Dead || Cutscene.Playing) return;
        float dt = Time.deltaTime;
        timer += dt;
        hitCooldown -= dt;
        Stomp();
        switch (CurrentPhase)
        {
            case Phase.Stalk:
            {
                float d = Flat(Target() - body.transform.position).magnitude;
                // Blinded prey: it comes for you, fast.
                float walk = InputReader.Stunned && d < flareRange ? 5.5f : 2.2f;
                body.CurrentSpeed = d > height * 0.4f ? walk * body.SpeedMultiplier : 0f;
                SetCore(0.3f + 0.05f * Mathf.Sin(Time.time * 3f));
                body.jawOpen = 0f;
                if (timer >= stalkTime * Mathf.Lerp(1f, 0.55f, rage)) { Enter(Phase.Charge); Log("charging a flare"); }
                break;
            }
            case Phase.Charge:
            {
                body.CurrentSpeed = 0f;
                float t = Mathf.Clamp01(timer / chargeTime);
                SetCore(0.3f + 0.7f * t * t);
                body.crouchWeight = 0.25f * t;
                body.jawOpen = t * 0.7f;
                for (int i = 0; i < 2; i++)
                {
                    body.armWeight[i] = t;
                    body.shoulderPose[i] = Quaternion.FromToRotation(Vector3.down, new Vector3(i == 0 ? -1f : 1f, -0.1f, 0.15f).normalized);   // arms thrown wide
                }
                if (t >= 1f) DoFlare();
                break;
            }
            case Phase.Flare:
                if (timer > 0.4f) { Enter(Phase.Recharge); Log("recharging (core dark): get behind it"); }
                break;
            case Phase.Recharge:
            {
                body.CurrentSpeed = 0f;
                SetCore(0.02f);
                body.crouchWeight = Mathf.MoveTowards(body.crouchWeight, 0.35f, dt);   // slumped, nape tipped forward
                for (int i = 0; i < 2; i++) body.armWeight[i] = Mathf.MoveTowards(body.armWeight[i], 0f, dt * 2f);
                body.jawOpen = Mathf.MoveTowards(body.jawOpen, 0.2f, dt);
                if (timer >= rechargeTime * Mathf.Lerp(1f, 0.8f, rage)) { body.crouchWeight = 0f; Enter(Phase.Stalk); Log("core relit"); }
                break;
            }
        }
    }

    void FixedUpdate()
    {
        if (body == null || rb == null || body.IsDead || CurrentPhase == Phase.Intro || Cutscene.Playing) return;
        float dt = Time.fixedDeltaTime;
        // Always turning to face you; slowly while recharging.
        float turn = CurrentPhase == Phase.Recharge ? Mathf.Lerp(18f, 30f, rage) : CurrentPhase == Phase.Charge ? Mathf.Lerp(45f, 70f, rage) : Mathf.Lerp(70f, 110f, rage);
        Vector3 to = Flat(Target() - rb.position);
        if (to.sqrMagnitude > 0.01f) rb.MoveRotation(Quaternion.RotateTowards(rb.rotation, Quaternion.LookRotation(to.normalized), turn * dt));
        float speed = body.CurrentSpeed * (height / 9f);
        if (speed > 0.05f)
        {
            Vector3 next = rb.position + body.transform.forward * speed * dt;
            next.y = groundY;
            rb.MovePosition(next);
        }
    }

    /// <summary>Anyone low and close in front of it gets trampled and swatted.</summary>
    void Stomp()
    {
        if (health == null || health.IsDead || hitCooldown > 0f || CurrentPhase == Phase.Recharge) return;
        Vector3 to = player.transform.position - body.transform.position;
        if (to.y > height * 0.85f || Flat(to).magnitude > height * 0.6f) return;
        if (Vector3.Dot(Flat(body.transform.forward).normalized, Flat(to).normalized) < 0.1f) return;   // only what's in front
        hitCooldown = 1.6f;
        Vector3 push = Flat(to).normalized * 1.1f + Vector3.up * 0.8f;
        health.TakeHit(stompDamage, push.normalized * 22f, "Trampled by the Lantern.");
        SoundFX.Play(SoundFX.Clip.Thud, player.transform.position, 1f, 0.7f);
        Log("stomped the player");
    }

    /// <summary>
    /// True if the player is in front of the Lantern and any part of them (head or body) is in plain sight
    /// of its core. The roof you're standing on doesn't hide you; a house or tower in between does.
    /// </summary>
    public bool PlayerExposed()
    {
        if (player == null || core == null) return false;
        Vector3 c = core.position;
        Vector3 feet = player.transform.position;
        Vector3 to = feet - c;
        if (to.magnitude > flareRange) return false;
        if (Vector3.Dot(Flat(body.transform.forward).normalized, Flat(to).normalized) < -0.15f) return false;   // behind it: safe
        // The burst blooms up out of its chest into a ball of light above it, so rooftops get it too;
        // only a street behind a house (or a tower in the way) keeps you in shadow.
        Vector3 bloom = c + Vector3.up * height * 0.6f;
        foreach (Vector3 src in new[] { c, bloom })
            if (Visible(src, feet + Vector3.up * 1.8f) || Visible(src, feet + Vector3.up * 1.0f)) return true;
        return false;
    }

    static bool Visible(Vector3 from, Vector3 to)
    {
        Vector3 d = to - from;
        float len = d.magnitude - 1.2f;   // stop short of the player so the ledge under them doesn't count
        if (len <= 0f) return true;
        foreach (var h in Physics.RaycastAll(from, d.normalized, len, ~(1 << 2), QueryTriggerInteraction.Ignore))
            if (h.collider.attachedRigidbody == null) return false;   // a house or tower in between (titans and the player don't count)
        return true;
    }

    void DoFlare()
    {
        Enter(Phase.Flare);
        Flares++;
        SetCore(1f);
        if (coreLight != null) coreLight.intensity = 60f;
        SoundFX.Play(SoundFX.Clip.BigImpact, core != null ? core.position : body.transform.position, 1f, 1.6f);
        SoundFX.Play(SoundFX.Clip.Chime, core != null ? core.position : body.transform.position, 1f, 0.5f, false);
        SteamFX.Burst(core != null ? core.position : body.transform.position, height * 0.4f, 60);
        StartCoroutine(Bloom());
        CameraShake.Add(0.3f);
        if (PlayerExposed())
        {
            PlayerStuns++;
            flash = 1f;
            InputReader.StunnedUntil = Time.time + stunTime * Mathf.Lerp(1f, 1.3f, rage);
            if (health != null && !health.IsDead) health.TakeHit(flareDamage, Vector3.zero, "Burnt out by the Lantern's flare.");
            foreach (var h in player.GetComponentsInChildren<GrappleHook>()) h.Release();
            Log("FLARE: player blinded and stunned");
        }
        else
        {
            flash = 0.25f;   // a glow round the edges, but you can see
            Log("FLARE: player was safe (behind it or in cover)");
        }
    }

    /// <summary>The flare itself: a ball of white light that swells up out of its chest and fades.</summary>
    System.Collections.IEnumerator Bloom()
    {
        if (core == null) yield break;
        var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Destroy(go.GetComponent<Collider>());
        go.name = "LanternBloom";
        var r = go.GetComponent<MeshRenderer>();
        r.sharedMaterial = coreMat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var light = go.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = new Color(1f, 0.95f, 0.8f);
        light.range = height * 6f;
        light.shadows = LightShadows.None;
        Vector3 from = core.position, to = core.position + Vector3.up * height * 0.6f;
        for (float t = 0f; t < 0.7f; t += Time.deltaTime)
        {
            float k = t / 0.7f;
            go.transform.position = Vector3.Lerp(from, to, Mathf.Sqrt(k));
            go.transform.localScale = Vector3.one * height * Mathf.Lerp(0.15f, 0.9f, Mathf.Sqrt(k)) * (1f - k * 0.6f);
            light.intensity = 40f * (1f - k);
            yield return null;
        }
        Destroy(go);
    }

    // ------------------------------------------------------------------ nape

    string OnNapeHit(int grade, Vector3 direction)
    {
        if (CurrentPhase != Phase.Recharge) { Log("nape cut blocked (core lit)"); return "IT'S WATCHING!  Wait for the flare, then hit it from behind"; }
        // From behind only: moving the way it faces.
        if (Vector3.Dot(Flat(direction).normalized, Flat(body.transform.forward).normalized) < 0.2f) { Log("nape cut blocked (from the front)"); return "IT SENSED YOU!  Come round behind it"; }
        NapeCuts++;
        Log($"nape cut {NapeCuts}/{napeCutsNeeded}");
        if (NapeCuts >= napeCutsNeeded) return null;
        rage = NapeCuts / (float)(napeCutsNeeded - 1);
        SteamFX.Burst(body.NapeTransform.position, height * 0.25f, 90);
        SoundFX.Play(SoundFX.Clip.Roar, body.Head.position, 1f, 0.8f);
        body.HealAllLimbs();
        body.crouchWeight = 0f;
        Enter(Phase.Stalk);
        return $"DEEP CUT  {NapeCuts}/{napeCutsNeeded}  Its core is relighting!";
    }

    void Victory() => Cutscene.Play(StoryBosses.LanternOutro(), body != null ? body.transform.position : Vector3.zero, () => md.CompleteScripted(true, ""));

    Vector3 Target() => player != null ? player.transform.position : body.transform.position;
    static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

    /// <summary>Auto-test hooks.</summary>
    public void TestFlareNow() { Enter(Phase.Charge); timer = chargeTime; }
    public void TestRechargeNow() { Enter(Phase.Recharge); }

    // ------------------------------------------------------------------ HUD

    void OnGUI()
    {
        if (flash > 0.001f)
        {
            GUI.color = new Color(1f, 0.98f, 0.9f, Mathf.Clamp01(flash * 1.1f));
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }
        if (body == null || CurrentPhase == Phase.Intro || Cutscene.Playing) return;
        float w = Screen.width;
        float bw = Mathf.Min(560f, w - 80f), bx = (w - bw) * 0.5f, by = 22f;
        GUI.color = new Color(0f, 0f, 0f, 0.6f);
        GUI.DrawTexture(new Rect(bx - 4f, by - 4f, bw + 8f, 44f), Texture2D.whiteTexture);
        GUI.color = new Color(1f, 0.95f, 0.8f);
        GUI.Label(new Rect(bx, by - 2f, bw, 22f), BossName + "   ·   Primal Titan", new GUIStyle(GUI.skin.label) { fontSize = 15, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter });
        float seg = (bw - 8f) / napeCutsNeeded;
        for (int i = 0; i < napeCutsNeeded; i++)
        {
            GUI.color = i < NapeCuts ? new Color(0.25f, 0.25f, 0.25f, 0.9f) : new Color(0.75f, 0.2f, 0.18f, 0.95f);
            GUI.DrawTexture(new Rect(bx + i * (seg + 4f), by + 22f, seg, 12f), Texture2D.whiteTexture);
        }
        bool stunned = InputReader.Stunned;
        string tip = stunned ? "BLINDED!"
                   : CurrentPhase == Phase.Charge ? "IT'S FLARING: GET BEHIND IT OR INTO COVER!"
                   : CurrentPhase == Phase.Recharge ? "CORE DARK: HIT THE NAPE FROM BEHIND"
                   : "Circle round it. Don't be in front when it flares.";
        GUI.color = CurrentPhase == Phase.Stalk && !stunned ? Color.white : new Color(1f, 0.8f, 0.3f);
        GUI.Label(new Rect(0f, by + 40f, w, 24f), tip, new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false, clipping = TextClipping.Overflow });
        GUI.color = Color.white;
    }

    void OnDestroy()
    {
        InputReader.StunnedUntil = 0f;
    }
}
