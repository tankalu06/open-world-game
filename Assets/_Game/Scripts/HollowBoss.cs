using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// M5, the fourth Primal Titan boss: THE HOLLOW (brief: "Thin, half-made of drifting smoke. Dissolves
/// into smoke and reforms elsewhere. Weakness: strike the moment it reforms").
/// Pattern:
///  - HAUNT: solid but wreathed in smoke, so blades pass through its nape. It stalks you and lashes out
///    if you're close. Come near, hook it or strike at it, and it dissolves.
///  - DRIFT: a smoke trail crosses the district; a swirling column marks where it will reform (the tell).
///    After the first cut it throws a decoy column too: the real one has embers in it.
///  - REFORM: a couple of seconds where it's solid, hunched and the nape is open. That's the window.
///  - Three nape cuts. Each one shortens the window and quickens the drift.
/// Added and started by MissionDirector.
/// </summary>
public class HollowBoss : MonoBehaviour
{
    public const string MissionName = "Primal Titan: The Hollow";
    public const string BossName = "THE HOLLOW";

    public enum Phase { Intro, Haunt, Lash, Dissolve, Drift, Reform, Dead }

    [Header("Fight tuning")]
    public float height = 14f;
    public int napeCutsNeeded = 3;
    public float hauntTime = 7f;
    public float dissolveTime = 0.5f;
    public float driftTime = 1.8f;
    public float reformWindow = 2.4f;
    public float approachRadius = 15f;
    public float lashDamage = 28f;

    public Phase CurrentPhase { get; private set; } = Phase.Intro;
    public int NapeCuts { get; private set; }
    public int Dissolves { get; private set; }
    public int Reforms { get; private set; }
    public int Lashes { get; private set; }
    public int Ambushes { get; private set; }
    /// <summary>This reform is an ambush: right behind you, lashing out almost at once.</summary>
    public bool Ambush { get; private set; }
    public TitanBody Body => body;
    /// <summary>Where it will reform (the column with embers in it).</summary>
    public Vector3 ReformPoint { get; private set; }
    public Vector3 DecoyPoint { get; private set; }
    public bool HasDecoy { get; private set; }
    public bool Solid => CurrentPhase == Phase.Haunt || CurrentPhase == Phase.Lash || CurrentPhase == Phase.Reform;

    MissionDirector md;
    PlayerController player;
    PlayerHealth health;
    NapeStrike strike;
    TitanBody body;
    Rigidbody rb;
    float timer, rage, lashCooldown, crushTimer, fxTimer, groundY;
    /// <summary>Act 3-2: the fight is in the Sunken City (it wades and reforms in the flooded streets, among the towers).</summary>
    public static bool Sunken;
    Vector3 driftFrom;
    string lastLog = "";
    readonly List<Renderer> renderers = new List<Renderer>();
    readonly List<Collider> colliders = new List<Collider>();
    readonly List<bool> colliderWasOn = new List<bool>();
    readonly List<ParticleSystem> trails = new List<ParticleSystem>();
    readonly List<Renderer> smokeOnly = new List<Renderer>();   // its lower legs: nothing but smoke
    static readonly Collider[] crushHits = new Collider[64];
    static readonly Color SmokeTint = new Color(0.22f, 0.21f, 0.24f);
    static readonly Color EmberTint = new Color(1f, 0.45f, 0.15f);

    public void Begin(MissionDirector director, PlayerController p)
    {
        height = Mathf.Min(height * TitanBody.SizeScale, TitanBody.MaxHeight);   // the realistic pass: titans twice as big
        approachRadius *= TitanBody.SizeScale;
        reformWindow *= 1.7f;
        if (Sunken) { reformWindow *= 1.3f; napeCutsNeeded = 2; }   // over deadly water every approach is a swing: more time, one cut fewer   // a bigger body takes longer to pull itself together: a fair window to reach its nape
        md = director;
        player = p;
        health = p != null ? p.GetComponent<PlayerHealth>() : null;
        strike = p != null ? p.GetComponent<NapeStrike>() : null;
        float R = GreyboxCity.Radius > 0f ? GreyboxCity.Radius : 240f;
        Vector3 spawn = GroundAt(new Vector3(70f, 0f, -95f));
        if (!Sunken && p != null) p.SetSpawn(new Vector3(0f, 1f, -(R - 60f)));
        if (Sunken) spawn = GroundAt(SunkenCity.Origin + new Vector3(60f, 0f, -150f));   // HollowReveal has already put you on a tower
        var cam = FindAnyObjectByType<PlayerCamera>();
        if (cam != null) cam.SetYaw(25f, 6f);
        body = SpawnHollow(spawn);
        rb = body.GetComponent<Rigidbody>();
        groundY = spawn.y;
        body.NapeHitHandler = OnNapeHit;
        body.NapeHardened = true;
        body.Died += _ => { CurrentPhase = Phase.Dead; SetTrails(false); Log("defeated"); Invoke(nameof(Victory), body.fallDuration + 1.5f); };
        md.TrackerText = "";
        CrushAround(spawn);
        Cutscene.Play(StoryBosses.HollowIntro(), spawn + Vector3.up * height * 0.7f, () => { Enter(Phase.Haunt); Log("fight starts"); });
    }

