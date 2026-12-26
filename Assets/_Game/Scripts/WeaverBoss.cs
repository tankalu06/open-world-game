using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// M5, the second Primal Titan boss: THE WEAVER (brief: "Gaunt, eight-fingered, sinew cords trailing
/// from its arms. Fires sinew lines and swings through the city like a soldier. Weakness: severing its
/// cords grounds it"). Pattern:
///  - It shoots a thick sinew cord at a tower or rooftop (a short, visible cast), then swings past you
///    on it, raking anything close.
///  - Fly through the cord with your blades (right-click as you pass) to sever it. Mid-cast or
///    mid-swing, it falls and crashes face-down, stunned, nape open.
///  - On the ground it lashes at anything close, and its nape is too well guarded to cut.
///  - Three nape cuts. Each time it gets up faster and swings more often.
/// Added and started by MissionDirector.
/// </summary>
public class WeaverBoss : MonoBehaviour
{
    public const string MissionName = "Primal Titan: The Weaver";
    public const string BossName = "THE WEAVER";

    public enum Phase { Intro, Grounded, Casting, Swinging, Falling, Stunned, Dead }

    [Header("Fight tuning")]
    public float height = 15f;
    public int napeCutsNeeded = 3;
    public float groundTime = 2.2f;
    public float castTime = 0.9f;
    public float swingTime = 2.8f;
    public float stunTime = 7f;
    public float swingHitDamage = 30f;

    public Phase CurrentPhase { get; private set; } = Phase.Intro;
    public int NapeCuts { get; private set; }
    public TitanBody Body => body;
    public SinewCord Cord => cord;
    public int AnchorCount => anchors.Count;
    public int CordsSevered { get; private set; }

    MissionDirector md;
    PlayerController player;
    PlayerHealth health;
    TitanBody body;
    Rigidbody rb;
    readonly List<Vector3> anchors = new List<Vector3>();
    /// <summary>Act 2-2: the fight happens in the Greenwake, swinging between the giant trees instead of the city's towers.</summary>
    public static bool Forest;
    public static Vector3 ForestSpawn => Frontier.Origin + new Vector3(0f, 0f, 1290f);
    float G(Vector3 p) => Forest ? Frontier.Height(p) : groundY;
    float timer, rage, fallSpeed, groundY, hitCooldown, swipeTimer;
    Vector3 swingStart, swingEnd, anchor;
    SinewCord cord;
    LineRenderer line;
    Material sinewMat;
    string lastLog = "";

    public void Begin(MissionDirector director, PlayerController p)
    {
        height = Mathf.Min(height * TitanBody.SizeScale, TitanBody.MaxHeight);   // the realistic pass: titans twice as big
        md = director;
        player = p;
        health = p != null ? p.GetComponent<PlayerHealth>() : null;
        Vector3 spawn = new Vector3(0f, 0f, 18f);   // the market
        if (Forest) { spawn = ForestSpawn; spawn.y = Frontier.Height(spawn); }
        if (p != null) p.SetSpawn(Forest ? Frontier.Haven + new Vector3(0f, 1.5f, 7.6f) : new Vector3(0f, 1f, -58f));
        var cam = FindAnyObjectByType<PlayerCamera>();
        if (cam != null) cam.SetYaw(0f, 6f);
        body = SpawnWeaver(spawn);
        rb = body.GetComponent<Rigidbody>();
        groundY = spawn.y;
        body.NapeHitHandler = OnNapeHit;
        body.Died += _ => { CurrentPhase = Phase.Dead; DropCord(); Log("defeated"); Invoke(nameof(Victory), body.fallDuration + 1.5f); };
        FindAnchors(spawn);
        BuildCordVisual();
        md.TrackerText = "";
        Cutscene.Play(StoryBosses.WeaverIntro(), spawn + Vector3.up * height * 0.7f, () => { Enter(Phase.Grounded); Log($"fight starts ({anchors.Count} anchor points)"); });
    }

