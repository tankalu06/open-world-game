using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// M5, the seventh Primal Titan boss: THE BURROWER (brief: "Long-limbed, crawling, low to the ground.
/// Tunnels under streets and erupts beneath you. Weakness: watch for cracks; hook high before it surfaces").
/// Pattern:
///  - CRAWL: it skitters along on all fours with its long limbs, swiping at anything low and close.
///  - DIG: it tears into the street and vanishes.
///  - TUNNEL: a ridge of dust and cracks races under the streets towards the ground beneath you.
///  - TELL: the street splits in a ring of cracks under where you are (or were) and the ground shakes.
///  - ERUPT: it bursts up through the cracks, jaws first. Anyone low enough is flung.
///  - LODGED: having missed, it's stuck half out of the ground for a few seconds, nape open.
///  - Three nape cuts. After the first it erupts twice in a row, after the second it's quicker still.
/// Added and started by MissionDirector.
/// </summary>
public class BurrowerBoss : MonoBehaviour
{
    public const string MissionName = "Primal Titan: The Burrower";
    public const string BossName = "THE BURROWER";

    public enum Phase { Intro, Crawl, Swipe, Dig, Tunnel, Tell, Erupt, Lodged, Dead }

    [Header("Fight tuning")]
    public float height = 14f;
    public int napeCutsNeeded = 3;
    public float crawlTime = 3.5f;
    public float tunnelSpeed = 24f;
    public float tellTime = 1.3f;
    public float lodgedTime = 4.2f;
    public float eruptRadius = 7.5f;
    public float eruptDamage = 40f;
    public float swipeDamage = 26f;

    public Phase CurrentPhase { get; private set; } = Phase.Intro;
    public int NapeCuts { get; private set; }
    public int Eruptions { get; private set; }
    public int EruptHits { get; private set; }
    public int Swipes { get; private set; }
    public TitanBody Body => body;
    /// <summary>Where the street is cracking (where it will burst up).</summary>
    public Vector3 EruptPoint { get; private set; }
    /// <summary>Above this height over the street, an eruption can't reach you.</summary>
    public float SafeHeight => height * 0.85f;

    MissionDirector md;
    PlayerController player;
    PlayerHealth health;
    TitanBody body;
    Rigidbody rb;
    float timer, rage, fxTimer, crushTimer, swipeCooldown;
    int eruptionsLeft;
    bool hitDone;
    Vector3 tunnelPos;
    string lastLog = "";
    readonly List<Renderer> renderers = new List<Renderer>();
    readonly List<Collider> colliders = new List<Collider>();
    readonly List<bool> colliderWasOn = new List<bool>();
    readonly List<GameObject> cracks = new List<GameObject>();
    Material crackMat;
    static readonly Collider[] crushHits = new Collider[64];
    static readonly Color Dust = new Color(0.62f, 0.52f, 0.4f);

    public void Begin(MissionDirector director, PlayerController p)
    {
        height = Mathf.Min(height * TitanBody.SizeScale, TitanBody.MaxHeight);   // the realistic pass: titans twice as big
        eruptRadius *= TitanBody.SizeScale;
        md = director;
        player = p;
        health = p != null ? p.GetComponent<PlayerHealth>() : null;
        Vector3 spawn = new Vector3(-70f, 0f, -60f);
        if (p != null) p.SetSpawn(new Vector3(-20f, 1f, -140f));
        var cam = FindAnyObjectByType<PlayerCamera>();
        if (cam != null) cam.SetYaw(-30f, 6f);
        body = SpawnBurrower(spawn);
        rb = body.GetComponent<Rigidbody>();
        body.NapeHitHandler = OnNapeHit;
        body.NapeHardened = true;
        body.Died += _ => { CurrentPhase = Phase.Dead; ClearCracks(); Log("defeated"); Invoke(nameof(Victory), body.fallDuration + 1.5f); };
        md.TrackerText = "";
        crackMat = new Material(Shader.Find("TitanGame/Toon") ?? Shader.Find("Universal Render Pipeline/Lit")) { name = "Crack" };
        if (crackMat.HasProperty("_BaseColor")) crackMat.SetColor("_BaseColor", new Color(0.12f, 0.09f, 0.07f));
        CrushAround(spawn);
        Cutscene.Play(StoryBosses.BurrowerIntro(), spawn + Vector3.up * height * 0.4f, () => { Enter(Phase.Crawl); Log("fight starts"); });
    }