    TitanBody SpawnHollow(Vector3 pos)
    {
        var go = new GameObject("Primal_TheHollow");
        go.SetActive(false);
        go.transform.position = pos;
        go.transform.rotation = Quaternion.LookRotation(Vector3.back);
        TitanTraits t = TitanTraits.Random(TitanType.Erratic, 4413);
        t.height = height;
        t.build = Build.Skeletal;
        t.hunch = 1.2f;
        t.hair = HairStyle.LongLank;
        t.marks = SkinMarks.Blotches;
        t.skin = new Color(0.36f, 0.34f, 0.37f);   // ash grey
        t.archetype = Archetype.Mourner;
        t.quirk = Quirk.Sways;
        var b = go.AddComponent<TitanBody>();
        b.modelName = "PrimalHollow";   // its lifelike body
        b.traits = t;
        b.height = height;
        b.randomiseLook = false;
        b.testWalkInCircle = false;
        b.respawnAfterDeath = false;
        b.ExternalDrive = true;
        go.SetActive(true);
        renderers.AddRange(go.GetComponentsInChildren<Renderer>(true));
        foreach (var c in go.GetComponentsInChildren<Collider>(true)) { colliders.Add(c); colliderWasOn.Add(c.enabled); }
        // Half-made of smoke: below the knees it's nothing but two churning pillars of smoke,
        // and smoke pours off its forearms, shoulders and head.
        foreach (Transform knee in new[] { b.KneeLeft, b.KneeRight })
        {
            if (knee == null) continue;
            var parts = knee.GetComponentsInChildren<Renderer>(true);
            smokeOnly.AddRange(parts);
            foreach (var r in parts)
            {
                // A churning knot of smoke where each part of the shin and foot would be.
                var pillar = SteamFX.CreateTrail(knee, height * 0.15f, SmokeTint, 30f);
                pillar.transform.position = r.bounds.center;
                trails.Add(pillar);
            }
        }
        foreach (Transform j in new[] { b.ElbowLeft, b.ElbowRight, b.ShoulderLeft, b.ShoulderRight, b.Head, b.Chest, b.Hips })
            if (j != null) trails.Add(SteamFX.CreateTrail(j, height * 0.08f, SmokeTint, 18f));
        HideSmokeLimbs();
        return b;
    }

    void Log(string s) { if (s == lastLog) return; lastLog = s; Debug.Log($"[Hollow] {s}"); }
    void Enter(Phase p) { CurrentPhase = p; timer = 0f; }

    // ------------------------------------------------------------------ the pattern

