using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// M5, the fifth Primal Titan boss: THE GLASS (brief: "Lean, translucent crystal skin. Extreme speed,
/// but brittle. Weakness: one clean cut shatters a limb").
/// Pattern:
///  - PROWL: it circles you at a sprint, too fast to strike: a lock-on at it gets dodged in a blur.
///  - GLINT (the tell): it drops into a sprinter's crouch and light glints all along its crystal.
///  - DASH: a straight-line charge through everything in its path. Get out of the line, or above it.
///  - SKID: it overshoots and skids, off balance for a couple of seconds. That's the opening:
///    one cut to a leg shatters it and it crashes down, nape open. (An arm just makes it flinch.)
///  - Three nape cuts. It regrows the crystal each time, and gets quicker.
/// Added and started by MissionDirector.
/// </summary>
public class GlassBoss : MonoBehaviour
{
    public const string MissionName = "Primal Titan: The Glass";
    public const string BossName = "THE GLASS";

    public enum Phase { Intro, Prowl, Glint, Dash, Skid, Fallen, Flinch, Volley, Dead }

    [Header("Fight tuning")]
    public float height = 15f;
    public int napeCutsNeeded = 3;
    public float prowlTime = 3.6f;
    public float glintTime = 1f;
    public float dashSpeed = 58f;
    public float skidTime = 2.6f;
    public float fallenTime = 6.5f;
    public float dashDamage = 38f;
    public float prowlRadius = 38f;

    public Phase CurrentPhase { get; private set; } = Phase.Intro;
    public int NapeCuts { get; private set; }
    public int Dashes { get; private set; }
    public int DashHits { get; private set; }
    public int Dodges { get; private set; }
    public int Shatters { get; private set; }
    public int Volleys { get; private set; }
    public int ShardHits { get; private set; }
    public float shardDamage = 16f;
    public TitanBody Body => body;
    /// <summary>The line of the coming (or current) dash, start and end, for the HUD and the bot.</summary>
    public Vector3 DashFrom { get; private set; }
    public Vector3 DashTo { get; private set; }

    MissionDirector md;
    PlayerController player;
    PlayerHealth health;
    NapeStrike strike;
    TitanBody body;
    Rigidbody rb;
    float timer, rage, crushTimer, fxTimer, dodgeCooldown, orbitSign = 1f, groundY, campTimer, volleyCooldown = 4f;
    bool volleyThrown;
    readonly List<(Transform t, Vector3 v, float life)> flying = new List<(Transform, Vector3, float)>();
    bool hitThisDash;
    string lastLog = "";
    readonly List<Transform> shards = new List<Transform>();
    Material crystal;
    static readonly Collider[] crushHits = new Collider[64];
    static readonly Color CrystalTint = new Color(0.72f, 0.9f, 0.98f);
    static readonly Color GlintTint = new Color(0.9f, 0.98f, 1f);

    public void Begin(MissionDirector director, PlayerController p)
    {
        height = Mathf.Min(height * TitanBody.SizeScale, TitanBody.MaxHeight);   // the realistic pass: titans twice as big
        prowlRadius *= TitanBody.SizeScale;
        md = director;
        player = p;
        health = p != null ? p.GetComponent<PlayerHealth>() : null;
        strike = p != null ? p.GetComponent<NapeStrike>() : null;
        Vector3 spawn = new Vector3(0f, 0f, 30f);   // the market square: room to run
        if (p != null) p.SetSpawn(new Vector3(0f, 1f, -45f));
        var cam = FindAnyObjectByType<PlayerCamera>();
        if (cam != null) cam.SetYaw(0f, 6f);
        body = SpawnGlass(spawn);
        rb = body.GetComponent<Rigidbody>();
        groundY = spawn.y;
        body.NapeHitHandler = OnNapeHit;
        body.NapeHardened = true;
        body.PartCut += OnPartCut;
        body.Died += _ => { CurrentPhase = Phase.Dead; Log("defeated"); Shatter(body.Chest != null ? body.Chest.position : body.transform.position, 40); Invoke(nameof(Victory), body.fallDuration + 1.5f); };
        md.TrackerText = "";
        Cutscene.Play(StoryBosses.GlassIntro(), spawn + Vector3.up * height * 0.7f, () => { Enter(Phase.Prowl); Log("fight starts"); });
    }