    TitanBody SpawnBurrower(Vector3 pos)
    {
        var go = new GameObject("Primal_TheBurrower");
        go.SetActive(false);
        go.transform.position = pos;
        go.transform.rotation = Quaternion.LookRotation(Vector3.back);
        TitanTraits t = TitanTraits.Random(TitanType.Erratic, 7741);
        t.height = height;
        t.build = Build.Lanky;
        t.width = 0.8f; t.belly = 0.8f; t.limbThickness = 0.72f;
        t.armLength = 1.45f; t.legLength = 1.25f;
        t.hunch = 30f;
        t.hair = HairStyle.Patchy;
        t.marks = SkinMarks.Blotches;
        t.skin = new Color(0.55f, 0.47f, 0.4f);   // earth-stained
        t.eyeShape = EyeShape.Sunken;
        t.mouth = MouthShape.Lipless;
        t.teeth = Teeth.TooMany;
        t.archetype = Archetype.Grinner;
        t.quirk = Quirk.Crawl;
        var b = go.AddComponent<TitanBody>();
        b.modelName = "PrimalBurrower";   // its lifelike body
        b.traits = t;
        b.height = height;
        b.randomiseLook = false;
        b.testWalkInCircle = false;
        b.respawnAfterDeath = false;
        b.ExternalDrive = true;
        go.SetActive(true);
        renderers.AddRange(go.GetComponentsInChildren<Renderer>(true));
        foreach (var c in go.GetComponentsInChildren<Collider>(true)) { colliders.Add(c); colliderWasOn.Add(c.enabled); }
        return b;
    }

    void Log(string s) { if (s == lastLog) return; lastLog = s; Debug.Log($"[Burrower] {s}"); }
    void Enter(Phase p) { CurrentPhase = p; timer = 0f; hitDone = false; }

    // ------------------------------------------------------------------ the pattern

