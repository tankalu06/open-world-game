using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Beyond the Ringwall (brief: "Beyond the Ringwall"): the frontier the Hookwardens cross on expeditions, built
/// at run time far from the city (centred on <see cref="Origin"/>) so the two never overlap.
///
/// South to north along the expedition road:
///  - the outside face of the Ringwall with the Expedition Gate (start and return point);
///  - the Bare Plains: rolling grassland, boulders, a dirt road, lone trees; nothing tall to hook;
///  - Hollowmere ruins: an abandoned farming village (roofless cottages, a collapsed barn, a broken windmill, an
///    overgrown chapel) with lost supply crates;
///  - the Old Outpost: a crumbling fort with corner towers and a tall supply tower topped by a signal brazier;
///  - the Greenwake: a forest of giant trees 80-100 m tall, the best swinging outside the city, with a Hookwarden
///    camp (the canopy haven) built round one trunk 58 m up.
/// Mountains close the region on every side. The ground is one smooth height function (<see cref="Height"/>), so
/// titans and the horse can follow it exactly.
/// </summary>
public static partial class Frontier
{
    public static readonly Vector3 Origin = new Vector3(5000f, 0f, 0f);
    public static bool Built { get; private set; }
    public static Transform Root { get; private set; }

    // Key places, in world space.
    public static Vector3 GateOutside => W(0f, 26f);
    public static Vector3 GateInside => W(0f, 6f);
    public static Vector3 Village => W(-160f, 560f);
    public static Vector3 Outpost => W(10f, 830f);
    public static Vector3 SignalFire { get; private set; }
    public static Vector3 Haven { get; private set; }
    public static readonly List<Vector3> CratePoints = new List<Vector3>();
    public static readonly List<Vector3> GiantTrees = new List<Vector3>();
    public static readonly List<Transform> Crates = new List<Transform>();
    public const float ForestStart = 960f, ForestEnd = 1460f;

    static Vector3 W(float x, float z) { var p = Origin + new Vector3(x, 0f, z); p.y = Height(p); return p; }

    // ------------------------------------------------------------------ ground
    static readonly Vector2[] Road =
    {
        new Vector2(0, -10), new Vector2(0, 40), new Vector2(-35, 190), new Vector2(-110, 400), new Vector2(-150, 520),
        new Vector2(-145, 610), new Vector2(-70, 700), new Vector2(5, 790), new Vector2(10, 870), new Vector2(25, 980), new Vector2(10, 1150),
    };

    static float Fbm(float x, float z, int oct)
    {
        float s = 0f, a = 1f, f = 1f, n = 0f;
        for (int i = 0; i < oct; i++) { s += a * (Mathf.PerlinNoise(x * f + 31.7f * i, z * f + 17.3f * i) * 2f - 1f); n += a; a *= 0.5f; f *= 2.03f; }
        return s / n;
    }

    public static float RoadDistance(float x, float z)
    {
        float best = 1e9f; var p = new Vector2(x, z);
        for (int i = 0; i < Road.Length - 1; i++)
        {
            Vector2 a = Road[i], b = Road[i + 1], ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            best = Mathf.Min(best, Vector2.Distance(p, a + ab * t));
        }
        return best;
    }

