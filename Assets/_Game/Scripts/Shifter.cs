using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Titan shifting (brief: "Act 3: you inherit a Primal Titan after a tragedy and learn to transform"). After Rhea
/// falls, the Hollow's heart is yours. Press T: lightning, a column of steam, and you stand 30 m tall in the Hollow's
/// body, inside its nape.
///
/// As a titan: WASD walks (Shift runs), left click / Q throws a left punch, right click / E a right one, F roars
/// (titans close by stagger), T again (or running out of strength) lets you out of the nape in a burst of steam.
/// Punches break limbs and knock titans down; a punch to the neck of a titan that's down kills it. Titans fight back:
/// their blows hit the titan body (its strength bar), never you. Afterwards it takes a while before you can shift again.
/// </summary>
[DefaultExecutionOrder(1000)]
public class Shifter : MonoBehaviour
{
    Renderer[] hidden; bool[] wasOn;
    public static bool Unlocked;            // set by the story (Act 3-3) or once Act 3-2 is beaten
    public static Shifter Instance;
    public static bool Active => Instance != null && Instance.titan != null;
    public const float Height = 30f, Duration = 90f, Cooldown = 45f, MaxStrength = 100f;

    PlayerController player; PlayerHealth health; PlayerCamera cam; InputReader input;
    TitanBody titan; Rigidbody rb;
    float strength, timeLeft, cooldownLeft, punchT = -1f, roarT = -1f, roarCooldown;
    int punchSide;
    public const float WalkSpeed = 11f, RunSpeed = 26f;
    float curSpeed, nextStomp, grabT = -1f;
    TitanBody held, strikeTarget; TitanAI heldAI;
    readonly List<(TitanBody b, Vector3 v)> thrown = new List<(TitanBody, Vector3)>();
    public TitanBody Held => held;
    public float CurrentSpeed => curSpeed;
    public int Crushed { get; private set; }
    public int Thrown { get; private set; }
    Quaternion facing = Quaternion.identity;
    bool punchHit;
    float savedChase, savedExtra; Vector3 savedPivot;
    readonly Dictionary<TitanBody, int> hits = new Dictionary<TitanBody, int>();
    public int Kills { get; private set; }
    public float Strength => strength;
    public float CooldownLeft => cooldownLeft;
    public TitanBody Body => titan;
    public static bool TestTransform, TestPunchLeft, TestPunchRight, TestRoar, TestGrab, TestRun; public static Vector2 TestMove; public static bool UseTestMove; public static Vector3 TestWorldDir;

    void Awake() { Instance = this; player = GetComponent<PlayerController>(); health = GetComponent<PlayerHealth>(); }
    void OnDestroy() { if (Instance == this) Instance = null; PlayerHealth.Redirect = null; }

    void Update()
    {
        if (input == null && player != null) input = player.input;
        if (cooldownLeft > 0f) cooldownLeft -= Time.deltaTime;
        var kb = UnityEngine.InputSystem.Keyboard.current;
        bool tKey = (kb != null && kb.tKey.wasPressedThisFrame) || TestTransform; TestTransform = false;
        if (InputReader.MenuOpen || Time.timeScale == 0f || Cutscene.Playing) tKey = false;
        if (titan == null)
        {
            if (tKey && Unlocked && cooldownLeft <= 0f && health != null && !health.IsDead && !health.IsHeld && !Horse.Ridden) Transform();
            return;
        }
        if (titan.IsDead) { Release(false); return; }
        timeLeft -= Time.deltaTime;
        if (tKey || timeLeft <= 0f || strength <= 0f) { Release(strength > 0f); return; }
        Control(Time.deltaTime, kb);
    }