    void Update()
    {
        if (body == null) return;
        body.NapeHardened = CurrentPhase != Phase.Lodged && CurrentPhase != Phase.Dead;
        if (CurrentPhase == Phase.Intro || CurrentPhase == Phase.Dead || Cutscene.Playing) return;
        float dt = Time.deltaTime;
        timer += dt;
        fxTimer -= dt;
        swipeCooldown -= dt;
        Vector3 me = Target();

        switch (CurrentPhase)
        {
            case Phase.Crawl:
            {
                CrawlPose(dt, 1f);
                Vector3 rel = me - body.transform.position;
                float flat = Flat(rel).magnitude;
                body.CurrentSpeed = flat > height * 0.7f ? 5f : 0f;
                if (body.CurrentSpeed > 0f) { crushTimer -= dt; if (crushTimer <= 0f) { crushTimer = 0.3f; CrushAround(body.transform.position); } }
                if (flat < height * 0.9f && rel.y < height * 0.6f && swipeCooldown <= 0f && InFront(rel)) { Enter(Phase.Swipe); Log("swipe"); break; }
                if (timer >= crawlTime * Mathf.Lerp(1f, 0.6f, rage)) StartDig();
                break;
            }
            case Phase.Swipe:
            {
                // A long arm rakes along the ground in front of it.
                float k = timer / 0.6f;
                body.armWeight[1] = 1f;
                body.shoulderPose[1] = Quaternion.FromToRotation(Vector3.down, k < 1f ? new Vector3(0.9f, 0.1f, 0.2f).normalized : new Vector3(-0.5f, -0.4f, 0.8f).normalized);
                if (!hitDone && k >= 1f)
                {
                    hitDone = true;
                    Swipes++;
                    SoundFX.Play(SoundFX.Clip.Whoosh, body.transform.position + body.transform.forward * height * 0.5f, 1f, 0.7f);
                    Vector3 rel = me - body.transform.position;
                    if (health != null && !health.IsDead && Flat(rel).magnitude < height * 1.0f && rel.y < height * 0.6f && InFront(rel))
                    {
                        health.TakeHit(swipeDamage, (Flat(rel).normalized + Vector3.up * 0.5f).normalized * 20f, "Raked by the Burrower.");
                        Log("swipe hits the player");
                    }
                }
                if (timer >= 1.1f) { swipeCooldown = 2.5f; Enter(Phase.Crawl); timer = crawlTime; }   // straight back under
                break;
            }
            case Phase.Dig:
            {
                // Tearing into the street: it sinks out of sight in a cloud of dust.
                float k = Mathf.Clamp01(timer / 0.8f);
                SetSink(Mathf.Lerp(0f, height * 0.9f, k * k));
                if (fxTimer <= 0f) { fxTimer = 0.08f; SteamFX.Burst(Flat(body.transform.position) + Random.insideUnitSphere * 3f, height * 0.18f, 10, Dust); }
                if (k >= 1f)
                {
                    SetVisible(false);
                    tunnelPos = Flat(body.transform.position);
                    Enter(Phase.Tunnel);
                    Log("tunnelling");
                }
                break;
            }
            case Phase.Tunnel:
            {
                // A ridge of dust racing under the streets to the ground beneath you.
                Vector3 goal = Ground(Flat(me));
                Vector3 to = goal - tunnelPos;
                float step = tunnelSpeed * Mathf.Lerp(1f, 1.4f, rage) * dt;
                if (to.magnitude <= step || timer > 6f) { tunnelPos = goal; BeginTell(); break; }
                tunnelPos += to.normalized * step;
                if (fxTimer <= 0f)
                {
                    fxTimer = 0.06f;
                    SteamFX.Burst(Ground(tunnelPos) + Vector3.up * 0.5f, height * 0.09f, 6, Dust);
                    if (Random.value < 0.35f) AddCrack(Ground(tunnelPos), height * 0.12f, false);
                }
                break;
            }
            case Phase.Tell:
            {
                // The street splits in a ring under you and the ground shakes. Get high!
                if (fxTimer <= 0f) { fxTimer = 0.12f; SteamFX.Burst(EruptPoint + Random.insideUnitSphere * eruptRadius * 0.6f + Vector3.up * 0.3f, height * 0.1f, 6, Dust); CameraShake.Add(0.06f); }
                if (timer >= tellTime * Mathf.Lerp(1f, 0.7f, rage)) Erupt();
                break;
            }
            case Phase.Erupt:
            {
                // Bursting up through the cracks, jaws first.
                float k = Mathf.Clamp01(timer / 0.35f);
                SetSink(Mathf.Lerp(height * 0.95f, height * 0.25f, Mathf.Sqrt(k)));
                body.jawOpen = 1f;
                for (int i = 0; i < 2; i++) { body.armWeight[i] = 1f; body.shoulderPose[i] = Quaternion.FromToRotation(Vector3.down, new Vector3(i == 0 ? -0.4f : 0.4f, 0.9f, 0.1f).normalized); }
                if (!hitDone && k > 0.4f)
                {
                    hitDone = true;
                    Vector3 rel = me - EruptPoint;
                    if (health != null && !health.IsDead && Flat(rel).magnitude < eruptRadius && rel.y < SafeHeight)
                    {
                        EruptHits++;
                        health.TakeHit(eruptDamage, (Flat(rel).normalized * 0.4f + Vector3.up).normalized * 28f, "Swallowed by the street: the Burrower.");
                        Log("eruption hits the player");
                    }
                }
                if (k >= 1f)
                {
                    ClearCracks();
                    if (eruptionsLeft > 0) { eruptionsLeft--; StartDig(); Log("straight back down for another"); }
                    else { Enter(Phase.Lodged); body.NapeHardened = false; Log("lodged half out of the ground: nape open"); }
                }
                break;
            }
            case Phase.Lodged:
            {
                // Stuck half out of the street, flailing to free itself.
                body.jawOpen = Mathf.MoveTowards(body.jawOpen, 0.4f, dt);
                for (int i = 0; i < 2; i++)
                {
                    float sw = Mathf.Sin(Time.time * 5f + i * 2f);
                    body.armWeight[i] = 1f;
                    body.shoulderPose[i] = Quaternion.FromToRotation(Vector3.down, new Vector3((i == 0 ? -1f : 1f) * (0.6f + 0.3f * sw), 0.3f * sw, 0.5f).normalized);
                }
                if (fxTimer <= 0f) { fxTimer = 0.2f; SteamFX.Burst(Flat(body.transform.position) + Random.insideUnitSphere * 4f, height * 0.12f, 6, Dust); }
                if (timer >= lodgedTime * Mathf.Lerp(1f, 0.75f, rage))
                {
                    SetSink(0f);
                    Enter(Phase.Crawl);
                    Log("drags itself free");
                }
                break;
            }
        }
    }

