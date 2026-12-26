using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The player's character: a Hookwarden recruit in the crimson cloak (brief: "You (customisable),
/// crimson Hookwarden cloak"). Original look: charcoal coat, slate trousers, brass sash, twin tanks on the back. Built from simple shapes with toon shading, replacing the capsule,
/// with procedural animation: running, swinging and flying poses, the cloak streaming out with
/// speed, blade slashes and struggling when grabbed. Real VRoid/Mixamo models replace this later.
/// Added to the player automatically by GameBootstrap.
/// </summary>
[DefaultExecutionOrder(95)] // after movement and health, before the camera
public class PlayerAvatar : MonoBehaviour
{
    [Header("Look (customisable)")]
    public Color cloakColour = new Color(0.42f, 0.05f, 0.07f);   // deep crimson
    public Color skinColour = new Color(0.93f, 0.78f, 0.66f);
    public Color hairColour = new Color(0.16f, 0.11f, 0.08f);
    public Color jacketColour = new Color(0.22f, 0.24f, 0.28f);   // charcoal coat
    public Color trousersColour = new Color(0.42f, 0.44f, 0.5f);  // slate grey
    public Color bootColour = new Color(0.22f, 0.15f, 0.1f);
    public Color strapColour = new Color(0.55f, 0.42f, 0.2f);     // brass-buckled sash
    public Color metalColour = new Color(0.72f, 0.74f, 0.78f);

    [Header("Character model")]
    [Tooltip("VRM model under Resources (no extension). Leave empty to keep the simple block body.")]
    public string modelPath = "Characters/HookwardenLeadReal";

    PlayerController player;
    VrmBody model;
    /// <summary>The gas nozzles at the foot of the two tanks.</summary>
    public readonly Transform[] Nozzles = new Transform[2];
    /// <summary>The hook launchers on each hip (0 = left): the wires fire out of these.</summary>
    readonly Transform[] launcherParts = new Transform[2];
    readonly List<Renderer> blockBody = new List<Renderer>();
    HashSet<Material> bodyMats = new HashSet<Material>();
    PlayerHealth health;
    InputReader input;
    GrappleHook[] hooks;
    Transform visual, rig, hips, chest, head, cloak;
    Transform[] shoulder = new Transform[2], elbow = new Transform[2], hip = new Transform[2], knee = new Transform[2];
    float stride;
    float slashT = -1f;
    readonly Transform[] bladeSteel = new Transform[2];   // the blade itself, slid out of the hilt when drawn
    Vector3[] bladeLp, bladeLs;
    float drawK;   // 0 sheathed, 1 drawn
    int ropesDbg;
    Quaternion hang = Quaternion.identity;
    Vector3 rigRest; bool rigRestSet;
    float slideK, slideDust; int slideLead;
    float wallTouch; Vector3 lastWallN = Vector3.forward;
    const float SlideLean = 38f;   // degrees leant back while sliding
    const float SitDrop = 0.72f;   // how far the hips drop to sit on the street (hips are ~0.95 m up standing)
    float bodyDrop;
    /// <summary>On the ground and sliding: pulled along by a low rope, or skidding in faster than you can run.</summary>
    bool Sliding
    {
        get
        {
            return player.IsSliding;   // only ever from touching down with pace (a rope can keep it going)
        }
    }
    int slashSide;
    float cloakAngle;
    Transform[] cloakBones;
    GearTricks tricks;
    float wallLean;
    Vector3 lean;
    Vector3 lastVelocity, accelSmoothed;
    // Swing legs: 0 = tucked tight, 1 = straight. Driven by a springy follow so they carry momentum.
    float legExt = 0.3f, legExtVel, legTrail, legTrailVel;
    float seed;

    void Start()
    {
        player = GetComponent<PlayerController>();
        health = GetComponent<PlayerHealth>();
        input = FindFirstObjectByType<InputReader>();
        hooks = GetComponentsInChildren<GrappleHook>();
        seed = Random.Range(0f, 100f);
        visual = transform.Find("Visual");
        if (visual == null) { enabled = false; return; }

        // Replace the placeholder capsule and nose.
        foreach (Transform child in visual) Destroy(child.gameObject);
        Build();
        UseCharacterModel();
        RemoveCloak();
        if (hooks != null)
            foreach (var h in hooks)
                if (h != null) h.launcher = launcherParts[h.side == GrappleHook.Side.Left ? 0 : 1];
    }

    // ------------------------------------------------------------------ build

    void Build()
    {
        Material skin = Mat(skinColour), hair = Mat(hairColour), jacket = Mat(jacketColour), trousers = Mat(trousersColour),
                 boots = Mat(bootColour), strap = Mat(strapColour), metal = Mat(metalColour, 0.6f), cape = Mat(Profile.EquippedColour(Profile.Slot.Cloak)),
                 eye = Mat(new Color(0.12f, 0.1f, 0.1f)), brass = Mat(new Color(0.78f, 0.6f, 0.25f), 0.6f),
                 bladeMat = Mat(Profile.EquippedColour(Profile.Slot.Blade), 0.8f);
        cape.name = "Cape"; bladeMat.name = "BladeSteel";
        bodyMats = new HashSet<Material> { skin, hair, jacket, trousers, boots, eye };

        rig = Joint("Rig", visual, Vector3.zero);
        hips = Joint("Hips", rig, new Vector3(0f, 0.95f, 0f));
        Part(PrimitiveType.Cube, hips, new Vector3(0f, 0f, 0f), new Vector3(0.32f, 0.16f, 0.2f), trousers);
        blockBody.Add(Part(PrimitiveType.Cube, hips, new Vector3(0f, 0.06f, 0f), new Vector3(0.34f, 0.05f, 0.22f), strap).GetComponent<Renderer>()); // belt

        // Hookwarden rig: a hook launcher on each side of the belt.
        for (int i = 0; i < 2; i++)
        {
            float s = i == 0 ? -1f : 1f;
            var launcher = Part(PrimitiveType.Cylinder, hips, new Vector3(s * 0.2f, 0.04f, 0f), new Vector3(0.08f, 0.05f, 0.08f), metal);
            launcherParts[i] = launcher.transform;
        }

        chest = Joint("Chest", hips, new Vector3(0f, 0.1f, 0f));
        Part(PrimitiveType.Cube, chest, new Vector3(0f, 0.22f, 0f), new Vector3(0.36f, 0.42f, 0.2f), jacket);
        Part(PrimitiveType.Cube, chest, new Vector3(0f, 0.22f, 0.101f), new Vector3(0.14f, 0.38f, 0.01f), trousers); // shirt front
        // A single sash from shoulder to hip, and the coat's long tails.
        var sash = Part(PrimitiveType.Cube, chest, new Vector3(0f, 0.22f, 0.105f), new Vector3(0.05f, 0.5f, 0.01f), strap);
        sash.transform.localRotation = Quaternion.Euler(0f, 0f, 32f);
        blockBody.Add(sash.GetComponent<Renderer>());
        Part(PrimitiveType.Cube, hips, new Vector3(0f, -0.2f, -0.06f), new Vector3(0.34f, 0.32f, 0.06f), jacket);
        // Twin gas tanks and the blade magazine worn on the back, under the cloak.
        for (int i = 0; i < 2; i++)
        {
            var tank = Part(PrimitiveType.Capsule, chest, new Vector3((i == 0 ? -1f : 1f) * 0.08f, 0.2f, -0.15f), new Vector3(0.1f, 0.17f, 0.1f), metal);
            tank.transform.localRotation = Quaternion.Euler(0f, 0f, (i == 0 ? -1f : 1f) * 8f);
            // Gas nozzle at the bottom of each tank: GearFX blows the jets out of these. Rides with the tank.
            Nozzles[i] = new GameObject("Nozzle" + i).transform;
            Nozzles[i].SetParent(tank.transform, false);
            Nozzles[i].localPosition = new Vector3(0f, -1.05f, 0f);
        }
        Part(PrimitiveType.Cube, chest, new Vector3(0f, 0.0f, -0.16f), new Vector3(0.3f, 0.12f, 0.1f), metal);

        head = Joint("Head", chest, new Vector3(0f, 0.5f, 0f));
        Part(PrimitiveType.Sphere, head, new Vector3(0f, 0.1f, 0f), new Vector3(0.2f, 0.24f, 0.22f), skin);
        Part(PrimitiveType.Sphere, head, new Vector3(0f, 0.16f, -0.015f), new Vector3(0.215f, 0.17f, 0.23f), hair);
        Part(PrimitiveType.Cube, head, new Vector3(0f, 0.19f, 0.09f), new Vector3(0.19f, 0.05f, 0.06f), hair);   // fringe
        for (int i = 0; i < 2; i++)
            Part(PrimitiveType.Sphere, head, new Vector3((i == 0 ? -1f : 1f) * 0.045f, 0.11f, 0.1f), new Vector3(0.035f, 0.045f, 0.02f), eye);

        // The crimson cloak: a curved, two-sided sheet on a chain of bones, pinned at the shoulders.
        // It bends progressively down its length and a ripple runs down it, streaming out behind at speed.
        cloak = Joint("Cloak", chest, new Vector3(0f, 0.42f, -0.2f));
        BuildCloak(cape);
        Part(PrimitiveType.Cube, cloak, new Vector3(0f, 0.0f, 0.03f), new Vector3(0.42f, 0.07f, 0.12f), cape); // rolled collar

        for (int i = 0; i < 2; i++)
        {
            float s = i == 0 ? -1f : 1f;
            shoulder[i] = Joint("Shoulder" + i, chest, new Vector3(s * 0.22f, 0.38f, 0f));
            Part(PrimitiveType.Capsule, shoulder[i], new Vector3(0f, -0.14f, 0f), new Vector3(0.1f, 0.15f, 0.1f), jacket);
            elbow[i] = Joint("Elbow" + i, shoulder[i], new Vector3(0f, -0.28f, 0f));
            Part(PrimitiveType.Capsule, elbow[i], new Vector3(0f, -0.13f, 0f), new Vector3(0.085f, 0.14f, 0.085f), jacket);
            Part(PrimitiveType.Sphere, elbow[i], new Vector3(0f, -0.29f, 0f), new Vector3(0.08f, 0.09f, 0.08f), skin);
            // Blade grip and a long, thin blade pointing forward from each hand.
            Part(PrimitiveType.Cube, elbow[i], new Vector3(0f, -0.3f, 0.06f), new Vector3(0.04f, 0.04f, 0.16f), strap);
            bladeSteel[i] = Part(PrimitiveType.Cube, elbow[i], new Vector3(0f, -0.3f, 0.42f), new Vector3(0.012f, 0.055f, 0.58f), bladeMat).transform;
            Part(PrimitiveType.Cube, elbow[i], new Vector3(0f, -0.3f, 0.14f), new Vector3(0.05f, 0.09f, 0.02f), brass);   // guard

            hip[i] = Joint("Hip" + i, hips, new Vector3(s * 0.09f, -0.06f, 0f));
            Part(PrimitiveType.Capsule, hip[i], new Vector3(0f, -0.22f, 0f), new Vector3(0.13f, 0.22f, 0.13f), trousers);
            knee[i] = Joint("Knee" + i, hip[i], new Vector3(0f, -0.44f, 0f));
            Part(PrimitiveType.Capsule, knee[i], new Vector3(0f, -0.2f, 0f), new Vector3(0.12f, 0.2f, 0.12f), boots);
            Part(PrimitiveType.Cube, knee[i], new Vector3(0f, -0.42f, 0.05f), new Vector3(0.11f, 0.07f, 0.22f), boots);
        }
    }

