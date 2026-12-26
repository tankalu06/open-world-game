using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The Bonefields (brief: "Beyond the Ringwall"): dead grey land round a giant skeleton, ash and steam vents. The
/// final expedition and Primal Titan territory, the Sovereign's lair. Built at run time centred on <see cref="Origin"/>.
///
/// The skeleton of something far older than any titan lies across the plain: a spine of vertebrae you can run along,
/// ribs that arch 50-80 m over the ash (the best hook points out here), a skull as big as a cathedral and one arm
/// flung out towards the south. Steam vents crack the ground everywhere: stand over one and its blast throws you up
/// (a free lift towards the ribs). Ash drifts down all the time.
/// </summary>
public static class Bonefields
{
    public static readonly Vector3 Origin = new Vector3(15000f, 0f, 0f);
    public static bool Built { get; private set; }
    public static Transform Root { get; private set; }
    public static Vector3 Arrival { get; private set; }     // the southern edge, where the old road ends
    public static Vector3 SkullTop { get; private set; }    // on top of the skull
    public static Vector3 Lair { get; private set; }        // inside the rib cage, the Sovereign's floor
    public static readonly List<Vector3> Vents = new List<Vector3>();
    public static readonly List<Vector3> RibTops = new List<Vector3>();
    static readonly Color Ash = new Color(0.46f, 0.45f, 0.43f), DarkAsh = new Color(0.30f, 0.29f, 0.28f), Bone = new Color(0.78f, 0.74f, 0.64f), OldBone = new Color(0.62f, 0.57f, 0.48f);
    static readonly Dictionary<Color, Material> mats = new Dictionary<Color, Material>();
    static Material Mat(Color c, int layer) { var key = new Color(c.r, c.g, c.b, layer / 100f); if (!mats.TryGetValue(key, out var m)) { m = SurfaceLibrary.Make(c, layer); mats[key] = m; } return m; }

    static float Fbm(float x, float z, int oct)
    {
        float s = 0f, a = 1f, f = 1f, n = 0f;
        for (int i = 0; i < oct; i++) { s += a * (Mathf.PerlinNoise(x * f + 5.1f * i, z * f + 3.7f * i) * 2f - 1f); n += a; a *= 0.5f; f *= 2.1f; }
        return s / n;
    }

    public static float Height(Vector3 world) => LocalHeight(world.x - Origin.x, world.z - Origin.z);
    static float LocalHeight(float x, float z)
    {
        float h = 5f * Fbm(x / 260f, z / 260f, 4) + 1.2f * Fbm(x / 30f, z / 30f, 2);
        // the skeleton lies in a shallow trough it made when it fell
        float trough = Mathf.Exp(-(x * x) / (2f * 90f * 90f)) * Mathf.Clamp01(1f - Mathf.Abs(z - 100f) / 600f);
        h -= trough * 6f;
        float edge = Mathf.Max(Mathf.Abs(x) - 650f, Mathf.Abs(z - 100f) - 750f);
        if (edge > 0f) h += edge * edge * 0.0035f + edge * 0.3f * (1f + 0.5f * Fbm(x / 50f, z / 50f, 3));
        return h;
    }