    void FixedUpdate()
    {
        if (body == null || rb == null || body.IsDead || CurrentPhase == Phase.Intro || Cutscene.Playing) return;
        float dt = Time.fixedDeltaTime;
        if (CurrentPhase == Phase.Crawl || CurrentPhase == Phase.Swipe)
        {
            Vector3 to = Flat(Target() - rb.position);
            if (to.sqrMagnitude > 0.01f) rb.MoveRotation(Quaternion.RotateTowards(rb.rotation, Quaternion.LookRotation(to.normalized), 120f * dt));
            float speed = body.CurrentSpeed * (height / 9f);
            if (speed > 0.05f)
            {
                Vector3 next = ClampInside(rb.position + body.transform.forward * speed * dt);
                next.y = rb.position.y;
                rb.MovePosition(next);
            }
        }
    }

    /// <summary>On all fours: pitched forward onto long arms planted in the street.</summary>
    void CrawlPose(float dt, float w)
    {
        body.slamWeight = Mathf.MoveTowards(body.slamWeight, 0.5f * w, dt * 2f);
        body.crouchWeight = Mathf.MoveTowards(body.crouchWeight, 0.45f * w, dt * 2f);
        body.jawOpen = Mathf.MoveTowards(body.jawOpen, 0.25f, dt);
        float stride = Mathf.Sin(Time.time * 6f) * (body.CurrentSpeed > 0f ? 0.35f : 0.05f);
        for (int i = 0; i < 2; i++)
        {
            body.armWeight[i] = Mathf.MoveTowards(body.armWeight[i], w, dt * 3f);
            float s = i == 0 ? stride : -stride;
            body.shoulderPose[i] = Quaternion.FromToRotation(Vector3.down, new Vector3(i == 0 ? -0.25f : 0.25f, -0.75f, 0.55f + s).normalized);
        }
    }

    void StartDig()
    {
        Enter(Phase.Dig);
        body.NapeHardened = true;
        body.slamWeight = 0f;
        body.crouchWeight = 0f;
        SoundFX.Play(SoundFX.Clip.Crunch, body.transform.position, 1f, 0.6f);
        CameraShake.Add(0.15f);
        Log("digs into the street");
    }

    void BeginTell()
    {
        EruptPoint = OpenGround(tunnelPos);
        // A ring of cracks splitting the street, and a rumble.
        for (int i = 0; i < 9; i++) AddCrack(EruptPoint + Quaternion.Euler(0f, i * 40f + Random.Range(-10f, 10f), 0f) * Vector3.forward * eruptRadius * Random.Range(0.3f, 0.9f), height * Random.Range(0.18f, 0.32f), true);
        SoundFX.Play(SoundFX.Clip.Drone, EruptPoint, 1f, 0.5f);
        Enter(Phase.Tell);
        Log("cracks spreading: it's about to surface");
    }

