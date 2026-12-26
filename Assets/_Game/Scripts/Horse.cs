using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A Hookwarden's horse (brief: "Horses: whistle to call your horse; ride across the plains and leap from the
/// saddle into a swing"). Rigged bay horse from Resources/Animals/Horse: walk and trot are skeletal clips, the
/// canter and gallop play the model's 24-pose gallop morph cycle. It follows the ground, never walks through
/// buildings or trees (it stops and turns instead), and comes at a gallop when called.
///
/// Controls: G or CALL whistles; V or HORSE mounts and dismounts within a few metres. In the saddle: W/S (stick
/// up/down) speeds up and slows, A/D (stick sideways) steers, Shift for a flat-out gallop. Fire a hook or press
/// Space to leap out of the saddle with the horse's speed.
/// </summary>
public class Horse : MonoBehaviour
{
    public static Horse Active;          // the player's horse in this mission (CALL/HORSE buttons show while it exists)
    public static bool Ridden => Active != null && Active.rider != null;

    // Speeds (m/s), close to real horses: walk 1.7, trot 4, canter 8, gallop 14.
    public const float WalkSpeed = 1.8f, TrotSpeed = 4.2f, CanterSpeed = 9f, GallopSpeed = 13f, SprintSpeed = 19f;   // m/s; a racehorse flat out is ~19
    const float SeatHeight = 1.5f;       // metres from the ground to the saddle seat for a 16-hand horse

    Transform model, seat, rig, headBone;
    LineRenderer[] reins;
    Animation anim;
    readonly List<(SkinnedMeshRenderer r, int[] idx)> gallopShapes = new List<(SkinnedMeshRenderer, int[])>();
    string clipIdle, clipWalk, clipTrot, clipGallop;
    float speed, targetSpeed, yawRate, gallopPhase, gallopBlend, stepTimer, snortTimer = 6f;
    Vector3 velocity;
    PlayerController rider;
    PlayerController player;
    bool called;
    float callTime;
    public float Speed => speed;
    public string Gait { get; private set; } = "idle";
    public bool Called => called;
    public Vector3 Velocity => velocity;
    public static int ObstacleMask = ~(1 << 2);   // everything solid except Ignore Raycast (the horse itself, debris, the player while riding)

    /// <summary>Puts the horse in the world at `pos` facing `forward`.</summary>
    public static Horse Spawn(Vector3 pos, Vector3 forward)
    {
        var prefab = Resources.Load<GameObject>("Animals/Horse/Horse");
        var root = new GameObject("Horse");
        root.transform.position = pos;
        root.transform.rotation = Quaternion.LookRotation(Flat(forward), Vector3.up);
        var h = root.AddComponent<Horse>();
        if (prefab != null) h.Build(Instantiate(prefab, root.transform));
        else Debug.LogWarning("[Horse] model missing: Resources/Animals/Horse/Horse");
        Active = h;
        return h;
    }

    static Vector3 Flat(Vector3 v) { v.y = 0f; return v.sqrMagnitude < 1e-4f ? Vector3.forward : v.normalized; }

