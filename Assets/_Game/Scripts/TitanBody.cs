using UnityEngine;

/// <summary>
/// A grey-box titan built from simple shapes, with a separate collider for each body part
/// (head, eyes, nape, arms, legs, body), each tagged with a TitanPart.
/// It has a slow, heavy procedural walk. For this step it walks in a circle so you can practise
/// hooking onto a moving giant; the AI (M2 step 4) will drive it instead.
///
/// Put it on an EMPTY GameObject (its position is the titan's feet). It adds its own Rigidbody.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class TitanBody : MonoBehaviour
{
    [Header("Size")]
    [Tooltip("Height in metres. Small 6–9, Standard 13–17, Large 23–27")]
    public float height = 15f;
    /// <summary>Every titan is built this many times its nominal height (the realistic pass: titans twice as big).</summary>
    public const float SizeScale = 2f;
    public const float MaxHeight = 40f;

    [Header("Look")]
    [Tooltip("Size, build, skin, hair and face. Leave Randomise On so every titan looks different.")]
    public TitanTraits traits = new TitanTraits();
    [Tooltip("Roll a new look (skin, hair, face) every time Play starts, keeping the height above")]
    public bool randomiseLook = true;
    public Color skinColour = new Color(0.86f, 0.66f, 0.56f);
    public Color napeColour = new Color(0.75f, 0.25f, 0.22f);

    [Header("Test walk (until the AI exists)")]
    public bool testWalkInCircle = true;
    [Tooltip("Walking speed in m/s")]
    public float walkSpeed = 2.2f;
    public float circleRadius = 18f;
    public Vector3 circleCentre = Vector3.zero;

    [Header("Limb cuts and regeneration (seconds)")]
    public float legRegenTime = 20f;
    public float armRegenTime = 15f;
    public float eyeRegenTime = 10f;
    [Tooltip("How long a severed part takes to grow back once regeneration finishes")]
    public float regrowTime = 2f;
    [Tooltip("Speed multiplier with one leg cut")]
    [Range(0f, 1f)] public float oneLegSpeed = 0.4f;
    [Tooltip("How exaggerated the one-legged limp looks (0 = none, 1 = normal, 2 = very heavy).")]
    [Range(0f, 2f)] public float limpStrength = 1f;
    [Tooltip("How much the titan lurches: it nearly stops each time its weight lands on the stump.")]
    [Range(0f, 1f)] public float limpLurch = 0.7f;

    [Header("Death")]
    [Tooltip("For practice: the titan stands back up at its start point after dying")]
    public bool respawnAfterDeath = true;
    public float respawnDelay = 6f;
    [Tooltip("When not respawning: sink into the ground and remove the body this long after dying")]
    public float removeAfter = 26f;
    [Tooltip("Seconds to topple over")]
    public float fallDuration = 1.6f;

    // ---- For other scripts (AI, blades) ----
    /// <summary>How fast the titan is moving, in m/s. Drives the walk animation.</summary>
    public float CurrentSpeed { get; set; }
    public bool IsDead { get; private set; }
    /// <summary>Raised once when the titan dies (used by missions and the spawner).</summary>
    public event System.Action<TitanBody> Died;
    /// <summary>A foot hit the ground (world position). Used for footstep sounds and screen shake.</summary>
    public event System.Action<TitanBody, Vector3> Footstep;
    /// <summary>A limb or eye was cut (type, world position).</summary>
    public event System.Action<TitanBody, TitanPart.PartType, Vector3> PartCut;
    /// <summary>Bosses: return a message to refuse a limb cut (the blade is turned), or null to allow it.</summary>
    [System.NonSerialized] public System.Func<TitanPart.PartType, string> PartCutGuard;
    /// <summary>Extra parts the lock-on can target (a Sovereign's throat-sac).</summary>
    [System.NonSerialized] public readonly System.Collections.Generic.List<TitanPart> extraLockTargets = new System.Collections.Generic.List<TitanPart>();
    /// <summary>A wooden training dummy: no blood, no gore, stands back up after a kill.</summary>
    [System.NonSerialized] public bool isDummy;
    /// <summary>
    /// Bosses: called on a graded nape cut (grade 0 weak, 1 good, 2 clean) before the titan dies.
    /// Return a message to block the kill (shown to the player), or null to let the cut kill it.
    /// </summary>
    public System.Func<int, Vector3, string> NapeHitHandler;
    /// <summary>Bosses: true while the nape is armoured (the lock-on then targets limbs instead).</summary>
    [System.NonSerialized] public bool NapeHardened;
    /// <summary>True when a TitanAI (or other script) moves the titan instead of the test walk.</summary>
    public bool ExternalDrive { get; set; }

    // ---- Pose overrides, written by TitanAI every frame and applied after the walk animation ----
    [System.NonSerialized] public readonly float[] armWeight = new float[2];
    [System.NonSerialized] public readonly Quaternion[] shoulderPose = { Quaternion.identity, Quaternion.identity };
    [System.NonSerialized] public readonly Quaternion[] elbowPose = { Quaternion.identity, Quaternion.identity };
    [System.NonSerialized] public float stompWeight;  // 0..1 raises one leg high
    [System.NonSerialized] public int stompSide = 1;
    [System.NonSerialized] public float slamWeight;   // 0..1 pitches the whole body forward onto the ground
    [System.NonSerialized] public float crouchWeight; // 0..1 bends down (wind-up, picking things up)
    [System.NonSerialized] public Quaternion headPose = Quaternion.identity;
    [System.NonSerialized] public float headWeight;
    [System.NonSerialized] public float jawOpen;      // 0 shut .. 1 wide open

    // ---- Limb state (index 0 = left, 1 = right) ----
    public bool IsLegCut(int side) => legTimer[side] > 0f;
    public bool IsArmCut(int side) => armTimer[side] > 0f;
    public bool IsEyeBlind(int side) => eyeTimer[side] > 0f;
    public bool BothLegsCut => IsLegCut(0) && IsLegCut(1);
    public bool IsBlind => IsEyeBlind(0) && IsEyeBlind(1);
    /// <summary>Can this arm swipe or grab? Used by the AI (next step).</summary>
    public bool CanUseArm(int side) => !IsArmCut(side) && !BothLegsCut;
    /// <summary>1 = full speed, slower with a leg cut, 0 when kneeling.</summary>
    public float SpeedMultiplier => BothLegsCut ? 0f : (IsLegCut(0) || IsLegCut(1)) ? oneLegSpeed : 1f;
    public Transform Hips { get; private set; }
    public Transform Chest { get; private set; }
    public Transform Neck { get; private set; }
    public Transform Head { get; private set; }
    public Transform Jaw { get; private set; }
    /// <summary>Mouth position in the world (where food goes).</summary>
    public Vector3 MouthPosition => Jaw != null ? Jaw.position + Head.forward * height * 0.05f : Head.position;
    public Transform NapeTransform { get; private set; }
    public Transform ShoulderLeft { get; private set; }
    public Transform ShoulderRight { get; private set; }
    public Transform ElbowLeft { get; private set; }
    public Transform ElbowRight { get; private set; }
    public Transform HipLeft { get; private set; }
    public Transform HipRight { get; private set; }
    public Transform KneeLeft { get; private set; }
    public Transform KneeRight { get; private set; }

    Rigidbody rb;
    float phase;
    float limpStance; // 0..1, how much weight is on the stump right now (set in Update, used in FixedUpdate)
    float circleAngle;
    Material skin, eyeMaterial, napeMaterial, blindMaterial;
    [Tooltip("Wear a lifelike body (MakeHuman model) over the hit-zone rig")]
    public bool realistic = true;
    [Tooltip("Which lifelike body (Resources/Characters/Titans/<name>Real). Empty: picked from the titan's build.")]
    public string modelName = "";
    /// <summary>Materials of the rig's own body shapes (hidden under a lifelike body). Boss add-ons use their own.</summary>
    public bool IsFleshMaterial(Material m) => m != null && (m == skin || m == eyeMaterial || m == napeMaterial || m == hairMaterial || m == pupilMaterial
        || m == mouthMaterial || m == teethMaterial || m == irisMaterial || m == irisMaterialB || m == shadowMaterial || m == skinDarkMaterial
        || m == lipMaterial || m == tearMaterial || m == moleMaterial || m == blotchMaterial);
    public Transform HandLeftT { get; private set; }
    public Transform HandRightT { get; private set; }
    readonly float[] legTimer = new float[2], armTimer = new float[2], eyeTimer = new float[2];
    readonly TitanPart[] eyeParts = new TitanPart[2], forearmParts = new TitanPart[2], shinParts = new TitanPart[2];
    TitanPart napePart;
    float kneel;      // 0 standing .. 1 kneeling
    float hipHeight = 0.5f; // unit-space hip height (depends on leg length)
    Material hairMaterial, pupilMaterial, mouthMaterial, teethMaterial, irisMaterial, irisMaterialB,
             shadowMaterial, skinDarkMaterial, lipMaterial, tearMaterial, moleMaterial, blotchMaterial;
    readonly Transform[] eyelids = new Transform[2];
    Material woundMaterial;
    readonly float[] lidRest = new float[2];
    float blinkTimer = 3f, blinkT = -1f, twitchTimer = 2f, twitchT;
    Quaternion twitchRot = Quaternion.identity;
    float steamTick;
    Vector3 startPosition;
    Quaternion startRotation;
    Quaternion deathStartRotation;
    Vector3 deathStartPosition;
    Vector3 fallAxis;
    Vector3 fallDirection;
    float deathTimer;
    bool landed;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        rb.isKinematic = true;                      // moved by code, but still pushes the player around
        rb.interpolation = RigidbodyInterpolation.Interpolate;

        if (traits == null) traits = new TitanTraits();
        if (randomiseLook) TitanTraits.RandomLook(traits);
        traits.height = height;
        skinColour = traits.skin;
        Build();                                    // built 1 unit tall...
        // A lifelike body over the hit-zone rig (the rig's shapes stay, invisible, for collisions and cuts).
        if (realistic) TitanFlesh.Attach(this);
        transform.localScale = Vector3.one * height; // ...then scaled up to full size

        startPosition = transform.position;
        startRotation = transform.rotation;
        ResetCircleAngle();
    }

    void ResetCircleAngle()
    {
        Vector3 fromCentre = transform.position - circleCentre;
        circleAngle = Mathf.Atan2(fromCentre.x, fromCentre.z);
    }

    // ------------------------------------------------------------------ death

    /// <summary>Called by Blades on a successful nape cut. The titan topples in the direction of the cut.</summary>
    public void Kill(Vector3 hitDirection)
    {
        if (IsDead) return;
        IsDead = true;
        CurrentSpeed = 0f;
        deathTimer = 0f;
        landed = false;
        deathStartRotation = transform.rotation;

        Vector3 flat = new Vector3(hitDirection.x, 0f, hitDirection.z);
        if (flat.sqrMagnitude < 0.01f) flat = transform.forward;
        fallDirection = flat.normalized;
        fallAxis = Vector3.Cross(Vector3.up, fallDirection); // rotating about this tips the body towards fallDirection
        deathStartPosition = transform.position;
        CacheDecayParts();

        var watch = System.Diagnostics.Stopwatch.StartNew();
        SteamFX.Burst(NapeTransform.position, height * 0.2f, 70);
        Died?.Invoke(this);
        if (watch.ElapsedMilliseconds > 8) Debug.Log($"[Perf] titan death effects took {watch.ElapsedMilliseconds} ms");
    }

    void UpdateDeath(float dt)
    {
        deathTimer += dt;
        float t = Mathf.Clamp01(deathTimer / fallDuration);
        float angle = 85f * t * t; // slow start, heavy finish
        rb.MoveRotation(Quaternion.AngleAxis(angle, fallAxis) * deathStartRotation);
        // Rest the body on the ground: its lowest point sits exactly on the ground (no floating, no sinking).
        if (deathTimer < removeAfter - 3f)
        {
            float shift = deathStartPosition.y - LowestPoint();
            rb.MovePosition(rb.position + Vector3.up * shift);
        }
        if (!respawnAfterDeath && landed) UpdateDecay();

        if (t >= 1f && !landed)
        {
            landed = true;
            CrushUnder(transform.position + fallDirection * height * 0.5f, fallDirection, height * 0.5f);
            SteamFX.Burst(transform.position + fallDirection * height * 0.5f, height * 0.3f, 90);
        }

        if (respawnAfterDeath && deathTimer > respawnDelay) Respawn();
        else if (!respawnAfterDeath && deathTimer > removeAfter - 3f)
        {
            // Evaporate: steam pours off as the body sinks, then it's gone.
            if (Random.value < 0.15f) SteamFX.Burst(transform.position + Random.insideUnitSphere * height * 0.4f, height * 0.12f, 12);
            transform.position += Vector3.down * (height * 0.12f * dt);
            if (deathTimer > removeAfter) Destroy(gameObject);
        }
    }

    // ---- Death decay: the body steams away until only a skeleton is left ----
    Renderer[] deathRenderers;
    Vector3[] deathScales;
    PrimitiveType[] deathShapes;
    bool[] deathIsFlesh;
    Material boneMaterial;
    float decaySteamTick;

    void CacheDecayParts()
    {
        deathRenderers = GetComponentsInChildren<Renderer>();
        deathScales = new Vector3[deathRenderers.Length];
        deathShapes = new PrimitiveType[deathRenderers.Length];
        deathIsFlesh = new bool[deathRenderers.Length];
        for (int i = 0; i < deathRenderers.Length; i++)
        {
            Renderer r = deathRenderers[i];
            deathScales[i] = r.transform.localScale;
            var mf = r.GetComponent<MeshFilter>();
            string mesh = mf != null && mf.sharedMesh != null ? mf.sharedMesh.name : "";
            deathShapes[i] = mesh.Contains("Capsule") ? PrimitiveType.Capsule : mesh.Contains("Sphere") ? PrimitiveType.Sphere : PrimitiveType.Cube;
            deathIsFlesh[i] = r.sharedMaterial == skin || r.sharedMaterial == napeMaterial;
        }
    }

    float LowestPoint()
    {
        if (deathRenderers == null) return transform.position.y;
        float min = float.MaxValue;
        foreach (Renderer r in deathRenderers) if (r != null && r.enabled) min = Mathf.Min(min, r.bounds.min.y);
        return min == float.MaxValue ? transform.position.y : min;
    }

    /// <summary>
    /// After landing the flesh evaporates in clouds of steam: limbs thin to bones, the head and
    /// chest shrink to skull and ribcage, the colour turns bone-white, and face and hair vanish.
    /// </summary>
    void UpdateDecay()
    {
        float k = Mathf.Clamp01((deathTimer - fallDuration - 0.5f) / 13f);
        if (boneMaterial == null) boneMaterial = MakeMaterial("TitanBone", new Color(0.88f, 0.84f, 0.74f));
        for (int i = 0; i < deathRenderers.Length; i++)
        {
            Renderer r = deathRenderers[i];
            if (r == null) continue;
            if (!deathIsFlesh[i])
            {
                if (k > 0.35f) r.enabled = false;   // eyes, hair, mouth, marks steam off first
                continue;
            }
            Vector3 sc = deathScales[i];
            switch (deathShapes[i])
            {
                case PrimitiveType.Capsule: r.transform.localScale = new Vector3(sc.x * Mathf.Lerp(1f, 0.25f, k), sc.y, sc.z * Mathf.Lerp(1f, 0.25f, k)); break;
                case PrimitiveType.Sphere: r.transform.localScale = sc * Mathf.Lerp(1f, 0.6f, k); break;
                default: r.transform.localScale = new Vector3(sc.x * Mathf.Lerp(1f, 0.45f, k), sc.y * Mathf.Lerp(1f, 0.7f, k), sc.z * Mathf.Lerp(1f, 0.45f, k)); break;
            }
            if (k > 0.6f && r.sharedMaterial != boneMaterial) r.sharedMaterial = boneMaterial;
        }
        // Heavy steam the whole time the flesh is burning off.
        decaySteamTick -= Time.fixedDeltaTime;
        if (k < 1f && decaySteamTick <= 0f && deathRenderers.Length > 0)
        {
            decaySteamTick = 0.12f;
            Renderer r = deathRenderers[Random.Range(0, deathRenderers.Length)];
            if (r != null) SteamFX.Burst(r.bounds.center, height * 0.12f, 14);
        }
    }

    /// <summary>Houses under a falling body collapse instead of the body clipping through them.</summary>
    public void CrushUnder(Vector3 centre, Vector3 along, float halfLength)
    {
        Quaternion rot = along.sqrMagnitude > 0.01f ? Quaternion.LookRotation(along) : transform.rotation;
        Collider[] hits = Physics.OverlapBox(centre + Vector3.up * height * 0.1f, new Vector3(height * 0.18f, height * 0.15f, halfLength), rot, ~0, QueryTriggerInteraction.Ignore);
        foreach (Collider c in hits)
        {
            var crushable = c.GetComponentInParent<Crushable>();
            if (crushable != null && !crushable.Crushed) crushable.Crush(transform.position);
        }
    }

    /// <summary>Bosses: every cut limb and eye grows back at once (with a burst of steam).</summary>
    public void HealAllLimbs()
    {
        for (int i = 0; i < 2; i++)
        {
            if (legTimer[i] > 0f) { legTimer[i] = 0f; SetSevered(KneeOf(i), false); }
            if (armTimer[i] > 0f) { armTimer[i] = 0f; SetSevered(ElbowOf(i), false); }
            if (eyeTimer[i] > 0f) { eyeTimer[i] = 0f; SetBlind(i, false); }
        }
        if (NapeTransform != null) SteamFX.Burst(NapeTransform.position, height * 0.15f, 40);
    }

    void Respawn()
    {
        IsDead = false;
        for (int i = 0; i < 2; i++)
        {
            if (legTimer[i] > 0f) { legTimer[i] = 0f; SetSevered(KneeOf(i), false); }
            if (armTimer[i] > 0f) { armTimer[i] = 0f; SetSevered(ElbowOf(i), false); }
            if (eyeTimer[i] > 0f) { eyeTimer[i] = 0f; SetBlind(i, false); }
        }
        kneel = 0f;
        landed = false;
        rb.position = startPosition;
        rb.rotation = startRotation;
        transform.SetPositionAndRotation(startPosition, startRotation);
        ResetCircleAngle();
    }

    // ------------------------------------------------------------------ body

    void Build()
    {
        TitanTraits t = traits;
        skin = MakeMaterial("TitanSkin", t.skin);
        eyeMaterial = MakeMaterial("TitanEye", new Color(0.93f, 0.91f, 0.86f));
        pupilMaterial = MakeMaterial("TitanPupil", new Color(0.05f, 0.04f, 0.04f));
        napeMaterial = MakeMaterial("TitanNape", napeColour);
        blindMaterial = MakeMaterial("TitanEyeBlind", new Color(0.8f, 0.15f, 0.1f));
        hairMaterial = MakeMaterial("TitanHair", t.hairColour);
        mouthMaterial = MakeMaterial("TitanMouth", new Color(0.18f, 0.06f, 0.06f));
        teethMaterial = MakeMaterial("TitanTeeth", new Color(0.9f, 0.88f, 0.8f));
        Color irisB = t.irisColour.r > 0.4f ? new Color(0.3f, 0.18f, 0.1f) : new Color(0.55f, 0.7f, 0.85f);
        irisMaterial = MakeMaterial("TitanIris", t.milkyEyes ? new Color(0.82f, 0.84f, 0.86f) : t.irisColour);
        irisMaterialB = MakeMaterial("TitanIrisB", t.milkyEyes ? new Color(0.82f, 0.84f, 0.86f) : irisB);
        shadowMaterial = MakeMaterial("TitanShadow", t.skin * 0.55f);
        skinDarkMaterial = MakeMaterial("TitanSkinDark", t.skin * 0.7f);
        lipMaterial = MakeMaterial("TitanLip", Color.Lerp(t.skin, new Color(0.7f, 0.3f, 0.3f), 0.45f));
        tearMaterial = MakeMaterial("TitanTear", new Color(0.75f, 0.85f, 0.95f), 0.95f);
        moleMaterial = MakeMaterial("TitanMole", t.skin * 0.35f);
        blotchMaterial = MakeMaterial("TitanBlotch", Color.Lerp(t.skin, new Color(0.85f, 0.55f, 0.5f), 0.35f));

        float w = t.width, th = t.limbThickness, arm = t.armLength, leg = t.legLength, hs = t.headSize;
        hipHeight = 0.5f * leg;

        // All measurements are for a titan about 1 unit tall; the whole thing is scaled up afterwards.
        Hips = Joint("Hips", transform, new Vector3(0f, hipHeight, 0f));
        Part(PrimitiveType.Sphere, Hips, Vector3.zero, new Vector3(0.2f * w, 0.11f, 0.14f * Mathf.Lerp(1f, t.belly, 0.5f)), skin, TitanPart.PartType.Body);

        Transform spine = Joint("Spine", Hips, new Vector3(0f, 0.02f, 0f));
        Part(PrimitiveType.Sphere, spine, new Vector3(0f, 0.06f, 0.01f * (t.belly - 1f)), new Vector3(0.18f * w * Mathf.Lerp(1f, t.belly, 0.6f), 0.16f, 0.13f * t.belly), skin, TitanPart.PartType.Body);

        Chest = Joint("Chest", spine, new Vector3(0f, 0.16f, 0f));
        Part(PrimitiveType.Sphere, Chest, new Vector3(0f, 0.03f, 0f), new Vector3(0.22f * w * t.chestSize, 0.16f * Mathf.Sqrt(t.chestSize), 0.14f * t.chestSize), skin, TitanPart.PartType.Body);

        Neck = Joint("Neck", Chest, new Vector3(0f, 0.13f, 0f));
        Part(PrimitiveType.Capsule, Neck, new Vector3(0f, 0.025f, 0f), new Vector3(0.06f * Mathf.Lerp(1f, w, 0.5f), 0.03f, 0.06f), skin, TitanPart.PartType.Body);

        // The nape: the only place a deep cut kills. Slightly sunk into the back of the neck.
        GameObject nape = Part(PrimitiveType.Cube, Neck, new Vector3(0f, 0.03f, -0.03f), new Vector3(0.07f, 0.05f, 0.025f), napeMaterial, TitanPart.PartType.Nape);
        NapeTransform = nape.transform;
        napePart = nape.GetComponent<TitanPart>();

        BuildHead(t, hs);

        // Arms (facing +Z, the titan's right side is +X)
        for (int i = 0; i < 2; i++)
        {
            float s = i == 0 ? -1f : 1f;
            TitanPart.PartType armType = s < 0 ? TitanPart.PartType.ArmLeft : TitanPart.PartType.ArmRight;
            string sideName = s < 0 ? "Left" : "Right";

            Transform shoulder = Joint("Shoulder" + sideName, Chest, new Vector3(s * 0.13f * w * Mathf.Sqrt(t.chestSize), 0.08f, 0f));
            Part(PrimitiveType.Sphere, shoulder, Vector3.zero, new Vector3(0.07f, 0.07f, 0.07f) * th, skin, armType);
            Part(PrimitiveType.Capsule, shoulder, new Vector3(0f, -0.095f * arm, 0f), new Vector3(0.06f * th, 0.095f * arm, 0.06f * th), skin, armType);
            Transform elbow = Joint("Elbow" + sideName, shoulder, new Vector3(0f, -0.19f * arm, 0f));
            forearmParts[i] = Part(PrimitiveType.Capsule, elbow, new Vector3(0f, -0.09f * arm, 0f), new Vector3(0.05f * th, 0.09f * arm, 0.05f * th), skin, armType).GetComponent<TitanPart>();
            Transform hand = Joint("Hand" + sideName, elbow, new Vector3(0f, -0.18f * arm, 0f));
            Part(PrimitiveType.Cube, hand, new Vector3(0f, -0.035f, 0.005f), new Vector3(0.045f, 0.07f, 0.025f) * Mathf.Lerp(1f, th, 0.6f), skin, armType);

            if (s < 0) { ShoulderLeft = shoulder; ElbowLeft = elbow; HandLeftT = hand; }
            else { ShoulderRight = shoulder; ElbowRight = elbow; HandRightT = hand; }
        }

        // Legs
        for (int i = 0; i < 2; i++)
        {
            float s = i == 0 ? -1f : 1f;
            TitanPart.PartType legType = s < 0 ? TitanPart.PartType.LegLeft : TitanPart.PartType.LegRight;
            string sideName = s < 0 ? "Left" : "Right";

            Transform hip = Joint("Hip" + sideName, Hips, new Vector3(s * 0.06f * w, -0.02f, 0f));
            Part(PrimitiveType.Capsule, hip, new Vector3(0f, -0.12f * leg, 0f), new Vector3(0.085f * th, 0.12f * leg, 0.085f * th), skin, legType);
            Transform knee = Joint("Knee" + sideName, hip, new Vector3(0f, -0.24f * leg, 0f));
            shinParts[i] = Part(PrimitiveType.Capsule, knee, new Vector3(0f, -0.105f * leg, 0f), new Vector3(0.065f * th, 0.105f * leg, 0.065f * th), skin, legType).GetComponent<TitanPart>();
            Part(PrimitiveType.Cube, knee, new Vector3(0f, -0.225f * leg, 0.025f), new Vector3(0.06f * th, 0.03f, 0.11f), skin, legType); // foot

            if (s < 0) { HipLeft = hip; KneeLeft = knee; }
            else { HipRight = hip; KneeRight = knee; }
        }
    }

    /// <summary>
    /// The face is where titans get unsettling (brief: "Titan design: faces and bodies"):
    /// eyes a little too big and too far apart that blink far too slowly, a mouth a fraction too
    /// wide, doll-smooth skin, and a fixed expression that never matches what the titan is doing.
    /// </summary>
    void BuildHead(TitanTraits t, float hs)
    {
        var rng = new System.Random(t.seed != 0 ? t.seed : 12345);
        float k = t.intensity;

        Head = Joint("Head", Neck, new Vector3(0f, 0.05f, 0f));
        Transform face = Joint("Face", Head, Vector3.zero);
        face.localScale = Vector3.one * hs;

        // Skull and jaw by head shape.
        Vector3 skull = new Vector3(0.15f, 0.17f, 0.155f);
        Vector3 jaw = new Vector3(0.11f, 0.04f, 0.09f);
        switch (t.headShape)
        {
            case HeadShape.Long: skull = new Vector3(0.135f, 0.2f, 0.15f); jaw.y = 0.05f; break;
            case HeadShape.SquareJawed: jaw = new Vector3(0.14f, 0.05f, 0.1f); break;
            case HeadShape.Narrow: skull = new Vector3(0.125f, 0.175f, 0.145f); jaw.x = 0.09f; break;
        }
        if (t.archetype == Archetype.ChildFace) { skull = new Vector3(0.16f, 0.17f, 0.16f); jaw = new Vector3(0.1f, 0.03f, 0.08f); }
        Part(PrimitiveType.Sphere, face, new Vector3(0f, 0.05f, 0.005f), skull, skin, TitanPart.PartType.Head);
        // The jaw hinges open (for eating and chewing). A dark maw sits behind it.
        Jaw = Joint("Jaw", face, new Vector3(0f, 0.022f, -0.01f));
        Part(PrimitiveType.Cube, Jaw, new Vector3(0f, -0.022f, 0.04f), jaw, skin, TitanPart.PartType.Head);
        Part(PrimitiveType.Cube, Jaw, new Vector3(0f, -0.004f, 0.04f + jaw.z * 0.45f), new Vector3(jaw.x * 0.75f, 0.006f, 0.006f), teethMaterial, TitanPart.PartType.Head, false);
        Part(PrimitiveType.Cube, face, new Vector3(0f, 0.008f, 0.045f), new Vector3(jaw.x * 0.8f, 0.03f, 0.05f), mouthMaterial, TitanPart.PartType.Head, false);
        if (t.archetype == Archetype.Elder)
        {
            // Sunken cheeks.
            for (int i = 0; i < 2; i++)
                Part(PrimitiveType.Sphere, face, new Vector3((i == 0 ? -1f : 1f) * 0.05f, 0.025f, 0.06f), new Vector3(0.025f, 0.03f, 0.01f), shadowMaterial, TitanPart.PartType.Head, false);
        }

        // ---- Eyes: white (the target, goes red when blinded), coloured iris, pupil, eyelid ----
        float spacing = 0.032f * t.eyeSpacing;
        for (int i = 0; i < 2; i++)
        {
            float side = i == 0 ? -1f : 1f;
            float size = t.eyeSize;
            Vector3 eyeScale = new Vector3(0.028f, 0.022f, 0.015f) * size;
            Vector3 eyePos = new Vector3(side * spacing, 0.06f, 0.07f);
            switch (t.eyeShape)
            {
                case EyeShape.Narrow: eyeScale.y *= 0.6f; break;
                case EyeShape.Bulging: eyeScale.z *= 1.8f; eyePos.z += 0.004f; break;
                case EyeShape.Sunken:
                    eyePos.z -= 0.004f;
                    Part(PrimitiveType.Sphere, face, eyePos + new Vector3(0f, 0f, -0.002f), eyeScale * 1.35f, shadowMaterial, TitanPart.PartType.Head, false);
                    break;
            }
            if (t.archetype == Archetype.Startled) eyeScale.y *= 1.2f;

            var eye = Part(PrimitiveType.Sphere, face, eyePos, eyeScale, eyeMaterial, i == 0 ? TitanPart.PartType.EyeLeft : TitanPart.PartType.EyeRight);
            eyeParts[i] = eye.GetComponent<TitanPart>();
            Vector3 front = eyePos + new Vector3(0f, 0f, eyeScale.z * 0.47f);
            float irisSize = Mathf.Min(eyeScale.x, eyeScale.y) * 0.62f;
            Material iris = (t.mismatchedEye && i == 1) ? irisMaterialB : irisMaterial;
            Part(PrimitiveType.Sphere, face, front, new Vector3(irisSize, irisSize, 0.003f), iris, TitanPart.PartType.Head, false);
            if (!t.milkyEyes)
            {
                float pupil = irisSize * 0.45f * t.pupilSize;
                Part(PrimitiveType.Sphere, face, front + new Vector3(0f, 0f, 0.0012f), new Vector3(pupil, pupil, 0.003f), pupilMaterial, TitanPart.PartType.Head, false);
            }

            // Eyelid: a skin cap that lowers to blink. Hooded and Blank faces keep it half shut.
            var lidPivot = Joint("Eyelid" + i, face, eyePos + new Vector3(0f, eyeScale.y * 0.5f, 0f));
            Part(PrimitiveType.Sphere, lidPivot, new Vector3(0f, -eyeScale.y * 0.5f, 0.001f), eyeScale * 1.08f, skin, TitanPart.PartType.Head, false);
            eyelids[i] = lidPivot;
            lidRest[i] = 0f;
            if (t.eyeShape == EyeShape.Hooded) lidRest[i] = 0.4f;
            if (t.archetype == Archetype.Blank) lidRest[i] = Mathf.Max(lidRest[i], 0.45f * k + 0.1f);
            if (t.archetype == Archetype.Startled) lidRest[i] = 0f;
            SetLid(i, lidRest[i]);

            if (t.archetype == Archetype.Mourner)
            {
                // Wet eyes: a glossy tear track.
                Part(PrimitiveType.Cube, face, eyePos + new Vector3(0f, -0.022f, 0.004f), new Vector3(0.004f, 0.025f, 0.002f), tearMaterial, TitanPart.PartType.Head, false);
            }

            // Brows carry the archetype.
            float tilt = 0f, browY = 0.082f + eyeScale.y * 0.3f;
            switch (t.archetype)
            {
                case Archetype.Mourner: tilt = side * -22f * k; browY += 0.004f; break;
                case Archetype.Startled: browY += 0.012f * k; break;
                case Archetype.Grinner: tilt = side * 6f * k; break;
                case Archetype.Elder: tilt = side * -6f; break;
                case Archetype.ChildFace: browY += 0.006f; break;
            }
            Material browMat = t.hair == HairStyle.Bald ? skinDarkMaterial : hairMaterial;
            var brow = Part(PrimitiveType.Cube, face, new Vector3(side * spacing, browY, 0.072f), new Vector3(0.032f * size, 0.005f, 0.01f), browMat, TitanPart.PartType.Head, false);
            brow.transform.localRotation = Quaternion.Euler(0f, 0f, tilt);

            // Ears: flat or sticking out.
            var ear = Part(PrimitiveType.Sphere, face, new Vector3(side * (skull.x * 0.5f + 0.003f), 0.05f, 0f), new Vector3(0.012f, 0.035f, 0.025f) * t.earSize, skin, TitanPart.PartType.Head, false);
            if (t.earsStickOut) ear.transform.localRotation = Quaternion.Euler(0f, side * 35f, 0f);
        }

        // ---- Nose ----
        Vector3 nosePos = new Vector3(0f, 0.04f, 0.078f);
        switch (t.nose)
        {
            case NoseShape.Flat: Part(PrimitiveType.Cube, face, nosePos, new Vector3(0.022f, 0.022f, 0.012f), skin, TitanPart.PartType.Head, false); break;
            case NoseShape.Tiny: Part(PrimitiveType.Sphere, face, nosePos, new Vector3(0.012f, 0.012f, 0.012f), skin, TitanPart.PartType.Head, false); break;
            case NoseShape.Broad: Part(PrimitiveType.Sphere, face, nosePos + new Vector3(0f, -0.004f, 0f), new Vector3(0.034f, 0.024f, 0.02f), skin, TitanPart.PartType.Head, false); break;
            case NoseShape.Hooked:
                var n = Part(PrimitiveType.Cube, face, nosePos + new Vector3(0f, 0.003f, 0.004f), new Vector3(0.014f, 0.034f, 0.016f), skin, TitanPart.PartType.Head, false);
                n.transform.localRotation = Quaternion.Euler(-18f, 0f, 0f);
                break;
        }

        BuildMouth(face, t, rng);
        BuildHair(face, t, rng, skull);
        BuildSkinMarks(face, t, rng);
    }

    void BuildMouth(Transform face, TitanTraits t, System.Random rng)
    {
        float k = t.intensity;
        float mw = 0.06f;
        switch (t.mouth) { case MouthShape.Wide: mw = 0.08f; break; case MouthShape.Thin: mw = 0.055f; break; }
        if (t.archetype == Archetype.Grinner) mw *= 1f + 0.45f * k;   // a fraction (or a lot) too wide
        float lipH = t.mouth == MouthShape.Thin ? 0.004f : t.mouth == MouthShape.Overfull ? 0.012f : 0.007f;
        Vector3 c = new Vector3(0f, 0.016f, 0.073f);
        float openness = 0f;   // 0 shut .. 1 gaping
        float curve = 0f;      // + smile, - frown (degrees at the corners)
        switch (t.archetype)
        {
            case Archetype.Grinner: curve = 35f * k; openness = 0.35f; break;
            case Archetype.Mourner: curve = -22f * k; break;
            case Archetype.Blank: openness = 0.1f * k; break;
            case Archetype.ChildFace: curve = 15f * k; break;
            case Archetype.Elder: curve = -8f; break;
            case Archetype.Startled: openness = 0.55f * k; break;
        }

        // The dark mouth opening.
        float openH = Mathf.Lerp(lipH, 0.035f, openness);
        Part(PrimitiveType.Cube, face, c + new Vector3(0f, -openH * 0.3f, 0f), new Vector3(mw * 0.9f, openH, 0.01f), mouthMaterial, TitanPart.PartType.Head, false);

        // Teeth: even, gapped, or far too many. Lipless mouths show them all the time.
        bool showTeeth = openness > 0.2f || t.mouth == MouthShape.Lipless || t.archetype == Archetype.Grinner;
        if (showTeeth)
        {
            float ty = c.y + openH * 0.15f;
            switch (t.teeth)
            {
                case Teeth.Even:
                    Part(PrimitiveType.Cube, face, new Vector3(0f, ty, c.z + 0.003f), new Vector3(mw * 0.85f, Mathf.Min(0.008f, openH * 0.5f), 0.006f), teethMaterial, TitanPart.PartType.Head, false);
                    break;
                case Teeth.Gapped:
                    for (int i = 0; i < 6; i++)
                    {
                        if (rng.NextDouble() < 0.3) continue;
                        float x = Mathf.Lerp(-mw * 0.4f, mw * 0.4f, i / 5f);
                        Part(PrimitiveType.Cube, face, new Vector3(x, ty, c.z + 0.003f), new Vector3(mw * 0.1f, Mathf.Min(0.009f, openH * 0.55f), 0.006f), teethMaterial, TitanPart.PartType.Head, false);
                    }
                    break;
                case Teeth.TooMany:
                    for (int row = 0; row < 2; row++)
                        for (int i = 0; i < 12; i++)
                        {
                            float x = Mathf.Lerp(-mw * 0.43f, mw * 0.43f, i / 11f);
                            Part(PrimitiveType.Cube, face, new Vector3(x, ty - row * 0.005f, c.z + 0.003f - row * 0.002f), new Vector3(mw * 0.06f, 0.005f, 0.005f), teethMaterial, TitanPart.PartType.Head, false);
                        }
                    break;
            }
        }

        // Lips and the curl at the corners.
        if (t.mouth != MouthShape.Lipless)
        {
            Material lip = t.mouth == MouthShape.Overfull ? lipMaterial : skinDarkMaterial;
            Part(PrimitiveType.Cube, face, c + new Vector3(0f, openH * 0.55f, 0.001f), new Vector3(mw * 0.85f, lipH * 0.6f, 0.011f), lip, TitanPart.PartType.Head, false);
            Part(PrimitiveType.Cube, face, c + new Vector3(0f, -openH * 0.9f, 0.001f), new Vector3(mw * 0.8f, lipH * 0.7f, 0.011f), lip, TitanPart.PartType.Head, false);
        }
        if (Mathf.Abs(curve) > 1f)
        {
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                var corner = Part(PrimitiveType.Cube, face, c + new Vector3(side * mw * 0.5f, Mathf.Sign(curve) * 0.004f, -0.002f),
                                  new Vector3(mw * 0.25f, Mathf.Max(0.005f, lipH), 0.01f), mouthMaterial, TitanPart.PartType.Head, false);
                corner.transform.localRotation = Quaternion.Euler(0f, side * 12f, side * curve);
            }
        }
    }

    void BuildHair(Transform face, TitanTraits t, System.Random rng, Vector3 skull)
    {
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        Vector3 top = new Vector3(0f, 0.05f + skull.y * 0.3f, 0f);
        Vector3 cap = new Vector3(skull.x * 1.05f, skull.y * 0.6f, skull.z * 1.06f);
        bool elderThin = t.archetype == Archetype.Elder;
        switch (t.hair)
        {
            case HairStyle.Bald: break;
            case HairStyle.Cropped:
                Part(PrimitiveType.Sphere, face, top + new Vector3(0f, 0f, -0.008f), cap, hairMaterial, TitanPart.PartType.Head, false);
                break;
            case HairStyle.Receding:
                Part(PrimitiveType.Sphere, face, top + new Vector3(0f, -0.012f, -0.035f), new Vector3(cap.x, cap.y * 0.9f, cap.z * 0.75f), hairMaterial, TitanPart.PartType.Head, false);
                break;
            case HairStyle.LongLank:
                Part(PrimitiveType.Sphere, face, top + new Vector3(0f, 0f, -0.008f), cap, hairMaterial, TitanPart.PartType.Head, false);
                Part(PrimitiveType.Cube, face, new Vector3(0f, 0f, -skull.z * 0.42f), new Vector3(skull.x * 0.95f, 0.18f, 0.035f), hairMaterial, TitanPart.PartType.Head, false);
                for (int i = 0; i < 2; i++)
                    Part(PrimitiveType.Cube, face, new Vector3((i == 0 ? -1f : 1f) * skull.x * 0.48f, 0.0f, -0.02f), new Vector3(0.022f, 0.16f, 0.08f), hairMaterial, TitanPart.PartType.Head, false);
                break;
            case HairStyle.Shaggy:
                for (int i = 0; i < (elderThin ? 5 : 11); i++)
                {
                    float a = i / 11f * Mathf.PI * 2f;
                    Vector3 p = top + new Vector3(Mathf.Sin(a) * skull.x * 0.38f, R(-0.025f, 0.015f), Mathf.Cos(a) * skull.z * 0.38f - 0.01f);
                    Part(PrimitiveType.Sphere, face, p, Vector3.one * R(0.05f, 0.08f), hairMaterial, TitanPart.PartType.Head, false);
                }
                break;
            case HairStyle.Topknot:
                Part(PrimitiveType.Sphere, face, top + new Vector3(0f, -0.005f, -0.01f), cap * 0.98f, hairMaterial, TitanPart.PartType.Head, false);
                Part(PrimitiveType.Sphere, face, top + new Vector3(0f, cap.y * 0.6f, -0.03f), Vector3.one * 0.05f, hairMaterial, TitanPart.PartType.Head, false);
                break;
            case HairStyle.Patchy:
                // Clumps with bare scalp between them: one of the most unsettling looks.
                for (int i = 0; i < 6; i++)
                {
                    Vector3 p = top + new Vector3(R(-0.05f, 0.05f), R(-0.015f, 0.02f), R(-0.06f, 0.03f));
                    Part(PrimitiveType.Sphere, face, p, new Vector3(R(0.03f, 0.06f), R(0.02f, 0.035f), R(0.03f, 0.06f)), hairMaterial, TitanPart.PartType.Head, false);
                }
                break;
        }
    }

    void BuildSkinMarks(Transform face, TitanTraits t, System.Random rng)
    {
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        switch (t.marks)
        {
            case SkinMarks.Freckles:
                for (int i = 0; i < 18; i++)
                    Part(PrimitiveType.Sphere, face, new Vector3(R(-0.045f, 0.045f), R(0.03f, 0.055f), 0.074f), Vector3.one * 0.004f, skinDarkMaterial, TitanPart.PartType.Head, false);
                break;
            case SkinMarks.Moles:
                for (int i = 0; i < 3; i++)
                    Part(PrimitiveType.Sphere, face, new Vector3(R(-0.05f, 0.05f), R(0.0f, 0.08f), 0.072f), Vector3.one * R(0.005f, 0.009f), moleMaterial, TitanPart.PartType.Head, false);
                break;
            case SkinMarks.Wrinkles:
                for (int i = 0; i < 3; i++)
                    Part(PrimitiveType.Cube, face, new Vector3(0f, 0.1f + i * 0.008f, 0.066f - i * 0.004f), new Vector3(0.06f - i * 0.01f, 0.0015f, 0.01f), skinDarkMaterial, TitanPart.PartType.Head, false);
                break;
            case SkinMarks.Blotches:
                for (int i = 0; i < 4; i++)
                    Part(PrimitiveType.Sphere, face, new Vector3(R(-0.06f, 0.06f), R(-0.01f, 0.09f), R(0.04f, 0.07f)), new Vector3(R(0.02f, 0.04f), R(0.02f, 0.035f), 0.02f), blotchMaterial, TitanPart.PartType.Head, false);
                break;
        }
    }

    void SetLid(int i, float closed)
    {
        // Rotating the lid cap down over the eye: 0 open, 1 shut.
        if (eyelids[i] != null) eyelids[i].localRotation = Quaternion.Euler(Mathf.Lerp(-80f, 0f, closed), 0f, 0f);
    }

    Transform Joint(string jointName, Transform parent, Vector3 localPosition)
    {
        var t = new GameObject(jointName).transform;
        t.SetParent(parent, false);
        t.localPosition = localPosition;
        return t;
    }

    GameObject Part(PrimitiveType shape, Transform parent, Vector3 localPosition, Vector3 localScale,
                    Material material, TitanPart.PartType type, bool hasCollider = true)
    {
        GameObject go = GameObject.CreatePrimitive(shape);
        go.name = type.ToString();
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPosition;
        go.transform.localScale = localScale;
        go.GetComponent<MeshRenderer>().sharedMaterial = material;

        if (hasCollider)
        {
            var tag = go.AddComponent<TitanPart>();
            tag.type = type;
            tag.titan = this;
        }
        else
        {
            if (Application.isPlaying) Destroy(go.GetComponent<Collider>()); else DestroyImmediate(go.GetComponent<Collider>());
        }
        return go;
    }

    static Material MakeMaterial(string materialName, Color colour, float smoothness = 0.25f)
    {
        // Stylised toon shading (falls back to URP Lit if the toon shader is missing).
        Shader shader = Shader.Find("TitanGame/Toon");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        var mat = new Material(shader) { name = materialName };
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", colour);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", colour);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
        return mat;
    }

    // ------------------------------------------------------------------ limb cuts

    /// <summary>
    /// Called by Blades when a part is cut. Returns a short message for the player, or null if nothing changed.
    ///  Legs: one cut slows it, both cut drops it to its knees. Arms: a cut arm can't swipe or grab.
    ///  Eyes: both blinded and it can't track you. Everything regrows with steam.
    /// </summary>
    public string CutPart(TitanPart.PartType type)
    {
        if (PartCutGuard != null && PartCutGuard(type) is string refused) return refused;   // armoured (a Warden's forearms)
        string result = CutPartInternal(type);
        if (result != null) PartCut?.Invoke(this, type, PartPosition(type));
        return result;
    }

    Vector3 PartPosition(TitanPart.PartType type)
    {
        switch (type)
        {
            case TitanPart.PartType.LegLeft: return KneeLeft.position;
            case TitanPart.PartType.LegRight: return KneeRight.position;
            case TitanPart.PartType.ArmLeft: return ElbowLeft.position;
            case TitanPart.PartType.ArmRight: return ElbowRight.position;
            case TitanPart.PartType.EyeLeft: return eyeParts[0].transform.position;
            case TitanPart.PartType.EyeRight: return eyeParts[1].transform.position;
            default: return Head.position;
        }
    }

    string CutPartInternal(TitanPart.PartType type)
    {
        if (IsDead) return null;
        switch (type)
        {
            case TitanPart.PartType.LegLeft:
            case TitanPart.PartType.LegRight:
            {
                int side = type == TitanPart.PartType.LegLeft ? 0 : 1;
                if (IsLegCut(side)) return null;
                legTimer[side] = legRegenTime;
                SetSevered(KneeOf(side), true);
                SteamFX.Burst(KneeOf(side).position, height * 0.08f, 40);
                return BothLegsCut ? "Both legs cut: it's down!" : "Leg cut: it's slowing";
            }
            case TitanPart.PartType.ArmLeft:
            case TitanPart.PartType.ArmRight:
            {
                int side = type == TitanPart.PartType.ArmLeft ? 0 : 1;
                if (IsArmCut(side)) return null;
                armTimer[side] = armRegenTime;
                SetSevered(ElbowOf(side), true);
                SteamFX.Burst(ElbowOf(side).position, height * 0.06f, 30);
                return "Arm severed: it can't grab with it";
            }
            case TitanPart.PartType.EyeLeft:
            case TitanPart.PartType.EyeRight:
            {
                int side = type == TitanPart.PartType.EyeLeft ? 0 : 1;
                if (IsEyeBlind(side)) return null;
                eyeTimer[side] = eyeRegenTime;
                SetBlind(side, true);
                SteamFX.Burst(eyeParts[side].transform.position, height * 0.03f, 15);
                return IsBlind ? "Blinded!" : "One eye out";
            }
            default:
                return null;
        }
    }

    /// <summary>Points a lock-on can target: nape, plus any arm, leg or eye that isn't already cut.</summary>
    public void GetLockTargets(System.Collections.Generic.List<TitanPart> into)
    {
        into.Clear();
        if (IsDead) return;
        if (!NapeHardened) into.Add(napePart);   // the lock-on skips an armoured nape and goes for the limbs
        for (int i = 0; i < 2; i++)
        {
            if (!IsLegCut(i)) into.Add(shinParts[i]);
            if (!IsArmCut(i)) into.Add(forearmParts[i]);
            if (!IsEyeBlind(i)) into.Add(eyeParts[i]);
        }
        into.AddRange(extraLockTargets);
        // Parts with their collider switched off (an eyeless Primal Titan, say) can't be struck.
        into.RemoveAll(p => p == null || p.GetComponent<Collider>() == null || !p.GetComponent<Collider>().enabled);
    }

    Transform KneeOf(int side) => side == 0 ? KneeLeft : KneeRight;
    Transform ElbowOf(int side) => side == 0 ? ElbowLeft : ElbowRight;

    void SetSevered(Transform joint, bool severed)
    {
        foreach (Renderer r in joint.GetComponentsInChildren<Renderer>(true)) r.enabled = !severed;
        foreach (Collider c in joint.GetComponentsInChildren<Collider>(true)) c.enabled = !severed;
        joint.localScale = Vector3.one;

        if (severed && Application.isPlaying && !isDummy) BloodFX.DropLimb(joint, height);

        // Brief: damage shows as glowing, steaming wounds rather than gore.
        Transform wound = joint.parent != null ? joint.parent.Find("Wound_" + joint.name) : null;
        if (severed && wound == null && joint.parent != null)
        {
            if (woundMaterial == null)
            {
                woundMaterial = MakeMaterial("TitanWound", new Color(1f, 0.45f, 0.25f));
                if (woundMaterial.HasProperty("_EmissionColor")) woundMaterial.SetColor("_EmissionColor", new Color(2.2f, 0.7f, 0.25f));
            }
            var w = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            w.name = "Wound_" + joint.name;
            Destroy(w.GetComponent<Collider>());
            w.transform.SetParent(joint.parent, false);
            w.transform.localPosition = joint.localPosition;
            w.transform.localScale = new Vector3(0.05f, 0.025f, 0.05f);
            w.GetComponent<MeshRenderer>().sharedMaterial = woundMaterial;
        }
        else if (!severed && wound != null)
        {
            Destroy(wound.gameObject);
        }
    }

    void SetBlind(int side, bool blind)
    {
        eyeParts[side].GetComponent<Renderer>().sharedMaterial = blind ? blindMaterial : eyeMaterial;
        eyeParts[side].GetComponent<Collider>().enabled = !blind;
    }

    void UpdateLimbs(float dt)
    {
        bool steamNow = false;
        steamTick -= dt;
        if (steamTick <= 0f) { steamTick = 0.3f; steamNow = true; }

        for (int i = 0; i < 2; i++)
        {
            Tick(ref legTimer[i], KneeOf(i), dt, steamNow, height * 0.04f);
            Tick(ref armTimer[i], ElbowOf(i), dt, steamNow, height * 0.03f);
            if (eyeTimer[i] > 0f)
            {
                eyeTimer[i] -= dt;
                if (steamNow) SteamFX.Burst(eyeParts[i].transform.position, height * 0.015f, 4);
                if (eyeTimer[i] <= 0f) SetBlind(i, false);
            }
        }
        kneel = Mathf.MoveTowards(kneel, BothLegsCut ? 1f : 0f, dt * 1.5f);
    }

    /// <summary>Counts down a severed limb: steams the stump, then grows the part back over regrowTime.</summary>
    void Tick(ref float timer, Transform joint, float dt, bool steamNow, float steamSize)
    {
        if (timer <= 0f) return;
        timer -= dt;
        if (steamNow) SteamFX.Burst(joint.position, steamSize, 6);

        if (timer <= regrowTime && timer > 0f)
        {
            // Regrowing: the part reappears small and swells back to full size.
            if (!joint.GetComponentInChildren<Renderer>().enabled) SetSevered(joint, false);
            float t = 1f - timer / regrowTime;
            joint.localScale = Vector3.one * Mathf.Lerp(0.15f, 1f, t);
        }
        if (timer <= 0f)
        {
            timer = 0f;
            joint.localScale = Vector3.one;
        }
    }

    // ------------------------------------------------------------------ movement + animation

    void FixedUpdate()
    {
        if (IsDead)
        {
            UpdateDeath(Time.fixedDeltaTime);
            return;
        }
        if (!testWalkInCircle || ExternalDrive) return;

        float dt = Time.fixedDeltaTime;
        CurrentSpeed = walkSpeed * SpeedMultiplier;
        if (CurrentSpeed <= 0.01f) return; // kneeling: stays where it fell
        // Lurch: when its weight lands on the stump it almost stops, then stumbles forward off the good leg.
        float lurch = 1f - limpLurch * limpStance;
        circleAngle += CurrentSpeed * lurch / Mathf.Max(1f, circleRadius) * dt;

        Vector3 position = circleCentre + new Vector3(Mathf.Sin(circleAngle), 0f, Mathf.Cos(circleAngle)) * circleRadius;
        Vector3 facing = new Vector3(Mathf.Cos(circleAngle), 0f, -Mathf.Sin(circleAngle)); // along the circle
        rb.MovePosition(position);
        rb.MoveRotation(Quaternion.LookRotation(facing, Vector3.up));
    }

    void Update()
    {
        // Slow, heavy walk: the step rate scales with speed relative to the titan's size,
        // so bigger titans take slower, longer strides.
        float dt = Time.deltaTime;
        UpdateLimbs(dt);

        bool leftCut = IsLegCut(0), rightCut = IsLegCut(1);
        // Quirk: a permanent limp (a lighter version of the one-leg gait).
        bool quirkLimp = traits.quirk == Quirk.Limp && !leftCut && !rightCut;
        if (quirkLimp) { leftCut = traits.quirkSide < 0; rightCut = !leftCut; }
        bool oneLeg = leftCut ^ rightCut;
        float limpSide = leftCut ? -1f : 1f;          // -1 = stump on the left, +1 = stump on the right
        float L = oneLeg ? limpStrength * (quirkLimp ? 0.45f : 1f) : 0f;

        // With one leg it takes full-size, ugly steps (just covering less ground), and hurries off the stump.
        float amount = oneLeg && !quirkLimp ? 1f : Mathf.Clamp01(CurrentSpeed / Mathf.Max(0.1f, walkSpeed));
        float rate = oneLeg && !quirkLimp ? walkSpeed * 0.75f : CurrentSpeed;
        float s0 = Mathf.Sin(phase);
        // s > 0: left leg swings forward, right leg carries the weight. s < 0: the opposite.
        float stance = oneLeg ? Mathf.Max(0f, leftCut ? -s0 : s0) : 0f;
        phase += dt * (rate / Mathf.Max(0.5f, height)) * 6f * (1f + 0.9f * stance * L);
        float s = Mathf.Sin(phase);
        if (CurrentSpeed > 0.05f && Mathf.Sign(s) != Mathf.Sign(s0) && kneel < 0.5f)
        {
            // A foot lands each time the stride swaps legs.
            Transform foot = s > 0f ? KneeRight : KneeLeft;   // s>0: left swings, right carries weight
            Vector3 fp = foot.position; fp.y = transform.position.y;
            Footstep?.Invoke(this, fp);
        }
        limpStance = oneLeg ? Mathf.Clamp01(Mathf.Max(0f, leftCut ? -s : s) * L) : 0f;

        // Legs: negative X rotation swings a leg forward; knees bend while that leg swings through.
        float leftSwing = leftCut && oneLeg ? 0.35f : 1f;   // the stump barely swings: it gets dragged
        float rightSwing = rightCut && oneLeg ? 0.35f : 1f;
        float leftKnee = leftCut && oneLeg ? 0.15f : 1f;    // and stays stiff
        float rightKnee = rightCut && oneLeg ? 0.15f : 1f;
        float splay = 9f * L;                               // stump swings out to the side
        HipLeft.localRotation = Quaternion.Euler(-s * 25f * amount * leftSwing, 0f, leftCut && oneLeg ? -splay : 0f);
        HipRight.localRotation = Quaternion.Euler(s * 25f * amount * rightSwing, 0f, rightCut && oneLeg ? splay : 0f);
        KneeLeft.localRotation = Quaternion.Euler(Mathf.Max(0f, s) * 40f * amount * leftKnee
                                                  + (rightCut && oneLeg ? 12f * L : 0f), 0f, 0f);  // good leg stays bent, taking the load
        KneeRight.localRotation = Quaternion.Euler(Mathf.Max(0f, -s) * 40f * amount * rightKnee
                                                   + (leftCut && oneLeg ? 12f * L : 0f), 0f, 0f);

        // Arms swing opposite to the legs. Limping: the arm on the stump side flails out for balance.
        float flail = limpStance * 35f;
        ShoulderLeft.localRotation = Quaternion.Euler(s * 18f * amount - (leftCut && oneLeg ? flail * 0.6f : 0f), 0f,
                                                      -8f - (leftCut && oneLeg ? flail : 0f));
        ShoulderRight.localRotation = Quaternion.Euler(-s * 18f * amount - (rightCut && oneLeg ? flail * 0.6f : 0f), 0f,
                                                       8f + (rightCut && oneLeg ? flail : 0f));
        ElbowLeft.localRotation = Quaternion.Euler(-15f, 0f, 0f);
        ElbowRight.localRotation = Quaternion.Euler(-15f, 0f, 0f);

        // Body: a big hip drop and lurch towards the stump every time weight lands on it.
        // Kneeling (both shins cut) drops the hips onto the knees, bringing the nape down within reach.
        float bob = Mathf.Abs(Mathf.Cos(phase)) * 0.008f * amount;
        float drop = limpStance * 0.06f;
        float roll = limpSide * (5f * L + 16f * limpStance) * (1f - kneel);
        float hunch = 8f * L * (1f - kneel) + 6f * limpStance;
        Hips.localPosition = new Vector3(0f, Mathf.Lerp(hipHeight, hipHeight * 0.54f, kneel) + bob - drop, 0f);
        Hips.localRotation = Quaternion.Euler(kneel * 12f + hunch, 0f, -roll);
        if (kneel > 0.01f)
        {
            HipLeft.localRotation = Quaternion.Euler(-10f * kneel, 0f, 0f);
            HipRight.localRotation = Quaternion.Euler(-10f * kneel, 0f, 0f);
        }
        // Sprinting: leans far too far forward, arms flailing wide (human, but wrong).
        float run = Mathf.Clamp01(Mathf.InverseLerp(walkSpeed * 1.3f, walkSpeed * 2.6f, CurrentSpeed));
        Chest.localRotation = Quaternion.Euler(traits.hunch + 4f * limpStance + run * 10f, s * (4f + run * 10f) * amount, limpSide * 6f * limpStance);
        if (run > 0.01f)
        {
            ShoulderLeft.localRotation = Quaternion.Euler(s * (18f + 50f * run) * amount, 0f, -8f - 25f * run);
            ShoulderRight.localRotation = Quaternion.Euler(-s * (18f + 50f * run) * amount, 0f, 8f + 25f * run);
            HipLeft.localRotation *= Quaternion.Euler(-s * 15f * run, 0f, 0f);
            HipRight.localRotation *= Quaternion.Euler(s * 15f * run, 0f, 0f);
        }

        ApplyPoseOverrides();
    }

    void ApplyPoseOverrides()
    {
        // Crouch / body slam: pitch forward at the hips and lower the body.
        float crouch = Mathf.Max(crouchWeight, traits.quirk == Quirk.Crawl && CurrentSpeed > 0.5f ? 0.25f : 0f);
        float pitch = crouch * 25f + slamWeight * 78f;
        if (pitch > 0.01f)
        {
            Hips.localRotation = Quaternion.Euler(pitch, 0f, 0f) * Hips.localRotation;
            Vector3 hp = Hips.localPosition;
            hp.y = Mathf.Lerp(hp.y, hipHeight * 0.6f, crouch * 0.5f);
            hp.y = Mathf.Lerp(hp.y, hipHeight * 0.2f, slamWeight);
            Hips.localPosition = hp;
            // Legs stay roughly under the body instead of pitching with it.
            Quaternion counter = Quaternion.Euler(-pitch * 0.85f, 0f, 0f);
            HipLeft.localRotation = counter * HipLeft.localRotation;
            HipRight.localRotation = counter * HipRight.localRotation;
        }

        // Stomp: one thigh lifts high, knee bent.
        if (stompWeight > 0.01f && !BothLegsCut)
        {
            Transform hip = stompSide == 0 ? HipLeft : HipRight;
            Transform knee = stompSide == 0 ? KneeLeft : KneeRight;
            hip.localRotation = Quaternion.Slerp(hip.localRotation, Quaternion.Euler(-75f, 0f, 0f), stompWeight);
            knee.localRotation = Quaternion.Slerp(knee.localRotation, Quaternion.Euler(70f, 0f, 0f), stompWeight);
        }

        // Arms (swipe, grab, hold).
        for (int i = 0; i < 2; i++)
        {
            float w = armWeight[i];
            if (w <= 0.001f) continue;
            Transform shoulder = i == 0 ? ShoulderLeft : ShoulderRight;
            Transform elbow = i == 0 ? ElbowLeft : ElbowRight;
            shoulder.localRotation = Quaternion.Slerp(shoulder.localRotation, shoulderPose[i], w);
            elbow.localRotation = Quaternion.Slerp(elbow.localRotation, elbowPose[i], w);
        }

        // Head: turns to stare at its target.
        if (headWeight > 0.001f) Head.localRotation = Quaternion.Slerp(Quaternion.identity, headPose, headWeight);
        else Head.localRotation = Quaternion.identity;

        if (Jaw != null) Jaw.localRotation = Quaternion.Euler(Mathf.Clamp01(jawOpen) * 30f, 0f, 0f);

        if (!IsDead) KeepAboveGround();

        ApplyQuirks(Time.deltaTime);
    }

    /// <summary>
    /// Stops feet, knees and body sinking into the ground when crouching, kneeling or slamming:
    /// finds the lowest point of the body and lifts the hips by that much.
    /// </summary>
    void KeepAboveGround()
    {
        float groundY = transform.position.y;
        float lift = 0f;
        float footDrop = 0.24f * traits.legLength;
        for (int i = 0; i < 2; i++)
        {
            Transform knee = i == 0 ? KneeLeft : KneeRight;
            if (!IsLegCut(i)) lift = Mathf.Max(lift, groundY - knee.TransformPoint(0f, -footDrop, 0f).y);
            lift = Mathf.Max(lift, groundY + height * 0.035f - knee.position.y);
        }
        lift = Mathf.Max(lift, groundY + height * 0.06f - Hips.position.y);
        lift = Mathf.Max(lift, groundY + height * 0.07f - Chest.position.y);
        lift = Mathf.Max(lift, groundY + height * 0.06f - Head.position.y);
        if (lift > 0f) Hips.position += Vector3.up * lift;
    }

    /// <summary>Blinking (far too slowly), twitches, head tilt and swaying, per the titan's quirk.</summary>
    void ApplyQuirks(float dt)
    {
        // Blink: every titan blinks, slowly; the SlowBlink quirk takes well over a second.
        float blinkDuration = traits.quirk == Quirk.SlowBlink ? 1.6f : 0.55f;
        if (blinkT < 0f)
        {
            blinkTimer -= dt;
            if (blinkTimer <= 0f) blinkT = 0f;
        }
        else
        {
            blinkT += dt;
            float c = Mathf.Sin(Mathf.PI * Mathf.Clamp01(blinkT / blinkDuration));
            for (int i = 0; i < 2; i++) if (!IsEyeBlind(i)) SetLid(i, Mathf.Lerp(lidRest[i], 1f, c));
            if (blinkT >= blinkDuration) { blinkT = -1f; blinkTimer = Random.Range(5f, 12f); }
        }

        if (IsDead) return;

        if (traits.quirk == Quirk.HeadTilt)
            Head.localRotation *= Quaternion.Euler(0f, 0f, traits.quirkSide * 22f);

        if (traits.quirk == Quirk.Twitch)
        {
            twitchTimer -= dt;
            if (twitchTimer <= 0f)
            {
                twitchT = 0.12f;
                twitchRot = Quaternion.Euler(Random.Range(-15f, 15f), Random.Range(-25f, 25f), Random.Range(-18f, 18f));
                twitchTimer = Random.Range(1.2f, 4.5f);
            }
            if (twitchT > 0f)
            {
                twitchT -= dt;
                Head.localRotation *= twitchRot;
                Chest.localRotation *= Quaternion.Slerp(Quaternion.identity, twitchRot, 0.3f);
            }
        }

        if (traits.quirk == Quirk.Sways && CurrentSpeed < 0.1f && kneel < 0.1f)
            Hips.localRotation *= Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 1.1f) * 5f);
    }
}