    TitanBody SpawnWeaver(Vector3 pos)
    {
        var go = new GameObject("Primal_TheWeaver");
        go.SetActive(false);
        go.transform.position = pos;
        go.transform.rotation = Quaternion.LookRotation(Vector3.back);
        TitanTraits t = TitanTraits.Random(TitanType.Erratic, 2207);
        t.height = height;
        t.build = Build.Skeletal;
        t.hunch = 4f;
        t.hair = HairStyle.LongLank;
        t.skin = new Color(0.78f, 0.70f, 0.66f);
        t.archetype = Archetype.Mourner;
        t.quirk = Quirk.Twitch;
        t.armLength = 1.35f;
        t.limbThickness = 0.62f;
        t.width = 0.8f;
        var b = go.AddComponent<TitanBody>();
        b.modelName = "PrimalWeaver";   // its lifelike body
        b.traits = t;
        b.height = height;
        b.randomiseLook = false;
        b.testWalkInCircle = false;
        b.respawnAfterDeath = false;
        b.ExternalDrive = true;
        go.SetActive(true);
        AddFingersAndCords(b);
        return b;
    }

    /// <summary>The Weaver's look: long eight-fingered hands and loose sinew cords trailing from its forearms.</summary>
    void AddFingersAndCords(TitanBody b)
    {
        Shader shader = Shader.Find("TitanGame/Toon");
        sinewMat = new Material(shader != null ? shader : Shader.Find("Universal Render Pipeline/Lit"));
        if (sinewMat.HasProperty("_BaseColor")) sinewMat.SetColor("_BaseColor", new Color(0.72f, 0.28f, 0.26f));
        var skinMat = new Material(sinewMat);
        if (skinMat.HasProperty("_BaseColor")) skinMat.SetColor("_BaseColor", b.traits.skin);
        for (int side = 0; side < 2; side++)
        {
            Transform elbow = side == 0 ? b.ElbowLeft : b.ElbowRight;
            if (elbow == null) continue;
            Transform hand = elbow.Find(side == 0 ? "HandLeft" : "HandRight");
            if (hand == null) hand = elbow;
            for (int f = 0; f < 8; f++)
            {
                var finger = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                Destroy(finger.GetComponent<Collider>());
                finger.name = "Finger";
                finger.transform.SetParent(hand, false);
                float a = (f - 3.5f) / 3.5f;
                finger.transform.localPosition = new Vector3(a * 0.022f, -0.035f, 0.004f * Mathf.Abs(a));
                finger.transform.localRotation = Quaternion.Euler(8f, 0f, a * 22f);
                finger.transform.localScale = new Vector3(0.007f, 0.03f + 0.008f * (1f - Mathf.Abs(a)), 0.007f);
                finger.GetComponent<MeshRenderer>().sharedMaterial = skinMat;
            }
            for (int c = 0; c < 3; c++)
            {
                var strand = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(strand.GetComponent<Collider>());
                strand.name = "SinewStrand";
                strand.transform.SetParent(elbow, false);
                strand.transform.localPosition = new Vector3((c - 1) * 0.012f, -0.09f - c * 0.02f, -0.025f);
                strand.transform.localRotation = Quaternion.Euler(18f + c * 9f, 0f, (c - 1) * 6f);
                strand.transform.localScale = new Vector3(0.006f, 0.16f + c * 0.04f, 0.006f);
                strand.GetComponent<MeshRenderer>().sharedMaterial = sinewMat;
            }
        }
    }

    /// <summary>Hook points for its swings: bell towers, watchtower decks and the taller rooftops.</summary>
    void FindAnchors(Vector3 centre)
    {
        anchors.Clear();
        if (Forest)
        {
            // limbs of the giant trees, 45-70 m up
            foreach (var t in Frontier.GiantTrees)
            {
                if (Vector2.Distance(new Vector2(t.x, t.z), new Vector2(centre.x, centre.z)) > 220f) continue;
                anchors.Add(t + Vector3.up * Random.Range(45f, 70f));
            }
            return;
        }
        foreach (var c in FindObjectsByType<Collider>(FindObjectsSortMode.None))
        {
            if (c.attachedRigidbody != null || c.isTrigger) continue;
            bool tower = c.name == "BellTower" || c.name == "Deck";
            bool roof = c.name == "Walls" && c.bounds.max.y > 13f;
            if (!tower && !roof) continue;
            Vector3 top = new Vector3(c.bounds.center.x, c.bounds.max.y, c.bounds.center.z);
            float d = Vector2.Distance(new Vector2(top.x, top.z), new Vector2(centre.x, centre.z));
            if (d > 160f) continue;
            anchors.Add(top);
        }
    }