    TitanBody SpawnGlass(Vector3 pos)
    {
        var go = new GameObject("Primal_TheGlass");
        go.SetActive(false);
        go.transform.position = pos;
        go.transform.rotation = Quaternion.LookRotation(Vector3.back);
        TitanTraits t = TitanTraits.Random(TitanType.Wanderer, 5521);
        t.height = height;
        t.build = Build.Lanky;
        t.width = 0.78f; t.belly = 0.8f; t.limbThickness = 0.75f; t.legLength = 1.2f;
        t.hunch = 0.4f;
        t.hair = HairStyle.Bald;
        t.marks = SkinMarks.None;
        t.skin = CrystalTint;
        t.archetype = Archetype.Blank;
        t.quirk = Quirk.HeadTilt;
        var b = go.AddComponent<TitanBody>();
        b.modelName = "PrimalGlass";   // its lifelike body
        b.traits = t;
        b.height = height;
        b.randomiseLook = false;
        b.testWalkInCircle = false;
        b.respawnAfterDeath = false;
        b.ExternalDrive = true;
        b.legRegenTime = 999f;   // the fight regrows its crystal, not the timer
        b.armRegenTime = 4f;
        go.SetActive(true);
        AddCrystals(b);
        return b;
    }

    /// <summary>Crystal facets jutting from its shoulders, spine, forearms and crown.</summary>
    void AddCrystals(TitanBody b)
    {
        Shader shader = Shader.Find("TitanGame/Toon");
        crystal = new Material(shader != null ? shader : Shader.Find("Universal Render Pipeline/Lit")) { name = "Crystal" };
        if (crystal.HasProperty("_BaseColor")) crystal.SetColor("_BaseColor", new Color(0.55f, 0.85f, 1f));
        if (crystal.HasProperty("_EmissionColor")) crystal.SetColor("_EmissionColor", new Color(0.35f, 0.6f, 0.85f));
        var rnd = new System.Random(5521);
        void Facets(Transform parent, int count, Vector3 centre, Vector3 spread, float len)
        {
            if (parent == null) return;
            for (int i = 0; i < count; i++)
            {
                var s = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(s.GetComponent<Collider>());
                s.name = "Facet";
                s.transform.SetParent(parent, false);
                Vector3 o = new Vector3((float)(rnd.NextDouble() * 2 - 1) * spread.x, (float)(rnd.NextDouble() * 2 - 1) * spread.y, (float)(rnd.NextDouble() * 2 - 1) * spread.z);
                s.transform.localPosition = centre + o;
                // Point each spike outwards from the body (and a little up), like crystal growing out of it.
                Vector3 core = b.Chest != null ? b.Chest.position : b.transform.position + Vector3.up * height * 0.6f;
                Vector3 outward = (s.transform.position - core).normalized;
                Vector3 dir = Vector3.Slerp(outward, Vector3.up, 0.35f);
                dir = Quaternion.Euler((float)rnd.NextDouble() * 30f - 15f, 0f, (float)rnd.NextDouble() * 30f - 15f) * dir;
                s.transform.rotation = Quaternion.FromToRotation(Vector3.up, dir) * Quaternion.Euler(0f, (float)rnd.NextDouble() * 90f, 0f);
                float l = len * (0.6f + (float)rnd.NextDouble() * 0.8f);
                s.transform.localScale = new Vector3(l * 0.22f, l, l * 0.22f);
                s.GetComponent<MeshRenderer>().sharedMaterial = crystal;
                shards.Add(s.transform);
            }
        }
        Facets(b.ShoulderLeft, 4, new Vector3(0f, 0.07f, -0.02f), new Vector3(0.03f, 0.02f, 0.03f), 0.16f);
        Facets(b.ShoulderRight, 4, new Vector3(0f, 0.07f, -0.02f), new Vector3(0.03f, 0.02f, 0.03f), 0.16f);
        Facets(b.Chest, 7, new Vector3(0f, 0.05f, -0.12f), new Vector3(0.06f, 0.08f, 0.01f), 0.17f);   // a ridge of spikes down its back
        Facets(b.ElbowLeft, 3, new Vector3(0f, -0.09f, -0.04f), new Vector3(0.02f, 0.06f, 0.01f), 0.11f);
        Facets(b.ElbowRight, 3, new Vector3(0f, -0.09f, -0.04f), new Vector3(0.02f, 0.06f, 0.01f), 0.11f);
        Facets(b.Head, 5, new Vector3(0f, 0.13f, -0.02f), new Vector3(0.05f, 0.01f, 0.04f), 0.12f);    // a crown of spikes
    }