    void Update()
    {
        if (body == null) return;
        // Open while it reforms, and through the wind-up of an ambush lash (a risky, last-moment chance).
        body.NapeHardened = !(CurrentPhase == Phase.Reform || CurrentPhase == Phase.Dead || (CurrentPhase == Phase.Lash && Ambush && timer < 0.7f));
        if (CurrentPhase == Phase.Intro || CurrentPhase == Phase.Dead || Cutscene.Playing) return;
        float dt = Time.deltaTime;
        timer += dt;
        lashCooldown -= dt;
        fxTimer -= dt;
        Vector3 me = player != null ? player.transform.position : body.transform.position;
        Vector3 rel = me - body.transform.position;
        float flat = new Vector2(rel.x, rel.z).magnitude;

        switch (CurrentPhase)
        {
            case Phase.Haunt:
            {
                body.CurrentSpeed = flat > height * 0.9f ? 2.4f * body.SpeedMultiplier : 0f;
                body.crouchWeight = Mathf.MoveTowards(body.crouchWeight, 0f, dt);
                for (int i = 0; i < 2; i++) body.armWeight[i] = Mathf.MoveTowards(body.armWeight[i], 0f, dt * 2f);
                if (body.CurrentSpeed > 0f) { crushTimer -= dt; if (crushTimer <= 0f) { crushTimer = 0.3f; CrushAround(body.transform.position); } }
                // Close, hooked, struck at, or simply restless: it slips away into smoke.
                bool close = Vector3.Distance(me, body.NapeTransform.position) < approachRadius && timer > 0.6f;
                bool hooked = HookedIntoMe();
                bool targeted = strike != null && strike.IsStriking && strike.LockedTitan == body;
                if (close && flat < height * 0.9f && lashCooldown <= 0f && rel.y < height * 1.1f && InFront(rel)) { Enter(Phase.Lash); Log("lash"); break; }
                if (hooked || targeted || (close && timer > 1.5f) || timer > hauntTime * Mathf.Lerp(1f, 0.6f, rage)) StartDissolve(hooked ? "hooked" : targeted ? "lock-on" : close ? "too close" : "restless");
                break;
            }
            case Phase.Lash:
            {
                // Wind up (an arm of smoke rears back), then sweep through where you were.
                body.CurrentSpeed = 0f;
                float t = timer / 0.7f;
                int arm = Vector3.Dot(rel, body.transform.right) >= 0f ? 1 : 0;
                body.armWeight[arm] = Mathf.Clamp01(t * 2f);
                body.shoulderPose[arm] = Quaternion.FromToRotation(Vector3.down, new Vector3(arm == 0 ? -0.6f : 0.6f, t < 1f ? 0.7f : -0.2f, t < 1f ? -0.2f : 0.9f).normalized);
                if (timer >= 0.7f && timer - dt < 0.7f)
                {
                    SteamFX.Burst(body.transform.position + body.transform.forward * height * 0.5f + Vector3.up * height * 0.5f, height * 0.25f, 50, SmokeTint);
                    SoundFX.Play(SoundFX.Clip.Whoosh, body.transform.position + Vector3.up * height * 0.5f, 1f, 0.6f);
                    if (health != null && !health.IsDead && flat < height * 1.1f && rel.y < height * 1.2f && InFront(rel))
                    {
                        Lashes++;
                        health.TakeHit(lashDamage, (new Vector3(rel.x, 0f, rel.z).normalized + Vector3.up * 0.5f).normalized * 20f, "Torn apart by the Hollow.");
                        Log("lash hits the player");
                    }
                }
                if (timer >= 1.3f) { lashCooldown = 3f; Ambush = false; StartDissolve("after the lash"); }
                break;
            }
            case Phase.Dissolve:
                if (timer >= dissolveTime) BeginDrift();
                break;
            case Phase.Drift:
            {
                float total = driftTime * Mathf.Lerp(1f, 0.6f, rage);
                float k = Mathf.Clamp01(timer / total);
                // The wisp: smoke flowing low across the rooftops to the reform point.
                if (fxTimer <= 0f)
                {
                    fxTimer = 0.07f;
                    Vector3 wisp = Vector3.Lerp(driftFrom, ReformPoint, k) + Vector3.up * (height * 0.5f + Mathf.Sin(k * Mathf.PI) * height * 0.4f);
                    SteamFX.Burst(wisp, height * 0.12f, 10, SmokeTint);
                    Column(ReformPoint, k, true);
                    if (HasDecoy) Column(DecoyPoint, k, false);
                }
                if (timer >= total) DoReform();
                break;
            }
            case Phase.Reform:
            {
                // Hunched and solidifying: the nape's open.
                body.CurrentSpeed = 0f;
                body.crouchWeight = Mathf.MoveTowards(body.crouchWeight, 0.45f, dt * 3f);
                if (fxTimer <= 0f) { fxTimer = 0.25f; SteamFX.Burst(body.NapeTransform.position, height * 0.08f, 8, EmberTint); }
                // An ambush doesn't wait: it rears up and lashes at whoever is close.
                if (Ambush && timer >= 0.9f) { body.crouchWeight = 0f; Enter(Phase.Lash); Log("ambush lash"); break; }
                if (timer >= reformWindow * Mathf.Lerp(1f, 0.62f, rage)) { body.crouchWeight = 0f; Ambush = false; Enter(Phase.Haunt); Log("solid: haunting"); }
                break;
            }
        }
    }