    void BuildCordVisual()
    {
        var go = new GameObject("WeaverCordLine");
        line = go.AddComponent<LineRenderer>();
        line.positionCount = 2;
        line.startWidth = 0.9f; line.endWidth = 0.5f;
        line.sharedMaterial = sinewMat;
        line.numCapVertices = 4;
        line.enabled = false;
    }

    void Log(string s) { if (s == lastLog) return; lastLog = s; Debug.Log($"[Weaver] {s}"); }

    void Enter(Phase p)
    {
        CurrentPhase = p;
        timer = 0f;
    }

    Transform CastHand => body.ElbowRight != null ? (body.ElbowRight.Find("HandRight") ?? body.ElbowRight) : body.transform;

    // ------------------------------------------------------------------ the pattern

    void Update()
    {
        if (body != null) body.NapeHardened = CurrentPhase != Phase.Stunned && CurrentPhase != Phase.Dead;
        if (body == null || CurrentPhase == Phase.Intro || CurrentPhase == Phase.Dead || Cutscene.Playing) return;
        float dt = Time.deltaTime;
        timer += dt;
        hitCooldown -= dt;
        crushTick -= dt;
        if (crushTick <= 0f && (CurrentPhase == Phase.Swinging || CurrentPhase == Phase.Falling || (CurrentPhase == Phase.Grounded && body.CurrentSpeed > 0.1f)))
        {
            crushTick = 0.1f;
            CrushAround();
        }

        if (body.BothLegsCut && (CurrentPhase == Phase.Grounded || CurrentPhase == Phase.Casting))
        {
            DropCord();
            Enter(Phase.Stunned);
            Log("legs cut: down");
        }

        switch (CurrentPhase)
        {
            case Phase.Grounded:
            {
                Pose(0f, 0f);
                Vector3 to = Flat(Target() - body.transform.position);
                body.CurrentSpeed = to.magnitude > height * 0.6f ? 2.4f * body.SpeedMultiplier : 0f;
                // Lash at anyone who gets close while it's on the ground.
                swipeTimer -= dt;
                if (to.magnitude < height * 0.55f && swipeTimer <= 0f && health != null && player.transform.position.y < groundY + height * 0.6f)
                {
                    swipeTimer = 1.6f;
                    body.armWeight[0] = 1f;
                    body.shoulderPose[0] = Quaternion.FromToRotation(Vector3.down, new Vector3(-0.3f, -0.2f, 1f).normalized);
                    health.TakeHit(22f, (to.normalized + Vector3.up * 0.6f).normalized * 18f, "Lashed by the Weaver.");
                    Log("lash");
                }
                if (timer >= groundTime * Mathf.Lerp(1f, 0.55f, rage) && PickSwing()) { Enter(Phase.Casting); Log("casts a cord"); SoundFX.Play(SoundFX.Clip.HookFire, body.transform.position, 1f, 0.5f); }
                break;
            }
            case Phase.Casting:
            {
                body.CurrentSpeed = 0f;
                float t = Mathf.Clamp01(timer / castTime);
                AimArmAt(anchor, 1f);
                body.crouchWeight = Mathf.Lerp(0f, 0.5f, t);
                ShowCord(Vector3.Lerp(CastHand.position, anchor, t));
                if (t >= 1f) { MakeCord(); Enter(Phase.Swinging); swingStart = body.transform.position; Log("swings"); SoundFX.Play(SoundFX.Clip.Whoosh, body.transform.position, 1f, 0.5f); }
                break;
            }
            case Phase.Swinging:
            {
                body.CurrentSpeed = 0f;
                float dur = swingTime * Mathf.Lerp(1f, 0.75f, rage);
                float t = Mathf.Clamp01(timer / dur);
                Vector3 flat = Vector3.Lerp(swingStart, swingEnd, Mathf.SmoothStep(0f, 1f, t));
                float lift = Mathf.Sin(t * Mathf.PI) * height * 0.55f;
                Vector3 pos = new Vector3(flat.x, G(flat) + lift, flat.z);
                rb.MovePosition(pos);
                Vector3 dir = Flat(swingEnd - swingStart);
                if (dir.sqrMagnitude > 0.01f) rb.MoveRotation(Quaternion.LookRotation(dir.normalized));
                AimArmAt(anchor, 1f);
                body.crouchWeight = 0.65f;
                ShowCord(anchor);
                UpdateCordCollider();
                // Rakes anyone it swings past.
                if (health != null && hitCooldown <= 0f && body.Chest != null && Vector3.Distance(player.transform.position, body.Chest.position) < height * 0.4f)
                {
                    hitCooldown = 1.2f;
                    Vector3 push = (player.transform.position - body.Chest.position).normalized + dir.normalized;
                    health.TakeHit(swingHitDamage, push.normalized * 24f, "Swept off by the Weaver.");
                    Log("rakes the player");
                }
                if (t >= 1f) { DropCord(); Land(); Enter(Phase.Grounded); Log("lands"); }
                break;
            }
            case Phase.Falling:
            {
                fallSpeed += 30f * dt;
                Vector3 p = rb.position + Vector3.down * fallSpeed * dt;
                if (p.y <= G(p))
                {
                    p.y = G(p);
                    rb.MovePosition(p);
                    Land();
                    Enter(Phase.Stunned);
                    SoundFX.Play(SoundFX.Clip.BigImpact, p, 1f, 0.6f);
                    CameraShake.Add(0.5f);
                    SteamFX.Burst(p, height * 0.3f, 60);
                    Log("crashes down: stunned, nape open");
                }
                else rb.MovePosition(p);
                body.slamWeight = Mathf.MoveTowards(body.slamWeight, 0.6f, dt * 2f);
                break;
            }
            case Phase.Stunned:
                body.CurrentSpeed = 0f;
                Pose(0f, 0f);
                body.slamWeight = Mathf.MoveTowards(body.slamWeight, 1f, dt * 3f);   // face-down: nape low and open
                body.jawOpen = 0.5f;
                if (timer >= stunTime * Mathf.Lerp(1f, 0.7f, rage) && !body.BothLegsCut)
                {
                    body.slamWeight = 0f;
                    Enter(Phase.Grounded);
                    Log("gets back up");
                }
                break;
        }
    }