    void Log(string s) { if (s == lastLog) return; lastLog = s; Debug.Log($"[Glass] {s}"); }
    void Enter(Phase p) { CurrentPhase = p; timer = 0f; }

    // ------------------------------------------------------------------ the pattern

    void Update()
    {
        if (body == null) return;
        body.NapeHardened = CurrentPhase != Phase.Fallen && CurrentPhase != Phase.Dead;
        if (CurrentPhase == Phase.Intro || CurrentPhase == Phase.Dead || Cutscene.Playing) return;
        float dt = Time.deltaTime;
        timer += dt;
        fxTimer -= dt;
        dodgeCooldown -= dt;
        Vector3 me = Target();

        // Too fast to catch on its feet: a lock-on strike at it while it prowls gets dodged.
        if (strike != null && strike.IsStriking && strike.LockedTitan == body && dodgeCooldown <= 0f && (CurrentPhase == Phase.Prowl || CurrentPhase == Phase.Glint))
        {
            dodgeCooldown = 1.2f;
            Dodges++;
            strike.Deflect("TOO FAST!  Wait for it to skid");
            Vector3 side = body.transform.right * (Random.value < 0.5f ? -1f : 1f);
            Vector3 to = Flat(body.transform.position + side * 14f);
            to.y = groundY;
            rb.position = to; body.transform.position = to;
            Glints(6);
            SoundFX.Play(SoundFX.Clip.Whoosh, body.transform.position + Vector3.up * height * 0.5f, 1f, 1.4f);
            Log("dodges the lock-on in a blur");
        }

        switch (CurrentPhase)
        {
            case Phase.Prowl:
            {
                body.CurrentSpeed = 7f;
                body.crouchWeight = Mathf.MoveTowards(body.crouchWeight, 0f, dt * 2f);
                Crush(dt);
                if (fxTimer <= 0f) { fxTimer = 0.4f; Glints(1); }
                // Camping up out of reach? It throws crystal at you.
                volleyCooldown -= dt;
                bool camping = player != null && me.y - groundY > height + 2f && player.Body.linearVelocity.magnitude < 5f;
                campTimer = camping ? campTimer + dt : Mathf.Max(0f, campTimer - dt * 2f);
                if (campTimer > 3f && volleyCooldown <= 0f) { campTimer = 0f; Enter(Phase.Volley); volleyThrown = false; Log("winds up a shard volley at the camper"); break; }
                if (timer >= prowlTime * Mathf.Lerp(1f, 0.6f, rage)) { BeginGlint(); }
                break;
            }
            case Phase.Volley:
            {
                // Tell: an arm drawn back, crystal glinting in its fist. Then it hurls a fan of shards.
                body.CurrentSpeed = 0f;
                float k = Mathf.Clamp01(timer / 0.9f);
                body.armWeight[1] = 1f;
                body.shoulderPose[1] = Quaternion.FromToRotation(Vector3.down, k < 1f ? new Vector3(0.3f, 0.8f, -0.5f).normalized : new Vector3(0.1f, 0.2f, 1f).normalized);
                if (fxTimer <= 0f && body.ElbowRight != null) { fxTimer = 0.07f; SteamFX.Burst(body.ElbowRight.position, height * 0.03f, 3, GlintTint); }
                if (k >= 1f && !volleyThrown) { volleyThrown = true; ThrowVolley(); }
                if (timer >= 1.4f) { body.armWeight[1] = 0f; volleyCooldown = 6f; Enter(Phase.Prowl); }
                break;
            }
            case Phase.Glint:
            {
                body.CurrentSpeed = 0f;
                float k = Mathf.Clamp01(timer / (glintTime * Mathf.Lerp(1f, 0.75f, rage)));
                body.crouchWeight = 0.5f * k;   // a sprinter's crouch
                for (int i = 0; i < 2; i++) { body.armWeight[i] = k; body.shoulderPose[i] = Quaternion.FromToRotation(Vector3.down, new Vector3(i == 0 ? -0.2f : 0.2f, -0.6f, -0.8f).normalized); }
                // Keep aiming at you through the crouch, with a little lead.
                DashFrom = Flat(body.transform.position);
                Vector3 lead = player != null ? Flat(player.Body.linearVelocity) * 0.35f : Vector3.zero;
                Vector3 aim = Flat(me) + lead - DashFrom;
                if (aim.sqrMagnitude < 1f) aim = Flat(body.transform.forward);
                DashTo = DashFrom + aim.normalized * (aim.magnitude + 24f);
                DashTo = ClampInside(DashTo);
                if (fxTimer <= 0f) { fxTimer = 0.08f; Glints(2); }
                if (k >= 1f) BeginDash();
                break;
            }
            case Phase.Dash:
            {
                Crush(dt, 0.06f);
                // Anyone in its path (within its body's reach of the line) is smashed aside.
                if (!hitThisDash && health != null && !health.IsDead)
                {
                    Vector3 p = player.transform.position;
                    Vector3 c = body.transform.position;
                    Vector3 rel = p - c;
                    dashMin = Mathf.Min(dashMin, Flat(rel).sqrMagnitude);
                    if (Flat(rel).magnitude < height * 0.32f && rel.y < height * 0.95f && rel.y > -2f)
                    {
                        hitThisDash = true;
                        DashHits++;
                        Vector3 push = Flat(rel).normalized * 1.2f + Flat(body.transform.forward) * 1.5f + Vector3.up * 0.7f;
                        health.TakeHit(dashDamage, push.normalized * 30f, "Run down by the Glass.");
                        CameraShake.Add(0.5f);
                        Log("dash hits the player");
                    }
                }
                break;
            }
            case Phase.Skid:
            {
                body.CurrentSpeed = 0f;
                body.crouchWeight = Mathf.MoveTowards(body.crouchWeight, 0.25f, dt * 2f);
                for (int i = 0; i < 2; i++) { body.armWeight[i] = 0.8f; body.shoulderPose[i] = Quaternion.FromToRotation(Vector3.down, new Vector3(i == 0 ? -1f : 1f, -0.3f, 0.1f).normalized); }   // arms out, off balance
                if (fxTimer <= 0f) { fxTimer = 0.1f; SteamFX.Burst(body.transform.position + Random.insideUnitSphere * 2f, height * 0.12f, 6, new Color(0.75f, 0.65f, 0.5f)); }   // dust
                if (timer >= skidTime * Mathf.Lerp(1f, 0.75f, rage)) { Recover(); Enter(Phase.Prowl); Log("back on its feet"); }
                break;
            }
            case Phase.Flinch:
                body.CurrentSpeed = 0f;
                if (timer >= 1f) { Enter(Phase.Prowl); Log("recovers from the flinch"); }
                break;
            case Phase.Fallen:
                body.CurrentSpeed = 0f;
                body.crouchWeight = Mathf.MoveTowards(body.crouchWeight, 0.8f, dt * 3f);
                body.slamWeight = Mathf.MoveTowards(body.slamWeight, 0.6f, dt * 2f);
                if (timer >= fallenTime * Mathf.Lerp(1f, 0.8f, rage)) { Regrow(); Enter(Phase.Prowl); Log("regrows its leg"); }
                break;
        }
    }