    /// <summary>The cloak sheet: wraps a little round the back, flares from the shoulders to the knees, two-sided.</summary>
    void BuildCloak(Material m)
    {
        const int cols = 11, rows = 17, boneCount = 5;
        const float length = 0.85f, topW = 0.36f, botW = 0.62f;   // a fitted cape, not a blanket
        float seg = length / (boneCount - 1);
        // Bone chain down the back.
        cloakBones = new Transform[boneCount];
        Transform parent = cloak;
        for (int k = 0; k < boneCount; k++)
        {
            cloakBones[k] = Joint("CloakBone" + k, parent, k == 0 ? Vector3.zero : new Vector3(0f, -seg, 0f));
            parent = cloakBones[k];
        }
        var verts = new List<Vector3>(); var norms = new List<Vector3>(); var weights = new List<BoneWeight>(); var tris = new List<int>();
        for (int side = 0; side < 2; side++)
        {
            int baseIndex = verts.Count;
            for (int r = 0; r < rows; r++)
            {
                float v = r / (float)(rows - 1);
                float y = -v * length;
                float w = Mathf.Lerp(topW, botW, Mathf.Sqrt(v));
                float wrap = Mathf.Lerp(65f, 40f, v) * Mathf.Deg2Rad;    // how far it curls round the sides
                float rad = (w * 0.5f) / Mathf.Sin(wrap);
                for (int c = 0; c < cols; c++)
                {
                    float u = c / (float)(cols - 1) * 2f - 1f;
                    float th = u * wrap;
                    // Ragged, torn hem: the bottom row is cut unevenly.
                    float hem = r == rows - 1 ? Mathf.Abs(Mathf.Sin(c * 2.7f)) * 0.06f : 0f;
                    var p = new Vector3(Mathf.Sin(th) * rad, y + hem, (1f - Mathf.Cos(th)) * rad * 0.8f - 0.02f * v);
                    verts.Add(p);
                    var n = new Vector3(-Mathf.Sin(th), 0f, -Mathf.Cos(th));   // outward, away from the back
                    norms.Add(side == 0 ? n : -n);
                    float bt = Mathf.Clamp(-p.y / seg, 0f, boneCount - 1.001f);
                    int b0 = Mathf.FloorToInt(bt); float f = bt - b0;
                    weights.Add(new BoneWeight { boneIndex0 = b0, weight0 = 1f - f, boneIndex1 = Mathf.Min(b0 + 1, boneCount - 1), weight1 = f });
                }
            }
            for (int r = 0; r < rows - 1; r++)
                for (int c = 0; c < cols - 1; c++)
                {
                    int a = baseIndex + r * cols + c, b = a + 1, d = a + cols, e = d + 1;
                    // Wound so each side faces the way its normals point (side 0 outwards, side 1 towards the back).
                    if (side == 0) tris.AddRange(new[] { a, b, d, b, e, d });
                    else tris.AddRange(new[] { a, d, b, b, d, e });
                }
        }
        var mesh = new Mesh { name = "CloakSheet" };
        mesh.SetVertices(verts); mesh.SetNormals(norms); mesh.SetTriangles(tris, 0);
        mesh.boneWeights = weights.ToArray();
        var bind = new Matrix4x4[boneCount];
        for (int k = 0; k < boneCount; k++) bind[k] = Matrix4x4.Translate(new Vector3(0f, k * seg, 0f));
        mesh.bindposes = bind;
        mesh.RecalculateBounds();
        var go = new GameObject("CloakSheet");
        go.transform.SetParent(cloak, false);
        var smr = go.AddComponent<SkinnedMeshRenderer>();
        smr.sharedMesh = mesh;
        smr.bones = cloakBones;
        smr.rootBone = cloakBones[0];
        // Its own copy of the cloak material without the ink-outline pass: on a two-sided sheet the outline
        // shell of the inner face would cover the outer face in black.
        var sheetMat = new Material(m) { name = "CloakSheet" };
        sheetMat.SetShaderPassEnabled("SRPDefaultUnlit", false);
        // No rim light: on a thin sheet seen side-on the white rim washed the red out to a pale grey panel.
        if (sheetMat.HasProperty("_RimStrength")) sheetMat.SetFloat("_RimStrength", 0f);
        smr.sharedMaterial = sheetMat;
        smr.updateWhenOffscreen = true;
        smr.localBounds = new Bounds(new Vector3(0f, -0.5f, 0f), new Vector3(2f, 2.5f, 2f));
    }

    /// <summary>
    /// Blades out only when they're about to be used: the steel slides out of the hilt in a tenth of a second
    /// on the draw (any attack, or X) and back in when sheathed. The hilts stay in the hands: they fire the hooks.
    /// </summary>
    void AnimateDraw(float dt)
    {
        if (bladeSteel[0] == null) return;
        if (bladeLp == null)
        {
            bladeLp = new Vector3[2]; bladeLs = new Vector3[2];
            for (int i = 0; i < 2; i++) { bladeLp[i] = bladeSteel[i].localPosition; bladeLs[i] = bladeSteel[i].localScale; }
        }
        float target = Blades.Drawn ? 1f : 0f;
        drawK = Mathf.MoveTowards(drawK, target, dt / (target > drawK ? 0.1f : 0.18f));
        float k = Mathf.SmoothStep(0f, 1f, drawK);
        for (int i = 0; i < 2; i++)
        {
            Transform b = bladeSteel[i];
            if (b == null) continue;
            float len = bladeLs[i].z, start = bladeLp[i].z - len * 0.5f;   // the end at the guard stays put
            b.localScale = new Vector3(bladeLs[i].x, bladeLs[i].y, Mathf.Max(0.001f, len * k));
            b.localPosition = new Vector3(bladeLp[i].x, bladeLp[i].y, start + len * k * 0.5f);
            var r = b.GetComponent<Renderer>();
            if (r != null) r.enabled = k > 0.02f;
        }
    }