    void FixedUpdate()
    {
        if (body == null || rb == null || body.IsDead || CurrentPhase != Phase.Grounded || Cutscene.Playing) return;
        float dt = Time.fixedDeltaTime;
        Vector3 to = Flat(Target() - rb.position);
        if (to.sqrMagnitude > 0.01f) rb.MoveRotation(Quaternion.RotateTowards(rb.rotation, Quaternion.LookRotation(to.normalized), 120f * dt));
        float speed = body.CurrentSpeed * (height / 9f);
        if (speed > 0.05f)
        {
            Vector3 next = rb.position + body.transform.forward * speed * dt;
            next.y = G(next);
            rb.MovePosition(next);
        }
    }

    /// <summary>Picks a cord point so the swing carries it past the player.</summary>
    bool PickSwing()
    {
        Vector3 s = body.transform.position, p = Target();
        float best = float.MaxValue; bool found = false;
        foreach (Vector3 a in anchors)
        {
            Vector3 fa = Flat(a - s);
            float d = fa.magnitude;
            if (d < 22f || d > 85f) continue;
            Vector3 end = s + fa * 1.8f;
            end.y = G(end);
            float r = new Vector2(end.x, end.z).magnitude;
            if (!Forest && GreyboxCity.Radius > 0f && r > GreyboxCity.Radius - 12f) continue;           // never swing over the wall
            if (Forest && Mathf.Abs(end.x - Frontier.Origin.x) > 540f) continue;
            float miss = DistanceToSegment(Flat(p), Flat(s), Flat(end));
            float score = miss + Mathf.Abs(d - 45f) * 0.2f + Random.value * 6f;
            if (score < best) { best = score; anchor = a; swingEnd = end; found = true; }
        }
        return found;
    }