    static GameObject Bonestick(Transform parent, Vector3 a, Vector3 b, float r0, float r1, Color c, bool collide = true)
    {
        // a bone: a tapered shaft with knobbed ends
        float len = (b - a).magnitude;
        var go = new GameObject("Bone"); go.transform.SetParent(parent, false);
        go.transform.position = a; go.transform.rotation = Quaternion.FromToRotation(Vector3.up, (b - a).normalized);
        var v = new List<Vector3>(); var t = new List<int>(); int sides = 12, rings = Mathf.Clamp(Mathf.CeilToInt(len / 5f), 3, 20);
        for (int i = 0; i <= rings; i++)
        {
            float k = i / (float)rings, rr = Mathf.Lerp(r0, r1, k) * (1f + 0.35f * Mathf.Pow(Mathf.Abs(k * 2f - 1f), 6f));   // swollen ends
            for (int s = 0; s <= sides; s++) { float an = s * Mathf.PI * 2f / sides; v.Add(new Vector3(Mathf.Cos(an) * rr * (1f + 0.08f * Mathf.Sin(an * 2f)), k * len, Mathf.Sin(an) * rr)); }
        }
        for (int i = 0; i < rings; i++) for (int s = 0; s < sides; s++) { int p = i * (sides + 1) + s, q = p + sides + 1; t.Add(p); t.Add(q); t.Add(p + 1); t.Add(p + 1); t.Add(q); t.Add(q + 1); }
        var m = new Mesh { name = "Bone" }; m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds();
        go.AddComponent<MeshFilter>().sharedMesh = m; go.AddComponent<MeshRenderer>().sharedMaterial = Mat(c, SurfaceLibrary.Stone);
        if (collide) { var cap = go.AddComponent<CapsuleCollider>(); cap.direction = 1; cap.height = len + (r0 + r1); cap.center = new Vector3(0f, len * 0.5f, 0f); cap.radius = (r0 + r1) * 0.5f; }
        go.isStatic = true;
        return go;
    }