    Transform Joint(string n, Transform parent, Vector3 pos)
    {
        var t = new GameObject(n).transform;
        t.SetParent(parent, false);
        t.localPosition = pos;
        return t;
    }

    GameObject Part(PrimitiveType shape, Transform parent, Vector3 pos, Vector3 scale, Material m)
    {
        var go = GameObject.CreatePrimitive(shape);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        go.GetComponent<MeshRenderer>().sharedMaterial = m;
        Destroy(go.GetComponent<Collider>()); // the player's capsule does the colliding
        if (bodyMats.Contains(m)) blockBody.Add(go.GetComponent<Renderer>());
        return go;
    }

    void OnEnable() { Profile.Changed += Recolour; }
    void OnDisable() { Profile.Changed -= Recolour; }

    /// <summary>Apply the equipped cloak and blade colours (the locker changes them live).</summary>
    public void Recolour()
    {
        Color cl = Profile.EquippedColour(Profile.Slot.Cloak), bl = Profile.EquippedColour(Profile.Slot.Blade);
        foreach (var r in GetComponentsInChildren<Renderer>(true))
            foreach (var m in r.sharedMaterials)
            {
                if (m == null) continue;
                if (m.name.StartsWith("Cape") || m.name.StartsWith("CloakSheet")) m.SetColor("_BaseColor", cl);
                else if (m.name.StartsWith("BladeSteel")) m.SetColor("_BaseColor", bl);
            }
    }

    static Material Mat(Color c, float rim = 0.3f)
    {
        // Physically based gear: leather, brass and steel (rim > 0.5 marks polished metal).
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        var m = new Material(shader);
        m.SetColor("_BaseColor", c);
        bool metal = rim >= 0.5f;
        m.SetFloat("_Metallic", metal ? 0.9f : 0f);
        m.SetFloat("_Smoothness", metal ? 0.72f : 0.32f);
        return m;
    }

    // ------------------------------------------------------------------ animate

    // ---- Face: blend shapes on the realistic model ("Angry": a clenched snarl, "Shout": a battle cry) ----
    readonly System.Collections.Generic.List<(SkinnedMeshRenderer r, int angry, int shout)> faceShapes = new System.Collections.Generic.List<(SkinnedMeshRenderer, int, int)>();
    bool faceSearched;
    float faceAngry, faceShout;
    /// <summary>Set by the kill camera: 0..1 battle cry overriding the normal face.</summary>
    public static float ShoutOverride = -1f;
    public static string DebugPose = "";
    /// <summary>Set by Horse while you're in the saddle; RideGait 0 standing .. 1 full gallop (rider rises and leans).</summary>
    public static bool Riding; public static float RideGait;
    /// <summary>World position of a hand (0 left, 1 right), for reins.</summary>
    public bool HandPosition(int i, out Vector3 pos)
    {
        var t = model != null ? model.BoneOf(i == 0 ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand) : null;
        pos = t != null ? t.position : Vector3.zero; return t != null;
    }
    public static float RideHipX = -48f, RideHipZ = 52f, RideKnee = 62f;   // astride the barrel, heel under the hip
    /// <summary>Height of the hips above the player's feet when standing (the horse uses it to sit you in the saddle).</summary>
    public float HipHeight { get; private set; } = 0.95f;
    static PlayerAvatar instance;
    /// <summary>The kill shot: swing the blades through now.</summary>
    public static void SlashNow() { if (instance != null && instance.slashT < 0f) { instance.slashT = 0f; instance.slashSide = 1 - instance.slashSide; } }
    public float FaceShout => faceShout;
    void UpdateFace(float dt)
    {
        if (!faceSearched && model != null && model.Model != null)
        {
            faceSearched = true;
            foreach (var r in model.Model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var m = r.sharedMesh; if (m == null) continue;
                int a = m.GetBlendShapeIndex("Angry"), sh = m.GetBlendShapeIndex("Shout");
                if (a >= 0 || sh >= 0) faceShapes.Add((r, a, sh));
            }
            int total = 0; foreach (var r in model.Model.GetComponentsInChildren<SkinnedMeshRenderer>(true)) if (r.sharedMesh != null) total += r.sharedMesh.blendShapeCount;
            Debug.Log($"[Avatar] face: {faceShapes.Count} meshes with expressions, {total} blend shapes in the model");
        }
        if (faceShapes.Count == 0) return;
        // Blades out: jaw set, brows down. The kill: a full battle cry.
        float wantAngry = Blades.Drawn ? 0.55f : 0f, wantShout = 0f;
        if (ShoutOverride >= 0f) { wantShout = ShoutOverride; wantAngry = 0f; }
        faceAngry = Mathf.MoveTowards(faceAngry, wantAngry, dt * 2.5f);
        faceShout = Mathf.MoveTowards(faceShout, wantShout, dt * 5f);
        foreach (var f in faceShapes)
        {
            if (f.r == null) continue;
            if (f.angry >= 0) f.r.SetBlendShapeWeight(f.angry, faceAngry * 100f);
            if (f.shout >= 0) f.r.SetBlendShapeWeight(f.shout, faceShout * 100f);
        }
    }

