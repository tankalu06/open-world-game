using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The people of Halvard (brief: "Living city: NPCs and subtitles"). Each tier has its own folk:
///  - Ashmarch: labourers, the old, mothers, youths and children, in patched drab work clothes, in the slum yards and lanes.
///  - Gildmere: merchants, guildsmen, clerks, in good cloth, on the canal streets, the market and the gardens.
///  - Crownreach: nobles, ladies and senators in velvet, round the palace forecourt; the Queen under her portico
///    with the Crown Guard.
/// They wander between walk points, stop and chat in pairs; walk near and you overhear them (subtitles). When titans
/// come close they run (a few freeze in shock). Far ones stop animating and are hidden, so the frame rate holds.
/// Bodies are MakeHuman models with a humanoid rig, posed procedurally (no animation clips needed).
/// </summary>
public class Townsfolk : MonoBehaviour
{
    public enum Tier { Ashmarch, Gildmere, Crownreach }
    public static Townsfolk Instance;
    public static int Count => Instance != null ? Instance.people.Count : 0;
    public readonly List<Npc> people = new List<Npc>();
    public static bool Disabled;   // tests that need an empty city

    static readonly string[] AshKinds = { "AshLabourer", "AshOldMan", "AshWoman", "AshYouth", "AshChild" };
    static readonly string[] GildKinds = { "GildMerchant", "GildWoman", "GildGuildsman", "GildClerk" };
    static readonly string[] CrownKinds = { "CrownNoble", "CrownLady", "CrownSenator" };

    public static readonly Dictionary<Tier, string[]> Chatter = new Dictionary<Tier, string[]>
    {
        { Tier.Ashmarch, new[] {
            "Third breach this month. They patch the wall with our sons.",
            "Bread's gone up again. Up there they're feeding it to the swans.",
            "A Hookwarden flew right through my washing this morning. Took two shirts with her.",
            "If the bell rings, run for the lifts. Don't stop for anything. Not for me, not for anyone.",
            "They say the Spire Gate hasn't opened in ten years.",
            "My boy signed up with the Hookwardens. Said it beats waiting for them to come over the wall.",
            "Roof's leaking again. Rain or titans, something always gets in.",
        } },
        { Tier.Gildmere, new[] {
            "The guild wants the canal toll doubled. Doubled!",
            "My cousin's in the Hookwardens. Writes once a month. When he's alive to.",
            "Down in Ashmarch they're sleeping on the roofs now, I hear.",
            "The Bulwark will hold. It always holds.",
            "Fresh fish! Well. Fresh-ish.",
            "Officers' wives are buying lift passes for the summer. As if the titans keep a calendar.",
            "Did you hear the bell last night? Outer Ward again.",
        } },
        { Tier.Crownreach, new[] {
            "The Senate sits again tomorrow. Nothing will be decided, beautifully.",
            "Her Majesty hasn't left the palace since spring.",
            "Keep your voice down. The Warden has ears in every fountain.",
            "Titans? Down there, darling. Far, far down there.",
            "The lower tiers complain. The lower tiers always complain.",
            "They say the wall was built for a reason none of us were told.",
        } },
    };
    static readonly string[] QueenLines = {
        "Halvard stands because its people stand. Remember that, Hookwarden.",
        "Go carefully. The Warden watches all of us. Even me.",
        "I am told the lower wards are burning. I am told a great many things.",
    };
    static readonly string[] GuardLines = { "Move along.", "No one passes the Spire Gate without the Warden's seal.", "Eyes front, Hookwarden." };

    string subtitle = "", speaker = ""; Color speakerCol = Color.white; float subtitleT, nextLine;
    int frame;

    public static void Spawn(Transform cityRoot)
    {
        if (!Application.isPlaying || Disabled) return;
        if (Instance != null) Destroy(Instance.gameObject);
        var go = new GameObject("Townsfolk"); go.transform.SetParent(cityRoot, false);
        go.AddComponent<Townsfolk>();
    }

    void Awake() { Instance = this; }
    void OnDestroy() { if (Instance == this) Instance = null; }