    void LateUpdate()
    {
        // Shards in flight.
        float dt = Time.deltaTime;
        for (int i = flying.Count - 1; i >= 0; i--)
        {
            var f = flying[i];
            if (f.t == null) { flying.RemoveAt(i); continue; }
            Vector3 from = f.t.position, to = from + f.v * dt;
            f.t.position = to;
            f.t.rotation = Quaternion.LookRotation(f.v) * Quaternion.Euler(90f, 0f, 0f);
            f.life -= dt;
            bool done = f.life <= 0f;
            if (!done && health != null && !health.IsDead && player != null)
            {
                Vector3 p = player.transform.position + Vector3.up * 1f;
                Vector3 on = ClosestOnSeg(from, to, p);
                float hitR = 1.6f * Mathf.Max(1f, height / 15f);   // bigger titan, bigger shards
                if ((on - p).sqrMagnitude < hitR * hitR)
                {
                    ShardHits++;
                    health.TakeHit(shardDamage, f.v.normalized * 12f, "Cut to pieces by the Glass's shards.");
                    SoundFX.Play(SoundFX.Clip.Clank, p, 1f, 1.9f);
                    Log("a shard hits the player");
                    done = true;
                }
            }
            if (!done && Physics.Linecast(from, to, out RaycastHit hit, ~(1 << 2), QueryTriggerInteraction.Ignore) && hit.collider.attachedRigidbody == null)
            {
                SteamFX.Burst(hit.point, height * 0.04f, 8, GlintTint);
                done = true;
            }
            if (done) { Destroy(f.t.gameObject); flying.RemoveAt(i); }
            else flying[i] = f;
        }
    }

