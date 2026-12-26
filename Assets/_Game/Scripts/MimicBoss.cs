using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// M5, the eighth Primal Titan boss: THE MIMIC (brief: "Featureless, mirror-smooth face, shifting
/// proportions. Copies the last Primal power used near it, at half strength. Weakness: its copy fades
/// after 20 s; strike while it changes over").
/// Pattern:
///  - COPYING: for 20 seconds it fights with a borrowed power, at half strength: the Tide's slam,
///    the Lantern's flare, the Glass's dash or the Hollow's smoke. Read each one as you learned to.
///  - CHANGEOVER: when the copy fades its body bulges and shifts as it reaches for the next one.
///    For those few seconds its nape is open.
///  - Three nape cuts. Each one makes it change faster, and its copies hit a little harder.
/// Added and started by MissionDirector.
/// </summary>
public class MimicBoss : MonoBehaviour
{
    public const string MissionName = "Primal Titan: The Mimic";
    public const string BossName = "THE MIMIC";

    public enum Phase { Intro, Changeover, Copying, Dead }
    public enum Copy { None, Tide, Lantern, Glass, Hollow }
    public enum Move { Idle, Windup, Active, Recover }

    [Header("Fight tuning")]
    public float height = 15f;
    public int napeCutsNeeded = 3;
    public float copyTime = 20f;
    public float changeoverTime = 3.6f;
    [Tooltip("Half strength: every copied power's damage and reach is scaled by this")]
    public float strength = 0.5f;

    public Phase CurrentPhase { get; private set; } = Phase.Intro;
    public Copy CurrentCopy { get; private set; } = Copy.None;
    public Move CurrentMove { get; private set; } = Move.Idle;
    public float CopyTimeLeft { get; private set; }
    public int NapeCuts { get; private set; }
    public int Changeovers { get; private set; }
    public int CopiesUsed { get; private set; }
    public int MovesDone { get; private set; }
    public int PlayerHits { get; private set; }
    public TitanBody Body => body;
    public Vector3 DashFrom { get; private set; }
    public Vector3 DashTo { get; private set; }
    public Vector3 BlinkPoint { get; private set; }
    public Vector3 CorePosition => body != null && body.Chest != null ? body.Chest.position : transform.position;
    public float SafeHeight => height * 0.45f;   // a half-strength shockwave doesn't reach far up

    MissionDirector md;
    PlayerController player;
    PlayerHealth health;
    TitanBody body;
    Rigidbody rb;
    float timer, moveTimer, cooldown, rage, groundY, flash, fxTimer, ringRadius;
    bool hitDone, lashDone;
    int copyIndex;
    string lastLog = "";
    readonly List<Renderer> renderers = new List<Renderer>();
    readonly List<Collider> colliders = new List<Collider>();
    readonly List<bool> colliderWasOn = new List<bool>();
    Transform mirror;
    Light glow;
    static readonly Collider[] crushHits = new Collider[64];
    static readonly Copy[] Rotation = { Copy.Tide, Copy.Lantern, Copy.Glass, Copy.Hollow };
    static readonly Color Silver = new Color(0.8f, 0.82f, 0.86f);
    static readonly Color SmokeTint = new Color(0.22f, 0.21f, 0.24f);

    public void Begin(MissionDirector director, PlayerController p)
    {
        height = Mathf.Min(height * TitanBody.SizeScale, TitanBody.MaxHeight);   // the realistic pass: titans twice as big
        md = director;
        player = p;
        health = p != null ? p.GetComponent<PlayerHealth>() : null;
        Vector3 spawn = new Vector3(55f, 0f, -40f);
        if (p != null) p.SetSpawn(new Vector3(10f, 1f, -110f));
        var cam = FindAnyObjectByType<PlayerCamera>();
        if (cam != null) cam.SetYaw(30f, 6f);
        body = SpawnMimic(spawn);
        rb = body.GetComponent<Rigidbody>();
        groundY = spawn.y;
        body.NapeHitHandler = OnNapeHit;
        body.NapeHardened = true;
        body.Died += _ => { CurrentPhase = Phase.Dead; SetShape(Vector3.one); Log("defeated"); Invoke(nameof(Victory), body.fallDuration + 1.5f); };
        md.TrackerText = "";
        CrushAround(spawn);
        Cutscene.Play(StoryBosses.MimicIntro(), spawn + Vector3.up * height * 0.7f, () => { StartCopy(); Log("fight starts"); });
    }