    // ------------------------------------------------------------------ in and out
    void Transform()
    {
        Vector3 at = player.transform.position; at.y = GroundAt(at);
        Vector3 fwd = Camera.main != null ? Camera.main.transform.forward : player.transform.forward; fwd.y = 0f; fwd.Normalize();
        // the flash: lightning out of a clear sky, then steam
        SoundFX.Play(SoundFX.Clip.BigImpact, at, 1f, 0.45f);
        SoundFX.Play(SoundFX.Clip.Roar, at, 1f, 0.7f);
        CameraShake.Add(1.2f);
        Lightning(at);
        SteamFX.Burst(at + Vector3.up * Height * 0.5f, Height * 0.5f, 120);
        var go = new GameObject("Shifter_TheHollow");
        go.SetActive(false);
        go.transform.position = at; go.transform.rotation = Quaternion.LookRotation(fwd); facing = go.transform.rotation;
        TitanTraits t = TitanTraits.Random(TitanType.Wanderer, 3303);
        t.height = Height; t.build = Build.Muscular; t.hunch = 0f; t.quirk = Quirk.SlowBlink;
        titan = go.AddComponent<TitanBody>();
        titan.modelName = "PrimalHollow";   // Rhea's titan, now yours
        titan.traits = t; titan.height = Height; titan.randomiseLook = false; titan.testWalkInCircle = false; titan.respawnAfterDeath = false;
        titan.ExternalDrive = true;
        go.SetActive(true);
        foreach (var c in go.GetComponentsInChildren<Collider>()) c.enabled = false;
        rb = go.GetComponent<Rigidbody>();
        if (rb != null) { rb.isKinematic = true; rb.interpolation = RigidbodyInterpolation.Interpolate; }
        // you: hidden in the nape, carried along, untouchable; the titan takes the blows
        foreach (var h in player.GetComponents<GrappleHook>()) { h.Release(); h.Locked = true; }
        player.Body.linearVelocity = Vector3.zero; player.Body.isKinematic = true;
        foreach (var c in player.GetComponentsInChildren<Collider>()) c.enabled = false;
        hidden = player.GetComponentsInChildren<Renderer>(true);
        wasOn = new bool[hidden.Length];
        for (int i = 0; i < hidden.Length; i++) { wasOn[i] = hidden[i].enabled; hidden[i].enabled = false; }
        player.ExternalControl = true;
        PlayerHealth.Redirect = TakeBlow;
        strength = MaxStrength; timeLeft = Duration; hits.Clear();
        cam = FindAnyObjectByType<PlayerCamera>();
        if (cam != null) { savedChase = cam.chaseDistance; savedExtra = cam.chaseExtraAtSpeed; savedPivot = cam.pivotOffset; cam.chaseDistance = Height * 0.85f; cam.chaseExtraAtSpeed = 2f; cam.pivotOffset = new Vector3(0f, 2f, 0f); }
        Debug.Log("[Shifter] transformed");
    }

    /// <summary>Out of the nape in a burst of steam. 'Clean' = by choice (a shorter cooldown).</summary>
    void Release(bool clean)
    {
        if (held != null) LetGo();
        Vector3 nape = titan != null && titan.NapeTransform != null ? titan.NapeTransform.position : player.transform.position;
        Vector3 back = titan != null ? -titan.transform.forward : Vector3.back;
        if (titan != null)
        {
            SteamFX.Burst(titan.transform.position + Vector3.up * Height * 0.5f, Height * 0.6f, 140);
            Destroy(titan.gameObject, 0.05f);
        }
        titan = null; rb = null;
        PlayerHealth.Redirect = null;
        foreach (var h in player.GetComponents<GrappleHook>()) h.Locked = false;
        foreach (var c in player.GetComponentsInChildren<Collider>()) c.enabled = true;
        if (hidden != null) for (int i = 0; i < hidden.Length; i++) if (hidden[i] != null) hidden[i].enabled = wasOn[i];
        hidden = null;
        player.ExternalControl = false;
        player.Body.isKinematic = false;
        player.Body.position = nape + back * 2f; player.transform.position = player.Body.position;
        player.Body.linearVelocity = back * 8f + Vector3.up * 9f;
        player.Launch();
        if (cam != null) { cam.chaseDistance = savedChase; cam.chaseExtraAtSpeed = savedExtra; cam.pivotOffset = savedPivot; cam.ReapplyBodyHiding(); }
        cooldownLeft = clean ? Cooldown : Cooldown * 1.6f;
        SoundFX.Play(SoundFX.Clip.Steam, nape, 1f, 0.8f);
        Debug.Log($"[Shifter] released ({(clean ? "by choice" : "the titan gave out")}), kills {Kills}");
    }

    void LateUpdate()
    {
        // the camera and the avatar switch body parts back on as they see fit; inside the nape nothing of you shows
        if (titan != null && hidden != null) foreach (var r in hidden) if (r != null && r.enabled) r.enabled = false;
    }

    bool TakeBlow(float damage)
    {
        if (titan == null) return false;
        strength -= damage * 0.4f;
        CameraShake.Add(0.25f);
        return true;
    }