    static Vector3 ClosestOnSeg(Vector3 a, Vector3 b, Vector3 p)
    {
        Vector3 ab = b - a;
        float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 0.0001f));
        return a + ab * t;
    }

    /// <summary>Five crystal shards in a tight fan at where you're going to be.</summary>
    void ThrowVolley()
    {
        Volleys++;
        Vector3 hand = body.ElbowRight != null ? body.ElbowRight.position : body.transform.position + Vector3.up * height * 0.8f;
        Vector3 target = player.transform.position + Vector3.up * 1f + player.Body.linearVelocity * 0.5f;
        Vector3 aim = (target - hand).normalized;
        Vector3 right = Vector3.Cross(Vector3.up, aim).normalized;
        SoundFX.Play(SoundFX.Clip.Whoosh, hand, 1f, 1.5f);
        for (int i = -2; i <= 2; i++)
        {
            var s = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(s.GetComponent<Collider>());
            s.name = "ThrownShard";
            s.layer = 2;
            s.transform.position = hand;
            s.transform.localScale = new Vector3(0.35f, 1.6f, 0.35f) * height / 15f;
            s.GetComponent<MeshRenderer>().sharedMaterial = crystal;
            Vector3 dir = (aim + right * i * 0.06f + Vector3.up * Random.Range(-0.02f, 0.03f)).normalized;
            flying.Add((s.transform, dir * 70f, 3f));
        }
        Log("hurls a shard volley");
    }

    void FixedUpdate()
    {
        if (body == null || rb == null || body.IsDead || CurrentPhase == Phase.Intro || Cutscene.Playing) return;
        float dt = Time.fixedDeltaTime;
        Vector3 me = Target();
        switch (CurrentPhase)
        {
            case Phase.Prowl:
            {
                // Circle at the prowl radius: run round you, closing or opening the gap as it goes.
                Vector3 c = Flat(rb.position), toMe = Flat(me) - c;
                float d = toMe.magnitude;
                if (d < 0.1f) break;
                Vector3 tangent = Vector3.Cross(Vector3.up, toMe / d) * orbitSign;
                Vector3 radial = toMe / d * Mathf.Clamp((d - prowlRadius) / 10f, -1f, 1f);
                Vector3 dir = (tangent + radial).normalized;
                Vector3 next = c + dir * 15f * Mathf.Lerp(1f, 1.3f, rage) * dt;
                next = ClampInside(next);
                next.y = groundY;
                rb.MovePosition(next);
                rb.MoveRotation(Quaternion.RotateTowards(rb.rotation, Quaternion.LookRotation(dir), 360f * dt));
                break;
            }
            case Phase.Glint:
            {
                Vector3 f = DashTo - DashFrom;
                if (f.sqrMagnitude > 0.1f) rb.MoveRotation(Quaternion.RotateTowards(rb.rotation, Quaternion.LookRotation(f.normalized), 240f * dt));
                break;
            }
            case Phase.Dash:
            {
                Vector3 c = Flat(rb.position);
                Vector3 left = DashTo - c;
                float step = dashSpeed * Mathf.Lerp(1f, 1.2f, rage) * dt;
                if (left.magnitude <= step) { rb.MovePosition(new Vector3(DashTo.x, groundY, DashTo.z)); EndDash(); break; }
                Vector3 next = c + left.normalized * step;
                rb.MovePosition(new Vector3(next.x, groundY, next.z));
                body.CurrentSpeed = 12f;   // legs going flat out
                break;
            }
            case Phase.Skid:
            {
                // Carried on by its own speed for a moment.
                float k = Mathf.Clamp01(1f - timer / 0.6f);
                if (k > 0f) rb.MovePosition(ClampInside(rb.position + Flat(body.transform.forward) * 18f * k * dt) + Vector3.up * (groundY - rb.position.y));
                break;
            }
        }
    }

    void BeginGlint()
    {
        Enter(Phase.Glint);
        orbitSign = Random.value < 0.5f ? -1f : 1f;
        SoundFX.Play(SoundFX.Clip.Chime, body.transform.position + Vector3.up * height * 0.6f, 1f, 1.6f, false);
        Log("glints: about to dash");
    }

    void BeginDash()
    {
        Enter(Phase.Dash);
        Dashes++;
        hitThisDash = false;
        for (int i = 0; i < 2; i++) body.armWeight[i] = 0f;
        body.crouchWeight = 0.2f;
        SoundFX.Play(SoundFX.Clip.Whoosh, body.transform.position + Vector3.up * height * 0.5f, 1f, 0.7f);
        CameraShake.Add(0.15f);
        dashMin = 1e9f;
        Log($"DASH ({Vector3.Distance(DashFrom, DashTo):0} m) from {DashFrom} to {DashTo}, player at {(player != null ? player.transform.position : Vector3.zero)}");
    }

    float dashMin = 1e9f;
    void EndDash()
    {
        Enter(Phase.Skid);
        SoundFX.Play(SoundFX.Clip.BigImpact, body.transform.position, 0.8f, 1.3f);
        Log($"skids: off balance, legs open (closest pass {Mathf.Sqrt(dashMin):0.0} m, reach {height * 0.32f:0.0} m, player at {(player != null ? player.transform.position : Vector3.zero)})");
    }

    void Recover()
    {
        body.crouchWeight = 0f;
        for (int i = 0; i < 2; i++) body.armWeight[i] = 0f;
    }

    void Regrow()
    {
        body.HealAllLimbs();
        body.slamWeight = 0f;
        body.crouchWeight = 0f;
        Glints(16);
        SoundFX.Play(SoundFX.Clip.Chime, body.transform.position + Vector3.up * height * 0.3f, 1f, 1.1f, false);
    }

    void OnPartCut(TitanBody b, TitanPart.PartType type, Vector3 at)
    {
        if (CurrentPhase == Phase.Dead || CurrentPhase == Phase.Intro) return;
        Shatters++;
        Shatter(at, 24);
        if (type == TitanPart.PartType.LegLeft || type == TitanPart.PartType.LegRight)
        {
            // Brittle: one cut and the whole leg goes. It crashes down, nape open.
            Enter(Phase.Fallen);
            body.NapeHardened = false;
            CameraShake.Add(0.4f);
            SoundFX.Play(SoundFX.Clip.BigImpact, body.transform.position, 1f, 0.8f);
            Log($"{type} shattered: it crashes down, nape open");
        }
        else if (type == TitanPart.PartType.ArmLeft || type == TitanPart.PartType.ArmRight)
        {
            if (CurrentPhase != Phase.Fallen) Enter(Phase.Flinch);
            Log($"{type} shattered: it flinches");
        }
    }

    /// <summary>A spray of crystal shards (they tumble, glint and vanish).</summary>
    void Shatter(Vector3 at, int count)
    {
        SoundFX.Play(SoundFX.Clip.Clank, at, 1f, 1.8f);
        SoundFX.Play(SoundFX.Clip.Chime, at, 1f, 2f);
        SteamFX.Burst(at, height * 0.1f, 30, GlintTint);
        for (int i = 0; i < count; i++)
        {
            var s = GameObject.CreatePrimitive(PrimitiveType.Cube);
            s.name = "Shard";
            s.layer = 2;   // never hooked, never blocks the camera
            s.transform.position = at + Random.insideUnitSphere * height * 0.05f;
            s.transform.rotation = Random.rotation;
            float l = Random.Range(0.3f, 0.9f) * height / 15f;
            s.transform.localScale = new Vector3(l * 0.25f, l, l * 0.25f);
            s.GetComponent<MeshRenderer>().sharedMaterial = crystal;
            var shardBody = s.AddComponent<Rigidbody>();
            shardBody.mass = 5f;
            shardBody.linearVelocity = Random.insideUnitSphere * 12f + Vector3.up * 6f;
            shardBody.angularVelocity = Random.insideUnitSphere * 10f;
            Destroy(s, Random.Range(2.5f, 4f));
        }
    }

    void Glints(int n)
    {
        for (int i = 0; i < n && shards.Count > 0; i++)
        {
            var s = shards[Random.Range(0, shards.Count)];
            if (s != null) SteamFX.Burst(s.position, height * 0.03f, 3, GlintTint);
        }
    }

    void Crush(float dt, float every = 0.25f)
    {
        crushTimer -= dt;
        if (crushTimer > 0f) return;
        crushTimer = every;
        Vector3 p = body.transform.position;
        int n = Physics.OverlapCapsuleNonAlloc(p + Vector3.up * height * 0.1f, p + Vector3.up * height * 0.55f, height * 0.22f, crushHits, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var c = crushHits[i].GetComponentInParent<Crushable>();
            if (c != null && !c.Crushed) c.Crush(p);
        }
    }

    /// <summary>Keeps it inside the walls and off the central cliff.</summary>
    static Vector3 ClampInside(Vector3 p)
    {
        float R = (GreyboxCity.Radius > 0f ? GreyboxCity.Radius : 240f) - 30f;
        Vector3 f = Flat(p);
        if (f.magnitude > R) f = f.normalized * R;
        Vector3 cc = Flat(OuterWard.CliffCentre);
        Vector3 fromCliff = f - cc;
        float keep = OuterWard.CliffRadius + 14f;
        if (fromCliff.magnitude < keep) f = cc + (fromCliff.sqrMagnitude > 0.01f ? fromCliff.normalized : Vector3.forward) * keep;
        return new Vector3(f.x, p.y, f.z);
    }

    // ------------------------------------------------------------------ nape

    string OnNapeHit(int grade, Vector3 direction)
    {
        if (CurrentPhase != Phase.Fallen) { Log("nape cut glances off crystal"); return "IT'S TOO QUICK!  Shatter a leg first"; }
        NapeCuts++;
        Log($"nape cut {NapeCuts}/{napeCutsNeeded}");
        if (NapeCuts >= napeCutsNeeded) return null;
        rage = NapeCuts / (float)(napeCutsNeeded - 1);
        Shatter(body.NapeTransform.position, 16);
        SoundFX.Play(SoundFX.Clip.Roar, body.Head.position, 1f, 1.2f);
        Regrow();
        Enter(Phase.Prowl);
        return $"DEEP CUT  {NapeCuts}/{napeCutsNeeded}  The crystal's growing back!";
    }

    void Victory() => Cutscene.Play(StoryBosses.GlassOutro(), body != null ? body.transform.position : Vector3.zero, () => md.CompleteScripted(true, ""));

    Vector3 Target() => player != null ? player.transform.position : body.transform.position;
    static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

    /// <summary>Auto-test hooks.</summary>
    public void TestDashNow() { Recover(); body.slamWeight = 0f; BeginGlint(); timer = 99f; }
    public void TestSkidNow() { Enter(Phase.Skid); }

    // ------------------------------------------------------------------ HUD

    void OnGUI()
    {
        if (body == null || CurrentPhase == Phase.Intro || Cutscene.Playing) return;
        float w = Screen.width;
        float bw = Mathf.Min(560f, w - 80f), bx = (w - bw) * 0.5f, by = 22f;
        GUI.color = new Color(0f, 0f, 0f, 0.6f);
        GUI.DrawTexture(new Rect(bx - 4f, by - 4f, bw + 8f, 44f), Texture2D.whiteTexture);
        GUI.color = new Color(0.8f, 0.95f, 1f);
        GUI.Label(new Rect(bx, by - 2f, bw, 22f), BossName + "   ·   Primal Titan", new GUIStyle(GUI.skin.label) { fontSize = 15, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter });
        float seg = (bw - 8f) / napeCutsNeeded;
        for (int i = 0; i < napeCutsNeeded; i++)
        {
            GUI.color = i < NapeCuts ? new Color(0.25f, 0.25f, 0.25f, 0.9f) : new Color(0.75f, 0.2f, 0.18f, 0.95f);
            GUI.DrawTexture(new Rect(bx + i * (seg + 4f), by + 22f, seg, 12f), Texture2D.whiteTexture);
        }
        string tip = CurrentPhase == Phase.Volley ? "SHARDS INCOMING: MOVE!"
                   : CurrentPhase == Phase.Glint ? "IT'S GLINTING: GET OUT OF ITS LINE, OR ABOVE IT!"
                   : CurrentPhase == Phase.Dash ? "DASH!"
                   : CurrentPhase == Phase.Skid ? "IT'S SKIDDING: CUT A LEG, ONE CUT SHATTERS IT!"
                   : CurrentPhase == Phase.Fallen ? "IT'S DOWN: THE NAPE!"
                   : "Too fast to catch on its feet. Wait for the glint, dodge, then strike.";
        GUI.color = CurrentPhase == Phase.Prowl ? Color.white : new Color(1f, 0.8f, 0.3f);
        GUI.Label(new Rect(0f, by + 40f, w, 24f), tip, new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false, clipping = TextClipping.Overflow });
        GUI.color = Color.white;
    }
}