    TitanBody SpawnMimic(Vector3 pos)
    {
        var go = new GameObject("Primal_TheMimic");
        go.SetActive(false);
        go.transform.position = pos;
        go.transform.rotation = Quaternion.LookRotation(Vector3.back);
        TitanTraits t = TitanTraits.Random(TitanType.Wanderer, 8801);
        t.height = height;
        t.build = Build.Lanky;
        t.width = 0.95f; t.belly = 0.85f;
        t.hair = HairStyle.Bald;
        t.marks = SkinMarks.None;
        t.skin = Silver;
        t.archetype = Archetype.Blank;
        t.quirk = Quirk.HeadTilt;
        var b = go.AddComponent<TitanBody>();
        b.modelName = "PrimalMimic";   // its lifelike body
        b.traits = t;
        b.height = height;
        b.randomiseLook = false;
        b.testWalkInCircle = false;
        b.respawnAfterDeath = false;
        b.ExternalDrive = true;
        go.SetActive(true);
        MakeFaceless(b);
        renderers.AddRange(go.GetComponentsInChildren<Renderer>(true));
        foreach (var c in go.GetComponentsInChildren<Collider>(true)) { colliders.Add(c); colliderWasOn.Add(c.enabled); }
        if (b.Chest != null)
        {
            var lg = new GameObject("MimicGlow");
            lg.transform.SetParent(b.Chest, false);
            glow = lg.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.range = height * 2f;
            glow.intensity = 0f;
            glow.shadows = LightShadows.None;
        }
        return b;
    }