    float crushTick;
    readonly Collider[] crushHits = new Collider[64];

    /// <summary>Houses it swings, falls or walks through collapse (the titan doesn't clip through them).</summary>
    void CrushAround()
    {
        Vector3 p = body.transform.position;
        int n = Physics.OverlapCapsuleNonAlloc(p + Vector3.up * height * 0.1f, p + Vector3.up * height * 0.55f, height * 0.18f, crushHits, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var c = crushHits[i].GetComponentInParent<Crushable>();
            if (c != null && !c.Crushed) c.Crush(p);
        }
    }

    void Land()
    {
        Vector3 p = rb.position; p.y = G(p);
        rb.MovePosition(p);
        fallSpeed = 0f;
        body.crouchWeight = 0f;
    }

    void AimArmAt(Vector3 world, float weight)
    {
        if (body.Chest == null || body.ShoulderRight == null) return;
        Vector3 local = body.Chest.InverseTransformDirection(world - body.ShoulderRight.position);
        body.armWeight[1] = weight;
        if (local.sqrMagnitude > 0.0001f) body.shoulderPose[1] = Quaternion.FromToRotation(Vector3.down, local.normalized);
        body.elbowPose[1] = Quaternion.identity;
    }

    void Pose(float crouch, float arm)
    {
        body.crouchWeight = Mathf.MoveTowards(body.crouchWeight, crouch, Time.deltaTime * 2f);
        for (int i = 0; i < 2; i++) body.armWeight[i] = Mathf.MoveTowards(body.armWeight[i], arm, Time.deltaTime * 3f);
        body.jawOpen = Mathf.MoveTowards(body.jawOpen, 0f, Time.deltaTime);
    }

    // ------------------------------------------------------------------ the cord

    void ShowCord(Vector3 tip)
    {
        line.enabled = true;
        line.SetPosition(0, CastHand.position);
        line.SetPosition(1, tip);
    }

    void MakeCord()
    {
        var go = new GameObject("SinewCord") { layer = 2 };   // hooks pass through it; blades don't
        cord = go.AddComponent<SinewCord>();
        cord.owner = this;
        var cap = go.AddComponent<CapsuleCollider>();
        cap.direction = 2;
        cap.radius = 1.1f;
        var pc = player != null ? player.GetComponent<Collider>() : null;
        if (pc != null) Physics.IgnoreCollision(cap, pc);
        UpdateCordCollider();
    }

    void UpdateCordCollider()
    {
        if (cord == null) return;
        Vector3 a = CastHand.position, b = anchor;
        Vector3 d = b - a;
        float len = d.magnitude;
        if (len < 0.1f) return;
        cord.transform.SetPositionAndRotation((a + b) * 0.5f, Quaternion.LookRotation(d / len));
        var cap = cord.GetComponent<CapsuleCollider>();
        cap.height = len;
    }

    void DropCord()
    {
        if (cord != null) Destroy(cord.gameObject);
        cord = null;
        if (line != null) line.enabled = false;
    }

    /// <summary>Called by Blades when a slash goes through the cord.</summary>
    public void OnCordSevered(SinewCord c)
    {
        if (c != cord) return;
        CordsSevered++;
        Vector3 at = c.transform.position;
        DropCord();
        SoundFX.Play(SoundFX.Clip.Slice, at, 1f, 0.6f);
        SteamFX.Burst(at, 2f, 30);
        if (CurrentPhase == Phase.Swinging || CurrentPhase == Phase.Casting)
        {
            fallSpeed = 0f;
            Enter(Phase.Falling);
            Log("cord severed: falling");
        }
    }