    void Start()
    {
        var rnd = new System.Random(2027);
        SpawnTier(Tier.Ashmarch, AshKinds, OuterWard.AshmarchWalk, 34, rnd);
        SpawnTier(Tier.Gildmere, GildKinds, OuterWard.GildmereWalk, 20, rnd);
        SpawnTier(Tier.Crownreach, CrownKinds, OuterWard.CrownWalk, 12, rnd);
        // the Queen under her portico, two guards at her side and two at the steps
        Vector3 fwd = Flat(OuterWard.PalaceDoor - OuterWard.ThroneSpot).normalized;
        if (fwd.sqrMagnitude < 0.1f) fwd = Vector3.back;
        Vector3 side = Vector3.Cross(Vector3.up, fwd);
        var q = Make("Queen", Tier.Crownreach, OuterWard.ThroneSpot, fwd, rnd);
        if (q != null) { q.role = Npc.Role.Queen; q.stationary = true; q.displayName = "Queen Aurelle"; q.nameColour = new Color(0.85f, 0.7f, 1f); AddCrown(q); AddCape(q, new Color(0.3f, 0.1f, 0.45f)); }
        foreach (var off in new[] { side * 2.4f, -side * 2.4f, side * 5f + fwd * 4.5f, -side * 5f + fwd * 4.5f })
        {
            var gd = Make("CrownGuard", Tier.Crownreach, OuterWard.ThroneSpot + off, fwd, rnd);
            if (gd != null) { gd.role = Npc.Role.Guard; gd.stationary = true; gd.displayName = "Crown Guard"; gd.nameColour = new Color(0.9f, 0.4f, 0.4f); AddSpear(gd); }
        }
        Debug.Log($"[Townsfolk] {people.Count} people: {CountTier(Tier.Ashmarch)} in Ashmarch, {CountTier(Tier.Gildmere)} in Gildmere, {CountTier(Tier.Crownreach)} in Crownreach");
    }

    int CountTier(Tier t) { int n = 0; foreach (var p in people) if (p.tier == t) n++; return n; }

    void SpawnTier(Tier tier, string[] kinds, List<Vector3> points, int count, System.Random rnd)
    {
        if (points.Count == 0) return;
        var good = new List<Vector3>();
        foreach (var p in points) if (Npc.GroundAt(p, out float gy) && Mathf.Abs(gy - p.y) < 1.5f) good.Add(new Vector3(p.x, gy, p.z));
        if (good.Count == 0) return;
        for (int i = 0; i < count; i++)
        {
            Vector3 p = good[rnd.Next(good.Count)] + new Vector3((float)rnd.NextDouble() - 0.5f, 0f, (float)rnd.NextDouble() - 0.5f) * 2f;
            var n = Make(kinds[rnd.Next(kinds.Length)], tier, p, Quaternion.Euler(0f, (float)rnd.NextDouble() * 360f, 0f) * Vector3.forward, rnd);
            if (n == null) continue;
            n.walkPoints = good;
            // every few, a second person standing with them: a conversation
            if (i % 4 == 1 && people.Count >= 2) { var other = people[people.Count - 2]; if (other.tier == tier) { n.transform.position = other.transform.position + other.transform.forward * 1.3f; n.Face(other.transform.position); other.Face(n.transform.position); n.partner = other; other.partner = n; } }
        }
    }