    // ------------------------------------------------------------------ as a titan
    void Control(float dt, UnityEngine.InputSystem.Keyboard kb)
    {
        if (timeLeft > Duration - 1.5f) foreach (var c in titan.GetComponentsInChildren<Collider>()) if (c.enabled) c.enabled = false;   // built after spawn
        Vector2 m = UseTestMove ? TestMove : (input != null ? input.Move : Vector2.zero);
        bool run = TestRun || (input != null && input.ReelHeld);
        var mouse = UnityEngine.InputSystem.Mouse.current;
        bool punchL = TestPunchLeft || (kb != null && kb.qKey.wasPressedThisFrame) || (mouse != null && mouse.leftButton.wasPressedThisFrame && input != null && input.MouseCaptured);
        bool punchR = TestPunchRight || (kb != null && kb.eKey.wasPressedThisFrame) || (mouse != null && mouse.rightButton.wasPressedThisFrame && input != null && input.MouseCaptured);
        bool roar = TestRoar || (kb != null && kb.fKey.wasPressedThisFrame);
        bool grabKey = TestGrab || (kb != null && kb.rKey.wasPressedThisFrame);
        TestPunchLeft = TestPunchRight = TestRoar = TestGrab = false;
        // walk relative to the camera; turn heavily, the way a giant turns
        Vector3 f = Camera.main != null ? Camera.main.transform.forward : titan.transform.forward; f.y = 0f; f.Normalize();
        Vector3 r = new Vector3(f.z, 0f, -f.x);
        Vector3 wish = UseTestMove && TestWorldDir.sqrMagnitude > 0.001f ? Flat(TestWorldDir).normalized * Mathf.Clamp01(m.magnitude) : Vector3.ClampMagnitude(f * m.y + r * m.x, 1f);
        // a 30 m body covers ground fast: a stride of ~10 m walking, a flat-out run of ~26 m/s
        float want = wish.magnitude * (run ? RunSpeed : WalkSpeed);
        if (punchT >= 0f) want *= 0.35f;
        curSpeed = Mathf.MoveTowards(curSpeed, want, (want > curSpeed ? 14f : 30f) * dt);
        float speed = curSpeed;
        if (wish.sqrMagnitude > 0.01f)
            facing = Quaternion.RotateTowards(facing, Quaternion.LookRotation(wish), (run ? 150f : 230f) * dt);
        if (run && curSpeed > WalkSpeed + 2f && Time.time > nextStomp) { nextStomp = Time.time + Height * 0.9f / Mathf.Max(curSpeed, 1f); CameraShake.Add(0.12f); SoundFX.Play(SoundFX.Clip.BigImpact, titan.transform.position, 0.6f, 0.5f); }
        // the rigidbody owns the pose (interpolated): turn it through the body, not the transform
        if (rb != null) rb.MoveRotation(facing); titan.transform.rotation = facing;
        titan.CurrentSpeed = speed / (Height / 9f);   // the body's walk cycle scales with height
        Vector3 fw = facing * Vector3.forward;
        Vector3 next = titan.transform.position + fw * speed * Mathf.Clamp01(Vector3.Dot(fw, wish.normalized) + 0.3f) * dt;
        next += Separation(next);
        next = Wade(titan.transform.position, next);
        next.y = GroundAt(next);
        if (rb != null) rb.MovePosition(next); else titan.transform.position = next;
        // punches: wind back, drive the fist at whatever's in front, follow through
        if (held == null && grabT < 0f && punchT < 0f && (punchL || punchR)) { punchT = 0f; punchSide = punchL ? 0 : 1; punchHit = false; strikeTarget = Acquire(float.MaxValue); Debug.Log("[Shifter] punch " + (punchL ? "left" : "right") + (strikeTarget != null ? $" at {strikeTarget.name} {Flat(strikeTarget.transform.position - titan.transform.position).magnitude:0} m" : " (nothing near)")); }
        if (punchT >= 0f || grabT >= 0f) Lunge(dt);
        if (punchT >= 0f) Punch(dt);
        else { titan.armWeight[0] = Mathf.MoveTowards(titan.armWeight[0], 0f, dt * 3f); titan.armWeight[1] = Mathf.MoveTowards(titan.armWeight[1], 0f, dt * 3f); }
        // R: grab the nearest titan in reach; R again crushes it in your fist; a punch while holding throws it
        if (grabKey) { if (held != null) Crush(); else if (grabT < 0f) { grabT = 0f; strikeTarget = Acquire(Height * 1.35f); } }
        if (grabT >= 0f) Reach(dt);
        if (held != null) Hold(dt, punchL || punchR);
        roarCooldown -= dt;
        if (roar && roarCooldown <= 0f) Roar();
        if (roarT >= 0f) { roarT += dt; titan.jawOpen = Mathf.Sin(Mathf.Clamp01(roarT / 1.4f) * Mathf.PI); if (roarT > 1.4f) { roarT = -1f; titan.jawOpen = 0f; } }
        // you ride in the nape: the camera follows you there
        if (titan.NapeTransform != null)
        {
            player.Body.position = titan.NapeTransform.position - titan.transform.forward * 1.2f;
            player.transform.position = player.Body.position;
        }
    }