    // ------------------------------------------------------------------ nape

    string OnNapeHit(int grade, Vector3 direction)
    {
        if (CurrentPhase != Phase.Stunned) { Log("nape cut blocked"); return "TOO QUICK!  Sever its cord to bring it down"; }
        NapeCuts++;
        Log($"nape cut {NapeCuts}/{napeCutsNeeded}");
        if (NapeCuts >= napeCutsNeeded) return null;
        rage = NapeCuts / (float)(napeCutsNeeded - 1);
        SteamFX.Burst(body.NapeTransform.position, height * 0.25f, 90);
        SoundFX.Play(SoundFX.Clip.Roar, body.Head.position, 1f, 0.7f);
        body.HealAllLimbs();
        body.slamWeight = 0f;
        Enter(Phase.Grounded);
        return $"DEEP CUT  {NapeCuts}/{napeCutsNeeded}  It's up again. Cut the next cord!";
    }

    void Victory() => Cutscene.Play(StoryBosses.WeaverOutro(), body != null ? body.transform.position : Vector3.zero, () => md.CompleteScripted(true, ""));

    Vector3 Target() => player != null ? player.transform.position : body.transform.position;
    static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }
    static float DistanceToSegment(Vector3 p, Vector3 a, Vector3 b)
    {
        Vector3 ab = b - a;
        float t = ab.sqrMagnitude > 0f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
        return Vector3.Distance(p, a + ab * t);
    }

    /// <summary>Auto-test hooks.</summary>
    public bool TestCastNow()
    {
        if (CurrentPhase == Phase.Dead || !PickSwing()) return false;
        body.slamWeight = 0f;
        Enter(Phase.Casting);
        return true;
    }

    // ------------------------------------------------------------------ HUD

    void OnGUI()
    {
        if (body == null || CurrentPhase == Phase.Intro || Cutscene.Playing) return;
        float w = Screen.width;
        float bw = Mathf.Min(560f, w - 80f), bx = (w - bw) * 0.5f, by = 22f;
        GUI.color = new Color(0f, 0f, 0f, 0.6f);
        GUI.DrawTexture(new Rect(bx - 4f, by - 4f, bw + 8f, 44f), Texture2D.whiteTexture);
        GUI.color = new Color(0.95f, 0.85f, 0.85f);
        GUI.Label(new Rect(bx, by - 2f, bw, 22f), BossName + "   ·   Primal Titan", new GUIStyle(GUI.skin.label) { fontSize = 15, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter });
        float seg = (bw - 8f) / napeCutsNeeded;
        for (int i = 0; i < napeCutsNeeded; i++)
        {
            GUI.color = i < NapeCuts ? new Color(0.25f, 0.25f, 0.25f, 0.9f) : new Color(0.75f, 0.2f, 0.18f, 0.95f);
            GUI.DrawTexture(new Rect(bx + i * (seg + 4f), by + 22f, seg, 12f), Texture2D.whiteTexture);
        }
        string tip = CurrentPhase == Phase.Stunned ? "IT'S DOWN!  CUT THE NAPE"
                   : CurrentPhase == Phase.Casting || CurrentPhase == Phase.Swinging ? "CUT THE CORD! Fly through it, right-click"
                   : CurrentPhase == Phase.Falling ? "IT'S FALLING!"
                   : "Keep your distance. Wait for it to swing.";
        GUI.color = CurrentPhase == Phase.Grounded ? Color.white : new Color(1f, 0.8f, 0.3f);
        GUI.Label(new Rect(0f, by + 40f, w, 24f), tip, new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false, clipping = TextClipping.Overflow });
        GUI.color = Color.white;
    }

    void OnDestroy()
    {
        if (line != null) Destroy(line.gameObject);
        DropCord();
    }
}

/// <summary>A Primal Titan's sinew cord: Blades sever it when a slash passes through.</summary>
public class SinewCord : MonoBehaviour
{
    public WeaverBoss owner;
    public void Sever() { if (owner != null) owner.OnCordSevered(this); }
}