    Npc Make(string kind, Tier tier, Vector3 pos, Vector3 forward, System.Random rnd)
    {
        var prefab = Resources.Load<GameObject>("Characters/Townsfolk/" + kind + "Real");
        if (prefab == null) { Debug.LogWarning("[Townsfolk] missing model " + kind); return null; }
        var root = new GameObject("Npc_" + kind);
        root.transform.SetParent(transform, false);
        root.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(Flat(forward).sqrMagnitude > 0.01f ? Flat(forward) : Vector3.forward));
        var model = Instantiate(prefab, root.transform);
        model.transform.localPosition = Vector3.zero; model.transform.localRotation = Quaternion.identity;
        float scale = kind.Contains("Child") ? 0.75f : 1f;
        model.transform.localScale *= (float)(0.95 + rnd.NextDouble() * 0.1) * scale;
        var n = root.AddComponent<Npc>();
        n.Init(model, tier, rnd.Next());
        n.displayName = NameFor(kind, rnd);
        people.Add(n);
        return n;
    }

    static string NameFor(string kind, System.Random rnd)
    {
        if (kind.Contains("Child")) return "Child";
        if (kind.Contains("Old")) return "Old Man";
        if (kind.Contains("Senator")) return "Senator";
        if (kind.Contains("Lady")) return "Lady";
        if (kind.Contains("Noble")) return "Lord";
        if (kind.Contains("Merchant")) return "Merchant";
        if (kind.Contains("Guildsman")) return "Guildsman";
        if (kind.Contains("Clerk")) return "Clerk";
        if (kind.Contains("Woman")) return rnd.NextDouble() < 0.5 ? "Washerwoman" : "Townswoman";
        if (kind.Contains("Labourer")) return "Labourer";
        return "Townsman";
    }

    // ---- regalia
    static Material Metal(Color c) { var m = new Material(Shader.Find("Universal Render Pipeline/Lit")); m.SetColor("_BaseColor", c); m.SetFloat("_Metallic", 0.9f); m.SetFloat("_Smoothness", 0.7f); return m; }
    static Material Cloth(Color c) { var m = new Material(Shader.Find("Universal Render Pipeline/Lit")); m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", 0.25f); m.SetFloat("_Cull", 0f); return m; }

    void AddCrown(Npc n)
    {
        var head = n.Bone(HumanBodyBones.Head); if (head == null) return;
        var gold = Metal(new Color(0.95f, 0.75f, 0.3f));
        var crown = new GameObject("Crown").transform; crown.SetParent(head, false);
        crown.position = head.position + n.transform.up * 0.17f; crown.rotation = n.transform.rotation;
        var band = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Destroy(band.GetComponent<Collider>());
        band.transform.SetParent(crown, false); band.transform.localScale = new Vector3(0.19f, 0.025f, 0.19f); band.GetComponent<Renderer>().sharedMaterial = gold;
        for (int i = 0; i < 8; i++)
        {
            var spike = GameObject.CreatePrimitive(PrimitiveType.Cube); Destroy(spike.GetComponent<Collider>());
            spike.transform.SetParent(crown, false);
            float a = i * 45f * Mathf.Deg2Rad;
            spike.transform.localPosition = new Vector3(Mathf.Sin(a) * 0.09f, 0.05f, Mathf.Cos(a) * 0.09f);
            spike.transform.localRotation = Quaternion.Euler(0f, i * 45f, 45f);
            spike.transform.localScale = new Vector3(0.035f, 0.035f, 0.01f);
            spike.GetComponent<Renderer>().sharedMaterial = gold;
        }
    }

    void AddCape(Npc n, Color c)
    {
        var chest = n.Bone(HumanBodyBones.UpperChest) ?? n.Bone(HumanBodyBones.Chest); if (chest == null) return;
        var cape = GameObject.CreatePrimitive(PrimitiveType.Cube); Destroy(cape.GetComponent<Collider>());
        cape.name = "RoyalCape"; cape.transform.SetParent(n.transform, false);
        float h = chest.position.y - n.transform.position.y + 0.05f;
        cape.transform.localPosition = new Vector3(0f, h * 0.5f, -0.2f);
        cape.transform.localRotation = Quaternion.Euler(-4f, 0f, 0f);
        cape.transform.localScale = new Vector3(0.62f, h, 0.03f);
        cape.GetComponent<Renderer>().sharedMaterial = Cloth(c);
        n.cape = cape.transform;
    }

    void AddSpear(Npc n)
    {
        var shaft = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Destroy(shaft.GetComponent<Collider>());
        shaft.name = "Spear"; shaft.transform.SetParent(n.transform, false);
        shaft.transform.localPosition = new Vector3(0.32f, 1.1f, 0.18f); shaft.transform.localScale = new Vector3(0.035f, 1.1f, 0.035f);
        shaft.GetComponent<Renderer>().sharedMaterial = Cloth(new Color(0.3f, 0.22f, 0.14f));
        var tip = GameObject.CreatePrimitive(PrimitiveType.Cube); Destroy(tip.GetComponent<Collider>());
        tip.transform.SetParent(n.transform, false); tip.transform.localPosition = new Vector3(0.32f, 2.27f, 0.18f);
        tip.transform.localRotation = Quaternion.Euler(0f, 0f, 45f); tip.transform.localScale = new Vector3(0.07f, 0.07f, 0.02f);
        tip.GetComponent<Renderer>().sharedMaterial = Metal(new Color(0.75f, 0.75f, 0.78f));
        n.holdsSpear = true;
    }

    // ---- overheard conversation
    void Update()
    {
        frame++;
        var cam = Camera.main; if (cam == null) return;
        Vector3 cp = cam.transform.position;
        var player = PlayerRef;
        Vector3 pp = player != null ? player.position : cp;
        // level of detail: animate the near ones every frame, mid ones every few frames, hide the far ones
        foreach (var n in people)
        {
            if (n == null) continue;
            float d = Vector3.Distance(n.transform.position, cp);
            n.SetVisible(d < 170f);
            n.lodSkip = d < 40f ? 1 : d < 90f ? 3 : 8;
        }
        subtitleT -= Time.unscaledDeltaTime;
        if (Time.time > nextLine && !Cutscene.Playing)
        {
            Npc best = null; float bd = 8f;
            foreach (var n in people) { if (n == null || n.Fleeing) continue; float d = Vector3.Distance(n.transform.position, pp); if (d < bd) { bd = d; best = n; } }
            if (best != null)
            {
                string[] pool = best.role == Npc.Role.Queen ? QueenLines : best.role == Npc.Role.Guard ? GuardLines : Chatter[best.tier];
                subtitle = pool[Random.Range(0, pool.Length)]; speaker = best.displayName; speakerCol = best.nameColour;
                subtitleT = 5.5f; nextLine = Time.time + 8f; best.Gesture(3f);
                if (best.partner != null) best.partner.Gesture(2f);
            }
        }
    }

    static Transform playerT;
    static Transform PlayerRef { get { if (playerT == null) { var p = FindAnyObjectByType<PlayerController>(); if (p != null) playerT = p.transform; } return playerT; } }

    GUIStyle style, nameStyle;
    void OnGUI()
    {
        if (subtitleT <= 0f || string.IsNullOrEmpty(subtitle) || InputReader.MenuOpen || Cutscene.Playing) return;
        float h = Screen.height, w = Screen.width, a = Mathf.Clamp01(subtitleT / 0.6f);
        if (style == null) { style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, wordWrap = true }; nameStyle = new GUIStyle(style) { fontStyle = FontStyle.Bold }; }
        style.fontSize = Mathf.RoundToInt(h * 0.022f); nameStyle.fontSize = style.fontSize;
        var r = new Rect(w * 0.2f, h * 0.8f, w * 0.6f, h * 0.06f);
        GUI.color = new Color(0f, 0f, 0f, 0.45f * a); GUI.DrawTexture(new Rect(r.x - 10f, r.y - h * 0.03f, r.width + 20f, r.height + h * 0.035f), Texture2D.whiteTexture);
        GUI.color = new Color(speakerCol.r, speakerCol.g, speakerCol.b, a); GUI.Label(new Rect(r.x, r.y - h * 0.03f, r.width, h * 0.03f), speaker, nameStyle);
        GUI.color = new Color(1f, 1f, 1f, a); GUI.Label(r, subtitle, style);
        GUI.color = Color.white;
    }

    static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }
}