    void FixedUpdate()
    {
        if (body == null || rb == null || body.IsDead || !Solid || Cutscene.Playing || CurrentPhase == Phase.Intro) return;
        float dt = Time.fixedDeltaTime;
        Vector3 to = Flat(Target() - rb.position);
        float turn = CurrentPhase == Phase.Reform ? 25f : 90f;
        if (to.sqrMagnitude > 0.01f) rb.MoveRotation(Quaternion.RotateTowards(rb.rotation, Quaternion.LookRotation(to.normalized), turn * dt));
        float speed = body.CurrentSpeed * (height / 9f);
        if (speed > 0.05f)
        {
            Vector3 next = rb.position + body.transform.forward * speed * dt;
            next.y = Sunken ? SunkenCity.Height(next) : groundY;
            rb.MovePosition(next);
        }
    }

    void StartDissolve(string why)
    {
        Enter(Phase.Dissolve);
        body.NapeHardened = true;
        Dissolves++;
        Log($"dissolves into smoke ({why})");
        SteamFX.Burst(body.transform.position + Vector3.up * height * 0.5f, height * 0.35f, 120, SmokeTint);
        SoundFX.Play(SoundFX.Clip.Hiss, body.transform.position + Vector3.up * height * 0.5f, 1f, 0.6f);
        SetSolid(false);
    }

    void BeginDrift()
    {
        driftFrom = body.transform.position;
        Vector3 me = player != null ? player.transform.position : driftFrom;
        Ambush = forceAmbush || (NapeCuts >= 1 && Random.value < 0.4f);
        forceAmbush = false;
        ReformPoint = Ambush ? PickAmbushPoint(me) : PickReformPoint(me, driftFrom, out _);
        if (Ambush) Ambushes++;
        HasDecoy = NapeCuts >= 1 && !Ambush;
        if (HasDecoy) DecoyPoint = PickReformPoint(me, ReformPoint, out _);
        Enter(Phase.Drift);
        Log($"drifting to reform {Vector3.Distance(me, ReformPoint):0} m from the player{(HasDecoy ? " (with a decoy)" : "")}{(Ambush ? " (AMBUSH behind them)" : "")}");
    }

    void DoReform()
    {
        Reforms++;
        Vector3 me = player != null ? player.transform.position : ReformPoint;
        Vector3 face = Flat(me - ReformPoint);
        rb.position = ReformPoint;
        body.transform.position = ReformPoint;
        if (face.sqrMagnitude > 0.01f) { rb.rotation = Quaternion.LookRotation(face.normalized); body.transform.rotation = rb.rotation; }
        groundY = ReformPoint.y;
        body.HealAllLimbs();
        SetSolid(true);
        CrushAround(ReformPoint);
        body.crouchWeight = 0.3f;
        SteamFX.Burst(ReformPoint + Vector3.up * height * 0.5f, height * 0.3f, 90, SmokeTint);
        SoundFX.Play(SoundFX.Clip.Growl, ReformPoint + Vector3.up * height * 0.7f, 1f, 0.7f);
        if (HasDecoy) SteamFX.Burst(DecoyPoint + Vector3.up * height * 0.4f, height * 0.3f, 60, SmokeTint);   // the decoy just blows away
        HasDecoy = false;
        Enter(Phase.Reform);
        body.NapeHardened = false;   // open from this very frame
        if (Ambush) SoundFX.Play(SoundFX.Clip.Breath, ReformPoint + Vector3.up * height * 0.8f, 1f, 0.8f, false);   // a breath right behind you
        Log("reforms: nape open");
    }

    /// <summary>A swirling column of smoke where it's about to reform. The real one carries embers.</summary>
    void Column(Vector3 at, float k, bool real)
    {
        float y = Random.Range(0.1f, 1f) * height * Mathf.Lerp(0.4f, 1.1f, k);
        Vector3 off = Quaternion.Euler(0f, Time.time * 400f % 360f, 0f) * Vector3.forward * height * 0.15f;
        SteamFX.Burst(at + off + Vector3.up * y, height * 0.1f, 6, SmokeTint);
        if (real && Random.value < 0.6f) SteamFX.Burst(at - off + Vector3.up * y * 0.8f, height * 0.04f, 4, EmberTint);
    }

    void HideSmokeLimbs()
    {
        foreach (var r in smokeOnly) if (r != null) r.enabled = false;
    }