    void LateUpdate()
    {
        instance = this;
        UpdateFace(Time.unscaledDeltaTime);
        if (rig == null || player == null) return;
        // If scripts were reloaded mid-game some references can be lost: skip quietly instead of erroring every frame.
        if (hip == null || hip[0] == null || hip[1] == null || shoulder == null || shoulder[0] == null || cloak == null || head == null) return;
        float dt = Time.deltaTime;
        if (!rigRestSet) { rigRest = rig.localPosition; rigRestSet = true; HipHeight = Mathf.Clamp(hip[0].position.y - transform.position.y, 0.6f, 1.3f); }
        if (tricks == null) tricks = GetComponent<GearTricks>();
        Vector3 v = player.Body != null && !player.Body.isKinematic ? player.Body.linearVelocity : Vector3.zero;
        Vector3 flat = new Vector3(v.x, 0f, v.z);
        float speed = v.magnitude;
        bool grounded = player.Grounded;
        bool swinging = false;
        foreach (GrappleHook h in hooks) if (h.IsAttached) swinging = true;
        bool held = health != null && health.IsHeld;
        if (dt > 0f)
        {
            Vector3 accel = (v - lastVelocity) / dt;
            accelSmoothed = Vector3.Lerp(accelSmoothed, Vector3.ClampMagnitude(accel, 60f), 1f - Mathf.Exp(-8f * dt));
            lastVelocity = v;
        }

        if (input != null && input.SlashPressed && slashT < 0f && !held) { slashT = 0f; slashSide = 1 - slashSide; }
        if (slashT >= 0f) { slashT += dt / 0.22f; if (slashT >= 1f) slashT = -1f; }
        AnimateDraw(dt);

        // Body lean: into the direction of travel when airborne, a little when running.
        Vector3 localV = visual.InverseTransformDirection(v);
        Vector3 targetLean = grounded
            ? new Vector3(Mathf.Clamp(localV.z * (swinging ? 1.3f : 0.8f), -6f, swinging ? 24f : 12f), 0f, 0f)
            : new Vector3(Mathf.Clamp(localV.z * 0.6f, -12f, 22f), 0f, Mathf.Clamp(-localV.x * 0.6f, -18f, 18f));
        if (held) targetLean = Vector3.zero;
        lean = Vector3.Lerp(lean, targetLean, 1f - Mathf.Exp(-6f * dt));
        rig.localRotation = Quaternion.Euler(lean.x, 0f, lean.z);

        // Legs and arms.
        if (Riding)
        {
            // In the saddle: thighs forward and apart round the barrel, lower legs back to the stirrups, hands low
            // and forward on the reins. At speed the rider rises out of the seat and leans over the neck.
            float g = RideGait; float f = 1f - Mathf.Exp(-14f * dt);
            rig.localRotation = Quaternion.Euler(Mathf.Lerp(4f, 24f, g), 0f, 0f);
            for (int i = 0; i < 2; i++)
            {
                float s = i == 0 ? 1f : -1f;
                hip[i].localRotation = Quaternion.Slerp(hip[i].localRotation, Quaternion.Euler(Mathf.Lerp(RideHipX, RideHipX + 12f, g), 0f, s * RideHipZ), f);
                knee[i].localRotation = Quaternion.Slerp(knee[i].localRotation, Quaternion.Euler(Mathf.Lerp(RideKnee, RideKnee + 15f, g), 0f, 0f), f);
                shoulder[i].localRotation = Quaternion.Slerp(shoulder[i].localRotation, Quaternion.Euler(Mathf.Lerp(-38f, -55f, g), 0f, s * 10f), f);
                elbow[i].localRotation = Quaternion.Slerp(elbow[i].localRotation, Quaternion.Euler(-62f, 0f, 0f), f);
            }
            DebugPose = "ride";
        }
        else if (held)
        {
            // Struggling in the fist.
            float t = Time.time * 14f;
            for (int i = 0; i < 2; i++)
            {
                float s = i == 0 ? 1f : -1f;
                hip[i].localRotation = Quaternion.Euler(Mathf.Sin(t + i) * 30f, 0f, 0f);
                knee[i].localRotation = Quaternion.Euler(30f + Mathf.Sin(t * 1.3f + i) * 25f, 0f, 0f);
                shoulder[i].localRotation = Quaternion.Euler(-120f + Mathf.Sin(t * 1.1f + i * 2f) * 30f, 0f, s * -20f);
                elbow[i].localRotation = Quaternion.Euler(-40f, 0f, 0f);
            }
        }
        else if (grounded && Sliding && !(tricks != null && tricks.IsFlipping))
        {
            // Sliding on your backside: both legs out straight in front, a little apart, heels skimming
            // the street. (The body is sat down and leant back at the end of LateUpdate.)
            slideK = Mathf.MoveTowards(slideK, 1f, dt * 7f);
            for (int i = 0; i < 2; i++)
            {
                float s = i == 0 ? 1f : -1f;
                float f = 1f - Mathf.Exp(-18f * dt);
                hip[i].localRotation = Quaternion.Slerp(hip[i].localRotation, Quaternion.Euler(-(90f - SlideLean) + (i == slideLead ? 0f : 6f), 0f, s * 7f), f);
                knee[i].localRotation = Quaternion.Slerp(knee[i].localRotation, Quaternion.Euler(i == slideLead ? 4f : 22f, 0f, 0f), f);
                if (!swinging)
                {
                    // No rope: arms back, hands braced towards the ground.
                    shoulder[i].localRotation = Quaternion.Slerp(shoulder[i].localRotation, Quaternion.Euler(30f, 0f, s * 25f), f);
                    elbow[i].localRotation = Quaternion.Slerp(elbow[i].localRotation, Quaternion.Euler(-10f, 0f, 0f), f);
                }
            }
            slideDust -= dt;
            if (slideDust <= 0f)
            {
                slideDust = 0.03f;
                SteamFX.Burst(transform.position + Vector3.up * 0.1f - flat.normalized * 0.4f, 0.5f, 4, new Color(0.62f, 0.52f, 0.4f, 0.8f));
            }
        }
        else if (grounded && flat.magnitude > 0.5f)
        {
            // Running, including along the ground behind a low rope: a real sprinter's cadence
            // (strides get longer with speed, not frantic).
            stride += dt * Mathf.Clamp(flat.magnitude * 0.9f, 3.5f, 10.5f);
            float sw = Mathf.Sin(stride);
            float amp = Mathf.Clamp01(flat.magnitude / 8f);
            for (int i = 0; i < 2; i++)
            {
                float s = i == 0 ? 1f : -1f;
                hip[i].localRotation = Quaternion.Euler(-sw * s * 40f * amp, 0f, 0f);
                knee[i].localRotation = Quaternion.Euler(Mathf.Max(0f, sw * s) * 60f * amp + 5f, 0f, 0f);
                shoulder[i].localRotation = Quaternion.Euler(sw * s * 35f * amp - 10f, 0f, (i == 0 ? 1f : -1f) * 8f);
                elbow[i].localRotation = Quaternion.Euler(-30f, 0f, 0f);
            }
        }
        else if (!grounded || swinging)
        {
            // Airborne: a loose, living body. Legs trail behind the motion and swing out on turns
            // (they lag the acceleration), arms flail more the faster you go, and everything drifts
            // with a little noise so no two swings look the same.
            Vector3 localA = visual.InverseTransformDirection(accelSmoothed);
            float speedK = Mathf.Clamp01(speed / 35f);
            float t = Time.time;

            // Legs follow the swing like a gymnast's: they stream out straight through the fast bottom
            // of the arc and while dropping, then fold up tight as you rise and float over the top.
            // A slightly under-damped spring chases that target so they whip, overshoot and settle.
            float vy = v.y;
            float extTarget = Mathf.Clamp01((swinging ? 0.3f : 0.4f) + 0.45f * speedK - 0.035f * vy);
            if (dt > 0f)
            {
                legExtVel += ((extTarget - legExt) * 55f - legExtVel * 10f) * dt;
                legExt = Mathf.Clamp(legExt + legExtVel * dt, -0.05f, 1.05f);
                // Straight legs trail behind the direction of travel and swing out against acceleration.
                float trailTarget = Mathf.Clamp(localV.z * 0.9f, -20f, 40f) * Mathf.Clamp01(legExt) + Mathf.Clamp(localA.z * 0.9f, -20f, 20f);
                legTrailVel += ((trailTarget - legTrail) * 30f - legTrailVel * 8f) * dt;
                legTrail += legTrailVel * dt;
            }
            for (int i = 0; i < 2; i++)
            {
                float s = i == 0 ? 1f : -1f;
                float n1 = Mathf.PerlinNoise(seed + i * 3.1f, t * 1.7f) * 2f - 1f;
                float n2 = Mathf.PerlinNoise(seed + 10f + i * 2.3f, t * 2.3f) * 2f - 1f;
                float n3 = Mathf.PerlinNoise(seed + 20f + i * 1.7f, t * 3.1f) * 2f - 1f;

                // Legs: blend between tucked and straight; the back leg lags a touch so they never move as one block.
                float e = Mathf.Clamp01(legExt - i * 0.07f + n1 * 0.04f);
                float legPitch = Mathf.Lerp(-72f, -6f, e) + legTrail * Mathf.Lerp(0.35f, 1f, e) + n1 * (3f + 5f * speedK) + s * Mathf.Lerp(4f, 7f, e);
                float legRoll = s * Mathf.Lerp(5f, 9f, e) + Mathf.Clamp(-localA.x * 0.5f, -12f, 12f) + n2 * 4f * speedK;
                hip[i].localRotation = Quaternion.Euler(legPitch, 0f, legRoll);
                knee[i].localRotation = Quaternion.Euler(Mathf.Lerp(108f, 6f, e) + n3 * Mathf.Lerp(8f, 4f, e), 0f, 0f);

                // Arms: out for balance, flung back by acceleration, flailing with speed (blades still in hand).
                float armPitch = -55f + Mathf.Clamp(localA.z * 2f, -40f, 40f) + n2 * (12f + 35f * speedK);
                // Out to the side for balance; however hard the swing throws them, never in past the chest.
                float armRoll = -s * Mathf.Max(14f, 30f + 20f * speedK + Mathf.Clamp(-localA.x * 1.5f, -25f, 25f) + n1 * 15f * speedK);
                shoulder[i].localRotation = Quaternion.Euler(armPitch, n3 * 15f * speedK, armRoll);
                elbow[i].localRotation = Quaternion.Euler(-30f + n1 * 25f * speedK, 0f, 0f);
            }
        }
        else
        {
            // Standing: relaxed, blades low.
            for (int i = 0; i < 2; i++)
            {
                hip[i].localRotation = Quaternion.Slerp(hip[i].localRotation, Quaternion.identity, dt * 8f);
                knee[i].localRotation = Quaternion.Slerp(knee[i].localRotation, Quaternion.Euler(5f, 0f, 0f), dt * 8f);
                shoulder[i].localRotation = Quaternion.Slerp(shoulder[i].localRotation, Quaternion.Euler(-15f, 0f, (i == 0 ? 1f : -1f) * 10f), dt * 8f);
                elbow[i].localRotation = Quaternion.Slerp(elbow[i].localRotation, Quaternion.Euler(-40f, 0f, 0f), dt * 8f);
            }
        }

        // ---- Hanging from the ropes: the body tips so it hangs under the hooks and swings like a pendulum
        // (head towards the anchors, legs streaming out across the arc), and the hilt on each hooked side
        // reaches up along its cable, the way operators steer the gear from the grips. ----
        Vector3 ropeDir = Vector3.zero; int ropes = 0;
        Vector3 from = chest != null ? chest.position : transform.position + Vector3.up;
        foreach (GrappleHook h in hooks)
        {
            if (!h.IsAttached) continue;
            Vector3 to = h.AnchorPoint - from;
            if (to.sqrMagnitude < 0.25f) continue;
            ropeDir += to.normalized; ropes++;
            int i = h.side == GrappleHook.Side.Left ? 0 : 1;
            if (slashT < 0f && shoulder[i] != null && shoulder[i].parent != null)
            {
                // The arm leans towards its cable but never past the middle of the body: a cable anchored over
                // on the other side tips the hand up and forward on its own side instead of across the chest.
                Vector3 local = visual.InverseTransformDirection(to.normalized);
                float own = i == 0 ? -1f : 1f;                       // left arm lives on -x, right arm on +x
                local.x = own * Mathf.Max(own * local.x, 0.3f);
                local.z = Mathf.Max(local.z, 0.15f);                 // and a little forward, gripping the handle
                Vector3 aim = visual.TransformDirection(local.normalized);
                Quaternion reach = Quaternion.FromToRotation(shoulder[i].parent.rotation * Vector3.down, aim) * shoulder[i].parent.rotation;
                shoulder[i].rotation = Quaternion.Slerp(shoulder[i].rotation, reach, 0.5f);
                elbow[i].localRotation = Quaternion.Euler(-35f, 0f, 0f);
            }
        }
        ropesDbg = ropes;
        Quaternion hangTarget = Quaternion.identity;
        if (ropes > 0 && !held && !grounded)
        {
            Vector3 ropeLocal = rig.parent.InverseTransformDirection(ropeDir.normalized);
            // Tip towards the ropes, more the faster you swing; never fully upside down.
            float k = Mathf.Lerp(0.12f, 0.28f, Mathf.Clamp01(speed / 30f));
            hangTarget = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(Vector3.up, ropeLocal), k);
        }
        hang = Quaternion.Slerp(hang, hangTarget, 1f - Mathf.Exp(-7f * dt));
        rig.localRotation = hang * rig.localRotation;