    static float Flatten(float h, float x, float z, float cx, float cz, float r, float target)
    {
        float d = Mathf.Sqrt((x - cx) * (x - cx) + (z - cz) * (z - cz));
        float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((d - r) / (r * 0.8f)));
        return Mathf.Lerp(target, h, k);
    }

    /// <summary>Ground height at a world position (exact: the mesh is built from this).</summary>
    public static float Height(Vector3 world) => LocalHeight(world.x - Origin.x, world.z - Origin.z);

    static float LocalHeight(float x, float z)
    {
        float h = 7f * Fbm(x / 340f, z / 340f, 3) + 2.2f * Fbm(x / 80f + 9f, z / 80f, 2);
        // the forest floor rolls a little more
        float forest = Mathf.Clamp01((z - (ForestStart - 60f)) / 120f);
        h += forest * 4f * Fbm(x / 150f + 4f, z / 150f + 2f, 2);
        // the road keeps to the gentle ground
        float rd = RoadDistance(x, z);
        float baseH = 7f * Fbm(x / 340f, z / 340f, 3);
        h = Mathf.Lerp(baseH, h, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((rd - 6f) / 18f)));
        // flat places
        h = Flatten(h, x, z, 0f, 20f, 70f, 0f);                 // outside the gate
        h = Flatten(h, x, z, -160f, 560f, 85f, 1.5f);           // Hollowmere
        h = Flatten(h, x, z, 10f, 830f, 55f, 3f);               // the Old Outpost
        // mountains close the region
        float edge = Mathf.Max(Mathf.Max(Mathf.Abs(x) - 640f, z - 1620f), -z - 120f);
        if (edge > 0f) h += edge * edge * 0.002f * (1f + 0.55f * Fbm(x / 240f, z / 240f, 3)) + edge * 0.14f * (1f + 0.45f * Fbm(x / 95f + 5f, z / 95f, 3));
        // the city side of the wall stays level (hidden)
        if (z < 0f) h = Mathf.Lerp(h, 0f, Mathf.Clamp01(-z / 10f));
        return h;
    }

    static readonly Color GrassA = new Color(0.36f, 0.44f, 0.24f), GrassB = new Color(0.47f, 0.50f, 0.28f), Dry = new Color(0.58f, 0.54f, 0.34f);
    static readonly Color Dirt = new Color(0.47f, 0.39f, 0.29f), RockC = new Color(0.52f, 0.50f, 0.47f), Moss = new Color(0.27f, 0.33f, 0.20f);
    static readonly Color WallStone = new Color(0.87f, 0.85f, 0.79f), Stone = new Color(0.62f, 0.60f, 0.55f), DarkStone = new Color(0.45f, 0.43f, 0.40f);
    static readonly Color Timber = new Color(0.38f, 0.28f, 0.19f), OldTimber = new Color(0.30f, 0.25f, 0.20f), Bark = new Color(0.30f, 0.23f, 0.17f);
    static readonly Color[] Leaves = { new Color(0.22f, 0.36f, 0.18f), new Color(0.27f, 0.40f, 0.20f), new Color(0.19f, 0.31f, 0.17f) };
    static readonly Color Thatch = new Color(0.55f, 0.47f, 0.30f), Cloth = new Color(0.55f, 0.12f, 0.10f);

    static Material vcMat;
    static readonly Dictionary<Color, Material> mats = new Dictionary<Color, Material>();
    static Material Mat(Color c, int layer = -1)
    {
        var key = new Color(c.r, c.g, c.b, layer / 100f);
        if (!mats.TryGetValue(key, out var m)) { m = SurfaceLibrary.Make(c, layer); mats[key] = m; }
        return m;
    }

    // ------------------------------------------------------------------ build
    public static void Build()
    {
        if (Built) return;
        SurfaceLibrary.Init();
        Root = new GameObject("Frontier").transform;
        Random.State saved = Random.state; Random.InitState(1219);
        BuildGround();
        BuildRingwall();
        BuildBoundary();
        BuildRocks();
        BuildPlainsTrees();
        BuildHollowmere();
        BuildOutpost();
        BuildGreenwake();
        var gf = Root.gameObject.AddComponent<GrassField>();
        gf.HeightAt = Height; gf.DensityAt = GrassDensity;
        Random.state = saved;
        Physics.SyncTransforms();
        Built = true;
        Debug.Log($"[Frontier] built: {GiantTrees.Count} giant trees, {CratePoints.Count} crates, haven at {Haven - Origin}");
    }

    public static void Destroy()
    {
        if (Root != null) Object.Destroy(Root.gameObject);
        Built = false; CratePoints.Clear(); GiantTrees.Clear(); Crates.Clear();
    }

    static void BuildGround()
    {
        if (vcMat == null)
        {
            var ts = Shader.Find("TitanGame/Terrain");
            vcMat = new Material(ts != null ? ts : SurfaceLibrary.Shader) { name = "FrontierGround" };
            if (vcMat.HasProperty("_UseVertexColor")) vcMat.SetFloat("_UseVertexColor", 1f);
            if (vcMat.HasProperty("_Smoothness")) vcMat.SetFloat("_Smoothness", 0.3f);   // grass and earth: matte, no sky in it
            if (vcMat.HasProperty("_RockTint")) vcMat.SetColor("_RockTint", new Color(0.42f, 0.40f, 0.37f));
            if (vcMat.HasProperty("_ForestTint")) vcMat.SetColor("_ForestTint", new Color(0.23f, 0.18f, 0.12f));   // damp earth and leaf litter (lit only by what gets through the canopy, so not too dark)
        }
        const float x0 = -1000f, z0 = -260f, size = 2000f, step = 5f;
        const int chunks = 8; int per = Mathf.RoundToInt(size / chunks / step);
        var g = Group("Ground");
        for (int cx = 0; cx < chunks; cx++)
            for (int cz = 0; cz < chunks; cz++)
            {
                int n = per + 1;
                var v = new Vector3[n * n]; var col = new Color[n * n]; var uv1 = new Vector2[n * n];
                float bx = x0 + cx * per * step, bz = z0 + cz * per * step;
                for (int i = 0; i < n; i++)
                    for (int j = 0; j < n; j++)
                    {
                        float x = bx + i * step, z = bz + j * step;
                        float h = LocalHeight(x, z);
                        v[i * n + j] = new Vector3(x, h, z);
                        // surface weights (grass, dirt, rock, forest floor): rock on steep or high ground, dirt on the road,
                        // forest floor under the giants, grass elsewhere; blended smoothly, the shader breaks up the edges
                        Color wt = SurfaceWeights(x, z, h, out float var1, out float var2);
                        col[i * n + j] = wt;
                        uv1[i * n + j] = new Vector2(var1, Mathf.Clamp01(var2 - 0.5f) * 1.6f + (z < 300f ? 0.2f : 0f));
                    }
                var tris = new int[per * per * 6]; int t = 0;
                for (int i = 0; i < per; i++)
                    for (int j = 0; j < per; j++)
                    {
                        int a = i * n + j, b = (i + 1) * n + j, c2 = (i + 1) * n + j + 1, d = i * n + j + 1;
                        tris[t++] = a; tris[t++] = d; tris[t++] = c2; tris[t++] = a; tris[t++] = c2; tris[t++] = b;
                    }
                var mesh = new Mesh { name = $"FrontierGround_{cx}_{cz}" };
                mesh.vertices = v; mesh.colors = col; mesh.uv2 = uv1; mesh.triangles = tris;
                mesh.RecalculateNormals(); mesh.RecalculateBounds();
                var go = new GameObject(mesh.name); go.transform.SetParent(g, false); go.transform.position = Origin;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = vcMat;
                go.AddComponent<MeshCollider>().sharedMesh = mesh;
                go.isStatic = true;
            }
    }

    /// <summary>Surface weights (grass, dirt, rock, forest floor) at a local point: rock on steep or high ground, dirt on
    /// the road, forest floor under the giants, grass elsewhere.</summary>
    static Color SurfaceWeights(float x, float z, float h, out float var1, out float var2)
    {
        float hx = LocalHeight(x + 1f, z) - h, hz = LocalHeight(x, z + 1f) - h;
        float slope = Mathf.Atan(Mathf.Sqrt(hx * hx + hz * hz)) * Mathf.Rad2Deg;
        float rd = RoadDistance(x, z);
        var1 = Mathf.PerlinNoise(x / 37f + 3f, z / 37f); var2 = Mathf.PerlinNoise(x / 9f, z / 9f + 7f);
        float rock = Mathf.Clamp01((slope - 24f) / 14f) + Mathf.Clamp01((h - 45f) / 30f);
        float dirt = Mathf.Clamp01((4.2f - rd) / 2.5f) * (1f - Mathf.Clamp01(rock));
        float forestK = Mathf.Clamp01((z - (ForestStart - 50f)) / 60f) * Mathf.Clamp01((ForestEnd + 90f - z) / 60f) * Mathf.Clamp01((560f - Mathf.Abs(x)) / 40f);
        float forestF = forestK * Mathf.Clamp01(0.6f + var1 * 0.7f) * (1f - dirt);
        rock = Mathf.Clamp01(rock);
        float grass = Mathf.Max(0f, 1f - rock - dirt - forestF);
        return new Color(grass, dirt, rock, forestF);
    }

    /// <summary>How thick the grass grows here (0 bare .. 1 thick): grass ground, thinner in the dry patches, none by the wall or in the villages' yards.</summary>
    public static float GrassDensity(Vector3 world)
    {
        float x = world.x - Origin.x, z = world.z - Origin.z;
        if (z < 6f) return 0f;
        float h = LocalHeight(x, z);
        Color w = SurfaceWeights(x, z, h, out float v1, out float v2);
        float g = Mathf.Clamp01((w.r - 0.35f) / 0.5f);
        g *= Mathf.Lerp(1f, 0.45f, Mathf.Clamp01(v2 * 1.5f - 0.4f));          // dry, patchy places
        g *= Mathf.Clamp01((Vector2.Distance(new Vector2(x, z), new Vector2(-160f, 560f)) - 40f) / 30f);   // Hollowmere's yards
        g *= Mathf.Clamp01((Vector2.Distance(new Vector2(x, z), new Vector2(10f, 830f)) - 32f) / 25f);    // the outpost
        g += w.a * 0.6f;                                                       // a little under the forest giants
        return Mathf.Clamp01(g);
    }

    static Transform Group(string name) { var t = new GameObject(name).transform; t.SetParent(Root, false); return t; }

    static GameObject Box(Transform parent, Vector3 worldPos, Vector3 size, Color c, Quaternion? rot = null, int layer = -1, bool collide = true)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.transform.SetParent(parent, false);
        go.transform.position = worldPos; go.transform.rotation = rot ?? Quaternion.identity; go.transform.localScale = size;
        go.GetComponent<MeshRenderer>().sharedMaterial = Mat(c, layer);
        if (!collide) Object.Destroy(go.GetComponent<Collider>());
        go.isStatic = true;
        return go;
    }

    static GameObject Cyl(Transform parent, Vector3 a, Vector3 b, float r0, float r1, Color c, int sides = 10, int layer = -1, bool collide = true)
    {
        var mesh = Tapered(sides, r0, r1, (b - a).magnitude);
        var go = new GameObject("Limb"); go.transform.SetParent(parent, false);
        go.transform.position = a; go.transform.rotation = Quaternion.FromToRotation(Vector3.up, (b - a).normalized);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = Mat(c, layer);
        if (collide)
        {
            var cap = go.AddComponent<CapsuleCollider>();
            cap.direction = 1; cap.height = (b - a).magnitude; cap.center = new Vector3(0f, cap.height * 0.5f, 0f); cap.radius = (r0 + r1) * 0.5f;
        }
        go.isStatic = true;
        return go;
    }

    static readonly Dictionary<string, Mesh> meshCache = new Dictionary<string, Mesh>();
    static Mesh Tapered(int sides, float r0, float r1, float len)
    {
        string key = $"{sides}_{r0:0.00}_{r1:0.00}_{len:0.0}";
        if (meshCache.TryGetValue(key, out var cached)) return cached;
        var v = new List<Vector3>(); var tri = new List<int>();
        int rings = Mathf.Clamp(Mathf.CeilToInt(len / 6f), 1, 16);
        for (int r = 0; r <= rings; r++)
        {
            float k = r / (float)rings, rad = Mathf.Lerp(r0, r1, k);
            for (int s = 0; s <= sides; s++)
            {
                float a = s * Mathf.PI * 2f / sides;
                float wob = 1f + 0.06f * Mathf.Sin(a * 3f + k * 9f);   // bark ridges
                v.Add(new Vector3(Mathf.Cos(a) * rad * wob, k * len, Mathf.Sin(a) * rad * wob));
            }
        }
        for (int r = 0; r < rings; r++)
            for (int s = 0; s < sides; s++)
            {
                int a = r * (sides + 1) + s, b = a + sides + 1;
                tri.Add(a); tri.Add(b); tri.Add(a + 1); tri.Add(a + 1); tri.Add(b); tri.Add(b + 1);
            }
        int top = v.Count; v.Add(new Vector3(0f, len, 0f));
        for (int s = 0; s < sides; s++) { int a = rings * (sides + 1) + s; tri.Add(a); tri.Add(top); tri.Add(a + 1); }
        var m = new Mesh { name = "Tapered" }; m.SetVertices(v); m.SetTriangles(tri, 0); m.RecalculateNormals(); m.RecalculateBounds();
        meshCache[key] = m; return m;
    }

    static Mesh blobMesh;
    /// <summary>A lumpy sphere (leaf clumps, boulders).</summary>
    static Mesh Blob(int seed)
    {
        var v = new List<Vector3>(); var tri = new List<int>();
        int la = 10, lo = 14;
        for (int i = 0; i <= la; i++)
            for (int j = 0; j <= lo; j++)
            {
                float th = Mathf.PI * i / la, ph = 2f * Mathf.PI * j / lo;
                Vector3 d = new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(ph));
                float n = 1f + 0.22f * (Mathf.PerlinNoise(d.x * 2.1f + seed, d.y * 2.1f + d.z * 1.3f) - 0.5f) * 2f;
                if (j == lo) n = 1f + 0.22f * (Mathf.PerlinNoise(Mathf.Sin(th) * 2.1f + seed, Mathf.Cos(th) * 2.1f) - 0.5f) * 2f;
                v.Add(d * n);
            }
        for (int i = 0; i < la; i++)
            for (int j = 0; j < lo; j++)
            {
                int a = i * (lo + 1) + j, b = a + lo + 1;
                tri.Add(a); tri.Add(a + 1); tri.Add(b); tri.Add(a + 1); tri.Add(b + 1); tri.Add(b);
            }
        var m = new Mesh { name = "Blob" }; m.SetVertices(v); m.SetTriangles(tri, 0); m.RecalculateNormals(); m.RecalculateBounds();
        return m;
    }
    static Mesh[] blobs;
    static Mesh AnyBlob() { if (blobs == null) { blobs = new Mesh[6]; for (int i = 0; i < 6; i++) blobs[i] = Blob(i * 7 + 3); } return blobs[Random.Range(0, blobs.Length)]; }

    static GameObject BlobAt(Transform parent, Vector3 pos, Vector3 scale, Color c, int layer, bool collide)
    {
        var go = new GameObject("Blob"); go.transform.SetParent(parent, false);
        go.transform.position = pos; go.transform.rotation = Quaternion.Euler(Random.Range(-10f, 10f), Random.Range(0f, 360f), Random.Range(-10f, 10f)); go.transform.localScale = scale;
        go.AddComponent<MeshFilter>().sharedMesh = AnyBlob();
        go.AddComponent<MeshRenderer>().sharedMaterial = Mat(c, layer);
        if (collide) { var mc = go.AddComponent<MeshCollider>(); mc.sharedMesh = go.GetComponent<MeshFilter>().sharedMesh; mc.convex = true; }
        go.isStatic = true;
        return go;
    }

    // ------------------------------------------------------------------ foliage: leaf cards
    static Material[] leafMats;
    static Material LeafMat(int i)
    {
        if (leafMats == null)
        {
            var tex = Resources.Load<Texture2D>("Frontier/LeafCluster");
            Color[] tints = { new Color(0.52f, 0.62f, 0.46f), new Color(0.44f, 0.55f, 0.40f), new Color(0.6f, 0.62f, 0.44f) };   // deep, varied greens
            leafMats = new Material[3];
            for (int k = 0; k < 3; k++)
            {
                var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Leaves" + k };
                m.SetTexture("_BaseMap", tex); m.SetColor("_BaseColor", tints[k]);
                m.SetFloat("_AlphaClip", 1f); m.SetFloat("_Cutoff", 0.42f); m.EnableKeyword("_ALPHATEST_ON");
                m.SetFloat("_Cull", 0f); m.SetFloat("_Smoothness", 0.18f); m.renderQueue = 2450;
                m.doubleSidedGI = true;
                leafMats[k] = m;
            }
        }
        return leafMats[i % 3];
    }

    /// <summary>Collects leaf cards for one tree, then makes a single mesh of them.</summary>
    class Cards
    {
        readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(); readonly List<Vector2> uv = new List<Vector2>(); readonly List<int> t = new List<int>();
        public int Count => v.Count / 4;
        /// <summary>A crown: cards scattered through an ellipsoid of radius r round c, lit as one soft rounded mass.</summary>
        public void Crown(Vector3 c, float r, int count, float flatten = 0.7f)
        {
            // many smaller cards rather than a few big ones: the crown breaks up into sprays of leaves, not puffballs
            int n2 = Mathf.RoundToInt(count * 1.8f);
            for (int i = 0; i < n2; i++)
            {
                Vector3 d = Random.onUnitSphere; d.y = Mathf.Abs(d.y) * 0.8f + d.y * 0.2f;
                Vector3 p = c + Vector3.Scale(d * Random.Range(0.3f, 1.0f), new Vector3(r, r * flatten, r));
                Card(p, c, r * Random.Range(0.42f, 0.68f));
            }
        }
        void Card(Vector3 p, Vector3 centre, float size)
        {
            Vector3 outward = (p - centre).normalized;
            Vector3 face = (outward + Random.insideUnitSphere * 0.9f + Vector3.up * 0.3f).normalized;
            Vector3 right = Vector3.Cross(Vector3.up, face); if (right.sqrMagnitude < 0.01f) right = Vector3.right; right.Normalize();
            Vector3 up = Vector3.Cross(face, right);
            float a = Random.Range(0f, Mathf.PI * 2f), ca = Mathf.Cos(a), sa = Mathf.Sin(a);
            Vector3 r2 = (right * ca + up * sa) * size * 0.5f, u2 = (up * ca - right * sa) * size * 0.5f;
            int b = v.Count;
            Vector3[] corners = { p - r2 - u2, p + r2 - u2, p + r2 + u2, p - r2 + u2 };
            Vector2[] uvs = { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            for (int k = 0; k < 4; k++)
            {
                v.Add(corners[k]); uv.Add(uvs[k]);
                n.Add(((corners[k] - centre).normalized * 0.75f + Vector3.up * 0.35f).normalized);   // soft, rounded lighting for the whole crown
            }
            t.Add(b); t.Add(b + 1); t.Add(b + 2); t.Add(b); t.Add(b + 2); t.Add(b + 3);
        }
        public void Build(Transform parent, int tint)
        {
            if (v.Count == 0) return;
            var m = new Mesh { name = "LeafCards", indexFormat = v.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateBounds();
            var go = new GameObject("Leaves"); go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = m;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = LeafMat(tint);
            go.isStatic = true;
        }
    }

    // ------------------------------------------------------------------ the wall and the edges
    static void BuildRingwall()
    {
        var g = Group("Ringwall");
        const float H = OuterWard.WallHeight, T = 10f, gateW = 14f, gateH = 20f;
        // The outside face: a long panelled cliff of pale stone, gently curving away (it rings the mountain).
        for (int i = -14; i <= 14; i++)
        {
            float x0 = i * 30f;
            float zc = (x0 * x0) * 0.00035f;   // curves back
            float yaw = Mathf.Atan(2f * 0.00035f * x0) * Mathf.Rad2Deg;
            Vector3 c = Origin + new Vector3(x0, 0f, -T * 0.5f - zc);
            if (i == 0)
            {
                // the gate: two piers and a lintel block over a 14 x 20 m opening, with a portcullis raised
                Box(g, c + new Vector3(-(gateW * 0.5f + 4f), H * 0.5f, 0f), new Vector3(8f, H, T), WallStone, null, SurfaceLibrary.Stone);
                Box(g, c + new Vector3(gateW * 0.5f + 4f, H * 0.5f, 0f), new Vector3(8f, H, T), WallStone, null, SurfaceLibrary.Stone);
                Box(g, c + new Vector3(0f, gateH + (H - gateH) * 0.5f, 0f), new Vector3(gateW, H - gateH, T), WallStone, null, SurfaceLibrary.Stone);
                Box(g, c + new Vector3(0f, gateH - 0.6f, 1f), new Vector3(gateW, 1.2f, 0.5f), new Color(0.3f, 0.3f, 0.32f), null, SurfaceLibrary.Metal);
                // the city side behind the gate is a closed inner door (the expedition starts outside)
                Box(g, c + new Vector3(0f, gateH * 0.5f, -T * 0.5f + 0.4f), new Vector3(gateW, gateH, 0.8f), Timber, null, SurfaceLibrary.Wood);
                // twin gate towers proud of the wall
                Box(g, c + new Vector3(-(gateW * 0.5f + 7f), H * 0.55f, 4f), new Vector3(9f, H * 1.1f, 6f), Stone, null, SurfaceLibrary.Stone);
                Box(g, c + new Vector3(gateW * 0.5f + 7f, H * 0.55f, 4f), new Vector3(9f, H * 1.1f, 6f), Stone, null, SurfaceLibrary.Stone);
                continue;
            }
            float w = 30.4f;
            Box(g, c + Vector3.up * H * 0.5f, new Vector3(w, H, T), i % 3 == 0 ? new Color(0.80f, 0.78f, 0.72f) : WallStone, Quaternion.Euler(0f, -yaw, 0f), SurfaceLibrary.Stone);
            // buttress ribs every segment so it reads as one endless panelled wall
            Box(g, c + new Vector3(15f, H * 0.5f, 1.2f), new Vector3(2.4f, H, T + 2.4f), new Color(0.78f, 0.76f, 0.70f), Quaternion.Euler(0f, -yaw, 0f), SurfaceLibrary.Stone);
            Box(g, c + new Vector3(0f, H + 0.6f, 0.6f), new Vector3(w, 1.2f, T + 1.2f), new Color(0.78f, 0.76f, 0.70f), Quaternion.Euler(0f, -yaw, 0f), SurfaceLibrary.Stone);
        }
        // big weathered masonry: blocks the size of carts, rain streaks, moss at the foot
        var variants = new Dictionary<Material, Material>();
        foreach (var r in g.GetComponentsInChildren<MeshRenderer>())
        {
            var m = r.sharedMaterial; if (m == null || !m.HasProperty("_Weathering")) continue;
            if (m.HasProperty("_SurfaceId") && Mathf.RoundToInt(m.GetFloat("_SurfaceId")) != SurfaceLibrary.Stone) continue;
            if (!variants.TryGetValue(m, out var v)) { v = new Material(m) { name = m.name + "_Masonry" }; v.SetFloat("_TileScale", 2.6f); v.SetFloat("_Weathering", 1f); variants[m] = v; }
            r.sharedMaterial = v;
        }
    }

    static void BuildBoundary()
    {
        var g = Group("Boundary");
        void Wall(Vector3 c, Vector3 s) { var go = new GameObject("Edge"); go.transform.SetParent(g, false); go.transform.position = c; var b = go.AddComponent<BoxCollider>(); b.size = s; }
        Wall(Origin + new Vector3(-700f, 200f, 700f), new Vector3(4f, 400f, 2000f));
        Wall(Origin + new Vector3(700f, 200f, 700f), new Vector3(4f, 400f, 2000f));
        Wall(Origin + new Vector3(0f, 200f, 1700f), new Vector3(1400f, 400f, 4f));
        Wall(Origin + new Vector3(0f, 200f, -40f), new Vector3(1400f, 400f, 4f));
    }

    // ------------------------------------------------------------------ plains
    static void BuildRocks()
    {
        var g = Group("Rocks");
        for (int k = 0; k < 170; k++)
        {
            float x = Random.Range(-600f, 600f), z = Random.Range(60f, 1550f);
            if (RoadDistance(x, z) < 10f) continue;
            if (Vector2.Distance(new Vector2(x, z), new Vector2(-160f, 560f)) < 100f) continue;
            if (Vector2.Distance(new Vector2(x, z), new Vector2(10f, 830f)) < 70f) continue;
            float s = Random.value < 0.12f ? Random.Range(5f, 10f) : Random.Range(0.8f, 3.2f);
            Vector3 p = Origin + new Vector3(x, 0f, z); p.y = Height(p) + s * 0.15f;
            var c = Color.Lerp(RockC, DarkStone, Random.value * 0.6f);
            BlobAt(g, p, new Vector3(s * Random.Range(1f, 1.6f), s * Random.Range(0.55f, 0.9f), s * Random.Range(1f, 1.5f)), c, SurfaceLibrary.Rock, s > 1.5f);
        }
    }

    static void BuildPlainsTrees()
    {
        var g = Group("PlainsTrees");
        for (int k = 0; k < 90; k++)
        {
            float x = Random.Range(-580f, 580f), z = Random.Range(80f, ForestStart - 40f);
            if (RoadDistance(x, z) < 12f) continue;
            if (Vector2.Distance(new Vector2(x, z), new Vector2(-160f, 560f)) < 95f) continue;
            if (Vector2.Distance(new Vector2(x, z), new Vector2(10f, 830f)) < 65f) continue;
            if (Random.value < 0.45f && Mathf.PerlinNoise(x / 120f, z / 120f) < 0.5f) continue;   // in clumps
            Vector3 p = Origin + new Vector3(x, 0f, z); p.y = Height(p) - 0.3f;
            float h = Random.Range(9f, 17f);
            Cyl(g, p, p + Vector3.up * h * 0.62f, h * 0.035f, h * 0.022f, Bark, 7, SurfaceLibrary.Wood, true);
            var cards = new Cards();
            int clumps = Random.Range(3, 6);
            for (int i = 0; i < clumps; i++)
            {
                Vector3 o = new Vector3(Random.Range(-1f, 1f), 0f, Random.Range(-1f, 1f)) * h * 0.18f + Vector3.up * h * Random.Range(0.6f, 0.85f);
                float r = h * Random.Range(0.18f, 0.27f);
                BlobAt(g, p + o, new Vector3(r, r * 0.8f, r) * 0.55f, new Color(0.10f, 0.15f, 0.08f), SurfaceLibrary.Grass, false);   // dark core
                cards.Crown(p + o, r, 14);
            }
            cards.Build(g, k);
        }
    }

    // ------------------------------------------------------------------ Hollowmere
    static void BuildHollowmere()
    {
        var g = Group("Hollowmere");
        Vector3 c = Village;
        // ruined cottages round a green: stone walls broken to uneven heights, roofs fallen in, a few charred beams left
        int n = 0;
        for (int i = 0; i < 9; i++)
        {
            float a = i / 9f * Mathf.PI * 2f + Random.Range(-0.2f, 0.2f), r = Random.Range(38f, 62f);
            Vector3 p = c + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
            if (RoadDistance(p.x - Origin.x, p.z - Origin.z) < 8f) p += (p - c).normalized * 10f;
            p.y = Height(p);
            RuinedCottage(g, p, Quaternion.LookRotation(c - p), i);
            n++;
        }
        // the collapsed barn
        Vector3 barn = c + new Vector3(-58f, 0f, -30f); barn.y = Height(barn);
        Quaternion br = Quaternion.Euler(0f, 25f, 0f);
        for (int k = 0; k < 5; k++)
        {
            float z = -8f + k * 4f;
            Box(g, barn + br * new Vector3(-6f, 3.5f, z), new Vector3(0.5f, 7f, 0.5f), OldTimber, br, SurfaceLibrary.Wood);
            if (k % 2 == 0) Box(g, barn + br * new Vector3(6f, 3.5f, z), new Vector3(0.5f, 7f, 0.5f), OldTimber, br, SurfaceLibrary.Wood);
        }
        Box(g, barn + br * new Vector3(-6f, 2.2f, 0f), new Vector3(0.3f, 4.4f, 16f), Timber, br, SurfaceLibrary.Wood);
        Box(g, barn + br * new Vector3(2f, 2.6f, 2f), new Vector3(12f, 0.3f, 9f), Thatch, br * Quaternion.Euler(0f, 0f, 24f), SurfaceLibrary.Wood);   // fallen roof slab
        Box(g, barn + br * new Vector3(-1f, 1.0f, -6f), new Vector3(9f, 0.3f, 5f), Thatch, br * Quaternion.Euler(-12f, 0f, -18f), SurfaceLibrary.Wood);
        // the broken windmill on its knoll
        Vector3 mill = c + new Vector3(52f, 0f, 70f); mill.y = Height(mill);
        Cyl(g, mill - Vector3.up, mill + Vector3.up * 15f, 4.2f, 3.0f, Stone, 12, SurfaceLibrary.Stone, true);
        Vector3 hub = mill + Vector3.up * 13.5f + Vector3.forward * -3.3f;
        Box(g, hub, new Vector3(1.2f, 1.2f, 1.2f), OldTimber, null, SurfaceLibrary.Wood);
        Box(g, hub + new Vector3(0f, 5f, -0.4f), new Vector3(0.5f, 11f, 0.3f), OldTimber, Quaternion.Euler(0f, 0f, 18f), SurfaceLibrary.Wood);
        Box(g, hub + new Vector3(2.5f, 2f, -0.4f), new Vector3(3.5f, 5f, 0.12f), new Color(0.62f, 0.56f, 0.45f), Quaternion.Euler(0f, 0f, 18f), SurfaceLibrary.Wood, false);
        Box(g, mill + new Vector3(6f, 0.4f, 4f), new Vector3(0.5f, 0.4f, 10f), OldTimber, Quaternion.Euler(0f, 60f, 8f), SurfaceLibrary.Wood);   // a sail arm on the ground
        // the overgrown chapel: roofless nave and a tower with its top broken off
        Vector3 ch = c + new Vector3(20f, 0f, -70f); ch.y = Height(ch);
        Quaternion cr = Quaternion.Euler(0f, -15f, 0f);
        Box(g, ch + cr * new Vector3(-5f, 4f, 0f), new Vector3(1f, 8f, 20f), Stone, cr, SurfaceLibrary.Stone);
        Box(g, ch + cr * new Vector3(5f, 3f, -3f), new Vector3(1f, 6f, 14f), Stone, cr, SurfaceLibrary.Stone);
        Box(g, ch + cr * new Vector3(5f, 1.2f, 7f), new Vector3(1f, 2.4f, 6f), Stone, cr, SurfaceLibrary.Stone);
        Box(g, ch + cr * new Vector3(0f, 4.5f, 10f), new Vector3(11f, 9f, 1f), Stone, cr, SurfaceLibrary.Stone);
        Box(g, ch + cr * new Vector3(0f, 9f, -12f), new Vector3(6f, 18f, 6f), Stone, cr, SurfaceLibrary.Stone);
        Box(g, ch + cr * new Vector3(1.2f, 18.6f, -12f), new Vector3(3.6f, 1.6f, 6f), DarkStone, cr, SurfaceLibrary.Stone);
        for (int k = 0; k < 14; k++) BlobAt(g, ch + cr * new Vector3(Random.Range(-4f, 4f), 0.2f, Random.Range(-9f, 9f)), Vector3.one * Random.Range(0.5f, 1.4f), Stone, SurfaceLibrary.Stone, false);
        for (int k = 0; k < 10; k++) BlobAt(g, ch + cr * new Vector3(Random.Range(-6f, 6f), Random.Range(0.5f, 6f), Random.Range(-10f, 10f)), Vector3.one * Random.Range(0.6f, 1.6f), Leaves[k % 3], SurfaceLibrary.Grass, false);   // ivy
        // the well on the green
        Cyl(g, c - Vector3.up * 0.3f, c + Vector3.up * 1f, 1.4f, 1.4f, Stone, 12, SurfaceLibrary.Stone, true);
        // lost supply crates (expedition objective), with a torn crimson Hookwarden cloth so you can spot them
        CratePoints.Clear(); Crates.Clear();
        Vector3[] spots = { c + new Vector3(-58f, 0f, -26f), c + new Vector3(18f, 0f, -62f), c + new Vector3(48f, 0f, 62f) };
        foreach (var s0 in spots)
        {
            Vector3 s = s0; s.y = Height(s);
            var crate = new GameObject("SupplyCrate").transform; crate.SetParent(g, false); crate.position = s;
            Box(crate, s + Vector3.up * 0.55f, new Vector3(1.4f, 1.1f, 1.0f), Timber, Quaternion.Euler(0f, Random.Range(0f, 90f), 0f), SurfaceLibrary.Wood);
            Box(crate, s + new Vector3(0.2f, 1.12f, 0f), new Vector3(1.0f, 0.04f, 1.2f), Cloth, Quaternion.Euler(0f, 30f, 4f), SurfaceLibrary.Plain, false);
            Box(crate, s + new Vector3(0.9f, 2.0f, 0f), new Vector3(0.08f, 4f, 0.08f), OldTimber, null, SurfaceLibrary.Wood, false);
            Box(crate, s + new Vector3(1.4f, 3.5f, 0f), new Vector3(1.0f, 0.6f, 0.03f), Cloth, null, SurfaceLibrary.Plain, false);
            CratePoints.Add(s); Crates.Add(crate);
        }
    }

    static readonly Color Quoin = new Color(0.74f, 0.71f, 0.64f), RoofTiles = new Color(0.50f, 0.33f, 0.25f), Plaster = new Color(0.78f, 0.73f, 0.62f), Shutter = new Color(0.27f, 0.33f, 0.26f);

    /// <summary>
    /// An abandoned farmhouse: rubble-stone walls with real door and window openings, lighter corner stones, a chimney
    /// on one gable and a pitched tile roof that has partly fallen in (some still whole, some down to bare rafters).
    /// </summary>
    static void RuinedCottage(Transform g, Vector3 p, Quaternion rot, int seed)
    {
        float w = Random.Range(8f, 11f), d = Random.Range(6.5f, 8f), h = Random.Range(3.8f, 4.6f), t = 0.55f;
        float decay = seed % 3 == 1 ? 0.15f : Random.Range(0.35f, 0.9f);   // some stand nearly whole
        Color wallC = Color.Lerp(Stone, DarkStone, Random.value * 0.35f);
        int wallLayer = SurfaceLibrary.Rock;
        // A wall along local X (front/back) or Z (sides), from a to b, with openings (centre, width, sill, top).
        void Wall(Vector3 a, Vector3 b, List<Vector4> openings, float topBroken)
        {
            Vector3 dir = (b - a); float len = dir.magnitude; dir /= len;
            Quaternion r = rot * Quaternion.LookRotation(dir);
            var cuts = new List<float> { 0f, len };
            foreach (var o in openings) { cuts.Add(o.x - o.y / 2f); cuts.Add(o.x + o.y / 2f); }
            cuts.Sort();
            for (int i = 0; i < cuts.Count - 1; i++)
            {
                float s0 = cuts[i], s1 = cuts[i + 1]; if (s1 - s0 < 0.05f) continue;
                float mid = (s0 + s1) * 0.5f;
                Vector4? hole = null; foreach (var o in openings) if (mid > o.x - o.y / 2f && mid < o.x + o.y / 2f) hole = o;
                // the wall's broken top line drops towards one end
                float hh = h * Mathf.Lerp(1f, Random.Range(0.45f, 0.8f), topBroken * Mathf.PerlinNoise(mid * 0.4f + seed, seed * 0.7f) * 1.4f);
                Vector3 c = a + dir * mid;
                if (hole == null) Box(g, p + rot * c + Vector3.up * hh * 0.5f, new Vector3(t, hh, s1 - s0), wallC, r, wallLayer);
                else
                {
                    var o = hole.Value;
                    if (o.z > 0.05f) Box(g, p + rot * c + Vector3.up * o.z * 0.5f, new Vector3(t, o.z, s1 - s0), wallC, r, wallLayer);   // below the sill
                    if (hh > o.w + 0.2f) Box(g, p + rot * c + Vector3.up * (o.w + (hh - o.w) * 0.5f), new Vector3(t, hh - o.w, s1 - s0), wallC, r, wallLayer);   // above the lintel
                    Box(g, p + rot * c + Vector3.up * (o.w + 0.08f), new Vector3(t + 0.08f, 0.16f, s1 - s0 + 0.3f), OldTimber, r, SurfaceLibrary.Wood, false);   // timber lintel
                    if (o.z > 0.05f && Random.value < 0.6f)   // a shutter hanging off one hinge
                        Box(g, p + rot * (c + Vector3.Cross(Vector3.up, dir) * 0.35f) + Vector3.up * (o.z + 0.5f), new Vector3(0.05f, 0.9f, o.y * 0.5f), Shutter, r * Quaternion.Euler(Random.Range(-10f, 25f), Random.Range(40f, 80f), 0f), SurfaceLibrary.Wood, false);
                }
            }
        }
        float hw = w / 2f, hd = d / 2f;
        Wall(new Vector3(-hw, 0f, -hd), new Vector3(hw, 0f, -hd), new List<Vector4> { new Vector4(w * 0.5f, 1.1f, 0f, 2.1f), new Vector4(w * 0.2f, 0.9f, 1.0f, 2.0f), new Vector4(w * 0.8f, 0.9f, 1.0f, 2.0f) }, decay);
        Wall(new Vector3(hw, 0f, hd), new Vector3(-hw, 0f, hd), new List<Vector4> { new Vector4(w * 0.35f, 0.9f, 1.0f, 2.0f) }, decay);
        Wall(new Vector3(-hw, 0f, hd), new Vector3(-hw, 0f, -hd), new List<Vector4> { new Vector4(d * 0.5f, 0.8f, 1.1f, 2.0f) }, decay * 0.6f);
        if (decay < 0.75f) Wall(new Vector3(hw, 0f, -hd), new Vector3(hw, 0f, hd), new List<Vector4>(), decay * 0.6f);
        // corner stones
        foreach (var cx in new[] { -hw, hw })
            foreach (var cz in new[] { -hd, hd })
                for (float y = 0.3f; y < h * (1f - decay * 0.4f); y += 0.6f)
                    Box(g, p + rot * new Vector3(cx, y, cz), new Vector3(t + 0.1f, 0.28f, (y * 3.3f) % 1f > 0.5f ? 0.7f : 0.45f) , Quoin, rot * Quaternion.Euler(0f, ((int)(y / 0.6f)) % 2 == 0 ? 0f : 90f, 0f), SurfaceLibrary.Stone, false);
        // gables, chimney
        float roofH = d * 0.42f;
        for (int k = 0; k < 4; k++)
        {
            float f = (k + 0.5f) / 4f;
            float gw = d * (1f - f); if (decay > 0.6f && k > 1) break;
            Box(g, p + rot * new Vector3(-hw, h + roofH * f - roofH / 8f, 0f), new Vector3(t, roofH / 4f, gw), wallC, rot, wallLayer);
        }
        Box(g, p + rot * new Vector3(-hw - 0.2f, (h + roofH + 1.2f) * 0.5f, d * 0.12f), new Vector3(1.1f, h + roofH + 1.2f, 1.0f), Color.Lerp(DarkStone, Stone, 0.3f), rot, wallLayer);
        // roof: two pitched slabs; the decayed ones have fallen in, leaving bare rafters
        float slope = Mathf.Atan2(roofH, hd) * Mathf.Rad2Deg, slab = Mathf.Sqrt(roofH * roofH + hd * hd) + 0.5f;
        for (int side = -1; side <= 1; side += 2)
        {
            Quaternion rr = rot * Quaternion.Euler(-side * slope, 0f, 0f);
            Vector3 c = new Vector3(0f, h + roofH * 0.5f, side * -hd * 0.5f);
            bool whole = Random.value > decay;
            if (whole) Box(g, p + rot * c, new Vector3(w + 0.6f, 0.22f, slab), RoofTiles, rr, SurfaceLibrary.RoofTile);
            else
            {
                float keep = Random.Range(0.1f, 0.45f);
                if (keep > 0.2f) Box(g, p + rot * (c + new Vector3(-w * (1f - keep) * 0.5f, 0f, 0f)), new Vector3(w * keep, 0.22f, slab), RoofTiles, rr, SurfaceLibrary.RoofTile);
                for (float x = -hw + 0.5f; x < hw; x += 1.2f)
                    if (Random.value > decay * 0.5f) Box(g, p + rot * (c + new Vector3(x, 0.05f, 0f)), new Vector3(0.14f, 0.16f, slab), new Color(0.2f, 0.16f, 0.12f), rr, SurfaceLibrary.Wood, false);
            }
        }
        if (decay > 0.3f) Box(g, p + rot * new Vector3(0f, h + roofH - 0.1f, 0f), new Vector3(w, 0.22f, 0.22f), new Color(0.2f, 0.16f, 0.12f), rot, SurfaceLibrary.Wood, false);   // ridge beam
        // fallen tiles and stones inside, weeds in the doorway
        for (int k = 0; k < 10; k++)
            BlobAt(g, p + rot * new Vector3(Random.Range(-hw, hw), 0.1f, Random.Range(-hd, hd)), new Vector3(Random.Range(0.4f, 1.1f), Random.Range(0.2f, 0.5f), Random.Range(0.4f, 1.1f)), k % 3 == 0 ? RoofTiles : Stone, k % 3 == 0 ? SurfaceLibrary.RoofTile : SurfaceLibrary.Stone, false);
        var weeds = new Cards(); weeds.Crown(p + rot * new Vector3(Random.Range(-hw, hw), 0.6f, -hd - 0.6f), 1.1f, 6, 0.5f); weeds.Build(g, seed);
    }

    // ------------------------------------------------------------------ the Old Outpost
    static void BuildOutpost()
    {
        var g = Group("OldOutpost");
        Vector3 c = Outpost;
        const float S = 44f, H = 10f, T = 2.4f;
        Color st = new Color(0.66f, 0.63f, 0.57f);
        // curtain walls with a gate gap on the south side and a breach on the east
        void Curtain(Vector3 a, Vector3 b, float gapAt = -1f, float gapW = 0f)
        {
            Vector3 dir = (b - a); float len = dir.magnitude; dir /= len;
            Quaternion r = Quaternion.LookRotation(dir);
            float x = 0f;
            while (x < len)
            {
                float segLen = Mathf.Min(6f, len - x);
                float mid = x + segLen * 0.5f;
                bool gap = gapAt >= 0f && Mathf.Abs(mid - gapAt) < gapW * 0.5f;
                if (!gap)
                {
                    float hh = H * Random.Range(0.75f, 1f);
                    Vector3 p = a + dir * mid; p.y = c.y;
                    Box(g, p + Vector3.up * hh * 0.5f, new Vector3(T, hh, segLen), Color.Lerp(st, DarkStone, Random.value * 0.3f), r, SurfaceLibrary.Rock);
                    if (Random.value < 0.7f) Box(g, p + Vector3.up * (hh + 0.7f), new Vector3(T, 1.4f, segLen * 0.45f), st, r, SurfaceLibrary.Rock);   // merlon
                }
                x += segLen;
            }
        }
        Vector3 sw = c + new Vector3(-S / 2f, 0f, -S / 2f), se = c + new Vector3(S / 2f, 0f, -S / 2f), ne = c + new Vector3(S / 2f, 0f, S / 2f), nw = c + new Vector3(-S / 2f, 0f, S / 2f);
        Curtain(sw, se, S / 2f, 8f);   // south: gate
        Curtain(se, ne, S * 0.6f, 7f); // east: a breach
        Curtain(ne, nw);
        Curtain(nw, sw);
        foreach (var corner in new[] { sw, se, ne, nw })
        {
            float th = Random.Range(13f, 16f);
            Box(g, corner + Vector3.up * th * 0.5f, new Vector3(5f, th, 5f), st, null, SurfaceLibrary.Rock);
        }
        // the supply tower: timber and stone, 30 m, with a lookout platform and the signal brazier
        Vector3 tw = c + new Vector3(8f, 0f, 6f);
        Box(g, tw + Vector3.up * 6f, new Vector3(7f, 12f, 7f), st, null, SurfaceLibrary.Rock);
        for (int i = 0; i < 4; i++)
        {
            Vector3 o = new Vector3(i < 2 ? -2.6f : 2.6f, 0f, i % 2 == 0 ? -2.6f : 2.6f);
            Box(g, tw + o + Vector3.up * 21f, new Vector3(0.6f, 18f, 0.6f), Timber, null, SurfaceLibrary.Wood);
        }
        Box(g, tw + Vector3.up * 30.2f, new Vector3(8f, 0.4f, 8f), Timber, null, SurfaceLibrary.Wood);
        Box(g, tw + new Vector3(0f, 31f, 3.9f), new Vector3(8f, 1.2f, 0.2f), OldTimber, null, SurfaceLibrary.Wood);
        Box(g, tw + new Vector3(0f, 31f, -3.9f), new Vector3(8f, 1.2f, 0.2f), OldTimber, null, SurfaceLibrary.Wood);
        Box(g, tw + new Vector3(3.9f, 31f, 0f), new Vector3(0.2f, 1.2f, 8f), OldTimber, null, SurfaceLibrary.Wood);
        Cyl(g, tw + Vector3.up * 30.4f, tw + Vector3.up * 31.4f, 0.9f, 1.1f, new Color(0.25f, 0.24f, 0.23f), 10, SurfaceLibrary.Metal, true);   // brazier
        SignalFire = tw + Vector3.up * 31.5f;
        // supplies inside the yard: gas and blades
        var st1 = new GameObject("OutpostResupply"); st1.transform.SetParent(g, false); st1.transform.position = c + new Vector3(-10f, 0f, -4f);
        st1.AddComponent<BoxCollider>(); st1.AddComponent<ResupplyStation>();
        var st2 = new GameObject("TowerResupply"); st2.transform.SetParent(g, false); st2.transform.position = tw + Vector3.up * 30.4f + new Vector3(-2.2f, 0f, -2.2f);
        st2.AddComponent<BoxCollider>(); st2.AddComponent<ResupplyStation>();
        // a collapsed lean-to and old barrels
        Box(g, c + new Vector3(-15f, 1.5f, 14f), new Vector3(10f, 0.3f, 5f), OldTimber, Quaternion.Euler(18f, 0f, 0f), SurfaceLibrary.Wood);
        for (int k = 0; k < 7; k++) Cyl(g, c + new Vector3(-18f + k * 1.3f, 0f, 17f), c + new Vector3(-18f + k * 1.3f, 1.1f, 17f), 0.42f, 0.42f, Timber, 10, SurfaceLibrary.Wood, true);
    }

    // ------------------------------------------------------------------ the Greenwake
    static void BuildGreenwake()
    {
        var g = Group("Greenwake");
        GiantTrees.Clear();
        var placed = new List<Vector2>();
        int tries = 0;
        while (placed.Count < 62 && tries < 4000)
        {
            tries++;
            float x = Random.Range(-520f, 520f), z = Random.Range(ForestStart + 10f, ForestEnd);
            var p2 = new Vector2(x, z);
            bool ok = true;
            foreach (var q in placed) if ((q - p2).sqrMagnitude < 38f * 38f) { ok = false; break; }
            if (!ok) continue;
            placed.Add(p2);
        }
        // the haven tree: the giant nearest the road's end
        Vector2 havenAt = new Vector2(10f, 1180f); int best = 0;
        for (int i = 0; i < placed.Count; i++) if ((placed[i] - havenAt).sqrMagnitude < (placed[best] - havenAt).sqrMagnitude) best = i;
        for (int i = 0; i < placed.Count; i++)
        {
            Vector3 p = Origin + new Vector3(placed[i].x, 0f, placed[i].y); p.y = Height(p) - 1.5f;
            GiantTree(g, p, i == best ? 95f : Random.Range(85f, 115f), i, i == best);
            GiantTrees.Add(p);
            if (i == best) BuildHaven(g, p);
        }
        // mud: dark wet hollows and puddles that hold the sky
        var puddle = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Puddle" };
        puddle.SetColor("_BaseColor", new Color(0.07f, 0.06f, 0.045f)); puddle.SetFloat("_Smoothness", 0.93f);
        var mudMat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "WetMud" };
        mudMat.SetColor("_BaseColor", new Color(0.16f, 0.12f, 0.08f)); mudMat.SetFloat("_Smoothness", 0.55f);
        for (int k = 0; k < 110; k++)
        {
            float x = Random.Range(-520f, 520f), z = Random.Range(ForestStart + 10f, ForestEnd + 20f);
            Vector3 p = Origin + new Vector3(x, 0f, z);
            float h0 = Height(p), slope = Mathf.Abs(Height(p + Vector3.right * 3f) - h0) + Mathf.Abs(Height(p + Vector3.forward * 3f) - h0);
            if (slope > 0.6f) continue;
            float rr = Random.Range(2.5f, 7f);
            for (int m = 0; m < 3; m++)
            {
                Vector3 q = p + new Vector3(Random.Range(-1f, 1f), 0f, Random.Range(-1f, 1f)) * rr * 0.6f;
                float qh = Height(q);
                Disc(g, q + Vector3.up * (0.035f + m * 0.002f), rr * Random.Range(0.8f, 1.25f), rr * Random.Range(0.5f, 0.9f), Random.Range(0f, 180f), mudMat);
                if (Random.value < 0.6f) Disc(g, q + Vector3.up * 0.05f, rr * Random.Range(0.35f, 0.6f), rr * Random.Range(0.25f, 0.45f), Random.Range(0f, 180f), puddle);
            }
        }
        // undergrowth and fallen logs
        for (int k = 0; k < 140; k++)
        {
            float x = Random.Range(-540f, 540f), z = Random.Range(ForestStart - 20f, ForestEnd + 40f);
            Vector3 p = Origin + new Vector3(x, 0f, z); p.y = Height(p);
            if (Random.value < 0.25f)
            {
                float len = Random.Range(10f, 24f); Vector3 dir = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward;
                Cyl(g, p + Vector3.up * 0.7f, p + Vector3.up * 0.9f + dir * len, 1.1f, 0.7f, Color.Lerp(Bark, Moss, 0.4f), 9, SurfaceLibrary.Wood, true);
            }
            else { var bush = new Cards(); float br = Random.Range(1.4f, 3f); bush.Crown(p + Vector3.up * br * 0.5f, br, 10, 0.6f); bush.Build(g, k); }
        }
        BuildForestFloor(g);
    }

    static void GiantTree(Transform g, Vector3 p, float h, int seed, bool haven = false)
    {
        // Ancient giants: trunks 10-17 m across at the foot (the haven tree a little slimmer, for its platform)
        float r = h * (haven ? 0.05f : Random.Range(0.058f, 0.075f));
        // flared roots
        for (int k = 0; k < 8; k++)
        {
            Vector3 dir = Quaternion.Euler(0f, k * 45f + Random.Range(-15f, 15f), 0f) * Vector3.forward;
            Cyl(g, p + dir * r * Random.Range(2.2f, 3.0f) - Vector3.up * 0.8f, p + dir * r * 0.4f + Vector3.up * r * 2.6f, r * 0.32f, r * 0.6f, Bark, 10, SurfaceLibrary.Rock, true);
        }
        // the trunk in three tapering lengths with a slight lean
        Vector3 lean = new Vector3(Random.Range(-0.03f, 0.03f), 1f, Random.Range(-0.03f, 0.03f)).normalized;
        Vector3 a = p, b = p + lean * h * 0.4f, c = b + (lean + new Vector3(Random.Range(-0.04f, 0.04f), 0f, Random.Range(-0.04f, 0.04f))).normalized * h * 0.35f, d = c + lean * h * 0.25f;
        Cyl(g, a, b, r, r * 0.82f, Bark, 24, SurfaceLibrary.Rock, true);
        Cyl(g, b, c, r * 0.82f, r * 0.6f, Bark, 22, SurfaceLibrary.Rock, true);
        Cyl(g, c, d, r * 0.6f, r * 0.25f, Bark, 18, SurfaceLibrary.Rock, true);
        // big limbs from 40% up, each ending in a crown of leaf clumps
        var cards = new Cards();
        int limbs = Random.Range(9, 14);
        for (int k = 0; k < limbs; k++)
        {
            float t = Random.Range(0.42f, 0.92f);
            Vector3 at = t < 0.75f ? Vector3.Lerp(b, c, (t - 0.4f) / 0.35f) : Vector3.Lerp(c, d, (t - 0.75f) / 0.25f);
            Vector3 dir = Quaternion.Euler(0f, k * (360f / limbs) + Random.Range(-20f, 20f), 0f) * Vector3.forward;
            float len = h * Random.Range(0.16f, 0.26f) * (1.2f - t * 0.6f);
            Vector3 end = at + (dir + Vector3.up * Random.Range(0.25f, 0.6f)).normalized * len;
            float lr = r * Random.Range(0.18f, 0.28f);
            Cyl(g, at, end, lr, lr * 0.45f, Bark, 10, SurfaceLibrary.Rock, true);
            int clumps = Random.Range(2, 4);
            for (int m = 0; m < clumps; m++)
            {
                float cr = h * Random.Range(0.085f, 0.125f);
                Vector3 cc = end + new Vector3(Random.Range(-1f, 1f), Random.Range(-0.3f, 0.6f), Random.Range(-1f, 1f)) * cr;
                BlobAt(g, cc, new Vector3(cr, cr * 0.5f, cr) * 0.22f, new Color(0.2f, 0.29f, 0.14f), SurfaceLibrary.Grass, false);   // dark core (small: it must not show as a ball)
                cards.Crown(cc, cr, 26, 0.55f);
            }
        }
        float topR = h * 0.14f;
        BlobAt(g, d, new Vector3(topR, topR * 0.7f, topR) * 0.34f, new Color(0.17f, 0.25f, 0.12f), SurfaceLibrary.Grass, false);
        cards.Crown(d, topR, 34, 0.7f);
        cards.Build(g, seed);
    }

    /// <summary>A flat irregular disc lying on the ground (mud, a puddle), following the slope.</summary>
    static void Disc(Transform g, Vector3 c, float rx, float rz, float yaw, Material m)
    {
        const int seg = 20;
        var v = new Vector3[seg + 1]; var t = new int[seg * 3];
        Quaternion q = Quaternion.Euler(0f, yaw, 0f);
        v[0] = Vector3.zero;
        for (int i = 0; i < seg; i++)
        {
            float a = i / (float)seg * Mathf.PI * 2f, wob = 1f + 0.18f * Mathf.Sin(a * 3f + rx) + 0.1f * Mathf.Sin(a * 7f + rz);
            Vector3 o = q * new Vector3(Mathf.Cos(a) * rx * wob, 0f, Mathf.Sin(a) * rz * wob);
            o.y = Height(c + o) - Height(c);
            v[i + 1] = o;
            t[i * 3] = 0; t[i * 3 + 1] = 1 + (i + 1) % seg; t[i * 3 + 2] = 1 + i;
        }
        var mesh = new Mesh { name = "Disc" }; mesh.vertices = v; mesh.triangles = t; mesh.RecalculateNormals(); mesh.RecalculateBounds();
        var go = new GameObject("Mud"); go.transform.SetParent(g, false); go.transform.position = c;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    static void BuildHaven(Transform g, Vector3 treeBase)
    {
        // A Hookwarden camp round the trunk 58 m up: a plank ring, a rail, a tent, stores and a resupply.
        float y = 58f; Vector3 c = treeBase + Vector3.up * y;
        Haven = c;
        float rIn = 4.6f, rOut = 11f;
        for (int k = 0; k < 18; k++)
        {
            float a = k * 20f;
            Quaternion q = Quaternion.Euler(0f, a, 0f);
            Box(g, c + q * new Vector3(0f, 0f, (rIn + rOut) * 0.5f), new Vector3(3.4f, 0.35f, rOut - rIn), Timber, q, SurfaceLibrary.Wood);
            Box(g, c + q * new Vector3(0f, 0.6f, rOut - 0.1f), new Vector3(3.4f, 0.12f, 0.12f), OldTimber, q, SurfaceLibrary.Wood, false);
            Box(g, c + q * new Vector3(1.7f, 0.55f, rOut - 0.1f), new Vector3(0.12f, 1.1f, 0.12f), OldTimber, q, SurfaceLibrary.Wood, false);
            if (k % 3 == 0) Cyl(g, c + q * new Vector3(0f, 0f, rOut - 1f), c + q * new Vector3(0f, 0f, rIn) - Vector3.up * 5f, 0.18f, 0.18f, OldTimber, 6, SurfaceLibrary.Wood, false);   // braces
        }
        // tent
        Box(g, c + new Vector3(-7f, 1.3f, 2f), new Vector3(0.1f, 2.6f, 3.2f), new Color(0.6f, 0.55f, 0.45f), Quaternion.Euler(0f, 0f, 35f), SurfaceLibrary.Plain, false);
        Box(g, c + new Vector3(-8.4f, 1.3f, 2f), new Vector3(0.1f, 2.6f, 3.2f), new Color(0.6f, 0.55f, 0.45f), Quaternion.Euler(0f, 0f, -35f), SurfaceLibrary.Plain, false);
        // banner
        Box(g, c + new Vector3(8f, 3.5f, 0f), new Vector3(0.12f, 7f, 0.12f), OldTimber, null, SurfaceLibrary.Wood, false);
        Box(g, c + new Vector3(8f, 6f, 0.9f), new Vector3(0.05f, 1.4f, 1.8f), Cloth, null, SurfaceLibrary.Plain, false);
        var st = new GameObject("HavenResupply"); st.transform.SetParent(g, false); st.transform.position = c + new Vector3(6.5f, 0.2f, -5f);
        st.AddComponent<BoxCollider>(); st.AddComponent<ResupplyStation>();
    }
}