    void Erupt()
    {
        Eruptions++;
        Vector3 face = Flat(Target() - EruptPoint);
        rb.position = EruptPoint; body.transform.position = EruptPoint;
        if (face.sqrMagnitude > 0.01f) { rb.rotation = Quaternion.LookRotation(face.normalized); body.transform.rotation = rb.rotation; }
        body.slamWeight = 0f; body.crouchWeight = 0f;
        body.HealAllLimbs();
        SetVisible(true);
        SetSink(height * 0.95f);
        CrushAround(EruptPoint);
        SteamFX.Burst(EruptPoint + Vector3.up * 2f, height * 0.4f, 120, Dust);
        SoundFX.Play(SoundFX.Clip.BigImpact, EruptPoint, 1f, 0.6f);
        SoundFX.Play(SoundFX.Clip.Roar, EruptPoint + Vector3.up * height * 0.5f, 1f, 0.8f);
        CameraShake.Add(0.5f);
        Enter(Phase.Erupt);
        Log("ERUPTS");
    }

    /// <summary>Sinks the whole titan this far below the street (0 = standing on it).</summary>
    void SetSink(float depth)
    {
        Vector3 p = rb.position;
        float y = Ground(Flat(p)).y - depth;
        rb.position = new Vector3(p.x, y, p.z);
        body.transform.position = rb.position;
    }

    void SetVisible(bool on)
    {
        for (int i = 0; i < renderers.Count; i++) if (renderers[i] != null) renderers[i].enabled = on;
        for (int i = 0; i < colliders.Count; i++) if (colliders[i] != null) colliders[i].enabled = on && colliderWasOn[i];
        if (!on && player != null)
            foreach (var h in player.GetComponentsInChildren<GrappleHook>())
                if (h.IsAttached && h.AnchorObject != null && h.AnchorObject.IsChildOf(body.transform)) h.Release();
    }

    void AddCrack(Vector3 at, float length, bool ring)
    {
        var c = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(c.GetComponent<Collider>());
        c.name = "Crack";
        c.transform.position = at + Vector3.up * 0.06f;
        c.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
        c.transform.localScale = new Vector3(length * (ring ? 0.12f : 0.18f), 0.08f, length);
        c.GetComponent<MeshRenderer>().sharedMaterial = crackMat;
        c.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        cracks.Add(c);
        if (!ring) Destroy(c, 3f);
    }

    void ClearCracks()
    {
        foreach (var c in cracks) if (c != null) Destroy(c, 0.5f);
        cracks.Clear();
    }

    /// <summary>
    /// The nearest spot it can burst up through: open street, or a house it can smash.
    /// Never up through a tower, the wall or the cliff.
    /// </summary>
    static Vector3 OpenGround(Vector3 p)
    {
        for (float r = 0f; r <= 24f; r += 3f)
            for (int a = 0; a < (r == 0f ? 1 : 10); a++)
            {
                Vector3 q = ClampInside(p + Quaternion.Euler(0f, a * 36f, 0f) * Vector3.forward * r);
                if (!Physics.Raycast(new Vector3(q.x, 90f, q.z), Vector3.down, out RaycastHit top, 100f, ~(1 << 2), QueryTriggerInteraction.Ignore)) continue;
                bool open = top.point.y < 2f || top.collider.attachedRigidbody != null || top.collider.GetComponentInParent<Crushable>() != null;
                if (open) return Ground(q);
            }
        return Ground(p);
    }

    bool InFront(Vector3 rel) => Vector3.Dot(Flat(body.transform.forward).normalized, Flat(rel).normalized) > 0.2f;

    /// <summary>The street under a point (ignoring roofs, titans and the player).</summary>
    static Vector3 Ground(Vector3 p)
    {
        p = ClampInside(p);
        foreach (var h in Physics.RaycastAll(new Vector3(p.x, 3f, p.z), Vector3.down, 12f, ~(1 << 2), QueryTriggerInteraction.Ignore))
            if (h.collider.attachedRigidbody == null) return new Vector3(p.x, h.point.y, p.z);
        return new Vector3(p.x, 0f, p.z);
    }

    static Vector3 ClampInside(Vector3 p)
    {
        float R = (GreyboxCity.Radius > 0f ? GreyboxCity.Radius : 240f) - 25f;
        Vector3 f = Flat(p);
        if (f.magnitude > R) f = f.normalized * R;
        Vector3 cc = Flat(OuterWard.CliffCentre);
        Vector3 fromCliff = f - cc;
        float keep = OuterWard.CliffRadius + 10f;
        if (fromCliff.magnitude < keep) f = cc + (fromCliff.sqrMagnitude > 0.01f ? fromCliff.normalized : Vector3.forward) * keep;
        return new Vector3(f.x, p.y, f.z);
    }