/// <summary>One townsperson: walks between points on their tier, idles, chats, flees titans. Posed procedurally on a
/// humanoid rig: each limb turns about the body's own axes from its rest pose, so any MakeHuman rig works.</summary>
public class Npc : MonoBehaviour
{
    public enum Role { Folk, Queen, Guard }
    public Role role = Role.Folk;
    public Townsfolk.Tier tier;
    public string displayName = "Townsperson";
    public Color nameColour = new Color(0.85f, 0.8f, 0.65f);
    public List<Vector3> walkPoints;
    public Npc partner;
    public bool stationary, holdsSpear;
    public Transform cape;
    public int lodSkip = 1;
    public bool Fleeing => state == State.Flee;
    public bool Frozen => state == State.Freeze;

    enum State { Idle, Walk, Flee, Freeze }
    State state = State.Idle;
    float stateT, idleFor, phase, speed, gesture, bob, freezeChance;
    Vector3 target;
    Transform model;
    Animator anim;
    readonly Dictionary<HumanBodyBones, Transform> bones = new Dictionary<HumanBodyBones, Transform>();
    readonly Dictionary<Transform, Quaternion> rest = new Dictionary<Transform, Quaternion>();   // bone rotation relative to the body at rest
    float leftArmDown, rightArmDown;   // how far each arm must come down from its rest pose to hang at the side
    Renderer[] renders; bool visible = true;
    System.Random rnd;
    Vector3 modelRestLocal;