    void Build(GameObject m)
    {
        pitchPivot = new GameObject("Pitch").transform; pitchPivot.SetParent(transform, false);
        model = m.transform;
        model.SetParent(pitchPivot, false);
        model.localPosition = Vector3.zero; model.localRotation = Quaternion.identity; model.localScale = Vector3.one;
        rig = Find(model, "HorseRig");
        headBone = Find(model, "Head");
        { string chain = ""; for (var t = headBone; t != null && t != model; t = t.parent) chain += t.name + " < "; Debug.Log("[Horse] head chain: " + chain); }
        { string rs = ""; foreach (var r in model.GetComponentsInChildren<Renderer>(true)) rs += r.name + "(" + string.Join(",", System.Array.ConvertAll(r.sharedMaterials, mm => mm != null ? mm.name : "-")) + ") "; Debug.Log("[Horse] renderers: " + rs); }
        seat = Find(model, "RiderSeat");
        // Face +Z: the head must be in front of the pelvis.
        Transform head = Find(model, "Head"), pelvis = Find(model, "Pelvis");
        if (head != null && pelvis != null)
        {
            Vector3 d = Flat(transform.InverseTransformDirection(head.position - pelvis.position));
            model.localRotation = Quaternion.FromToRotation(d, Vector3.forward);
        }
        // Scale: the saddle seat sits SeatHeight above the hooves.
        float low = LowestHoof();
        if (seat != null)
        {
            float hgt = seat.position.y - low;
            if (hgt > 0.1f) model.localScale = Vector3.one * (SeatHeight / hgt);
        }
        low = LowestHoof();
        model.position += Vector3.up * (transform.position.y - low);
        // Materials: coat (texture + normal), mane, leather, blanket in Hookwarden crimson, iron.
        var coat = Resources.Load<Texture2D>("Animals/Horse/Textures/HorseCoat");
        var coatN = Resources.Load<Texture2D>("Animals/Horse/Textures/HorseCoat_normal");
        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        foreach (var r in model.GetComponentsInChildren<Renderer>(true))
        {
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                string n = mats[i] != null ? mats[i].name : "";
                var mat = new Material(lit) { name = n };
                if (n.Contains("Coat")) { mat.SetTexture("_BaseMap", coat); if (coatN != null) { mat.SetTexture("_BumpMap", coatN); mat.EnableKeyword("_NORMALMAP"); mat.SetFloat("_BumpScale", 0.35f); } mat.SetFloat("_Smoothness", 0.42f); mat.color = Profile.EquippedColour(Profile.Slot.Horse); }
                else if (n.Contains("Mane")) { mat.color = new Color(0.035f, 0.03f, 0.028f); mat.SetFloat("_Smoothness", 0.35f); }
                else if (n.Contains("Blanket")) { mat.color = new Color(0.42f, 0.07f, 0.06f); mat.SetFloat("_Smoothness", 0.12f); }
                else if (n.Contains("Iron")) { mat.color = new Color(0.45f, 0.44f, 0.42f); mat.SetFloat("_Metallic", 0.85f); mat.SetFloat("_Smoothness", 0.55f); }
                else if (n.Contains("eyes") || n.Contains("Eye")) { mat.color = new Color(0.03f, 0.02f, 0.015f); mat.SetFloat("_Smoothness", 0.9f); }
                else { mat.color = new Color(0.20f, 0.12f, 0.07f); mat.SetFloat("_Smoothness", 0.38f); }   // leather
                mats[i] = mat;
            }
            r.sharedMaterials = mats;
            if (r is SkinnedMeshRenderer smr)
            {
                smr.updateWhenOffscreen = true;
                var mesh = smr.sharedMesh;
                if (mesh != null && mesh.blendShapeCount >= 24)
                {
                    var idx = new int[24];
                    bool ok = true;
                    for (int k = 0; k < 24; k++) { idx[k] = mesh.GetBlendShapeIndex("Gallop_" + k.ToString("00")); if (idx[k] < 0) ok = false; }
                    if (ok) gallopShapes.Add((smr, idx));
                }
            }
        }
        anim = model.GetComponentInChildren<Animation>();
        if (anim != null)
        {
            anim.cullingType = AnimationCullingType.AlwaysAnimate;
            foreach (AnimationState st in anim)
            {
                string n = st.name;
                st.wrapMode = WrapMode.Loop;
                if (n.EndsWith("Idle")) clipIdle = n; else if (n.EndsWith("Walk")) clipWalk = n;
                else if (n.EndsWith("Trot")) clipTrot = n; else if (n.Contains("Gallop")) clipGallop = n;
            }
            if (clipIdle != null) anim.Play(clipIdle);
        }
        // A capsule so hooks, titans and the camera treat it as solid (the horse moves itself, kinematically).
        var cap = gameObject.AddComponent<CapsuleCollider>();
        cap.direction = 2; cap.radius = 0.45f; cap.height = 2.4f; cap.center = new Vector3(0f, 1.25f, 0f);
        var rb = gameObject.AddComponent<Rigidbody>(); rb.isKinematic = true; rb.interpolation = RigidbodyInterpolation.Interpolate;
        gameObject.layer = 2;   // ignore raycasts: hooks and aim pass through it, the ground checks never hit it
        // Real hair for the mane and tail (cards), in place of the sculpted clumps.
        SkinnedMeshRenderer clumps = null, coatSkin = null;
        foreach (var r in model.GetComponentsInChildren<SkinnedMeshRenderer>(true)) { if (r.name.ToLowerInvariant().Contains("mane")) clumps = r; if (r.name == "Horse") coatSkin = r; }
        if (clumps != null) gameObject.AddComponent<HorseHair>().Build(this, model, clumps, coatSkin, Find(model, "Head"), Find(model, "Neck2"), Find(model, "Neck1"), Find(model, "Pelvis"));
        Debug.Log($"[Horse] built: scale {model.localScale.x:0.00}, clips {clipIdle}/{clipWalk}/{clipTrot}/{clipGallop}, gallop morphs on {gallopShapes.Count} meshes, seat {(seat != null)}");
    }

    float LowestHoof()
    {
        float low = float.MaxValue;
        foreach (var n in new[] { "FL_Pastern", "FR_Pastern", "RL_Pastern", "RR_Pastern" })
        {
            var t = Find(model, n); if (t == null) continue;
            // the pastern bone's tail is the hoof; its child (if any) or the bone itself plus its length
            Vector3 tip = t.childCount > 0 ? t.GetChild(0).position : t.position + (t.position - t.parent.position).normalized * 0.12f;
            low = Mathf.Min(low, tip.y, t.position.y - 0.15f * model.lossyScale.y);
        }
        return low == float.MaxValue ? transform.position.y : low;
    }

    static Transform Find(Transform t, string name)
    {
        if (t.name == name || t.name.EndsWith(":" + name)) return t;
        for (int i = 0; i < t.childCount; i++) { var r = Find(t.GetChild(i), name); if (r != null) return r; }
        return null;
    }

    void OnDestroy() { if (Active == this) Active = null; if (rider != null) Dismount(Vector3.zero); }

    // ------------------------------------------------------------------ control
    public bool CanMount(PlayerController p) => p != null && rider == null && Vector3.Distance(p.transform.position, transform.position) < 3.6f;

    public void Mount(PlayerController p)
    {
        if (p == null || rider != null) return;
        rider = p;
        foreach (var h in p.GetComponents<GrappleHook>()) h.Release();
        p.Body.linearVelocity = Vector3.zero;
        p.Body.isKinematic = true;
        foreach (var c in p.GetComponentsInChildren<Collider>()) c.enabled = false;
        p.RideSeat = seat != null ? seat : transform;
        PlayerAvatar.Riding = true;
        called = false;
        SoundFX.PlayFile("horse_snort", transform.position + transform.forward * 1.5f, 0.6f, 1f, 3f);
        Debug.Log("[Horse] mounted");
    }

    /// <summary>Out of the saddle with this extra velocity (a leap keeps the horse's speed).</summary>
    public void Dismount(Vector3 extra)
    {
        if (rider == null) return;
        var p = rider; rider = null;
        if (reins != null) foreach (var lr in reins) if (lr != null) lr.enabled = false;
        p.RideSeat = null;
        PlayerAvatar.Riding = false; PlayerAvatar.RideGait = 0f;
        foreach (var c in p.GetComponentsInChildren<Collider>()) c.enabled = true;
        if (extra == Vector3.zero)
        {
            // Step off on the left side, on the ground.
            Vector3 side = transform.position - transform.right * 1.2f;
            if (Physics.Raycast(side + Vector3.up * 3f, Vector3.down, out RaycastHit hit, 8f, ~(1 << 2), QueryTriggerInteraction.Ignore)) side.y = hit.point.y;
            p.transform.position = side + Vector3.up * 0.05f;
        }
        p.Body.isKinematic = false;
        p.Body.linearVelocity = extra;
        if (extra != Vector3.zero) p.Launch();
        Debug.Log("[Horse] dismounted" + (extra != Vector3.zero ? $" with a leap ({extra.magnitude:0} m/s)" : ""));
    }

    /// <summary>Whistle: the horse comes at a gallop and stops beside you.</summary>
    public void Call(PlayerController p)
    {
        player = p; called = true; callTime = Time.time;
        SoundFX.PlayFile("whistle", p.transform.position + Vector3.up * 1.6f, 0.7f, 1f, 2f);
        Debug.Log("[Horse] called");
    }

    void Update()
    {
        if (model == null) return;
        if (player == null) player = FindAnyObjectByType<PlayerController>();
        TouchInput.HorseButtons = true;
        var kb = UnityEngine.InputSystem.Keyboard.current;
        bool mountKey = (kb != null && kb.vKey.wasPressedThisFrame) || TouchInput.MountPressed || TestMount;
        bool callKey = (kb != null && kb.gKey.wasPressedThisFrame) || TouchInput.CallPressed || TestCall;
        TestMount = TestCall = false;
        if (InputReader.MenuOpen || Time.timeScale == 0f) mountKey = callKey = false;
        InputReader input = player != null ? player.input : null;

        if (rider != null)
        {
            if (mountKey && speed < 6f) { Dismount(Vector3.zero); }
            else if (input != null && (input.JumpPressed || input.HookLeftHeld || input.HookRightHeld || TestLeap))
            {
                // Leap from the saddle into a swing: up and forward with the horse's momentum.
                TestLeap = false;
                Dismount(velocity + Vector3.up * 6.5f + transform.forward * 1.5f);
            }
            else Ride(input);
        }
        else
        {
            if (mountKey && CanMount(player)) Mount(player);
            else if (callKey && player != null) Call(player);
            Wander();
        }
        Animate();
    }

    void LateUpdate()
    {
        if (rider == null || seat == null) return;
        // Sit the rider's hips on the seat; a little rise with each stride at speed.
        var av = rider.GetComponent<PlayerAvatar>();
        float hip = av != null ? av.HipHeight : 0.95f;
        float bob = Mathf.Sin(gallopPhase * Mathf.PI * 2f) * 0.05f * gallopBlend;
        rider.transform.position = seat.position + Vector3.up * (SeatUp + bob) - Vector3.up * hip + transform.forward * SeatBack;
        PlayerAvatar.RideGait = Mathf.Clamp01((speed - TrotSpeed) / (SprintSpeed - TrotSpeed));
        Profile.AddHorseMetres(Mathf.Abs(speed) * Time.deltaTime);
        DrawReins(av);
    }

    /// <summary>Two leather reins from the bit to the rider's hands, sagging a little, tighter at speed.</summary>
    void DrawReins(PlayerAvatar av)
    {
        if (headBone == null || av == null) return;
        if (reins == null)
        {
            reins = new LineRenderer[2];
            var mat = new Material(Shader.Find("Universal Render Pipeline/Unlit")); mat.color = new Color(0.16f, 0.1f, 0.06f);
            for (int i = 0; i < 2; i++)
            {
                var go = new GameObject("Rein" + i); go.transform.SetParent(transform, false);
                var lr = go.AddComponent<LineRenderer>(); lr.sharedMaterial = mat; lr.widthMultiplier = 0.018f; lr.positionCount = 6;
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; lr.numCapVertices = 2;
                reins[i] = lr;
            }
        }
        Vector3 bit = headBone.position + transform.forward * BitForward - transform.up * BitDown;
        for (int i = 0; i < 2; i++)
        {
            var lr = reins[i];
            lr.enabled = true;
            if (!av.HandPosition(i, out Vector3 hand)) { lr.enabled = false; continue; }
            Vector3 b = bit + transform.right * (i == 0 ? -0.07f : 0.07f);
            float sag = Mathf.Lerp(0.16f, 0.04f, Mathf.Clamp01(speed / GallopSpeed));
            for (int k = 0; k < 6; k++) { float u = k / 5f; lr.SetPosition(k, Vector3.Lerp(hand, b, u) - Vector3.up * sag * 4f * u * (1f - u)); }
        }
    }
    public static float BitForward = 0.09f, BitDown = 0.43f;

    public static bool TestMount, TestCall, TestLeap;
    public static float SeatBack = -0.12f, SeatUp = 0.06f;   // the rider's hips sit this far behind the model's seat marker (into the saddle's dip)
    /// <summary>Ground lower than this is water the horse won't walk into (the Sunken City). -9999 = no limit.</summary>
    public static float NoGoBelow = -9999f;
    public static Vector2 TestMove; public static bool TestGallop, TestWalk; public static bool UseTestMove;

    void Ride(InputReader input)
    {
        Vector2 m = UseTestMove ? TestMove : (input != null ? input.Move : Vector2.zero);
        bool sprint = UseTestMove ? TestGallop : (input != null && input.ReelHeld);
        var kb = UnityEngine.InputSystem.Keyboard.current;
        bool walk = UseTestMove ? TestWalk : (kb != null && (kb.leftCtrlKey.isPressed || kb.leftAltKey.isPressed || kb.cKey.isPressed));
        // Throttle: W gallops, Shift+W sprints flat out, Ctrl/Alt/C+W walks; a light stick trots. Back slows and steps back.
        if (m.y > 0.2f) targetSpeed = walk ? WalkSpeed : sprint ? SprintSpeed : Mathf.Lerp(TrotSpeed, GallopSpeed, (m.y - 0.2f) / 0.8f);
        else if (m.y < -0.2f) targetSpeed = speed > 0.5f ? 0f : -1.2f;
        else targetSpeed = speed > TrotSpeed + 0.5f ? TrotSpeed : (speed > WalkSpeed + 0.2f ? WalkSpeed : (Mathf.Abs(m.x) > 0.2f ? WalkSpeed : 0f));
        float turnMax = Mathf.Lerp(95f, 38f, Mathf.Clamp01(speed / SprintSpeed));
        yawRate = Mathf.MoveTowards(yawRate, m.x * turnMax, Time.deltaTime * 260f);
        Move(Time.deltaTime);
    }

    void Wander()
    {
        if (called && player != null)
        {
            Vector3 to = player.transform.position - transform.position; to.y = 0f;
            float d = to.magnitude;
            if (d < 3.2f || Time.time - callTime > 40f) { called = false; targetSpeed = 0f; }
            else
            {
                targetSpeed = d > 25f ? GallopSpeed : d > 10f ? CanterSpeed : d > 5f ? TrotSpeed : WalkSpeed;
                float ang = Vector3.SignedAngle(transform.forward, to, Vector3.up);
                yawRate = Mathf.Clamp(ang * 2.5f, -120f, 120f);
            }
        }
        else { targetSpeed = 0f; yawRate = Mathf.MoveTowards(yawRate, 0f, Time.deltaTime * 200f); }
        Move(Time.deltaTime);
    }

    void Move(float dt)
    {
        if (dt <= 0f) return;
        float acc = targetSpeed > speed ? (speed < TrotSpeed ? 3.5f : speed > GallopSpeed ? 3.2f : 4.5f) : 9f;
        speed = Mathf.MoveTowards(speed, targetSpeed, acc * dt);
        transform.rotation = Quaternion.Euler(0f, transform.eulerAngles.y + yawRate * dt, 0f);
        Vector3 fwd = transform.forward;
        Vector3 step = fwd * speed * dt;
        // Never through walls, trees or titans: probe ahead at chest height and stop short.
        if (Mathf.Abs(speed) > 0.05f)
        {
            Vector3 dir = Mathf.Sign(speed) * fwd;
            Vector3 chest = transform.position + Vector3.up * 1.1f;
            float probe = Mathf.Abs(speed) * dt + 1.6f;
            if (Physics.SphereCast(chest, 0.45f, dir, out RaycastHit hit, probe, ObstacleMask, QueryTriggerInteraction.Ignore)
                && hit.collider.attachedRigidbody != (rider != null ? rider.Body : null) && Vector3.Angle(hit.normal, Vector3.up) > 50f)
            {
                float allowed = Mathf.Max(0f, hit.distance - 1.4f);
                if (allowed < step.magnitude) { step = dir * allowed; speed = Mathf.MoveTowards(speed, 0f, 30f * dt); if (rider == null) yawRate = 90f; }
            }
        }
        Vector3 pos = transform.position + step;
        if (NoGoBelow > -9000f && Mathf.Abs(speed) > 0.05f && Ground(pos + fwd * Mathf.Sign(speed) * 1.6f, pos.y) < NoGoBelow)
        {
            // the water's edge: stop, and turn away if nobody is riding
            pos = transform.position; speed = Mathf.MoveTowards(speed, 0f, 30f * dt); if (rider == null) yawRate = 90f;
        }
        // Follow the ground: average the height under the front and back hooves, and pitch with the slope.
        float yF = Ground(pos + fwd * 1.1f, pos.y), yB = Ground(pos - fwd * 1.1f, pos.y);
        float y = (yF + yB) * 0.5f;
        pos.y = Mathf.Abs(y - pos.y) < 1.2f ? Mathf.Lerp(pos.y, y, 1f - Mathf.Exp(-20f * dt)) : y;
        velocity = (pos - transform.position) / dt;
        transform.position = pos;
        float pitch = Mathf.Atan2(yB - yF, 2.2f) * Mathf.Rad2Deg;
        if (pitchPivot != null) pitchPivot.localRotation = Quaternion.Slerp(pitchPivot.localRotation, Quaternion.Euler(Mathf.Clamp(pitch, -25f, 25f), 0f, 0f), 1f - Mathf.Exp(-8f * dt));
    }
    Transform pitchPivot;

    float Ground(Vector3 p, float cur)
    {
        if (Physics.Raycast(new Vector3(p.x, cur + 2.5f, p.z), Vector3.down, out RaycastHit hit, 8f, ObstacleMask, QueryTriggerInteraction.Ignore))
            return hit.point.y;
        return cur;
    }

    void Animate()
    {
        float dt = Time.deltaTime;
        float s = Mathf.Abs(speed);
        string want; float animSpeed = 1f;
        if (s < 0.25f) { want = clipIdle; Gait = "idle"; }
        else if (s < (WalkSpeed + TrotSpeed) * 0.5f) { want = clipWalk; animSpeed = Mathf.Max(0.4f, s / WalkSpeed); Gait = "walk"; }
        else if (s < (TrotSpeed + CanterSpeed) * 0.5f) { want = clipTrot; animSpeed = Mathf.Max(0.6f, s / TrotSpeed); Gait = "trot"; }
        else { want = clipGallop; Gait = s > (GallopSpeed + SprintSpeed) * 0.5f ? "sprint" : s > (CanterSpeed + GallopSpeed) * 0.5f ? "gallop" : "canter"; }
        bool galloping = want == clipGallop;
        gallopBlend = Mathf.MoveTowards(gallopBlend, galloping ? 1f : 0f, dt * 4f);
        if (anim != null && want != null)
        {
            if (!anim.IsPlaying(want)) anim.CrossFade(want, galloping ? 0.25f : 0.3f);
            var st = anim[want]; if (st != null) st.speed = speedSign(animSpeed);
        }
        // The morph gallop: a canter stride is ~0.6 s, a racing gallop ~0.42 s.
        float strideTime = Mathf.Lerp(0.62f, 0.4f, Mathf.InverseLerp(CanterSpeed, SprintSpeed, s));
        float prev = gallopPhase;
        gallopPhase = (gallopPhase + dt / strideTime * (gallopBlend > 0f ? 1f : 0f)) % 1f;
        float f = gallopPhase * 24f; int i0 = Mathf.FloorToInt(f) % 24, i1 = (i0 + 1) % 24; float w = f - Mathf.Floor(f);
        foreach (var g in gallopShapes)
            for (int k = 0; k < 24; k++)
                g.r.SetBlendShapeWeight(g.idx[k], (k == i0 ? (1f - w) : k == i1 ? w : 0f) * 100f * gallopBlend);
        // Hoofbeats: four per gallop stride, otherwise with the gait cadence.
        if (s > 0.3f)
        {
            float beatsPerSec = galloping ? 4f / strideTime : Gait == "trot" ? 2f * animSpeed / 0.7f : 4f * animSpeed / 1.1f;
            stepTimer -= dt * beatsPerSec;
            if (stepTimer <= 0f)
            {
                stepTimer += 1f;
                float vol = galloping ? 0.55f : 0.35f;
                SoundFX.PlayFile("hoof_" + Random.Range(0, 4), transform.position, vol, Random.Range(0.92f, 1.08f), 4f);
                if (galloping && Random.value < 0.35f) SteamFX.Burst(transform.position - transform.forward * 1.2f + Vector3.up * 0.1f, 0.6f, 3, new Color(0.6f, 0.52f, 0.4f, 0.55f));
            }
        }
        snortTimer -= dt;
        if (snortTimer <= 0f)
        {
            snortTimer = Random.Range(7f, 16f);
            SoundFX.PlayFile(s > CanterSpeed ? "horse_breath" : "horse_snort", transform.position + transform.forward * 1.6f + Vector3.up * 1.4f, 0.4f, Random.Range(0.95f, 1.05f), 3f);
        }
    }
    float speedSign(float a) => speed < 0f ? -a : a;
}