    void SetSolid(bool solid)
    {
        for (int i = 0; i < renderers.Count; i++) if (renderers[i] != null) renderers[i].enabled = solid;
        HideSmokeLimbs();
        for (int i = 0; i < colliders.Count; i++) if (colliders[i] != null) colliders[i].enabled = solid && colliderWasOn[i];
        SetTrails(solid);
        if (!solid)
        {
            // Hooks in it have nothing to hold now.
            if (player != null)
                foreach (var h in player.GetComponentsInChildren<GrappleHook>())
                    if (h.IsAttached && h.AnchorObject != null && h.AnchorObject.IsChildOf(body.transform)) h.Release();
        }
    }

    void SetTrails(bool on)
    {
        foreach (var ps in trails)
        {
            if (ps == null) continue;
            if (on && !ps.isPlaying) ps.Play();
            if (!on && ps.isPlaying) ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }
    }

    bool HookedIntoMe()
    {
        if (player == null) return false;
        foreach (var h in player.GetComponentsInChildren<GrappleHook>())
            if (h.IsAttached && h.AnchorObject != null && h.AnchorObject.IsChildOf(body.transform)) return true;
        return false;
    }

    bool InFront(Vector3 rel) => Vector3.Dot(Flat(body.transform.forward).normalized, Flat(rel).normalized) > 0.1f;

    /// <summary>A street-level spot 18-32 m from the player, inside the walls and off the cliff, away from 'avoid'.</summary>
    Vector3 PickReformPoint(Vector3 me, Vector3 avoid, out bool ok)
    {
        float R = GreyboxCity.Radius > 0f ? GreyboxCity.Radius : 240f;
        Vector3 best = Vector3.zero; float bestScore = float.MaxValue; ok = false;
        Vector3 back = player != null ? -Flat(Camera.main != null ? Camera.main.transform.forward : player.transform.forward).normalized : Vector3.back;
        for (int i = 0; i < 24; i++)
        {
            float a = Random.Range(0f, 360f), d = Random.Range(18f, 32f) * Mathf.Sqrt(TitanBody.SizeScale);   // near enough to reach while it reforms
            Vector3 p = me + Quaternion.Euler(0f, a, 0f) * Vector3.forward * d;
            p.y = 0f;
            if (Sunken)
            {
                if (Vector2.Distance(new Vector2(p.x, p.z), new Vector2(SunkenCity.Origin.x, SunkenCity.Origin.z)) > 400f) continue;
                // out over the water there must be a tower near enough to hook from, or the window is unfair
                bool towerNear = false;
                foreach (var tt in SunkenCity.TowerTops) if (Vector2.Distance(new Vector2(tt.x, tt.z), new Vector2(p.x, p.z)) < 28f) { towerNear = true; break; }
                if (!towerNear) continue;
            }
            else if (p.magnitude > R - 35f) continue;
            if (Vector2.Distance(new Vector2(p.x, p.z), new Vector2(OuterWard.CliffCentre.x, OuterWard.CliffCentre.z)) < OuterWard.CliffRadius + 12f) continue;
            if (!Physics.Raycast(new Vector3(p.x, 90f, p.z), Vector3.down, out RaycastHit hit, 100f, ~(1 << 2), QueryTriggerInteraction.Ignore)) continue;
            if (hit.collider.attachedRigidbody != null) continue;
            float roofPenalty = hit.point.y > 3f ? 10f : 0f;   // prefer streets and squares
            float awayFromLast = Vector3.Distance(p, avoid) < 15f ? 20f : 0f;
            float behindBonus = Vector3.Dot(Flat(p - me).normalized, back) * -4f;   // now and then it comes from behind
            float s = roofPenalty + awayFromLast + behindBonus + Random.value * 6f;
            if (s < bestScore) { bestScore = s; best = Sunken ? GroundAt(p) : new Vector3(p.x, hit.point.y > 3f ? 0f : hit.point.y, p.z); ok = true; }
        }
        if (!ok) best = GroundAt(me + Flat(avoid - me).normalized * 25f);
        return best;
    }

    /// <summary>Right behind the player (where the camera isn't looking), close enough to lash.</summary>
    Vector3 PickAmbushPoint(Vector3 me)
    {
        Vector3 look = Flat(Camera.main != null ? Camera.main.transform.forward : player.transform.forward).normalized;
        for (int i = 0; i < 12; i++)
        {
            Vector3 dir = Quaternion.Euler(0f, Random.Range(-50f, 50f), 0f) * -look;
            Vector3 p = me + dir * Random.Range(7f, 10f) * TitanBody.SizeScale;
            if (Vector2.Distance(new Vector2(p.x, p.z), new Vector2(OuterWard.CliffCentre.x, OuterWard.CliffCentre.z)) < OuterWard.CliffRadius + 12f) continue;
            return GroundAt(p);
        }
        return PickReformPoint(me, me, out _);
    }