    /// <summary>No face at all: the eyes are hidden under a smooth mirror oval.</summary>
    void MakeFaceless(TitanBody b)
    {
        foreach (var part in b.GetComponentsInChildren<TitanPart>())
        {
            if (part.type != TitanPart.PartType.EyeLeft && part.type != TitanPart.PartType.EyeRight) continue;
            foreach (var r in part.GetComponentsInChildren<Renderer>()) r.enabled = false;
            var col = part.GetComponent<Collider>();
            if (col != null) col.enabled = false;
        }
        if (b.Head == null) return;
        Shader shader = Shader.Find("TitanGame/Toon");
        var mat = new Material(shader != null ? shader : Shader.Find("Universal Render Pipeline/Lit")) { name = "Mirror" };
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", new Color(0.92f, 0.95f, 1f));
        if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", new Color(0.35f, 0.38f, 0.45f));
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.95f);
        var face = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Destroy(face.GetComponent<Collider>());
        face.name = "MirrorFace";
        face.transform.SetParent(b.Head, false);
        face.transform.localPosition = new Vector3(0f, 0.005f, 0.055f);
        face.transform.localScale = new Vector3(0.16f, 0.19f, 0.09f);
        face.GetComponent<MeshRenderer>().sharedMaterial = mat;
        mirror = face.transform;
    }

    void Log(string s) { if (s == lastLog) return; lastLog = s; Debug.Log($"[Mimic] {s}"); }

    // ------------------------------------------------------------------ the pattern

    void Update()
    {
        flash = Mathf.MoveTowards(flash, 0f, Time.unscaledDeltaTime / 1.2f);
        if (body == null) return;
        body.NapeHardened = CurrentPhase != Phase.Changeover && CurrentPhase != Phase.Dead;
        if (CurrentPhase == Phase.Intro || CurrentPhase == Phase.Dead || Cutscene.Playing) return;
        float dt = Time.deltaTime;
        timer += dt;
        fxTimer -= dt;

        if (CurrentPhase == Phase.Changeover)
        {
            // Bulging, stretching, reaching for the next power: the nape is open.
            float k = timer * 7f;
            SetShape(new Vector3(1f + 0.14f * Mathf.Sin(k), 1f + 0.06f * Mathf.Sin(k * 1.3f + 1f), 1f + 0.14f * Mathf.Cos(k * 0.9f)));
            body.CurrentSpeed = 0f;
            body.crouchWeight = Mathf.MoveTowards(body.crouchWeight, 0.3f, dt);
            for (int i = 0; i < 2; i++) { body.armWeight[i] = Mathf.MoveTowards(body.armWeight[i], 0f, dt * 2f); }
            if (glow != null) { glow.color = Color.white; glow.intensity = 2f + Mathf.Sin(k * 2f) * 1.5f; }
            if (fxTimer <= 0f) { fxTimer = 0.2f; SteamFX.Burst(body.NapeTransform.position, height * 0.06f, 6); }
            if (timer >= changeoverTime * Mathf.Lerp(1f, 0.75f, rage)) StartCopy();
            return;
        }

        // Copying: a borrowed power for a while.
        CopyTimeLeft -= dt;
        cooldown -= dt;
        if (CopyTimeLeft <= 0f && CurrentMove == Move.Idle) { StartChangeover(); return; }
        if (CurrentMove == Move.Idle)
        {
            Stalk(dt);
            if (cooldown <= 0f && CopyTimeLeft > 1.5f) BeginMove();
        }
        else UpdateMove(dt);
    }

    void Stalk(float dt)
    {
        Vector3 rel = Target() - body.transform.position;
        body.CurrentSpeed = Flat(rel).magnitude > 30f ? 2.2f : 0f;
        body.crouchWeight = Mathf.MoveTowards(body.crouchWeight, 0f, dt);
        for (int i = 0; i < 2; i++) body.armWeight[i] = Mathf.MoveTowards(body.armWeight[i], 0f, dt * 2f);
        if (glow != null) glow.intensity = Mathf.MoveTowards(glow.intensity, 0f, dt * 10f);
    }

    void FixedUpdate()
    {
        if (body == null || rb == null || body.IsDead || CurrentPhase == Phase.Intro || Cutscene.Playing) return;
        float dt = Time.fixedDeltaTime;
        if (CurrentCopy == Copy.Glass && CurrentMove == Move.Active)
        {
            Vector3 c = Flat(rb.position);
            Vector3 left = DashTo - c;
            float step = 30f * dt;
            if (left.magnitude <= step) { rb.MovePosition(new Vector3(DashTo.x, groundY, DashTo.z)); EndMove(); return; }
            Vector3 next = c + left.normalized * step;
            rb.MovePosition(new Vector3(next.x, groundY, next.z));
            return;
        }
        bool turning = CurrentPhase == Phase.Copying && (CurrentMove == Move.Idle || CurrentMove == Move.Windup);
        if (turning)
        {
            Vector3 to = CurrentCopy == Copy.Glass && CurrentMove == Move.Windup ? DashTo - DashFrom : Flat(Target() - rb.position);
            if (to.sqrMagnitude > 0.01f) rb.MoveRotation(Quaternion.RotateTowards(rb.rotation, Quaternion.LookRotation(to.normalized), 80f * dt));
        }
        float speed = body.CurrentSpeed * (height / 9f);
        if (speed > 0.05f)
        {
            Vector3 next = ClampInside(rb.position + body.transform.forward * speed * dt);
            next.y = groundY;
            rb.MovePosition(next);
        }
    }

    void StartChangeover()
    {
        CurrentPhase = Phase.Changeover;
        CurrentMove = Move.Idle;
        timer = 0f;
        Changeovers++;
        body.NapeHardened = false;
        SoundFX.Play(SoundFX.Clip.Drone, body.transform.position + Vector3.up * height * 0.6f, 1f, 1.4f);
        Log($"changing over (copy of the {CurrentCopy} faded): nape open");
    }

    void StartCopy()
    {
        SetShape(Vector3.one);
        body.crouchWeight = 0f;
        CurrentCopy = Rotation[copyIndex % Rotation.Length];
        copyIndex++;
        CopiesUsed++;
        CurrentPhase = Phase.Copying;
        CopyTimeLeft = copyTime;
        cooldown = 1.5f;
        timer = 0f;
        body.NapeHardened = true;
        SoundFX.Play(SoundFX.Clip.Chime, body.transform.position + Vector3.up * height * 0.7f, 1f, 0.7f, false);
        Log($"copies the {CurrentCopy}'s power");
    }

    // ------------------------------------------------------------------ the copied moves (half strength)

    void BeginMove()
    {
        CurrentMove = Move.Windup;
        moveTimer = 0f;
        hitDone = false;
        lashDone = false;
        switch (CurrentCopy)
        {
            case Copy.Glass:
            {
                DashFrom = Flat(body.transform.position);
                Vector3 aim = Flat(Target()) - DashFrom;
                if (aim.sqrMagnitude < 1f) aim = Flat(body.transform.forward);
                DashTo = ClampInside(DashFrom + aim.normalized * (aim.magnitude + 15f));
                break;
            }
            case Copy.Hollow:
                BlinkPoint = PickBlink();
                break;
        }
        Log($"{CurrentCopy} move: wind-up");
    }

    void UpdateMove(float dt)
    {
        moveTimer += dt;
        Vector3 me = Target();
        Vector3 rel = me - body.transform.position;
        switch (CurrentCopy)
        {
            case Copy.Tide:
                // Arms raised high, then a slam: a ring of force rolls out along the ground.
                if (CurrentMove == Move.Windup)
                {
                    Arms(new Vector3(0.3f, 1f, 0.2f), dt);
                    if (moveTimer >= 1.2f) { CurrentMove = Move.Active; moveTimer = 0f; ringRadius = 2f; SoundFX.Play(SoundFX.Clip.BigImpact, body.transform.position, 1f, 0.8f); CameraShake.Add(0.3f); }
                }
                else if (CurrentMove == Move.Active)
                {
                    Arms(new Vector3(0.3f, -0.7f, 0.6f), dt * 3f);
                    float before = ringRadius;
                    ringRadius += 32f * dt;
                    if (fxTimer <= 0f) { fxTimer = 0.05f; for (int i = 0; i < 6; i++) SteamFX.Burst(body.transform.position + Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * ringRadius + Vector3.up * 0.5f, height * 0.08f, 4, new Color(0.65f, 0.55f, 0.42f)); }
                    float d = Flat(rel).magnitude;
                    if (!hitDone && d >= before - 1f && d <= ringRadius + 1f && me.y - groundY < SafeHeight)
                        Hit(36f * strength, (Flat(rel).normalized + Vector3.up * 0.9f).normalized * 18f, "Knocked flat by the Mimic's copied slam.");
                    if (ringRadius >= 70f * strength) EndMove();
                }
                break;
            case Copy.Lantern:
                // Its chest glows brighter and brighter, then flares.
                if (CurrentMove == Move.Windup)
                {
                    float k = Mathf.Clamp01(moveTimer / 1.6f);
                    if (glow != null) { glow.color = new Color(1f, 0.92f, 0.65f); glow.intensity = 1f + 12f * k * k; }
                    Arms(new Vector3(1f, -0.1f, 0.15f), dt);
                    if (k >= 1f)
                    {
                        CurrentMove = Move.Active; moveTimer = 0f;
                        if (glow != null) glow.intensity = 40f;
                        SoundFX.Play(SoundFX.Clip.Chime, CorePosition, 1f, 0.5f, false);
                        SteamFX.Burst(CorePosition, height * 0.3f, 50, new Color(1f, 0.97f, 0.85f));
                        if (PlayerExposed())
                        {
                            flash = 0.8f;
                            InputReader.StunnedUntil = Time.time + 2.8f * strength;
                            foreach (var h in player.GetComponentsInChildren<GrappleHook>()) h.Release();
                            Hit(18f * strength, Vector3.zero, "Burnt out by the Mimic's copied flare.");
                        }
                        else { flash = 0.2f; Log($"copied flare: player out of sight ({Vector3.Distance(Target(), CorePosition):0} m, blocked by {LastBlocker})"); }
                    }
                }
                else if (CurrentMove == Move.Active && moveTimer > 0.4f) EndMove();
                break;
            case Copy.Glass:
                // A glint and a crouch, then a dash along a line (FixedUpdate moves it).
                if (CurrentMove == Move.Windup)
                {
                    body.crouchWeight = Mathf.Clamp01(moveTimer) * 0.45f;
                    if (fxTimer <= 0f) { fxTimer = 0.1f; SteamFX.Burst(body.transform.position + Vector3.up * height * Random.Range(0.3f, 0.9f), height * 0.03f, 3, new Color(0.9f, 0.98f, 1f)); }
                    if (moveTimer >= 1f) { CurrentMove = Move.Active; moveTimer = 0f; body.crouchWeight = 0.15f; body.CurrentSpeed = 10f; SoundFX.Play(SoundFX.Clip.Whoosh, body.transform.position, 1f, 0.8f); }
                }
                else if (CurrentMove == Move.Active)
                {
                    CrushAround(body.transform.position);
                    if (!hitDone && Flat(rel).magnitude < height * 0.3f && rel.y < height * 0.9f && rel.y > -2f)
                        Hit(38f * strength, (Flat(rel).normalized + Flat(body.transform.forward) + Vector3.up * 0.6f).normalized * 24f, "Run down by the Mimic's copied dash.");
                    if (moveTimer > 3f) EndMove();
                }
                break;
            case Copy.Hollow:
                // Dissolve, drift, reform beside you and lash.
                if (CurrentMove == Move.Windup)
                {
                    if (moveTimer < 0.05f) { SetVisible(false); SteamFX.Burst(body.transform.position + Vector3.up * height * 0.5f, height * 0.3f, 80, SmokeTint); }
                    if (fxTimer <= 0f) { fxTimer = 0.1f; SteamFX.Burst(BlinkPoint + Vector3.up * Random.Range(0.1f, 1f) * height, height * 0.1f, 6, SmokeTint); }
                    if (moveTimer >= 1.3f)
                    {
                        Vector3 face = Flat(me - BlinkPoint);
                        rb.position = BlinkPoint; body.transform.position = BlinkPoint;
                        if (face.sqrMagnitude > 0.01f) { rb.rotation = Quaternion.LookRotation(face.normalized); body.transform.rotation = rb.rotation; }
                        SetVisible(true);
                        CrushAround(BlinkPoint);
                        CurrentMove = Move.Active; moveTimer = 0f;
                    }
                }
                else if (CurrentMove == Move.Active)
                {
                    int arm = Vector3.Dot(rel, body.transform.right) >= 0f ? 1 : 0;
                    body.armWeight[arm] = 1f;
                    body.shoulderPose[arm] = Quaternion.FromToRotation(Vector3.down, new Vector3(arm == 0 ? -0.6f : 0.6f, moveTimer < 0.7f ? 0.7f : -0.2f, moveTimer < 0.7f ? -0.2f : 0.9f).normalized);
                    if (!lashDone && moveTimer >= 0.7f)
                    {
                        lashDone = true;
                        SteamFX.Burst(body.transform.position + body.transform.forward * height * 0.4f + Vector3.up * height * 0.5f, height * 0.2f, 40, SmokeTint);
                        bool inReach = Flat(rel).magnitude < height * 1.0f && rel.y < height * 1.1f && Vector3.Dot(Flat(body.transform.forward).normalized, Flat(rel).normalized) > 0.1f;
                        if (!inReach) Log($"copied lash misses (flat {Flat(rel).magnitude:0} m, up {rel.y:0} m, facing {Vector3.Dot(Flat(body.transform.forward).normalized, Flat(rel).normalized):0.00})");
                        if (inReach)
                            Hit(28f * strength, (Flat(rel).normalized + Vector3.up * 0.5f).normalized * 16f, "Torn by the Mimic's copied smoke.");
                    }
                    if (moveTimer > 1.2f) EndMove();
                }
                break;
        }
    }

    void EndMove()
    {
        CurrentMove = Move.Idle;
        MovesDone++;
        body.CurrentSpeed = 0f;
        body.crouchWeight = 0f;
        cooldown = Mathf.Lerp(3.6f, 2.6f, rage);
    }

    void Hit(float damage, Vector3 push, string message)
    {
        if (hitDone || health == null || health.IsDead) return;
        hitDone = true;
        PlayerHits++;
        health.TakeHit(damage, push, message);
        Log($"{CurrentCopy} copy hits the player ({damage:0})");
    }

    void Arms(Vector3 dir, float dt)
    {
        for (int i = 0; i < 2; i++)
        {
            Vector3 d = new Vector3(i == 0 ? -dir.x : dir.x, dir.y, dir.z).normalized;
            body.armWeight[i] = Mathf.MoveTowards(body.armWeight[i], 1f, dt * 4f);
            body.shoulderPose[i] = Quaternion.Slerp(body.shoulderPose[i], Quaternion.FromToRotation(Vector3.down, d), Mathf.Clamp01(dt * 8f));
        }
    }

    /// <summary>In front of it and in plain sight of its chest (its copied flare).</summary>
    public string LastBlocker = "";
    public bool PlayerExposed()
    {
        if (player == null) return false;
        Vector3 c = CorePosition, feet = player.transform.position;
        Vector3 to = feet - c;
        if (to.magnitude > 90f * strength * 1.6f) return false;
        if (Vector3.Dot(Flat(body.transform.forward).normalized, Flat(to).normalized) < -0.15f) return false;
        foreach (Vector3 src in new[] { c, c + Vector3.up * height * 0.6f })
            foreach (Vector3 dst in new[] { feet + Vector3.up * 1.8f, feet + Vector3.up * 1f })
            {
                Vector3 d = dst - src;
                bool blocked = false;
                foreach (var h in Physics.RaycastAll(src, d.normalized, Mathf.Max(0f, d.magnitude - 1.2f), ~(1 << 2), QueryTriggerInteraction.Ignore))
                    if (h.collider.attachedRigidbody == null) { blocked = true; LastBlocker = h.collider.name + " (parent " + (h.collider.transform.parent != null ? h.collider.transform.parent.name : "-") + ") at " + h.point.ToString("F0"); break; }
                if (!blocked) return true;
            }
        return false;
    }

    Vector3 PickBlink()
    {
        Vector3 me = Target();
        for (int i = 0; i < 16; i++)
        {
            Vector3 p = ClampInside(me + Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * Random.Range(7f, 10f));
            if (Physics.Raycast(new Vector3(p.x, 3f, p.z), Vector3.down, out RaycastHit hit, 10f, ~(1 << 2), QueryTriggerInteraction.Ignore)) return new Vector3(p.x, hit.point.y, p.z);
        }
        return new Vector3(me.x, groundY, me.z) + Vector3.forward * 12f;
    }

    void SetShape(Vector3 k)
    {
        if (body == null) return;
        body.transform.localScale = new Vector3(height * k.x, height * k.y, height * k.z);
    }

    void SetVisible(bool on)
    {
        for (int i = 0; i < renderers.Count; i++) if (renderers[i] != null && renderers[i].transform != null) renderers[i].enabled = on && !IsEye(renderers[i]);
        for (int i = 0; i < colliders.Count; i++) if (colliders[i] != null) colliders[i].enabled = on && colliderWasOn[i];
        if (!on && player != null)
            foreach (var h in player.GetComponentsInChildren<GrappleHook>())
                if (h.IsAttached && h.AnchorObject != null && h.AnchorObject.IsChildOf(body.transform)) h.Release();
    }

    static bool IsEye(Renderer r)
    {
        var part = r.GetComponentInParent<TitanPart>();
        return part != null && (part.type == TitanPart.PartType.EyeLeft || part.type == TitanPart.PartType.EyeRight);
    }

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
        if (CurrentPhase != Phase.Changeover) { Log("nape cut blocked (mid-copy)"); return "IT'S HOLDING A COPY!  Strike while it changes over"; }
        NapeCuts++;
        Log($"nape cut {NapeCuts}/{napeCutsNeeded}");
        if (NapeCuts >= napeCutsNeeded) return null;
        rage = NapeCuts / (float)(napeCutsNeeded - 1);
        strength = Mathf.Min(0.7f, strength + 0.1f);
        SteamFX.Burst(body.NapeTransform.position, height * 0.25f, 90);
        SoundFX.Play(SoundFX.Clip.Roar, body.Head.position, 1f, 1f);
        body.HealAllLimbs();
        StartCopy();
        return $"DEEP CUT  {NapeCuts}/{napeCutsNeeded}  It's grabbed another power!";
    }

    void Victory() => Cutscene.Play(StoryBosses.MimicOutro(), body != null ? body.transform.position : Vector3.zero, () => md.CompleteScripted(true, ""));

    Vector3 Target() => player != null ? player.transform.position : body.transform.position;
    static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

    /// <summary>Auto-test hooks.</summary>
    public void TestFadeCopyNow() { CopyTimeLeft = 0f; if (CurrentMove != Move.Idle) { SetVisible(true); EndMove(); } StartChangeover(); }
    public void TestCopyNow(Copy c) { copyIndex = System.Array.IndexOf(Rotation, c); StartCopy(); cooldown = 0f; }

    // ------------------------------------------------------------------ HUD

    void OnGUI()
    {
        if (flash > 0.001f)
        {
            GUI.color = new Color(1f, 0.98f, 0.9f, Mathf.Clamp01(flash));
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }
        if (body == null || CurrentPhase == Phase.Intro || Cutscene.Playing) return;
        float w = Screen.width;
        float bw = Mathf.Min(560f, w - 80f), bx = (w - bw) * 0.5f, by = 22f;
        GUI.color = new Color(0f, 0f, 0f, 0.6f);
        GUI.DrawTexture(new Rect(bx - 4f, by - 4f, bw + 8f, 44f), Texture2D.whiteTexture);
        GUI.color = new Color(0.88f, 0.9f, 0.96f);
        string copyText = CurrentPhase == Phase.Copying ? $"   ·   copying THE {CurrentCopy.ToString().ToUpper()}  {CopyTimeLeft:0}s" : "";
        GUI.Label(new Rect(bx, by - 2f, bw, 22f), BossName + copyText, new GUIStyle(GUI.skin.label) { fontSize = 15, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter });
        float seg = (bw - 8f) / napeCutsNeeded;
        for (int i = 0; i < napeCutsNeeded; i++)
        {
            GUI.color = i < NapeCuts ? new Color(0.25f, 0.25f, 0.25f, 0.9f) : new Color(0.75f, 0.2f, 0.18f, 0.95f);
            GUI.DrawTexture(new Rect(bx + i * (seg + 4f), by + 22f, seg, 12f), Texture2D.whiteTexture);
        }
        string tip = CurrentPhase == Phase.Changeover ? "IT'S CHANGING OVER: THE NAPE, NOW!"
                   : CopyTimeLeft < 4f ? "The copy's fading: get close, ready to strike"
                   : CurrentCopy == Copy.Tide ? "A copied slam: stay off the ground when its arms go up"
                   : CurrentCopy == Copy.Lantern ? "A copied flare: get out of sight when its chest glows"
                   : CurrentCopy == Copy.Glass ? "A copied dash: get off its line when it glints"
                   : "A copied smoke-blink: keep moving, it reforms beside you";
        GUI.color = CurrentPhase == Phase.Changeover || CopyTimeLeft < 4f ? new Color(1f, 0.8f, 0.3f) : Color.white;
        GUI.Label(new Rect(0f, by + 40f, w, 24f), tip, new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false, clipping = TextClipping.Overflow });
        GUI.color = Color.white;
    }

    void OnDestroy() { InputReader.StunnedUntil = 0f; }
}