        // Upright: on the gear the body hangs mostly upright under the wires; the momentum shows in the legs,
        // which swing out behind. The head never goes past the waist line except in a trick.
        {
            Vector3 up = rig.localRotation * Vector3.up;
            float tilt = Vector3.Angle(up, Vector3.up);
            float maxTilt = grounded ? 25f : 32f;
            if (tilt > maxTilt)
            {
                Quaternion toUpright = Quaternion.FromToRotation(up, Vector3.up);
                rig.localRotation = Quaternion.Slerp(Quaternion.identity, toUpright, 1f - maxTilt / tilt) * rig.localRotation;
            }
        }

        // Feet against a wall: brushing a building in the air (not a full wall-run), the legs run along it
        // and the body leans away, so nothing pokes through the wall.
        if (!grounded && !held && !(tricks != null && (tricks.IsWallRunning || tricks.IsFlipping || tricks.IsSpinning)))
        {
            Vector3 c = chest != null ? chest.position : transform.position + Vector3.up;
            int mask = ~(1 << 2);
            float bestD = 1.1f; Vector3 wallN = Vector3.zero;
            foreach (Vector3 dir in new[] { visual.right, -visual.right, visual.forward, -visual.forward })
                if (Physics.Raycast(c, dir, out RaycastHit wh, 1.1f, mask, QueryTriggerInteraction.Ignore) && Mathf.Abs(wh.normal.y) < 0.3f
                    && wh.collider.attachedRigidbody == null && wh.distance < bestD) { bestD = wh.distance; wallN = wh.normal; }
            wallTouch = Mathf.MoveTowards(wallTouch, wallN != Vector3.zero ? 1f : 0f, dt * 6f);
            if (wallN != Vector3.zero) lastWallN = wallN;
            if (wallTouch > 0.01f)
            {
                Vector3 nLocal = visual.InverseTransformDirection(lastWallN);
                // Lean away from the wall: the top of the body tips along the wall's normal.
                Quaternion away = Quaternion.FromToRotation(Vector3.up, (Vector3.up + nLocal * 0.45f).normalized);
                rig.localRotation = Quaternion.Slerp(rig.localRotation, away * Quaternion.Euler(Mathf.Clamp(localV.z * 0.4f, 0f, 15f), 0f, 0f), wallTouch);
                stride += speed * dt * 0.5f + dt * 4f;
                for (int i = 0; i < 2; i++)
                {
                    float sw = Mathf.Sin(stride + i * Mathf.PI);
                    Quaternion legRun = Quaternion.Euler(-sw * 45f - 20f, 0f, 0f);
                    hip[i].localRotation = Quaternion.Slerp(hip[i].localRotation, legRun, wallTouch);
                    knee[i].localRotation = Quaternion.Slerp(knee[i].localRotation, Quaternion.Euler(Mathf.Max(0f, sw) * 75f + 15f, 0f, 0f), wallTouch);
                }
            }
        }
        else wallTouch = Mathf.MoveTowards(wallTouch, 0f, dt * 6f);

        // Slash: one arm whips across.
        DebugPose = slashT >= 0f ? "slash" + slashSide : (Riding ? "ride" : ropesDbg > 0 ? "rope" : "air");
        if (slashT >= 0f)
        {
            int i = slashSide;
            float s = i == 0 ? 1f : -1f;
            float k = Mathf.Sin(slashT * Mathf.PI);
            shoulder[i].localRotation = Quaternion.Euler(-80f, s * Mathf.Lerp(-60f, 70f, slashT), s * 40f * (1f - k));
            elbow[i].localRotation = Quaternion.Euler(-10f, 0f, 0f);
        }

        // ---- Gear tricks: wall-running and the gas spin ----
        if (tricks == null) tricks = GetComponent<GearTricks>();
        if (tricks != null && tricks.IsWallRunning)
        {
            // Feet planted on the wall, head tipped AWAY from it (the top of the body leans out along the wall's normal).
            // AngleAxis(-lean, forward) tips the head towards +x, so the sign is the side the wall's normal points to.
            Vector3 outLocal = visual.InverseTransformDirection(tricks.WallNormal);
            float sideSign = Mathf.Sign(outLocal.x == 0f ? 1f : outLocal.x);
            wallLean = Mathf.Lerp(wallLean, sideSign * 42f, 1f - Mathf.Exp(-10f * dt));
            stride += speed * dt * 0.55f;
            for (int i = 0; i < 2; i++)
            {
                float s = i == 0 ? 1f : -1f;
                float sw = Mathf.Sin(stride + i * Mathf.PI);
                hip[i].localRotation = Quaternion.Euler(-sw * 50f - 15f, 0f, 0f);
                knee[i].localRotation = Quaternion.Euler(Mathf.Max(0f, sw) * 80f + 15f, 0f, 0f);
                shoulder[i].localRotation = Quaternion.Euler(-35f + sw * 25f, 0f, -s * 25f);   // out to each side for balance (negative roll = outward on this rig)
                elbow[i].localRotation = Quaternion.Euler(-50f, 0f, 0f);
            }
        }
        else wallLean = Mathf.Lerp(wallLean, 0f, 1f - Mathf.Exp(-8f * dt));
        if (Mathf.Abs(wallLean) > 0.1f) rig.localRotation = Quaternion.AngleAxis(-wallLean, Vector3.forward) * rig.localRotation;
        if (tricks != null && tricks.IsSpinning)
        {
            // Corkscrew round the way you're flying, arms flung out with the blades.
            float spin = tricks.SpinProgress * 720f;
            rig.localRotation = Quaternion.AngleAxis(spin, Vector3.forward) * Quaternion.Euler(70f, 0f, 0f) * rig.localRotation;
            for (int i = 0; i < 2; i++)
            {
                float s = i == 0 ? -1f : 1f;
                shoulder[i].localRotation = Quaternion.Euler(-20f, 0f, s * 95f);
                elbow[i].localRotation = Quaternion.Euler(-15f, 0f, 0f);
                hip[i].localRotation = Quaternion.Euler(10f, 0f, s * 8f);
                knee[i].localRotation = Quaternion.Euler(30f, 0f, 0f);
            }
        }

        // Heavy landing: knees buckle and the body drops into a crouch, then straightens up.
        float sinceLand = Time.time - player.LastLandingTime;
        float landK = Mathf.Clamp01((player.LastLandingSpeed - 6f) / 20f) * Mathf.Clamp01(1f - sinceLand / 0.35f);
        if (grounded && landK > 0.01f)
        {
            float bend = Mathf.Sin(Mathf.Clamp01(sinceLand / 0.35f) * Mathf.PI * 0.5f + Mathf.PI * 0.5f) * landK;   // strongest at touchdown
            for (int i = 0; i < 2; i++)
            {
                hip[i].localRotation = Quaternion.Euler(-70f * bend, 0f, (i == 0 ? 1f : -1f) * 8f * bend) * hip[i].localRotation;
                knee[i].localRotation = Quaternion.Euler(110f * bend, 0f, 0f) * knee[i].localRotation;
                shoulder[i].localRotation = Quaternion.Euler(-30f * bend, 0f, (i == 0 ? 1f : -1f) * 35f * bend) * shoulder[i].localRotation;
            }
            rig.localRotation = Quaternion.Euler(25f * bend, 0f, 0f) * rig.localRotation;
            bodyDrop = 0.45f * bend;
        }
        else bodyDrop = 0f;
        if (!(grounded && Sliding && !(tricks != null && tricks.IsFlipping))) { slideK = Mathf.MoveTowards(slideK, 0f, dt * 6f); if (slideK <= 0f) slideLead = Random.value < 0.5f ? 0 : 1; }