    void Punch(float dt)
    {
        const float wind = 0.22f, strike = 0.18f, recover = 0.3f;
        punchT += dt;
        int i = punchSide;
        Transform shoulder = i == 0 ? titan.ShoulderLeft : titan.ShoulderRight;
        Vector3 target = titan.transform.position + titan.transform.forward * Height * 0.45f + Vector3.up * Height * 0.62f;
        TitanBody victim = strikeTarget != null && !strikeTarget.IsDead ? strikeTarget : null;
        if (victim != null) target = (victim.Chest != null ? victim.Chest.position : victim.transform.position + Vector3.up * victim.height * 0.6f);
        Vector3 local = titan.Chest.InverseTransformDirection(target - shoulder.position);
        Quaternion aim = Quaternion.FromToRotation(Vector3.down, local.normalized);
        Quaternion back = Quaternion.Euler(30f, 0f, (i == 0 ? -1f : 1f) * 70f);
        titan.armWeight[i] = 1f;
        float low = victim != null ? Mathf.Clamp01(1f - victim.height / Height) * 0.85f : 0f;
        titan.crouchWeight = Mathf.MoveTowards(titan.crouchWeight, low, dt * 4f);
        if (punchT < wind) { titan.shoulderPose[i] = Quaternion.Slerp(Quaternion.identity, back, punchT / wind); titan.elbowPose[i] = Quaternion.Euler(-95f, 0f, 0f); }
        else if (punchT < wind + strike)
        {
            float k = (punchT - wind) / strike;
            titan.shoulderPose[i] = Quaternion.Slerp(back, aim, k);
            titan.elbowPose[i] = Quaternion.Slerp(Quaternion.Euler(-95f, 0f, 0f), Quaternion.Euler(-6f, 0f, 0f), k);
            if (!punchHit && k > 0.6f) { punchHit = true; Land(i); }
        }
        else if (punchT < wind + strike + recover) titan.armWeight[i] = Mathf.Lerp(1f, 0f, (punchT - wind - strike) / recover);
        else { punchT = -1f; titan.armWeight[i] = 0f; }
        if (punchT < 0f || punchT > wind + strike) titan.crouchWeight = Mathf.MoveTowards(titan.crouchWeight, 0f, dt * 2f);
    }

    void Land(int side)
    {
        Transform hand = side == 0 ? titan.HandLeftT : titan.HandRightT;
        Vector3 fist = hand != null ? hand.position : titan.transform.position + titan.transform.forward * Height * 0.4f + Vector3.up * Height * 0.6f;
        // the arm was aimed at the nearest titan in front; if it's within arm's reach, the blow lands
        TitanBody victim = strikeTarget != null && !strikeTarget.IsDead && Flat(strikeTarget.transform.position - titan.transform.position).magnitude < Height * 0.8f ? strikeTarget : null;
        TitanPart.PartType where = TitanPart.PartType.Body;
        if (victim != null)
        {
            // which part of it took the fist: the closest of its parts to the fist
            float best = float.MaxValue;
            foreach (var part in victim.GetComponentsInChildren<TitanPart>())
            {
                var c = part.GetComponent<Collider>(); if (c == null) continue;
                float d = Vector3.Distance(c.ClosestPoint(fist), fist);
                if (d < best) { best = d; where = part.type; }
            }
        }
        if (victim == null) { SoundFX.Play(SoundFX.Clip.Whoosh, fist, 0.8f, 0.5f); Debug.Log("[Shifter] punch missed"); return; }
        hits.TryGetValue(victim, out int n); n++; hits[victim] = n;
        SoundFX.Play(SoundFX.Clip.BigImpact, fist, 1f, 0.8f);
        SoundFX.Play(SoundFX.Clip.Crunch, fist, 1f, 0.7f);
        CameraShake.Add(0.45f);
        BloodFX.Spray(fist, (fist - titan.transform.position).normalized, 2.5f, 60, true);
        // a body blow breaks something; a titan that's down (two hits taken) dies to the next, or to any blow on the nape/head
        bool down = victim.BothLegsCut || n >= 3;
        if (down || where == TitanPart.PartType.Nape || (where == TitanPart.PartType.Head && n >= 2))
        {
            victim.Kill((victim.transform.position - titan.transform.position).normalized);
            Kills++;
            Debug.Log($"[Shifter] crushed {victim.name} ({where}, hit {n})");
            return;
        }
        var cut = n == 1 ? (side == 0 ? TitanPart.PartType.ArmRight : TitanPart.PartType.ArmLeft) : (Random.value < 0.5f ? TitanPart.PartType.LegLeft : TitanPart.PartType.LegRight);
        if (where == TitanPart.PartType.Head) cut = Random.value < 0.5f ? TitanPart.PartType.EyeLeft : TitanPart.PartType.EyeRight;
        victim.CutPart(cut);
        // and it's shoved back
        var vrb = victim.GetComponent<Rigidbody>();
        if (vrb != null) vrb.MovePosition(victim.transform.position + Flat(victim.transform.position - titan.transform.position).normalized * 3f);
        Debug.Log($"[Shifter] hit {victim.name} ({where}) -> {cut}");
    }