    static GameObject Lump(Transform parent, Vector3 p, Vector3 scale, Color c, bool collide = true)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Sphere); go.name = "Lump";
        go.transform.SetParent(parent, false); go.transform.position = p; go.transform.localScale = scale;
        go.transform.rotation = Quaternion.Euler(Random.Range(0f, 30f), Random.Range(0f, 360f), Random.Range(0f, 30f));
        go.GetComponent<MeshRenderer>().sharedMaterial = Mat(c, SurfaceLibrary.Stone);
        if (!collide) Object.Destroy(go.GetComponent<Collider>());
        go.isStatic = true;
        return go;
    }

    public static void Build()
    {
        if (Built) return;
        SurfaceLibrary.Init();
        Root = new GameObject("Bonefields").transform;
        Random.State saved = Random.state; Random.InitState(9091);
        BuildGround();
        BuildSkeleton();
        BuildVents();
        BuildDebris();
        BuildBoundary();
        BuildAshfall();
        Arrival = new Vector3(Origin.x + 40f, 0f, Origin.z - 520f); Arrival = new Vector3(Arrival.x, Height(Arrival) + 0.2f, Arrival.z);
        var st = new GameObject("ArrivalResupply"); st.transform.SetParent(Root, false); st.transform.position = Arrival + new Vector3(-8f, 0f, 6f);
        st.AddComponent<BoxCollider>(); st.AddComponent<ResupplyStation>();
        Random.state = saved;
        Physics.SyncTransforms();
        Built = true;
        Debug.Log($"[Bonefields] built: {RibTops.Count} ribs, {Vents.Count} vents, skull at {SkullTop - Origin}");
    }

    public static void Destroy()
    {
        if (Root != null) Object.Destroy(Root.gameObject);
        Built = false; Vents.Clear(); RibTops.Clear();
    }

    static void BuildGround()
    {
        var ts = Shader.Find("TitanGame/Terrain");
        var mat = new Material(ts != null ? ts : SurfaceLibrary.Shader) { name = "AshGround" };
        if (mat.HasProperty("_GrassTint")) mat.SetColor("_GrassTint", Ash);      // the "grass" layer reads as packed ash, tinted grey
        if (mat.HasProperty("_DirtTint")) mat.SetColor("_DirtTint", new Color(0.50f, 0.49f, 0.47f));
        if (mat.HasProperty("_RockTint")) mat.SetColor("_RockTint", new Color(0.33f, 0.31f, 0.30f));
        if (mat.HasProperty("_ForestTint")) mat.SetColor("_ForestTint", new Color(0.38f, 0.36f, 0.33f));
        const float x0 = -1000f, z0 = -900f, size = 2000f, step = 6.25f; const int chunks = 8;
        int per = Mathf.RoundToInt(size / chunks / step);
        var g = new GameObject("Ground").transform; g.SetParent(Root, false);
        for (int cx = 0; cx < chunks; cx++)
            for (int cz = 0; cz < chunks; cz++)
            {
                int n = per + 1; var v = new Vector3[n * n]; var col = new Color[n * n]; var uv = new Vector2[n * n];
                float bx = x0 + cx * per * step, bz = z0 + cz * per * step;
                for (int i = 0; i < n; i++) for (int j = 0; j < n; j++)
                    {
                        float x = bx + i * step, z = bz + j * step, h = LocalHeight(x, z);
                        v[i * n + j] = new Vector3(x, h, z);
                        float hx = LocalHeight(x + 1f, z) - h, hz = LocalHeight(x, z + 1f) - h;
                        float slope = Mathf.Atan(Mathf.Sqrt(hx * hx + hz * hz)) * Mathf.Rad2Deg;
                        float rock = Mathf.Clamp01((slope - 20f) / 12f);
                        float cracks = Mathf.Clamp01((Mathf.Abs(Fbm(x / 22f + 9f, z / 22f, 2)) < 0.05f ? 1f : 0f) * (1f - rock));   // dark fissures
                        float forest = Mathf.Clamp01(Mathf.PerlinNoise(x / 60f, z / 60f) * 1.4f - 0.5f) * (1f - rock);
                        float ash = Mathf.Max(0f, 1f - rock - cracks);
                        col[i * n + j] = new Color(0f, ash + cracks * 0.3f, rock + cracks * 0.7f, 0f);
                        uv[i * n + j] = new Vector2(Mathf.PerlinNoise(x / 50f, z / 50f), 0f);
                    }
                var tris = new int[per * per * 6]; int t = 0;
                for (int i = 0; i < per; i++) for (int j = 0; j < per; j++)
                    { int a = i * n + j, b = (i + 1) * n + j, c = (i + 1) * n + j + 1, d = i * n + j + 1; tris[t++] = a; tris[t++] = d; tris[t++] = c; tris[t++] = a; tris[t++] = c; tris[t++] = b; }
                var mesh = new Mesh { name = $"AshGround_{cx}_{cz}" }; mesh.vertices = v; mesh.colors = col; mesh.uv2 = uv; mesh.triangles = tris; mesh.RecalculateNormals(); mesh.RecalculateBounds();
                var go = new GameObject(mesh.name); go.transform.SetParent(g, false); go.transform.position = Origin;
                go.AddComponent<MeshFilter>().sharedMesh = mesh; go.AddComponent<MeshRenderer>().sharedMaterial = mat; go.AddComponent<MeshCollider>().sharedMesh = mesh;
                go.isStatic = true;
            }
    }

    static void BuildSkeleton()
    {
        // Lying along +Z: tail at z -350, skull at z +520. Head turned a little, mouth open.
        var g = new GameObject("Skeleton").transform; g.SetParent(Root, false);
        Vector3 P(float x, float y, float z) { var p = Origin + new Vector3(x, 0f, z); p.y = Height(p) + y; return p; }
        // spine: vertebrae from the tail to the neck, a ridge you can run along
        Vector3 prev = P(0f, 4f, -360f);
        for (float z = -340f; z <= 400f; z += 18f)
        {
            float lift = Mathf.Lerp(4f, 22f, Mathf.InverseLerp(-360f, 0f, z)) * (z > 260f ? Mathf.Lerp(1f, 1.4f, (z - 260f) / 140f) : 1f);
            float x = Mathf.Sin(z / 220f) * 18f;
            Vector3 cur = P(x, lift, z);
            float r = Mathf.Lerp(3f, 7f, Mathf.InverseLerp(-360f, 100f, z)) * (z > 280f ? 0.7f : 1f);
            Bonestick(g, prev, cur, r * 0.7f, r * 0.7f, OldBone);
            Lump(g, cur, new Vector3(r * 2.6f, r * 1.8f, r * 2.2f), Bone);                                  // centrum
            Bonestick(g, cur, cur + new Vector3(0f, r * 2.4f, -2f), r * 0.5f, r * 0.2f, Bone);              // spinous process
            prev = cur;
        }
        // ribs: great arches over the chest, between z -60 and 220; some broken off
        for (float z = -60f; z <= 220f; z += 26f)
        {
            float x0 = Mathf.Sin(z / 220f) * 18f;
            Vector3 root = P(x0, Mathf.Lerp(16f, 22f, Mathf.InverseLerp(-360f, 0f, z)), z);
            float span = Mathf.Lerp(58f, 74f, Mathf.Sin(Mathf.InverseLerp(-60f, 220f, z) * Mathf.PI));
            float height = Mathf.Lerp(52f, 80f, Mathf.Sin(Mathf.InverseLerp(-60f, 220f, z) * Mathf.PI));
            for (int side = -1; side <= 1; side += 2)
            {
                bool broken = Random.value < 0.22f;
                int segs = broken ? Random.Range(3, 6) : 9;
                Vector3 a = root;
                for (int k = 1; k <= segs; k++)
                {
                    float u = k / 9f;   // a half-ellipse from the spine, up and over, down to the ground
                    float ang = u * Mathf.PI * 0.95f;
                    Vector3 b = root + new Vector3(side * Mathf.Sin(ang * 0.5f) * span, Mathf.Sin(ang) * (height - root.y + Origin.y) * 0.6f + (1f - u) * 6f, -u * 10f);
                    if (k == 9) { b = P(x0 + side * span, 0f, z - 10f); }
                    Bonestick(g, a, b, 2.2f - u * 0.7f, 2.0f - u * 0.7f, k % 2 == 0 ? Bone : OldBone);
                    if (k == 4) RibTops.Add(b + Vector3.up * 2.2f);
                    a = b;
                }
                if (broken) Bonestick(g, P(x0 + side * span * 0.85f, 0f, z - 12f), P(x0 + side * span * 0.85f, 0f, z - 12f) + new Vector3(side * 6f, 3f, 14f), 1.6f, 1.2f, OldBone);   // the broken piece on the ash
            }
        }
        // the skull: a domed cranium, brow, eye sockets, a jaw lying open
        Vector3 skull = P(30f, 30f, 470f);
        Quaternion sr = Quaternion.Euler(0f, 18f, 0f);
        Lump(g, skull, new Vector3(70f, 52f, 90f), Bone).transform.rotation = sr;                          // cranium
        Lump(g, skull + sr * new Vector3(0f, -6f, 48f), new Vector3(44f, 26f, 60f), OldBone).transform.rotation = sr;   // snout
        foreach (int s in new[] { -1, 1 })
        {
            Lump(g, skull + sr * new Vector3(s * 15f, 5f, 38f), new Vector3(15f, 13f, 12f), new Color(0.06f, 0.05f, 0.05f), false).transform.rotation = sr;   // eye socket (dark)
            Bonestick(g, skull + sr * new Vector3(s * 30f, -6f, 18f), skull + sr * new Vector3(s * 20f, -12f, 56f), 4.5f, 3.5f, OldBone);   // cheekbone
            Bonestick(g, skull + sr * new Vector3(s * 22f, -18f, 10f), skull + sr * new Vector3(s * 18f, -26f, 70f), 5f, 4f, OldBone);   // jaw
        }
        Bonestick(g, skull + sr * new Vector3(-28f, 15f, 34f), skull + sr * new Vector3(28f, 15f, 34f), 6.5f, 6.5f, Bone);   // brow ridge
        Bonestick(g, skull + sr * new Vector3(0f, 26f, -30f), skull + sr * new Vector3(0f, 22f, 30f), 4f, 3f, OldBone);       // crest
        for (int k = 0; k < 10; k++)
            Bonestick(g, skull + sr * new Vector3(-14f + k * 3.1f, -18f, 72f), skull + sr * new Vector3(-14f + k * 3.1f, -26f - (k % 3) * 2f, 74f), 1.1f, 0.4f, Bone, false);   // teeth
        Physics.SyncTransforms();
        SkullTop = Physics.Raycast(skull + Vector3.up * 120f, Vector3.down, out RaycastHit sh, 200f, ~(1 << 2), QueryTriggerInteraction.Ignore) ? sh.point + Vector3.up * 0.2f : skull + Vector3.up * 26f;
        // one arm flung out to the south-west, a hand of bones as big as houses
        Vector3 shoulder = P(-30f, 18f, 230f), elbow = P(-150f, 6f, 150f), wrist = P(-230f, 3f, 20f);
        Bonestick(g, shoulder, elbow, 8f, 6f, OldBone); Bonestick(g, elbow, wrist, 6f, 5f, Bone);
        for (int f = 0; f < 4; f++) Bonestick(g, wrist, wrist + Quaternion.Euler(0f, -40f + f * 22f, 0f) * new Vector3(0f, 6f + f, -50f), 3f, 1.5f, OldBone);
        Lair = P(Mathf.Sin(80f / 220f) * 18f, 0.2f, 80f);   // the floor of the rib cage
    }

    static void BuildVents()
    {
        // Steam vents: a cracked cone, a white column, and an updraft that throws you up (VentLift).
        var g = new GameObject("Vents").transform; g.SetParent(Root, false);
        Vents.Clear();
        for (int k = 0; k < 34; k++)
        {
            Vector3 p = Origin + new Vector3(Random.Range(-520f, 520f), 0f, Random.Range(-480f, 640f));
            if (Mathf.Abs(p.x - Origin.x) < 30f && p.z - Origin.z > -360f && p.z - Origin.z < 420f) continue;   // not under the spine
            p.y = Height(p);
            Vents.Add(p);
            for (int c = 0; c < 6; c++) Lump(g, p + Quaternion.Euler(0f, c * 60f, 0f) * Vector3.forward * 2.4f, new Vector3(2.2f, 1.2f, 1.6f), DarkAsh, false);
            var vent = new GameObject("SteamVent"); vent.transform.SetParent(g, false); vent.transform.position = p;
            vent.AddComponent<VentLift>();
        }
    }

    /// <summary>A steam vent: puffs and roars every few seconds; while it blows, anyone over it is thrown upwards.</summary>
    public class VentLift : MonoBehaviour
    {
        ParticleSystem ps; float timer; bool blowing;
        public static float LastLiftTime = -99f;
        void Start()
        {
            timer = Random.Range(0f, 6f);
            var go = new GameObject("Steam"); go.transform.SetParent(transform, false);
            ps = go.AddComponent<ParticleSystem>();
            var main = ps.main; main.startLifetime = new ParticleSystem.MinMaxCurve(2.5f, 4f); main.startSpeed = new ParticleSystem.MinMaxCurve(8f, 16f);
            main.startSize = new ParticleSystem.MinMaxCurve(3f, 7f); main.startColor = new Color(0.9f, 0.9f, 0.88f, 0.35f); main.maxParticles = 300; main.gravityModifier = -0.05f;
            var em = ps.emission; em.rateOverTime = 4f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 9f; sh.radius = 1.4f; sh.rotation = new Vector3(-90f, 0f, 0f);
            var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 2.4f));
            var col = ps.colorOverLifetime; col.enabled = true;
            var gr = new Gradient(); gr.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.75f, 0.74f, 0.72f), 1f) }, new[] { new GradientAlphaKey(0.45f, 0f), new GradientAlphaKey(0f, 1f) }); col.color = gr;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = SteamFX.SoftMaterial(true);
        }
        void Update()
        {
            timer -= Time.deltaTime;
            if (timer <= 0f)
            {
                blowing = !blowing; timer = blowing ? 2.2f : Random.Range(3.5f, 7f);
                var em = ps.emission; em.rateOverTime = blowing ? 70f : 4f;
                if (blowing) SoundFX.Play(SoundFX.Clip.Steam, transform.position, 0.9f, Random.Range(0.6f, 0.8f));
            }
            if (!blowing) return;
            var pc = PlayerRef;
            if (pc == null || pc.Body == null || pc.Body.isKinematic) return;
            Vector3 d = pc.transform.position - transform.position;
            if (new Vector2(d.x, d.z).magnitude < 3.2f && d.y > -1f && d.y < 30f)
            {
                var v = pc.Body.linearVelocity;
                v.y = Mathf.Max(v.y, Mathf.Lerp(26f, 8f, d.y / 30f));
                pc.Body.linearVelocity = v; pc.Launch(); LastLiftTime = Time.time;
            }
        }
        static PlayerController cached;
        static PlayerController PlayerRef { get { if (cached == null) cached = FindAnyObjectByType<PlayerController>(); return cached; } }
    }

    static void BuildDebris()
    {
        var g = new GameObject("Debris").transform; g.SetParent(Root, false);
        // scattered bones of lesser things, ash dunes, dead trees
        for (int k = 0; k < 120; k++)
        {
            Vector3 p = Origin + new Vector3(Random.Range(-600f, 600f), 0f, Random.Range(-560f, 700f)); p.y = Height(p);
            float r = Random.value;
            if (r < 0.4f) Bonestick(g, p, p + Quaternion.Euler(Random.Range(60f, 90f), Random.Range(0f, 360f), 0f) * Vector3.up * Random.Range(4f, 14f), Random.Range(0.4f, 1.2f), Random.Range(0.3f, 0.9f), OldBone, Random.value < 0.5f);
            else if (r < 0.7f) Lump(g, p - Vector3.up * 1.5f, new Vector3(Random.Range(8f, 22f), Random.Range(2f, 4f), Random.Range(8f, 22f)), Ash, false);
            else
            {
                float h = Random.Range(5f, 11f);
                Bonestick(g, p, p + new Vector3(Random.Range(-1f, 1f), h, Random.Range(-1f, 1f)), 0.35f, 0.12f, new Color(0.16f, 0.14f, 0.13f));
                for (int b = 0; b < 3; b++) Bonestick(g, p + Vector3.up * h * Random.Range(0.5f, 0.9f), p + Vector3.up * h + Random.insideUnitSphere * 3f, 0.14f, 0.05f, new Color(0.16f, 0.14f, 0.13f), false);
            }
        }
    }

    static void BuildBoundary()
    {
        var g = new GameObject("Boundary").transform; g.SetParent(Root, false);
        void Wall(Vector3 c, Vector3 s) { var go = new GameObject("Edge"); go.transform.SetParent(g, false); go.transform.position = Origin + c; go.AddComponent<BoxCollider>().size = s; }
        Wall(new Vector3(-700f, 200f, 100f), new Vector3(4f, 500f, 1700f)); Wall(new Vector3(700f, 200f, 100f), new Vector3(4f, 500f, 1700f));
        Wall(new Vector3(0f, 200f, 860f), new Vector3(1500f, 500f, 4f)); Wall(new Vector3(0f, 200f, -650f), new Vector3(1500f, 500f, 4f));
    }

    static void BuildAshfall()
    {
        // Ash drifting down round the player all the time (a box of particles that follows the camera).
        var go = new GameObject("Ashfall"); go.transform.SetParent(Root, false);
        go.AddComponent<Ashfall>();
    }

    class Ashfall : MonoBehaviour
    {
        ParticleSystem ps;
        void Start()
        {
            ps = gameObject.AddComponent<ParticleSystem>();
            var main = ps.main; main.startLifetime = 9f; main.startSpeed = 0.6f; main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.16f);
            main.startColor = new Color(0.75f, 0.73f, 0.7f, 0.8f); main.maxParticles = 2500; main.simulationSpace = ParticleSystemSimulationSpace.World; main.gravityModifier = 0.02f;
            var em = ps.emission; em.rateOverTime = 260f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(70f, 2f, 70f);
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.6f; noise.frequency = 0.2f;
            var r = GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = SteamFX.SoftMaterial(false);
        }
        void LateUpdate() { var c = Camera.main; if (c != null) transform.position = c.transform.position + Vector3.up * 22f; }
    }
}