    static readonly HumanBodyBones[] Used = {
        HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest, HumanBodyBones.Neck, HumanBodyBones.Head,
        HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot,
        HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand };

    public Transform Bone(HumanBodyBones b) => bones.TryGetValue(b, out var t) ? t : null;

    public void Init(GameObject m, Townsfolk.Tier t, int seed)
    {
        model = m.transform; tier = t; rnd = new System.Random(seed);
        modelRestLocal = model.localPosition;
        anim = m.GetComponent<Animator>();
        if (anim != null && anim.isHuman) foreach (var b in Used) { var tr = anim.GetBoneTransform(b); if (tr != null) bones[b] = tr; }
        if (anim != null) anim.enabled = false;   // no clips: we pose the bones ourselves
        foreach (var kv in bones) rest[kv.Value] = Quaternion.Inverse(transform.rotation) * kv.Value.rotation;
        leftArmDown = ArmDrop(HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm);
        rightArmDown = ArmDrop(HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm);
        renders = m.GetComponentsInChildren<Renderer>();
        foreach (var r in renders)
        {
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            if (r is SkinnedMeshRenderer sk) sk.updateWhenOffscreen = false;
            FixMaterials(r);
        }
        freezeChance = (float)rnd.NextDouble();
        idleFor = (float)rnd.NextDouble() * 6f;
        phase = (float)rnd.NextDouble() * 10f;
    }