    // ------------------------------------------------------------------ grab, crush, throw
    void Reach(float dt)
    {
        // the right arm sweeps out and down at the nearest titan in front; it closes on it at the end of the reach
        const float reach = 0.42f;
        grabT += dt;
        TitanBody target = strikeTarget != null && !strikeTarget.IsDead ? strikeTarget : null;
        Vector3 aimAt = target != null ? (target.Chest != null ? target.Chest.position : target.transform.position + Vector3.up * target.height * 0.6f)
                                       : titan.transform.position + titan.transform.forward * Height * 0.4f + Vector3.up * Height * 0.4f;
        Vector3 local = titan.Chest.InverseTransformDirection(aimAt - titan.ShoulderRight.position);
        titan.armWeight[1] = 1f;
        titan.shoulderPose[1] = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(Vector3.down, local.normalized), Mathf.Clamp01(grabT / reach));
        titan.elbowPose[1] = Quaternion.Euler(-15f, 0f, 0f);
        float low = target != null ? Mathf.Clamp01(1f - target.height / Height) * 0.9f : 0.3f;
        titan.crouchWeight = Mathf.MoveTowards(titan.crouchWeight, low, dt * 4f);
        if (grabT < reach) return;
        grabT = -1f;
        if (target == null || Flat(target.transform.position - titan.transform.position).magnitude > Height * 0.8f || target.height > Height * 1.35f)
        {
            SoundFX.Play(SoundFX.Clip.Whoosh, titan.HandRightT != null ? titan.HandRightT.position : titan.transform.position, 0.8f, 0.5f);
            Debug.Log("[Shifter] grab missed" + (target != null ? $" ({target.name} {Flat(target.transform.position - titan.transform.position).magnitude:0} m, {target.height:0} m tall)" : " (nothing in reach)"));
            return;
        }
        held = target;
        heldAI = target.GetComponent<TitanAI>();
        if (heldAI != null) heldAI.enabled = false;
        target.ExternalDrive = true; target.CurrentSpeed = 0f;
        var hrb = target.GetComponent<Rigidbody>(); if (hrb != null) hrb.isKinematic = true;
        foreach (var c in target.GetComponentsInChildren<Collider>()) if (!c.isTrigger) c.enabled = false;
        SoundFX.Play(SoundFX.Clip.Crunch, titan.HandRightT.position, 1f, 0.6f);
        CameraShake.Add(0.35f);
        Debug.Log($"[Shifter] grabbed {target.name}");
    }

    void Hold(float dt, bool throwIt)
    {
        if (held == null || held.IsDead) { LetGo(); return; }
        titan.crouchWeight = Mathf.MoveTowards(titan.crouchWeight, 0f, dt * 2f);
        // fist up beside the face, the titan dangling from it, kicking
        titan.armWeight[1] = 1f;
        titan.shoulderPose[1] = Quaternion.Slerp(titan.shoulderPose[1], Quaternion.FromToRotation(Vector3.down, new Vector3(0.35f, 0.35f, 0.85f).normalized), dt * 6f);
        titan.elbowPose[1] = Quaternion.Slerp(titan.elbowPose[1], Quaternion.Euler(-70f, 0f, 0f), dt * 6f);
        Transform hand = titan.HandRightT;
        if (hand != null)
        {
            // gripped round the chest: the root (its feet) hangs 0.62 of its height below the fist
            Vector3 to = hand.position - Vector3.up * held.height * 0.62f + titan.transform.forward * held.height * 0.05f;
            Place(held, Vector3.Lerp(held.transform.position, to, 1f - Mathf.Exp(-20f * dt)), Quaternion.Slerp(held.transform.rotation, Quaternion.LookRotation(-Flat(titan.transform.forward).normalized), dt * 5f));
        }
        held.armWeight[0] = held.armWeight[1] = 1f;
        float k = Time.time * 7f;
        held.shoulderPose[0] = Quaternion.Euler(-60f + Mathf.Sin(k) * 30f, 0f, 30f); held.shoulderPose[1] = Quaternion.Euler(-60f + Mathf.Sin(k + 1.7f) * 30f, 0f, -30f);
        if (throwIt) Throw();
    }

    void Crush()
    {
        if (held == null) return;
        var v = held;
        Vector3 at = titan.HandRightT != null ? titan.HandRightT.position : v.transform.position;
        BloodFX.Spray(at, Vector3.up, 3.5f, 120, true);
        SteamFX.Burst(at, Height * 0.12f, 60);
        SoundFX.Play(SoundFX.Clip.Crunch, at, 1f, 0.5f);
        SoundFX.Play(SoundFX.Clip.BigImpact, at, 1f, 0.7f);
        CameraShake.Add(0.6f);
        LetGo();
        v.Kill(Vector3.down);
        Kills++; Crushed++;
        Debug.Log($"[Shifter] crushed {v.name} in its fist");
    }

    void Throw()
    {
        if (held == null) return;
        var v = held;
        Vector3 vel = titan.transform.forward * 34f + Vector3.up * 14f;
        LetGo(keepDriven: true);
        thrown.Add((v, vel));
        Thrown++;
        SoundFX.Play(SoundFX.Clip.Whoosh, v.transform.position, 1f, 0.4f);
        Debug.Log($"[Shifter] threw {v.name}");
    }

    void LetGo(bool keepDriven = false)
    {
        var v = held; held = null;
        titan.armWeight[1] = 0f;
        if (v == null) return;
        if (!keepDriven)
        {
            if (heldAI != null && !v.IsDead) heldAI.enabled = true;
            v.ExternalDrive = false;
            var hrb = v.GetComponent<Rigidbody>(); if (hrb != null) hrb.isKinematic = false;
            foreach (var c in v.GetComponentsInChildren<Collider>()) c.enabled = true;
        }
        heldAI = null;
    }

    void FixedUpdate()
    {
        // thrown titans fly, then hit the ground hard: houses under them collapse and they don't get up
        for (int i = thrown.Count - 1; i >= 0; i--)
        {
            var (b, v) = thrown[i];
            if (b == null) { thrown.RemoveAt(i); continue; }
            v += Physics.gravity * Time.fixedDeltaTime;
            Vector3 p = b.transform.position + v * Time.fixedDeltaTime;
            Quaternion rot = Quaternion.Slerp(b.transform.rotation, Quaternion.LookRotation(Flat(v).sqrMagnitude > 0.1f ? Flat(v).normalized : b.transform.forward) * Quaternion.Euler(-60f, 0f, 0f), Time.fixedDeltaTime * 2f);
            float g = GroundAt(p);
            if (p.y <= g && v.y < 0f)
            {
                p.y = g;
                Place(b, p, b.transform.rotation);
                b.CrushUnder(p, Flat(v), b.height * 0.5f);
                BloodFX.Spray(p + Vector3.up, Vector3.up, 2.5f, 60, true);
                SoundFX.Play(SoundFX.Clip.BigImpact, p, 1f, 0.6f);
                CameraShake.Add(0.4f);
                if (!b.IsDead) { b.Kill(Flat(v).normalized); Kills++; }
                thrown.RemoveAt(i);
                continue;
            }
            Place(b, p, rot);
            thrown[i] = (b, v);
        }
    }

    /// <summary>The titan a punch or grab is meant for: the nearest one within ~45 m that isn't behind you,
    /// favouring the one you're facing (a player's aim with a 30 m body is rough; the body does the fine aiming).</summary>
    TitanBody Acquire(float maxHeight)
    {
        TitanBody best = null; float bs = float.MaxValue;
        Vector3 fw = Flat(titan.transform.forward).normalized;
        foreach (var b in FindObjectsByType<TitanBody>(FindObjectsSortMode.None))
        {
            if (b == titan || b.IsDead || b == held || b.height > maxHeight) continue;
            Vector3 d = Flat(b.transform.position - titan.transform.position);
            float dist = d.magnitude; if (dist > Height * 1.5f) continue;
            float dot = dist > 0.1f ? Vector3.Dot(d / dist, fw) : 1f;
            if (dot < -0.25f) continue;
            float score = dist * (1.6f - dot);   // near and in front first
            if (score < bs) { bs = score; best = b; }
        }
        return best;
    }

    /// <summary>During a punch's wind-up or a grab's reach the body squares up to the target and steps in to arm's length.</summary>
    void Lunge(float dt)
    {
        if (strikeTarget == null || strikeTarget.IsDead || held != null) return;
        Vector3 d = Flat(strikeTarget.transform.position - titan.transform.position);
        float dist = d.magnitude; if (dist < 0.1f) return;
        facing = Quaternion.RotateTowards(facing, Quaternion.LookRotation(d / dist), 540f * dt);
        if (rb != null) rb.MoveRotation(facing); titan.transform.rotation = facing;
        float want = Height * 0.42f;
        if (dist > want)
        {
            Vector3 next = titan.transform.position + d / dist * Mathf.Min(dist - want, 32f * dt);
            next = Wade(titan.transform.position, next); next.y = GroundAt(next);
            if (rb != null) rb.MovePosition(next); else titan.transform.position = next;
        }
    }

    /// <summary>Move a titan we're carrying: its kinematic, interpolated body owns the pose, so set both.</summary>
    static void Place(TitanBody b, Vector3 pos, Quaternion rot)
    {
        var brb = b.GetComponent<Rigidbody>();
        if (brb != null) { brb.interpolation = RigidbodyInterpolation.None; brb.position = pos; brb.rotation = rot; }
        b.transform.SetPositionAndRotation(pos, rot);
    }

    void Roar()
    {
        roarCooldown = 8f; roarT = 0f;
        SoundFX.Play(SoundFX.Clip.Roar, titan.transform.position, 1f, 0.55f);
        CameraShake.Add(0.8f);
        foreach (var b in FindObjectsByType<TitanBody>(FindObjectsSortMode.None))
        {
            if (b == titan || b.IsDead) continue;
            if (Vector3.Distance(b.transform.position, titan.transform.position) > Height * 2.5f) continue;
            var ai = b.GetComponent<TitanAI>(); if (ai != null) ai.Stagger(2.2f);
        }
    }

    // ------------------------------------------------------------------ helpers
    TitanBody Nearest(float range, float maxHeight = float.MaxValue)
    {
        TitanBody best = null; float bd = range;
        foreach (var b in FindObjectsByType<TitanBody>(FindObjectsSortMode.None))
        {
            if (b == titan || b.IsDead || b.height > maxHeight || b == held) continue;
            Vector3 d = b.transform.position - titan.transform.position; d.y = 0f;
            if (Vector3.Dot(d.normalized, titan.transform.forward) < 0.3f) continue;   // in front of you
            if (d.magnitude < bd) { bd = d.magnitude; best = b; }
        }
        return best;
    }

    Vector3 Separation(Vector3 next)
    {
        // giants don't walk through each other
        Vector3 push = Vector3.zero;
        foreach (var b in FindObjectsByType<TitanBody>(FindObjectsSortMode.None))
        {
            if (b == titan || b.IsDead) continue;
            Vector3 d = next - b.transform.position; d.y = 0f;
            float min = (Height + b.height) * 0.16f;
            if (d.magnitude < min && d.sqrMagnitude > 0.01f) push += d.normalized * (min - d.magnitude);
        }
        return push;
    }

    /// <summary>A 30 m body doesn't pass through a city: houses, sheds and trees in its stride collapse under it;
    /// stone towers and the wall stop it (it slides along them).</summary>
    Vector3 Wade(Vector3 from, Vector3 to)
    {
        if ((to - from).sqrMagnitude < 1e-6f) return to;
        if (!Blocked(to, true)) return to;
        Vector3 d = to - from;
        Vector3 a = from + new Vector3(d.x, 0f, 0f), b = from + new Vector3(0f, 0f, d.z);
        if (!Blocked(a, false)) return a;
        if (!Blocked(b, false)) return b;
        return from;
    }

    readonly Collider[] overlap = new Collider[64];
    bool Blocked(Vector3 at, bool crush)
    {
        float g = GroundAt(at);
        Vector3 half = new Vector3(Height * 0.11f, Height * 0.22f, Height * 0.11f);
        int n = Physics.OverlapBoxNonAlloc(new Vector3(at.x, g + half.y + 1.5f, at.z) + (facing * Vector3.forward) * Height * 0.04f, half, overlap, facing, ~(1 << 2), QueryTriggerInteraction.Ignore);
        bool blocked = false;
        for (int i = 0; i < n; i++)
        {
            Collider c = overlap[i];
            if (c == null || c.attachedRigidbody != null) continue;            // titans, debris, the player
            if (c.GetComponentInParent<TitanBody>() != null) continue;
            if (c.bounds.max.y < g + 3f) continue;                              // the street, kerbs, low walls: step over
            var cr = c.GetComponentInParent<Crushable>();
            if (cr != null)
            {
                if (crush && !cr.Crushed) { cr.Crush(titan.transform.position); CameraShake.Add(0.3f); }
                continue;
            }
            blocked = true;
        }
        return blocked;
    }

    static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

    static float GroundAt(Vector3 p)
    {
        if (TitanAI.GroundAt != null) return TitanAI.GroundAt(p);
        if (Physics.Raycast(new Vector3(p.x, p.y + 4f, p.z), Vector3.down, out RaycastHit hit, 30f, ~(1 << 2), QueryTriggerInteraction.Ignore) && hit.collider.attachedRigidbody == null)
            return Mathf.Min(hit.point.y, 2f);   // the street, not a roof it's stepping through
        return 0f;
    }

    static void Lightning(Vector3 at)
    {
        // a jagged bolt from the sky to the ground, gone in a moment, and a flash of light
        var go = new GameObject("ShiftLightning");
        var lr = go.AddComponent<LineRenderer>();
        int n = 14; lr.positionCount = n;
        Vector3 top = at + Vector3.up * 160f;
        for (int i = 0; i < n; i++) { float k = i / (float)(n - 1); lr.SetPosition(i, Vector3.Lerp(top, at, k) + (i > 0 && i < n - 1 ? Random.insideUnitSphere * 6f : Vector3.zero)); }
        lr.widthMultiplier = 1.6f;
        lr.material = new Material(Shader.Find("Sprites/Default"));
        lr.startColor = lr.endColor = new Color(1f, 0.95f, 0.75f);
        var light = go.AddComponent<Light>(); light.type = LightType.Point; light.range = 200f; light.intensity = 12f; light.color = new Color(1f, 0.92f, 0.7f);
        go.transform.position = at + Vector3.up * 20f;
        Destroy(go, 0.25f);
    }

    GUIStyle style;
    void OnGUI()
    {
        if (InputReader.MenuOpen || Cutscene.Playing || !Unlocked) return;
        float h = Screen.height, w = Screen.width;
        if (style == null) style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        style.fontSize = Mathf.RoundToInt(h * 0.02f);
        float bw = h * 0.5f, bh = h * 0.018f, bx = (w - bw) * 0.5f, by = h * 0.9f;
        if (titan != null)
        {
            GUI.color = new Color(0f, 0f, 0f, 0.6f); GUI.DrawTexture(new Rect(bx - 2, by - 2, bw + 4, bh + 4), Texture2D.whiteTexture);
            GUI.color = new Color(0.85f, 0.3f, 0.2f); GUI.DrawTexture(new Rect(bx, by, bw * Mathf.Clamp01(strength / MaxStrength), bh), Texture2D.whiteTexture);
            GUI.color = new Color(1f, 0.85f, 0.5f); GUI.DrawTexture(new Rect(bx, by + bh + 3, bw * Mathf.Clamp01(timeLeft / Duration), 3), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(bx, by - h * 0.035f, bw, h * 0.03f), "THE HOLLOW   ·   Shift run   Q/E punch   R grab (R again: crush, punch: throw)   F roar   T leave", style);
        }
        else
        {
            GUI.color = cooldownLeft > 0f ? new Color(1f, 1f, 1f, 0.45f) : new Color(1f, 0.85f, 0.5f, 0.95f);
            GUI.Label(new Rect(bx, by, bw, h * 0.03f), cooldownLeft > 0f ? $"The heart is spent: {cooldownLeft:0} s" : "T: become the Hollow", style);
            GUI.color = Color.white;
        }
    }
}