    void CrushAround(Vector3 p)
    {
        int n = Physics.OverlapCapsuleNonAlloc(p + Vector3.up * height * 0.1f, p + Vector3.up * height * 0.5f, height * 0.25f, crushHits, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var c = crushHits[i].GetComponentInParent<Crushable>();
            if (c != null && !c.Crushed) c.Crush(p);
        }
    }

    // ------------------------------------------------------------------ nape

    string OnNapeHit(int grade, Vector3 direction)
    {
        if (CurrentPhase != Phase.Lodged) { Log("nape cut too soon"); return "IT'S TOO QUICK!  Wait till it's stuck in the street"; }
        NapeCuts++;
        Log($"nape cut {NapeCuts}/{napeCutsNeeded}");
        if (NapeCuts >= napeCutsNeeded) return null;
        rage = NapeCuts / (float)(napeCutsNeeded - 1);
        SteamFX.Burst(body.NapeTransform.position, height * 0.25f, 90);
        SoundFX.Play(SoundFX.Clip.Roar, body.Head.position, 1f, 0.9f);
        eruptionsLeft = 1;   // from now on it comes up twice in a row
        SetSink(0f);
        StartDig();
        return $"DEEP CUT  {NapeCuts}/{napeCutsNeeded}  It's going under again!";
    }

    void Victory() => Cutscene.Play(StoryBosses.BurrowerOutro(), body != null ? body.transform.position : Vector3.zero, () => md.CompleteScripted(true, ""));

    Vector3 Target() => player != null ? player.transform.position : body.transform.position;
    static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

    /// <summary>Auto-test hooks.</summary>
    public void TestDigNow() { StartDig(); }
    public void TestLodgeNow() { SetVisible(true); body.slamWeight = 0f; body.crouchWeight = 0f; SetSink(height * 0.25f); Enter(Phase.Lodged); body.NapeHardened = false; }

    // ------------------------------------------------------------------ HUD

    void OnGUI()
    {
        if (body == null || CurrentPhase == Phase.Intro || Cutscene.Playing) return;
        float w = Screen.width;
        float bw = Mathf.Min(560f, w - 80f), bx = (w - bw) * 0.5f, by = 22f;
        GUI.color = new Color(0f, 0f, 0f, 0.6f);
        GUI.DrawTexture(new Rect(bx - 4f, by - 4f, bw + 8f, 44f), Texture2D.whiteTexture);
        GUI.color = new Color(0.95f, 0.85f, 0.7f);
        GUI.Label(new Rect(bx, by - 2f, bw, 22f), BossName + "   ·   Primal Titan", new GUIStyle(GUI.skin.label) { fontSize = 15, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter });
        float seg = (bw - 8f) / napeCutsNeeded;
        for (int i = 0; i < napeCutsNeeded; i++)
        {
            GUI.color = i < NapeCuts ? new Color(0.25f, 0.25f, 0.25f, 0.9f) : new Color(0.75f, 0.2f, 0.18f, 0.95f);
            GUI.DrawTexture(new Rect(bx + i * (seg + 4f), by + 22f, seg, 12f), Texture2D.whiteTexture);
        }
        string tip = CurrentPhase == Phase.Tell ? "THE STREET'S CRACKING UNDER YOU: HOOK HIGH, NOW!"
                   : CurrentPhase == Phase.Tunnel ? "It's under the streets. Watch the dust: it's coming for you."
                   : CurrentPhase == Phase.Lodged ? "IT'S STUCK IN THE STREET: THE NAPE!"
                   : CurrentPhase == Phase.Erupt ? "ERUPTION!"
                   : "Stay off the streets. When the cracks spread, get up high.";
        GUI.color = CurrentPhase == Phase.Crawl ? Color.white : new Color(1f, 0.8f, 0.3f);
        GUI.Label(new Rect(0f, by + 40f, w, 24f), tip, new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false, clipping = TextClipping.Overflow });
        GUI.color = Color.white;
    }
}