    static Vector3 GroundAt(Vector3 p)
    {
        if (Sunken) return new Vector3(p.x, SunkenCity.Height(p), p.z);
        if (Physics.Raycast(new Vector3(p.x, 3f, p.z), Vector3.down, out RaycastHit hit, 10f, ~(1 << 2), QueryTriggerInteraction.Ignore)) return new Vector3(p.x, hit.point.y, p.z);
        return new Vector3(p.x, 0f, p.z);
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
        if (CurrentPhase != Phase.Reform)
        {
            Log("nape cut slips through smoke");
            if (Solid && CurrentPhase != Phase.Dissolve) StartDissolve("struck at");
            return "SMOKE!  Strike the moment it reforms";
        }
        NapeCuts++;
        Log($"nape cut {NapeCuts}/{napeCutsNeeded}");
        if (NapeCuts >= napeCutsNeeded) return null;
        rage = NapeCuts / (float)(napeCutsNeeded - 1);
        SteamFX.Burst(body.NapeTransform.position, height * 0.25f, 90);
        SoundFX.Play(SoundFX.Clip.Roar, body.Head.position, 1f, 0.9f);
        StartDissolve("cut");
        return $"DEEP CUT  {NapeCuts}/{napeCutsNeeded}  It's slipping away again!";
    }

    void Victory() => Cutscene.Play(StoryBosses.HollowOutro(), body != null ? body.transform.position : Vector3.zero, () => md.CompleteScripted(true, ""));

    Vector3 Target() => player != null ? player.transform.position : body.transform.position;
    static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

    /// <summary>Auto-test hooks.</summary>
    public void TestDissolveNow() { if (Solid) StartDissolve("test"); }
    [System.NonSerialized] public bool forceAmbush;
    public void TestReformNow() { if (CurrentPhase == Phase.Dissolve) BeginDrift(); if (CurrentPhase == Phase.Drift) DoReform(); }

    // ------------------------------------------------------------------ HUD

    void OnGUI()
    {
        if (body == null || CurrentPhase == Phase.Intro || Cutscene.Playing) return;
        float w = Screen.width;
        float bw = Mathf.Min(560f, w - 80f), bx = (w - bw) * 0.5f, by = 22f;
        GUI.color = new Color(0f, 0f, 0f, 0.6f);
        GUI.DrawTexture(new Rect(bx - 4f, by - 4f, bw + 8f, 44f), Texture2D.whiteTexture);
        GUI.color = new Color(0.85f, 0.85f, 0.9f);
        GUI.Label(new Rect(bx, by - 2f, bw, 22f), BossName + "   ·   Primal Titan", new GUIStyle(GUI.skin.label) { fontSize = 15, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter });
        float seg = (bw - 8f) / napeCutsNeeded;
        for (int i = 0; i < napeCutsNeeded; i++)
        {
            GUI.color = i < NapeCuts ? new Color(0.25f, 0.25f, 0.25f, 0.9f) : new Color(0.75f, 0.2f, 0.18f, 0.95f);
            GUI.DrawTexture(new Rect(bx + i * (seg + 4f), by + 22f, seg, 12f), Texture2D.whiteTexture);
        }
        string tip = CurrentPhase == Phase.Reform && Ambush ? "BEHIND YOU!  Strike now or get clear!"
                   : CurrentPhase == Phase.Reform ? "IT'S REFORMING: STRIKE THE NAPE NOW!"
                   : CurrentPhase == Phase.Drift ? (NapeCuts >= 1 ? "Two columns: the real one burns with embers" : "Watch the smoke column: that's where it reforms")
                   : CurrentPhase == Phase.Lash ? "IT'S LASHING OUT: GET CLEAR!"
                   : "Smoke shields its nape. Make it dissolve, then catch it reforming.";
        GUI.color = CurrentPhase == Phase.Haunt ? Color.white : new Color(1f, 0.8f, 0.3f);
        GUI.Label(new Rect(0f, by + 40f, w, 24f), tip, new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false, clipping = TextClipping.Overflow });
        GUI.color = Color.white;
    }
}