        // Flips: the whole body turns over about its middle, tucked tight through the fast part.
        if (tricks != null && tricks.IsFlipping && tricks.CurrentTrick == GearTricks.Trick.WallKick)
        {
            // Two-footed kick off the wall: legs snap out straight against it and drive, the body lays out flat
            // away from the wall with the arms flung wide, then gathers into a tuck and comes back upright.
            float p = tricks.FlipProgress;
            float lay = p < 0.3f ? Mathf.SmoothStep(0f, 1f, p / 0.3f) : Mathf.SmoothStep(1f, 0f, (p - 0.3f) / 0.7f);
            float gather = Mathf.Sin(Mathf.Clamp01((p - 0.3f) / 0.7f) * Mathf.PI);
            float side = tricks.KickSide;   // +1: wall on the right, so the head goes out to the left
            rig.localRotation = Quaternion.AngleAxis(side * 78f * lay, Vector3.forward) * Quaternion.Euler(-12f * lay, 0f, 0f) * rig.localRotation;
            for (int i = 0; i < 2; i++)
            {
                float s = i == 0 ? 1f : -1f;
                Quaternion kickLeg = Quaternion.Euler(-8f, 0f, s * 4f), tuckLeg = Quaternion.Euler(-85f, 0f, s * 8f);
                hip[i].localRotation = Quaternion.Slerp(Quaternion.Slerp(hip[i].localRotation, kickLeg, lay), tuckLeg, gather * 0.8f);
                knee[i].localRotation = Quaternion.Slerp(Quaternion.Slerp(knee[i].localRotation, Quaternion.Euler(2f, 0f, 0f), lay), Quaternion.Euler(105f, 0f, 0f), gather * 0.8f);
                shoulder[i].localRotation = Quaternion.Slerp(shoulder[i].localRotation, Quaternion.Euler(-30f, 0f, s * 95f), Mathf.Max(lay, gather * 0.6f));
                elbow[i].localRotation = Quaternion.Slerp(elbow[i].localRotation, Quaternion.Euler(-20f, 0f, 0f), lay);
            }
        }
        else if (tricks != null && tricks.IsFlipping && tricks.CurrentTrick == GearTricks.Trick.Corkscrew)
        {
            // Corkscrew off the wall: a full twist with the body tipped out away from the wall, legs crossed and long.
            float p = tricks.FlipProgress;
            float turn = Mathf.SmoothStep(0f, 1f, p) * 360f;
            float tilt = Mathf.Sin(p * Mathf.PI);
            rig.localRotation = Quaternion.AngleAxis(turn * tricks.KickSide, Vector3.up) * Quaternion.AngleAxis(tricks.KickSide * 40f * tilt, Vector3.forward) * rig.localRotation;
            for (int i = 0; i < 2; i++)
            {
                float s = i == 0 ? 1f : -1f;
                hip[i].localRotation = Quaternion.Slerp(hip[i].localRotation, Quaternion.Euler(-15f, 0f, -s * 7f), tilt);
                knee[i].localRotation = Quaternion.Slerp(knee[i].localRotation, Quaternion.Euler(20f, 0f, 0f), tilt);
                shoulder[i].localRotation = Quaternion.Slerp(shoulder[i].localRotation, Quaternion.Euler(-150f, 0f, s * 15f), tilt);   // arms up over the head
                elbow[i].localRotation = Quaternion.Slerp(elbow[i].localRotation, Quaternion.Euler(-10f, 0f, 0f), tilt);
            }
        }
        else if (tricks != null && tricks.IsFlipping)
        {
            float p = tricks.FlipProgress;
            float turn = Mathf.SmoothStep(0f, 1f, p) * 360f;
            float tuck = Mathf.Sin(p * Mathf.PI);
            rig.localRotation = Quaternion.AngleAxis(turn, tricks.FlipAxis) * rig.localRotation;
            for (int i = 0; i < 2; i++)
            {
                float s = i == 0 ? 1f : -1f;
                bool twist = tricks.FlipAxis.y != 0f;
                hip[i].localRotation = Quaternion.Slerp(hip[i].localRotation, Quaternion.Euler(twist ? -10f : -95f, 0f, s * 6f), tuck);
                knee[i].localRotation = Quaternion.Slerp(knee[i].localRotation, Quaternion.Euler(twist ? 15f : 120f, 0f, 0f), tuck);
                shoulder[i].localRotation = Quaternion.Slerp(shoulder[i].localRotation, twist ? Quaternion.Euler(-20f, 0f, s * 80f) : Quaternion.Euler(-60f, 0f, s * 20f), tuck);
                elbow[i].localRotation = Quaternion.Slerp(elbow[i].localRotation, Quaternion.Euler(-70f, 0f, 0f), tuck);
            }
        }

        // Sat down in the slide: pelvis just off the street, body leant back against the speed,
        // turned a touch side-on. Done last so nothing else moves the body off the floor.
        if (slideK > 0.001f)
        {
            float k = Mathf.SmoothStep(0f, 1f, slideK);
            Quaternion sitRot = Quaternion.Euler(-SlideLean, (slideLead == 0 ? 1f : -1f) * 12f, 0f);
            rig.localRotation = Quaternion.Slerp(rig.localRotation, sitRot, k);
            bodyDrop = Mathf.Max(bodyDrop, SitDrop * k);   // pelvis down to just off the street
        }
        if (model != null) model.HipsOffset = Vector3.down * bodyDrop;

        // The cloak streams out behind with speed and flutters.
        float targetCloak = Mathf.Lerp(8f, 80f, Mathf.Clamp01(speed / 35f));
        cloakAngle = Mathf.Lerp(cloakAngle, targetCloak, 1f - Mathf.Exp(-5f * dt));
        float flutter = Mathf.Sin(Time.time * (6f + speed * 0.4f)) * Mathf.Clamp(speed * 0.3f, 1f, 9f);
        float localSide = player.Body != null ? Vector3.Dot(player.Body.linearVelocity, visual.right) / 20f : 0f;
        cloak.localRotation = Quaternion.Euler(cloakAngle * 0.3f + flutter * 0.3f, 0f, Mathf.Sin(Time.time * 3.1f) * 3f);
        if (cloakBones != null)
        {
            float ripple = Mathf.Clamp(speed * 0.35f, 2f, 12f);
            for (int k = 0; k < cloakBones.Length; k++)
            {
                float phase = Time.time * (5f + speed * 0.35f) - k * 0.9f;
                float bend = cloakAngle * 0.17f + Mathf.Sin(phase) * ripple * (0.3f + k * 0.18f);
                float sway = Mathf.Sin(Time.time * 2.3f - k * 0.7f) * (2f + k * 1.5f) + Mathf.Clamp(localSide, -1f, 1f) * -6f * k;
                cloakBones[k].localRotation = Quaternion.Euler(bend, 0f, sway);
            }
        }

        head.localRotation = Quaternion.Euler(-lean.x * 0.4f, 0f, 0f);