    /// <summary>The imported materials may be the built-in Standard shader: rebuild them as URP Lit with the same textures.</summary>
    static readonly Dictionary<Material, Material> fixedMats = new Dictionary<Material, Material>();
    static void FixMaterials(Renderer r)
    {
        // every material is rebuilt as URP Lit with its textures loaded from Characters/Townsfolk/Textures/<material>.png
        // (and <material>_n.png for the normal map); a name ending in _a is hair: alpha-cut, two-sided
        var mats = r.sharedMaterials;
        for (int i = 0; i < mats.Length; i++)
        {
            var src = mats[i]; if (src == null) continue;
            if (!fixedMats.TryGetValue(src, out var m))
            {
                string name = src.name.Replace(" (Instance)", "").Trim();
                m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name + "_URP" };
                var tex = Resources.Load<Texture2D>("Characters/Townsfolk/Textures/" + name);
                if (tex == null && src.HasProperty("_MainTex")) tex = src.GetTexture("_MainTex") as Texture2D;
                if (tex == null && src.HasProperty("_BaseMap")) tex = src.GetTexture("_BaseMap") as Texture2D;
                if (tex != null) m.SetTexture("_BaseMap", tex);
                m.SetColor("_BaseColor", Color.white);
                var nrm = Resources.Load<Texture2D>("Characters/Townsfolk/Textures/" + name + "_n");
                if (nrm != null) { m.SetTexture("_BumpMap", nrm); m.EnableKeyword("_NORMALMAP"); }
                m.SetFloat("_Smoothness", 0.22f);
                if (name.EndsWith("_a"))
                {
                    m.SetFloat("_AlphaClip", 1f); m.SetFloat("_Cutoff", 0.4f); m.EnableKeyword("_ALPHATEST_ON"); m.SetFloat("_Cull", 0f);
                    m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
                }
                if (tex == null) Debug.LogWarning("[Townsfolk] no texture for material " + name);
                fixedMats[src] = m;
            }
            mats[i] = m;
        }
        r.sharedMaterials = mats;
    }

    float ArmDrop(HumanBodyBones upper, HumanBodyBones lower)
    {
        var u = Bone(upper); var l = Bone(lower);
        if (u == null || l == null) return 0f;
        Vector3 d = transform.InverseTransformDirection(l.position - u.position).normalized;
        // angle of the arm below horizontal at rest; we want it ~80 degrees down
        float below = Mathf.Asin(Mathf.Clamp(-d.y, -1f, 1f)) * Mathf.Rad2Deg;
        return 82f - below;
    }

    public void SetVisible(bool v)
    {
        if (v == visible || renders == null) return;
        visible = v;
        foreach (var r in renders) if (r != null) r.enabled = v;
        if (cape != null) cape.gameObject.SetActive(v);
        foreach (Transform c in transform) if (c.name == "Spear" || c.name == "Crown") c.gameObject.SetActive(v);
    }

    public void Face(Vector3 p) { Vector3 d = p - transform.position; d.y = 0f; if (d.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(d); }
    public void Gesture(float t) { gesture = Mathf.Max(gesture, t); }

    public static bool GroundAt(Vector3 p, out float y)
    {
        y = p.y;
        if (Physics.Raycast(new Vector3(p.x, p.y + 3f, p.z), Vector3.down, out RaycastHit h, 8f, ~(1 << 2), QueryTriggerInteraction.Ignore)) { y = h.point.y; return true; }
        return false;
    }

    // ------------------------------------------------------------------ behaviour
    void Update()
    {
        float dt = Time.deltaTime;
        stateT += dt; gesture -= dt;
        TitanBody threat = NearestTitan(out float td);
        // nobody walks through a titan's feet: underfoot is the end of you (no phasing through giants)
        if (threat != null && td < threat.height * 0.13f + 0.5f && role != Role.Queen)
        {
            BloodFX.Spray(transform.position + Vector3.up * 0.4f, Vector3.up, 0.8f, 14, false);
            SetVisible(false); enabled = false;
            if (Townsfolk.Instance != null) Townsfolk.Instance.people.Remove(this);
            Destroy(gameObject, 0.1f);
            return;
        }
        if (role == Role.Folk && threat != null && td < threat.height * 3.5f + 25f && state != State.Flee && state != State.Freeze)
        {
            if (freezeChance < 0.12f) { state = State.Freeze; stateT = 0f; }
            else { state = State.Flee; stateT = 0f; }
        }
        switch (state)
        {
            case State.Idle:
                speed = Mathf.MoveTowards(speed, 0f, dt * 3f);
                if (stationary) { if (threat != null && td < 40f) Face(threat.transform.position); break; }
                if (partner != null && stateT < 25f + idleFor) break;   // chatting
                if (stateT > idleFor) PickTarget();
                break;
            case State.Walk:
                Move(target, 1.25f + (float)(rnd.NextDouble() * 0.02), dt);
                if (Flat(target - transform.position).magnitude < 0.6f || stateT > 40f) { state = State.Idle; stateT = 0f; idleFor = 2f + (float)rnd.NextDouble() * 8f; }
                break;
            case State.Flee:
                if (threat != null)
                {
                    Vector3 away = Flat(transform.position - threat.transform.position).normalized;
                    // run for the next walk point that takes you away from it
                    if (stateT < 0.05f || Flat(target - transform.position).magnitude < 1f) target = PointAway(away);
                    Move(target, 4.6f, dt);
                }
                else { speed = Mathf.MoveTowards(speed, 0f, dt * 3f); if (stateT > 6f) { state = State.Idle; stateT = 0f; } }
                if (threat == null || td > threat.height * 5f + 40f) { if (stateT > 4f) { state = State.Idle; stateT = 0f; idleFor = 6f; } }
                break;
            case State.Freeze:
                speed = 0f;
                if (threat != null) Face(threat.transform.position);
                if (threat == null || stateT > 10f) { state = State.Flee; stateT = 0f; freezeChance = 1f; }
                break;
        }
    }

    void PickTarget()
    {
        if (walkPoints == null || walkPoints.Count == 0) { stateT = 0f; idleFor = 5f; return; }
        for (int i = 0; i < 12; i++)
        {
            var p = walkPoints[rnd.Next(walkPoints.Count)];
            float d = Flat(p - transform.position).magnitude;
            if (d < 3f || d > 28f || Mathf.Abs(p.y - transform.position.y) > 3f) continue;
            if (Blocked(transform.position, p)) continue;
            target = p; state = State.Walk; stateT = 0f;
            if (partner != null) { partner.partner = null; partner = null; }
            return;
        }
        stateT = 0f; idleFor = 3f + (float)rnd.NextDouble() * 4f;
    }

    Vector3 PointAway(Vector3 away)
    {
        Vector3 best = transform.position + away * 12f; float bs = float.MinValue;
        if (walkPoints != null)
            for (int i = 0; i < 16; i++)
            {
                var p = walkPoints[rnd.Next(walkPoints.Count)];
                Vector3 d = Flat(p - transform.position);
                if (d.magnitude < 4f || d.magnitude > 35f || Mathf.Abs(p.y - transform.position.y) > 3f || Blocked(transform.position, p)) continue;
                float s = Vector3.Dot(d.normalized, away) * 10f - d.magnitude * 0.1f;
                if (s > bs) { bs = s; best = p; }
            }
        return best;
    }

    static bool Blocked(Vector3 a, Vector3 b)
    {
        Vector3 from = a + Vector3.up * 1f, dir = (b - a); dir.y = 0f;
        return Physics.SphereCast(from, 0.3f, dir.normalized, out _, dir.magnitude, ~(1 << 2), QueryTriggerInteraction.Ignore);
    }

    void Move(Vector3 to, float want, float dt)
    {
        speed = Mathf.MoveTowards(speed, want, dt * 4f);
        Vector3 d = Flat(to - transform.position);
        if (d.sqrMagnitude < 0.01f) return;
        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(d), 300f * dt);
        Vector3 next = transform.position + transform.forward * speed * dt;
        if (Physics.Raycast(transform.position + Vector3.up * 1f, transform.forward, 0.5f + speed * dt, ~(1 << 2), QueryTriggerInteraction.Ignore)) { stateT = 99f; return; }   // a wall: give up this leg
        if (GroundAt(next, out float gy) && Mathf.Abs(gy - transform.position.y) < 0.8f) next.y = gy; else { stateT = 99f; return; }   // no edge-walking off a cliff
        transform.position = next;
    }

    static TitanBody[] titans = new TitanBody[0]; static int titansFrame = -1;
    TitanBody NearestTitan(out float dist)
    {
        if (titansFrame != Time.frameCount && Time.frameCount % 15 == 0) { titans = FindObjectsByType<TitanBody>(FindObjectsSortMode.None); titansFrame = Time.frameCount; }
        TitanBody best = null; dist = float.MaxValue;
        foreach (var t in titans)
        {
            if (t == null || t.IsDead) continue;
            // a titan on the ward floor can't reach the cliff tops: those tiers only see it as a distant fear
            if (transform.position.y - t.transform.position.y > t.height * 0.9f) continue;
            float d = Flat(t.transform.position - transform.position).magnitude;
            if (d < dist) { dist = d; best = t; }
        }
        return best;
    }

    static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

    // ------------------------------------------------------------------ the body
    void LateUpdate()
    {
        if (!visible || bones.Count == 0) return;
        if (lodSkip > 1 && (Time.frameCount + GetInstanceID()) % lodSkip != 0) return;
        float dt = Time.deltaTime * lodSkip;
        bool running = speed > 2.5f;
        float stride = running ? 1.9f : 1.25f;
        phase += speed / stride * Mathf.PI * dt;   // one step per half cycle
        float walk = Mathf.Clamp01(speed / 1.2f);
        float s = Mathf.Sin(phase), c2 = Mathf.Sin(phase * 2f);
        Quaternion body = transform.rotation;
        Vector3 right = transform.right, fwd = transform.forward;
        float lean = running ? 14f : 3f * walk;
        if (Frozen) lean = -6f;
        // hips bob; spine leans into a run, the head looks about when idle
        model.localPosition = modelRestLocal + Vector3.up * (Mathf.Abs(c2) * (running ? 0.06f : 0.025f) * walk - (running ? 0.04f : 0f));
        Set(HumanBodyBones.Spine, Quaternion.AngleAxis(lean * 0.5f, right));
        Set(HumanBodyBones.Chest, Quaternion.AngleAxis(lean, right) * Quaternion.AngleAxis(-s * 6f * walk, Vector3.up));
        float look = speed < 0.2f ? Mathf.Sin(Time.time * 0.3f + phase) * 25f : 0f;
        Set(HumanBodyBones.Head, Quaternion.AngleAxis(Frozen ? -18f : lean * 0.3f, right) * Quaternion.AngleAxis(look, Vector3.up));
        // legs: thigh swings about the hip's right axis, the knee bends more on the forward swing
        float thighA = (running ? 40f : 24f) * walk, kneeA = (running ? 75f : 35f) * walk;
        for (int i = 0; i < 2; i++)
        {
            float sgn = i == 0 ? 1f : -1f;
            float swing = s * sgn;                       // + = forward
            float th = -swing * thighA;                  // rotating about +right by a negative angle brings the leg forward
            float kn = Mathf.Max(0f, Mathf.Sin(phase * sgn + 1.2f)) * kneeA + 3f;
            var up = i == 0 ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg;
            var lo = i == 0 ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg;
            var ft = i == 0 ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot;
            Set(up, Quaternion.AngleAxis(th, right));
            Set(lo, Quaternion.AngleAxis(th + kn, right));
            Set(ft, Quaternion.AngleAxis(th + kn * 0.5f, right));
        }
        // arms: down at the sides from the rest A-pose, swinging against the legs; up in a run; talking hands
        for (int i = 0; i < 2; i++)
        {
            float sgn = i == 0 ? 1f : -1f;
            float drop = i == 0 ? leftArmDown : rightArmDown;
            Quaternion down = Quaternion.AngleAxis(drop * sgn, fwd);            // left arm points -right: +angle about forward lowers it
            float swing = s * sgn * (running ? 35f : 18f) * walk;               // opposite to the same-side leg
            float elbow = running ? 65f : 12f + 6f * walk;
            if (gesture > 0f && speed < 0.3f && i == 1) { swing = -35f + Mathf.Sin(Time.time * 3.1f) * 12f; elbow = 70f + Mathf.Sin(Time.time * 4f) * 15f; }
            if (Fleeing && i == 0 && stateT < 2f) { swing = -50f; elbow = 40f; }
            if (Frozen) { swing = -15f; elbow = 30f; }
            if (holdsSpear && i == 1) { swing = -20f; elbow = 80f; }
            if (role == Role.Queen) { swing = -12f; elbow = 60f; }   // hands folded before her
            var ua = i == 0 ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm;
            var la = i == 0 ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm;
            var hd = i == 0 ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand;
            Quaternion upperQ = Quaternion.AngleAxis(-swing, right) * down;
            Set(ua, upperQ);
            Set(la, Quaternion.AngleAxis(-elbow, right) * upperQ);
            Set(hd, Quaternion.AngleAxis(-elbow, right) * upperQ);
        }
        if (cape != null) cape.localRotation = Quaternion.Euler(-4f - speed * 6f, 0f, 0f);
    }

    /// <summary>World rotation for a bone = the body's rotation, then this turn (about the body's axes), then its rest pose.</summary>
    void Set(HumanBodyBones b, Quaternion turnWorld)
    {
        if (!bones.TryGetValue(b, out var t) || !rest.TryGetValue(t, out var r)) return;
        t.rotation = turnWorld * transform.rotation * r;
    }
}