        // The character model copies the rig's pose.
        if (model != null) model.Pose();
    }

    // ------------------------------------------------------------------ character model

    /// <summary>
    /// Swaps the block body for the real character model: the rig keeps animating (unseen) and the model
    /// copies it. The gear (blades, tanks, hook launchers, cloak) moves onto the model's hands, back and hips.
    /// </summary>
    void UseCharacterModel()
    {
        if (string.IsNullOrEmpty(modelPath)) return;
        model = VrmBody.TryCreate(modelPath, visual, hips, chest, head, shoulder, elbow, hip, knee);
        if (model == null) return;
        RealisticMaterials(model.Model);
        foreach (var r in blockBody) if (r != null) r.enabled = false;

        // Blades and grips: into each hand, keeping their placement relative to the hand.
        for (int i = 0; i < 2; i++)
        {
            var handBone = model.BoneOf(i == 0 ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
            if (handBone == null) continue;
            var holder = model.Holder("HandGear" + i, i == 0 ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand, handBone.position);
            if (holder == null) continue;
            // Blades held angled forward and down rather than straight up the forearm.
            var grip = new GameObject("Grip").transform;
            grip.SetParent(holder, false);
            grip.localRotation = Quaternion.Euler(50f, 0f, 0f);
            holder = grip;
            var move = new List<Transform>();
            foreach (Transform c in elbow[i]) { var r = c.GetComponent<Renderer>(); if (r != null && !blockBody.Contains(r)) move.Add(c); }
            foreach (var c in move)
            {
                Vector3 lp = c.localPosition - new Vector3(0f, -0.29f, 0f);   // relative to the block hand
                Quaternion lr = c.localRotation; Vector3 ls = c.localScale;
                c.SetParent(holder, false);
                c.localPosition = lp; c.localRotation = lr; c.localScale = ls;
            }
        }
        // Tanks, blade magazine and cloak: onto the back. Hook launchers: onto the hips.
        MoveGear(chest, HumanBodyBones.Spine, "BackGear");
        MoveGear(hips, HumanBodyBones.Hips, "HipGear");
        BuildHarness();
        AddCrest();
        // Finally remove the block body outright (switching its renderers off isn't enough: the camera switches
        // every body renderer back on after hiding the body up close, which showed both bodies at once).
        foreach (var r in blockBody) if (r != null) Destroy(r.gameObject);
        blockBody.Clear();
        RemoveCloak();
    }

    [Tooltip("Wear the crimson cloak (off: just the harness and gear)")]
    public bool wearCloak = false;

    /// <summary>Takes the cloak, its collar and crest off. The bone chain stays (the animation code drives it), only the cloth goes.</summary>
    void RemoveCloak()
    {
        if (wearCloak || cloak == null) return;
        foreach (var r in cloak.GetComponentsInChildren<Renderer>(true)) Destroy(r.gameObject);
    }

    /// <summary>
    /// The realistic body's materials: physically based (URP Lit), hair, brows and lashes cut out by their
    /// alpha and drawn both sides, and the outfit coloured as a Hookwarden's: white shirt, charcoal
    /// trousers, near-black hair.
    /// </summary>
    static void RealisticMaterials(GameObject m)
    {
        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        if (lit == null) return;
        foreach (var r in m.GetComponentsInChildren<Renderer>(true))
        {
            var mats = r.materials;
            string n = (r.name + " " + (mats.Length > 0 && mats[0] != null ? mats[0].name : "")).ToLowerInvariant();
            for (int i = 0; i < mats.Length; i++)
            {
                var old = mats[i];
                if (old == null) continue;
                Texture tex = old.HasProperty("_BaseMap") ? old.GetTexture("_BaseMap") : old.mainTexture;
                Texture nrm = old.HasProperty("_BumpMap") ? old.GetTexture("_BumpMap") : null;
                // The MakeHuman textures ship beside the model (the FBX's embedded ones don't survive import).
                string key = n.Contains("eyebrow") ? "eyebrow001" : n.Contains("eyelash") ? "eyelashes01" : n.Contains("curtains") ? "curtains_diffuse" : n.Contains("teeth") ? "teeth" : n.Contains("tongue") ? "tongue01_diffuse" : n.Contains("short0") ? "short02_diffuse"
                    : n.Contains("casualsuit") ? "male_casualsuit06_diffuse" : n.Contains("shoes") ? "shoes03_diffuse" : n.Contains("low-poly") || n.Contains("lowpoly") ? "brown_eye"
                    : "young_lightskinned_male_diffuse";
                var t2 = Resources.Load<Texture2D>("Characters/LeadTextures/" + key);
                if (t2 != null) tex = t2;
                var n2 = Resources.Load<Texture2D>("Characters/LeadTextures/" + key.Replace("_diffuse", "_normal"));
                if (n2 != null && key.Contains("_diffuse")) nrm = n2;
                var nm = new Material(lit) { name = old.name + "_Real" };
                if (tex != null) nm.SetTexture("_BaseMap", tex);
                if (nrm != null) { nm.SetTexture("_BumpMap", nrm); nm.EnableKeyword("_NORMALMAP"); }
                Color tint = Color.white;
                float smooth = 0.35f;
                bool cutout = n.Contains("eyebrow") || n.Contains("eyelash") || n.Contains("short0") || n.Contains("hair") || n.Contains("curtains");
                if (n.Contains("curtains")) { tint = new Color(0.85f, 0.85f, 0.85f); smooth = 0.28f; }   // matte black: no blue sky sheen   // black curtains: the texture carries the colour
                else if (n.Contains("short0") || n.Contains("hair")) { tint = new Color(0.32f, 0.3f, 0.32f); smooth = 0.45f; }
                else if (n.Contains("eyebrow")) tint = new Color(0.3f, 0.28f, 0.28f);   // dark brows to match
                else if (n.Contains("casualsuit")) smooth = 0.15f;
                else if (n.Contains("teeth")) smooth = 0.7f;
                else if (n.Contains("tongue")) smooth = 0.6f;
                else if (n.Contains("shoes")) { tint = new Color(0.55f, 0.42f, 0.32f); smooth = 0.55f; }
                else if (n.Contains("eye") && !n.Contains("eyebrow") && !n.Contains("eyelash")) smooth = 0.9f;
                else smooth = 0.38f;   // skin
                nm.SetColor("_BaseColor", tint);
                nm.SetFloat("_Smoothness", smooth);
                if (cutout)
                {
                    nm.SetFloat("_AlphaClip", 1f); nm.SetFloat("_Cutoff", 0.45f); nm.EnableKeyword("_ALPHATEST_ON");
                    nm.SetFloat("_Cull", 0f); nm.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
                }
                mats[i] = nm;
            }
            r.materials = mats;
            if (r is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = true;
        }
    }

    // ------------------------------------------------------------------ harness

    Vector3[] bodyVerts, legVerts;   // the model's torso and thigh surfaces at rest, in the visual's space

    /// <summary>Front (+1) or back (-1) of the body surface at this height and sideways offset (visual space).</summary>
    float Surface(float y, float x, int dir, float band = 0.035f)
    {
        float best = dir > 0 ? float.MinValue : float.MaxValue;
        foreach (var v in bodyVerts)
        {
            if (Mathf.Abs(v.y - y) > band || Mathf.Abs(v.x - x) > band) continue;
            best = dir > 0 ? Mathf.Max(best, v.z) : Mathf.Min(best, v.z);
        }
        return best == float.MinValue || best == float.MaxValue ? 0.12f * dir : best;
    }

    /// <summary>Half-width of the body at this height (visual space).</summary>
    float HalfWidth(float y, float band = 0.03f)
    {
        float w = 0f;
        foreach (var v in bodyVerts) if (Mathf.Abs(v.y - y) < band && Mathf.Abs(v.z) < 0.2f) w = Mathf.Max(w, Mathf.Abs(v.x));
        return w > 0f ? w : 0.16f;
    }

    /// <summary>
    /// Dark leather harness with brass buckles, fitted to the model's body: straps over each shoulder that
    /// cross on the chest, a belt, and a strap round each thigh. Each piece hangs from the bone it moves with.
    /// </summary>
    void BuildHarness()
    {
        Material leather = Mat(new Color(0.16f, 0.1f, 0.07f), 0.25f), brass = Mat(new Color(0.78f, 0.6f, 0.25f), 0.6f);
        // The body surface at rest (T-pose), from the model's skinned meshes.
        // Only vertices that move with the torso (or a thigh): in the T-pose the arms stick straight out and
        // would make the body look far wider than it is.
        var torsoBones = new HashSet<Transform>();
        foreach (var hb in new[] { HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest, HumanBodyBones.Neck })
        { var t = model.BoneOf(hb); if (t != null) torsoBones.Add(t); }
        var legBones = new HashSet<Transform>();
        foreach (var hb in new[] { HumanBodyBones.LeftUpperLeg, HumanBodyBones.RightUpperLeg })
        { var t = model.BoneOf(hb); if (t != null) legBones.Add(t); }
        var list = new List<Vector3>(); var legList = new List<Vector3>();
        foreach (var smr in model.Model.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            if (smr.name.ToLower().Contains("hair") || smr.name.ToLower().Contains("face")) continue;
            var baked = new Mesh();
            smr.BakeMesh(baked, true);
            var verts = baked.vertices;
            var bw = smr.sharedMesh.boneWeights;
            var bones = smr.bones;
            for (int k = 0; k < verts.Length && k < bw.Length; k++)
            {
                int bi = bw[k].boneIndex0;
                if (bi < 0 || bi >= bones.Length || bones[bi] == null) continue;
                Vector3 v = visual.InverseTransformPoint(smr.transform.TransformPoint(verts[k]));
                if (torsoBones.Contains(bones[bi])) list.Add(v);
                else if (legBones.Contains(bones[bi])) legList.Add(v);
            }
            Destroy(baked);
        }
        bodyVerts = list.ToArray();
        legVerts = legList.ToArray();
        Debug.Log($"[Avatar] harness fitted to {bodyVerts.Length} torso and {legVerts.Length} thigh points");
        if (bodyVerts.Length == 0) return;

        Transform upper = model.BoneOf(HumanBodyBones.UpperChest) ?? model.BoneOf(HumanBodyBones.Chest);
        Transform hipsB = model.BoneOf(HumanBodyBones.Hips);
        Transform lArm = model.BoneOf(HumanBodyBones.LeftUpperArm), rArm = model.BoneOf(HumanBodyBones.RightUpperArm);
        if (upper == null || hipsB == null || lArm == null || rArm == null) return;
        float shoulderY = visual.InverseTransformPoint(lArm.position).y;
        float waistY = visual.InverseTransformPoint(hipsB.position).y + 0.08f;
        float chestY = Mathf.Lerp(waistY, shoulderY, 0.55f);
        const float lift = 0.012f;   // straps sit just proud of the shirt

        // Over each shoulder, down the front, crossing on the chest to the opposite side of the belt.
        for (int i = 0; i < 2; i++)
        {
            float s = i == 0 ? -1f : 1f;
            float sx = s * HalfWidth(shoulderY - 0.06f) * 0.55f;
            Vector3 topFront = new Vector3(sx, shoulderY + 0.02f, Surface(shoulderY - 0.02f, sx, 1) + lift);
            Vector3 topBack = new Vector3(sx, shoulderY + 0.02f, Surface(shoulderY - 0.02f, sx, -1) - lift);
            Vector3 cross = new Vector3(0f, chestY, Surface(chestY, 0f, 1) + lift * 2f);
            Vector3 hipFront = new Vector3(-s * HalfWidth(waistY) * 0.7f, waistY, Surface(waistY, -s * HalfWidth(waistY) * 0.7f, 1) + lift);
            Vector3 backLow = new Vector3(-s * HalfWidth(waistY) * 0.6f, waistY, Surface(waistY, -s * HalfWidth(waistY) * 0.6f, -1) - lift);
            Strap(topBack, topFront, 0.045f, leather, upper);                 // over the shoulder
            Strap(topFront, cross, 0.045f, leather, upper);                   // down to the cross
            Strap(cross, hipFront, 0.045f, leather, upper);                   // on to the far hip
            Strap(topBack, backLow, 0.045f, leather, upper);                  // and down the back
        }
        // The brass ring where the straps cross.
        Buckle(new Vector3(0f, chestY, Surface(chestY, 0f, 1) + lift * 3f), 0.07f, brass, upper);

        // Belt round the waist, with a buckle at the front.
        Ring(waistY, 0.05f, leather, hipsB, 14);
        Buckle(new Vector3(0f, waistY, Surface(waistY, 0f, 1) + lift * 2.5f), 0.06f, brass, hipsB);
        // A strap round each thigh.
        for (int i = 0; i < 2; i++)
        {
            Transform leg = model.BoneOf(i == 0 ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg);
            if (leg == null) continue;
            Vector3 lp = visual.InverseTransformPoint(leg.position);
            ThighRing(lp.x, lp.y - 0.16f, 0.035f, leather, leg);
        }
    }

    void Strap(Vector3 a, Vector3 b, float width, Material m, Transform bone)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = "HarnessStrap";
        Destroy(go.GetComponent<Collider>());
        Vector3 wa = visual.TransformPoint(a), wb = visual.TransformPoint(b);
        go.transform.position = (wa + wb) * 0.5f;
        // Long along a->b, flat against the body (thin along the surface normal, which is roughly the visual's z).
        Vector3 along = (wb - wa).normalized;
        Vector3 side = Vector3.Cross(along, visual.forward);
        if (side.sqrMagnitude < 0.01f) side = Vector3.Cross(along, visual.up);
        go.transform.rotation = Quaternion.LookRotation(Vector3.Cross(side.normalized, along), along);
        go.transform.localScale = new Vector3(width, Vector3.Distance(wa, wb) + 0.01f, 0.012f);
        go.GetComponent<MeshRenderer>().sharedMaterial = m;
        go.transform.SetParent(bone, true);
    }

    void Buckle(Vector3 at, float size, Material m, Transform bone)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = "Buckle";
        Destroy(go.GetComponent<Collider>());
        go.transform.position = visual.TransformPoint(at);
        go.transform.rotation = visual.rotation * Quaternion.Euler(0f, 0f, 45f);
        go.transform.localScale = new Vector3(size, size, 0.015f);
        go.GetComponent<MeshRenderer>().sharedMaterial = m;
        go.transform.SetParent(bone, true);
    }

    /// <summary>A band round the body at this height, following its outline.</summary>
    void Ring(float y, float height, Material m, Transform bone, int segs)
    {
        var pts = new Vector3[segs];
        float hw = HalfWidth(y);
        for (int k = 0; k < segs; k++)
        {
            float a = k * Mathf.PI * 2f / segs;
            float x = Mathf.Sin(a) * hw * 0.95f;
            int dir = Mathf.Cos(a) >= 0f ? 1 : -1;
            float z = Surface(y, x, dir);
            pts[k] = new Vector3(x, y, z + dir * 0.012f);
        }
        for (int k = 0; k < segs; k++) Strap(pts[k], pts[(k + 1) % segs], height, m, bone);
    }

    void ThighRing(float cx, float y, float height, Material m, Transform bone)
    {
        const int segs = 10;
        // Thigh radius from the surface near it.
        float r = 0f;
        float cz = 0f; int nz = 0;
        foreach (var v in legVerts) if (Mathf.Abs(v.y - y) < 0.03f && Mathf.Sign(v.x) == Mathf.Sign(cx)) { cz += v.z; nz++; }
        if (nz > 0) cz /= nz;
        foreach (var v in legVerts) if (Mathf.Abs(v.y - y) < 0.03f && Mathf.Sign(v.x) == Mathf.Sign(cx)) r = Mathf.Max(r, new Vector2(v.x - cx, v.z - cz).magnitude);
        if (r <= 0f) r = 0.08f;
        r += 0.008f;
        var pts = new Vector3[segs];
        for (int k = 0; k < segs; k++) { float a = k * Mathf.PI * 2f / segs; pts[k] = new Vector3(cx + Mathf.Sin(a) * r, y, cz + Mathf.Cos(a) * r); }
        for (int k = 0; k < segs; k++) Strap(pts[k], pts[(k + 1) % segs], height, m, bone);
    }

    /// <summary>The Hookwarden crest on the back of the cloak: a gold hook rising over a battlemented wall.</summary>
    void AddCrest()
    {
        if (cloakBones == null || cloakBones.Length < 2) return;
        Material gold = Mat(new Color(0.85f, 0.68f, 0.3f), 0.5f);
        var root = new GameObject("Crest").transform;
        root.SetParent(cloakBones[1], false);
        root.localPosition = new Vector3(0f, -0.02f, -0.014f);   // outer face of the sheet
        void Bar(Vector3 p, Vector3 size, float zRot)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube); Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(root, false); g.transform.localPosition = p; g.transform.localRotation = Quaternion.Euler(0f, 0f, zRot);
            g.transform.localScale = size; g.GetComponent<MeshRenderer>().sharedMaterial = gold;
        }
        // The wall: a bar with three merlons.
        Bar(new Vector3(0f, -0.17f, 0f), new Vector3(0.24f, 0.03f, 0.004f), 0f);
        for (int k = -1; k <= 1; k++) Bar(new Vector3(k * 0.09f, -0.14f, 0f), new Vector3(0.04f, 0.03f, 0.004f), 0f);
        // The hook: an eye at the top, a straight shank, and a curved bill opening upwards.
        Bar(new Vector3(0f, 0.09f, 0f), new Vector3(0.05f, 0.018f, 0.004f), 0f);
        Bar(new Vector3(0f, 0.01f, 0f), new Vector3(0.02f, 0.16f, 0.004f), 0f);
        const float r = 0.045f; Vector3 c = new Vector3(r, -0.07f, 0f);
        for (int k = 0; k <= 6; k++)
        {
            float ang = Mathf.Lerp(180f, 360f, k / 6f) * Mathf.Deg2Rad;   // from the shank's foot, under and round, up to the point
            Bar(c + new Vector3(Mathf.Cos(ang) * r, Mathf.Sin(ang) * r, 0f), new Vector3(0.02f, 0.03f, 0.004f), ang * Mathf.Rad2Deg);
        }
        Bar(c + new Vector3(r, 0.02f, 0f), new Vector3(0.02f, 0.035f, 0.004f), 0f);   // the point
    }

    void MoveGear(Transform joint, HumanBodyBones bone, string name)
    {
        var holder = model.Holder(name, bone, joint.position);
        if (holder == null) return;
        var move = new List<Transform>();
        foreach (Transform c in joint)
        {
            if (c == chest || c == head || System.Array.IndexOf(shoulder, c) >= 0 || System.Array.IndexOf(hip, c) >= 0) continue;
            var r = c.GetComponent<Renderer>();
            if (c == cloak || (r != null && !blockBody.Contains(r))) move.Add(c);
        }
        foreach (var c in move)
        {
            Vector3 lp = c.localPosition; Quaternion lr = c.localRotation; Vector3 ls = c.localScale;
            c.SetParent(holder, false);
            c.localPosition = lp; c.localRotation = lr; c.localScale = ls;
        }
    }
}
