using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The Salt Coast: where the land beyond the wall meets the open sea. A long curving beach of pale sand under
/// grassy downs, two rocky headlands with sheer cliffs (a lighthouse on the northern one), a fishing village with a
/// timber pier and boats, sea stacks standing out in the surf (good hook anchors), a wreck on the rocks, and the sea
/// itself: Gerstner swell, reflections, foam on the shore, dolphins and a whale out in the bay, gulls overhead.
/// Built at run time far from everything else, centred on <see cref="Origin"/>; local +x is out to sea.
/// </summary>
public static class SaltCoast
{
    public static readonly Vector3 Origin = new Vector3(20000f, 0f, 0f);
    public const float SeaLevel = 0f;
    public static bool Built { get; private set; }
    public static Transform Root { get; private set; }
    public static Vector3 Arrival { get; private set; }       // where you ride in, on the downs above the village
    public static Vector3 Lighthouse { get; private set; }    // foot of the tower
    public static Vector3 Beacon { get; private set; }        // the brazier on the gallery
    public static Vector3 Dock { get; private set; }          // the village end of the pier
    public static readonly List<Vector3> StackTops = new List<Vector3>();
    public static readonly List<Vector3> Rooftops = new List<Vector3>();
    public static Material OceanMaterial { get; private set; }
    static readonly Dictionary<Color, Material> mats = new Dictionary<Color, Material>();

    static readonly Color Sand = new Color(0.78f, 0.71f, 0.56f), WetSand = new Color(0.55f, 0.48f, 0.37f), Cliff = new Color(0.55f, 0.53f, 0.49f);
    static readonly Color Whitewash = new Color(0.88f, 0.86f, 0.8f), Tar = new Color(0.16f, 0.13f, 0.11f), Drift = new Color(0.52f, 0.46f, 0.38f);
    static readonly Color Thatch = new Color(0.56f, 0.48f, 0.3f), Slate = new Color(0.3f, 0.32f, 0.35f), Plank = new Color(0.42f, 0.33f, 0.24f), Red = new Color(0.6f, 0.13f, 0.1f);

    // ------------------------------------------------------------------ shape of the land

    static float Fbm(float x, float z, int oct)
    {
        float s = 0f, a = 1f, f = 1f, n = 0f;
        for (int i = 0; i < oct; i++) { s += a * (Mathf.PerlinNoise(x * f + 31.7f * i, z * f + 17.3f * i) * 2f - 1f); n += a; a *= 0.5f; f *= 2.03f; }
        return s / n;
    }

    /// <summary>Where the beach meets the water (local x for a given local z).</summary>
    public static float ShoreX(float z) => 60f * Mathf.Sin(z / 170f) + 25f * Mathf.Sin(z / 61f + 1f) + HeadlandOut(z);

    static float Headland(float z) => Mathf.Exp(-Mathf.Pow((z - 330f) / 110f, 2f)) + 0.8f * Mathf.Exp(-Mathf.Pow((z + 430f) / 90f, 2f));
    static float HeadlandOut(float z) => 90f * Headland(z);   // the headlands push out into the sea

    public static float Height(Vector3 world) => LocalHeight(world.x - Origin.x, world.z - Origin.z);

    static float LocalHeight(float x, float z)
    {
        float d = x - ShoreX(z);   // + out to sea
        float h;
        if (d >= 0f)
        {
            // the sea bed: gently shelving, then dropping away; rippled sand
            h = -d * 0.07f - d * d * 0.00008f + 0.15f * Fbm(x / 25f, z / 25f, 2) * Mathf.Clamp01(d / 30f);
            h = Mathf.Max(h, -30f);
        }
        else
        {
            float l = -d;
            // beach (flat, rising gently), then dunes and grassy downs rolling inland
            h = l < 40f ? l * 0.055f : 2.2f + (l - 40f) * 0.07f + 5f * Fbm(x / 140f, z / 140f, 3) * Mathf.Clamp01((l - 40f) / 60f);
            // mountains far inland close the area
            if (x < -560f) { float m = -560f - x; h += m * 0.3f * (0.7f + 0.6f * Mathf.PerlinNoise(z / 140f, 3.1f)) + 22f * Mathf.Abs(Fbm(x / 90f, z / 90f, 4)) * Mathf.Clamp01(m / 60f); }
        }
        // the headlands: a plateau of rock 32 m up, cliff faces dropping straight into the sea
        float hk = Headland(z);
        if (hk > 0.02f)
        {
            float top = 32f + 4f * Fbm(x / 60f, z / 60f, 2);
            float edge = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((8f - d) / 14f));   // cliff edge just seaward of the shore line
            float inland = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((d + 200f) / 80f));   // the headland is a promontory, not a ridge running inland
            float plateau = top * edge * Mathf.Clamp01(hk * 1.6f) * inland;
            h = Mathf.Max(h, plateau - 2f * Mathf.Clamp01((d - 6f) / 4f));
        }
        // edges of the world
        if (Mathf.Abs(z) > 700f && d < 20f) { float m = Mathf.Abs(z) - 700f; h += m * 0.3f * (0.7f + 0.6f * Mathf.PerlinNoise(x / 120f, 7.7f)) + 18f * Mathf.Abs(Fbm(x / 80f, z / 80f, 4)) * Mathf.Clamp01(m / 50f); }
        return h;
    }

    static Vector3 W(float x, float z) { var p = Origin + new Vector3(x, 0f, z); p.y = Height(p); return p; }

    static Material Mat(Color c, int layer) { var key = new Color(c.r, c.g, c.b, layer / 100f); if (!mats.TryGetValue(key, out var m)) { m = SurfaceLibrary.Make(c, layer); mats[key] = m; } return m; }

    static GameObject Box(Transform parent, Vector3 pos, Vector3 size, Color c, Quaternion? rot = null, int layer = SurfaceLibrary.Stone, bool collide = true)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.transform.SetParent(parent, false); go.transform.position = pos; go.transform.rotation = rot ?? Quaternion.identity; go.transform.localScale = size;
        go.GetComponent<Renderer>().sharedMaterial = Mat(c, layer);
        if (!collide) Object.Destroy(go.GetComponent<Collider>());
        go.isStatic = true;
        return go;
    }

    static GameObject Cyl(Transform parent, Vector3 a, Vector3 b, float r0, float r1, Color c, int sides, int layer, bool collide)
    {
        var go = new GameObject("Cyl"); go.transform.SetParent(parent, false);
        Vector3 dir = b - a; float len = dir.magnitude;
        go.transform.position = a; go.transform.rotation = Quaternion.FromToRotation(Vector3.up, dir.normalized);
        var mesh = Tube(sides, r0, r1, len);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = Mat(c, layer);
        if (collide) go.AddComponent<MeshCollider>().sharedMesh = mesh;
        go.isStatic = true;
        return go;
    }

    static Mesh Tube(int sides, float r0, float r1, float len)
    {
        var v = new List<Vector3>(); var t = new List<int>();
        for (int k = 0; k <= sides; k++) { float a = k / (float)sides * Mathf.PI * 2f; v.Add(new Vector3(Mathf.Cos(a) * r0, 0f, Mathf.Sin(a) * r0)); v.Add(new Vector3(Mathf.Cos(a) * r1, len, Mathf.Sin(a) * r1)); }
        for (int k = 0; k < sides; k++) { int i = k * 2; t.AddRange(new[] { i, i + 1, i + 3, i, i + 3, i + 2 }); }
        int top = v.Count; v.Add(new Vector3(0f, len, 0f));
        for (int k = 0; k < sides; k++) t.AddRange(new[] { top, k * 2 + 3, k * 2 + 1 });
        var m = new Mesh { name = "Tube" }; m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds();
        return m;
    }

    /// <summary>A craggy rock pillar or boulder: a noisy tapering column, solid.</summary>
    static GameObject Crag(Transform parent, Vector3 foot, float radius, float height, int seed, Color c)
    {
        int sides = 14, rings = 10;
        var v = new List<Vector3>(); var t = new List<int>();
        for (int ri = 0; ri <= rings; ri++)
        {
            float k = ri / (float)rings, r = radius * Mathf.Lerp(1f, 0.55f, k) * (ri == rings ? 0.75f : 1f);
            for (int s = 0; s <= sides; s++)
            {
                float a = s / (float)sides * Mathf.PI * 2f;
                float n = 1f + 0.36f * (Mathf.PerlinNoise(seed + Mathf.Cos(a) * 1.6f + 7f, k * 5f + Mathf.Sin(a) * 1.6f) - 0.5f) * 2f
                             + 0.12f * (Mathf.PerlinNoise(seed * 0.3f + Mathf.Cos(a) * 4f, k * 11f + Mathf.Sin(a) * 4f) - 0.5f) * 2f;   // ledges and cracks
                v.Add(new Vector3(Mathf.Cos(a) * r * n, k * height, Mathf.Sin(a) * r * n));
            }
        }
        for (int ri = 0; ri < rings; ri++) for (int s = 0; s < sides; s++) { int i = ri * (sides + 1) + s, j = i + sides + 1; t.AddRange(new[] { i, j, j + 1, i, j + 1, i + 1 }); }
        int top = v.Count; v.Add(new Vector3(0f, height * 1.01f, 0f));
        for (int s = 0; s < sides; s++) t.AddRange(new[] { top, rings * (sides + 1) + s + 1, rings * (sides + 1) + s });
        var m = new Mesh { name = "Crag" }; m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds();
        var go = new GameObject("Crag"); go.transform.SetParent(parent, false); go.transform.position = foot;
        go.transform.rotation = Quaternion.Euler(0f, seed * 37f, 0f);
        go.AddComponent<MeshFilter>().sharedMesh = m;
        var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = Mat(c, SurfaceLibrary.Stone);
        go.AddComponent<MeshCollider>().sharedMesh = m;
        go.isStatic = true;
        return go;
    }

    // ------------------------------------------------------------------ build

    public static void Build()
    {
        if (Built) return;
        SurfaceLibrary.Init();
        Root = new GameObject("SaltCoast").transform;
        Random.State saved = Random.state; Random.InitState(4242);
        StackTops.Clear(); Rooftops.Clear();
        BuildGround();
        BuildBoundary();
        BuildOcean();
        BuildHeadlandsAndRocks();
        BuildLighthouse();
        BuildVillage();
        BuildWreck();
        Root.gameObject.AddComponent<SeaLife>();
        var gf = Root.gameObject.AddComponent<GrassField>();
        gf.HeightAt = Height; gf.DensityAt = GrassDensity;
        Arrival = W(-260f, -40f) + Vector3.up * 0.4f;
        Random.state = saved;
        Physics.SyncTransforms();
        Built = true;
        Debug.Log($"[SaltCoast] built: lighthouse {Lighthouse - Origin}, dock {Dock - Origin}, {StackTops.Count} sea stacks");
    }

    public static void Destroy()
    {
        if (Root != null) Object.Destroy(Root.gameObject);
        Built = false; StackTops.Clear(); Rooftops.Clear();
    }

    /// <summary>Grass on the downs, none on the sand, the rock or in the sea.</summary>
    public static float GrassDensity(Vector3 world)
    {
        float x = world.x - Origin.x, z = world.z - Origin.z, d = x - ShoreX(z);
        if (d > -45f) return 0f;
        float h = LocalHeight(x, z);
        float hx = LocalHeight(x + 1f, z) - h, hz = LocalHeight(x, z + 1f) - h;
        if (hx * hx + hz * hz > 0.5f) return 0f;
        return Mathf.Clamp01((-d - 45f) / 25f) * (0.65f + 0.35f * Mathf.PerlinNoise(x / 30f, z / 30f));
    }

    static void BuildGround()
    {
        var ts = Shader.Find("TitanGame/Terrain");
        var mat = new Material(ts != null ? ts : SurfaceLibrary.Shader) { name = "CoastGround" };
        if (mat.HasProperty("_RockTint")) mat.SetColor("_RockTint", Cliff);
        if (mat.HasProperty("_GrassTint")) mat.SetColor("_GrassTint", new Color(0.38f, 0.46f, 0.26f));
        if (mat.HasProperty("_DirtTint")) mat.SetColor("_DirtTint", Sand);
        if (mat.HasProperty("_ForestTint")) mat.SetColor("_ForestTint", WetSand);
        const float x0 = -1000f, z0 = -1000f, size = 2000f, step = 5f; const int chunks = 10;
        int per = Mathf.RoundToInt(size / chunks / step);
        var g = new GameObject("Ground").transform; g.SetParent(Root, false);
        for (int cx = 0; cx < chunks; cx++)
            for (int cz = 0; cz < chunks; cz++)
            {
                int n = per + 1;
                var v = new Vector3[n * n]; var col = new Color[n * n]; var uv = new Vector2[n * n];
                float bx = x0 + cx * per * step, bz = z0 + cz * per * step;
                for (int i = 0; i < n; i++)
                    for (int j = 0; j < n; j++)
                    {
                        float x = bx + i * step, z = bz + j * step, h = LocalHeight(x, z);
                        v[i * n + j] = new Vector3(x, h, z);
                        float hx = LocalHeight(x + 1f, z) - h, hz = LocalHeight(x, z + 1f) - h;
                        float slope = Mathf.Atan(Mathf.Sqrt(hx * hx + hz * hz)) * Mathf.Rad2Deg;
                        float d = x - ShoreX(z);
                        float rock = Mathf.Clamp01((slope - 26f) / 12f) + Mathf.Clamp01((h - 26f) / 6f) * 0.7f;
                        float sand = Mathf.Clamp01((d + 48f) / 14f);                       // the beach and the sea bed
                        float wet = Mathf.Clamp01(1f - Mathf.Abs(d + 3f) / 9f) + Mathf.Clamp01(d / 6f);   // dark wet sand at the waterline, and below it
                        rock = Mathf.Clamp01(rock); sand *= 1f - rock; wet = Mathf.Min(wet, sand) * 0.8f; sand -= wet;
                        float grass = Mathf.Max(0f, 1f - rock - sand - wet);
                        col[i * n + j] = new Color(grass, sand, rock, wet);
                        uv[i * n + j] = new Vector2(Mathf.PerlinNoise(x / 40f, z / 40f), 0.35f);
                    }
                var tris = new int[per * per * 6]; int t = 0;
                for (int i = 0; i < per; i++) for (int j = 0; j < per; j++)
                    { int a = i * n + j, b = (i + 1) * n + j, c = (i + 1) * n + j + 1, d2 = i * n + j + 1; tris[t++] = a; tris[t++] = d2; tris[t++] = c; tris[t++] = a; tris[t++] = c; tris[t++] = b; }
                var mesh = new Mesh { name = $"CoastGround_{cx}_{cz}" };
                mesh.vertices = v; mesh.colors = col; mesh.uv2 = uv; mesh.triangles = tris; mesh.RecalculateNormals(); mesh.RecalculateBounds();
                var go = new GameObject(mesh.name); go.transform.SetParent(g, false); go.transform.position = Origin;
                go.AddComponent<MeshFilter>().sharedMesh = mesh; go.AddComponent<MeshRenderer>().sharedMaterial = mat; go.AddComponent<MeshCollider>().sharedMesh = mesh;
                go.isStatic = true;
            }
    }

    static void BuildBoundary()
    {
        var g = new GameObject("Edges").transform; g.SetParent(Root, false);
        void Wall(Vector3 c, Vector3 s) { var go = new GameObject("Edge"); go.transform.SetParent(g, false); go.transform.position = Origin + c; go.AddComponent<BoxCollider>().size = s; }
        Wall(new Vector3(0f, 100f, 800f), new Vector3(2000f, 400f, 10f));
        Wall(new Vector3(0f, 100f, -800f), new Vector3(2000f, 400f, 10f));
        Wall(new Vector3(-760f, 100f, 0f), new Vector3(10f, 400f, 2000f));
        Wall(new Vector3(700f, 100f, 0f), new Vector3(10f, 400f, 2000f));
    }

    // ------------------------------------------------------------------ the sea

    static void BuildOcean()
    {
        var sh = Shader.Find("TitanGame/Ocean");
        Material m;
        if (sh != null)
        {
            m = new Material(sh) { name = "Ocean" };
            var nt = Resources.Load<Texture2D>("Nature/OceanNormal"); if (nt != null) m.SetTexture("_NormalTex", nt);
            var ft = Resources.Load<Texture2D>("Nature/Foam"); if (ft != null) m.SetTexture("_FoamTex", ft);
            var rp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
            m.SetFloat("_UseDepth", rp != null && rp.supportsCameraDepthTexture ? 1f : 0f);
        }
        else
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "OceanFallback" };
            m.SetColor("_BaseColor", new Color(0.05f, 0.25f, 0.33f, 0.9f)); m.SetFloat("_Smoothness", 0.95f);
        }
        OceanMaterial = m;
        var go = new GameObject("Ocean"); go.transform.SetParent(Root, false);
        go.AddComponent<OceanSurface>().material = m;
    }

    static void BuildHeadlandsAndRocks()
    {
        var g = new GameObject("Rocks").transform; g.SetParent(Root, false);
        // sea stacks out in the bay: tall, solid, good anchors for the hooks
        float[] stackZ = { -260f, -140f, 40f, 170f, 260f, 420f };
        for (int i = 0; i < stackZ.Length; i++)
        {
            float z = stackZ[i] + Random.Range(-25f, 25f), d = Random.Range(110f, 260f);
            Vector3 foot = Origin + new Vector3(ShoreX(z) + d, 0f, z); foot.y = Height(foot) - 1f;
            float h = Random.Range(28f, 46f) - foot.y, r = Random.Range(7f, 12f);
            Crag(g, foot, r, h, i * 13 + 5, Color.Lerp(new Color(0.46f, 0.46f, 0.45f), new Color(0.32f, 0.33f, 0.32f), Random.value * 0.6f));
            StackTops.Add(foot + Vector3.up * h);
            // a fringe of boulders at its foot, in the surf
            for (int k = 0; k < 5; k++)
            {
                Vector3 b = foot + Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * (r * Random.Range(1.1f, 1.8f));
                b.y = Height(b) - 0.5f;
                Crag(g, b, Random.Range(1.5f, 3.5f), Random.Range(1.5f, 4f) - b.y * 0.2f, i * 31 + k, Cliff);
            }
        }
        // boulders tumbled at the foot of each headland's cliffs
        foreach (float hz in new[] { 330f, -430f })
            for (int k = 0; k < 28; k++)
            {
                float z = hz + Random.Range(-120f, 120f);
                if (Headland(z) < 0.3f) continue;
                Vector3 b = Origin + new Vector3(ShoreX(z) + Random.Range(6f, 26f), 0f, z); b.y = Height(b) - 0.6f;
                Crag(g, b, Random.Range(2f, 5f), Random.Range(2f, 7f), k * 7 + (int)hz, Color.Lerp(Cliff, new Color(0.3f, 0.32f, 0.28f), Random.value));
            }
        // driftwood and seaweed-dark rocks along the beach
        for (int k = 0; k < 60; k++)
        {
            float z = Random.Range(-650f, 650f);
            if (Headland(z) > 0.25f) continue;
            float d = Random.Range(-30f, -6f);
            Vector3 p = Origin + new Vector3(ShoreX(z) + d, 0f, z); p.y = Height(p) + 0.15f;
            if (Random.value < 0.55f)
            {
                Vector3 dir = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward;
                float len = Random.Range(2f, 6f);
                Vector3 e = p + dir * len; e.y = Height(e) + 0.12f;
                Cyl(g, p, e, Random.Range(0.12f, 0.3f), 0.08f, Drift, 7, SurfaceLibrary.Wood, false);
            }
            else Crag(g, p - Vector3.up * 0.4f, Random.Range(0.5f, 1.4f), Random.Range(0.5f, 1.4f), k, new Color(0.25f, 0.26f, 0.22f));
        }
    }

    // ------------------------------------------------------------------ the lighthouse

    static void BuildLighthouse()
    {
        var g = new GameObject("Lighthouse").transform; g.SetParent(Root, false);
        float z = 335f;
        Vector3 foot = Origin + new Vector3(ShoreX(z) - 12f, 0f, z); foot.y = Height(foot);
        Lighthouse = foot;
        float h = 30f;
        // the tower: whitewashed, tapering, with a red band
        Cyl(g, foot - Vector3.up * 2f, foot + Vector3.up * h * 0.45f, 4.2f, 3.6f, Whitewash, 24, SurfaceLibrary.Plaster, true);
        Cyl(g, foot + Vector3.up * h * 0.45f, foot + Vector3.up * h * 0.6f, 3.6f, 3.45f, Red, 24, SurfaceLibrary.Plaster, true);
        Cyl(g, foot + Vector3.up * h * 0.6f, foot + Vector3.up * h, 3.45f, 3f, Whitewash, 24, SurfaceLibrary.Plaster, true);
        // gallery and rail
        Cyl(g, foot + Vector3.up * h, foot + Vector3.up * (h + 0.5f), 4.6f, 4.6f, Slate, 24, SurfaceLibrary.Stone, true);
        for (int k = 0; k < 20; k++)
        {
            Quaternion q = Quaternion.Euler(0f, k * 18f, 0f);
            Box(g, foot + Vector3.up * (h + 1.1f) + q * Vector3.forward * 4.4f, new Vector3(0.08f, 1.2f, 0.08f), Tar, q, SurfaceLibrary.Metal, false);
        }
        Cyl(g, foot + Vector3.up * (h + 1.6f), foot + Vector3.up * (h + 1.75f), 4.45f, 4.45f, Tar, 24, SurfaceLibrary.Metal, false);
        // lantern room: glass (glowing at dusk) under a domed cap
        var glass = Cyl(g, foot + Vector3.up * (h + 0.5f), foot + Vector3.up * (h + 4f), 2.4f, 2.4f, new Color(1f, 0.92f, 0.7f), 16, SurfaceLibrary.Plain, true);
        var gm = new Material(Shader.Find("Universal Render Pipeline/Unlit")); gm.SetColor("_BaseColor", new Color(1f, 0.86f, 0.55f));
        glass.GetComponent<MeshRenderer>().sharedMaterial = gm;
        Cyl(g, foot + Vector3.up * (h + 4f), foot + Vector3.up * (h + 6.2f), 2.8f, 0.3f, Tar, 16, SurfaceLibrary.Metal, true);
        // the beacon brazier on the gallery, facing the sea
        Beacon = foot + Vector3.up * (h + 0.55f) + Vector3.right * 3.6f;
        Cyl(g, Beacon, Beacon + Vector3.up * 0.9f, 0.5f, 0.8f, Tar, 10, SurfaceLibrary.Metal, false);
        // a beam that sweeps the sea
        var beam = new GameObject("Beam"); beam.transform.SetParent(g, false); beam.transform.position = foot + Vector3.up * (h + 2.2f);
        var lt = beam.AddComponent<Light>(); lt.type = LightType.Spot; lt.range = 260f; lt.spotAngle = 14f; lt.intensity = 0f; lt.color = new Color(1f, 0.86f, 0.6f); lt.shadows = LightShadows.None;
        beam.AddComponent<LighthouseBeam>();
        // keeper's cottage
        Vector3 c = foot + new Vector3(-16f, 0f, -8f); c.y = Height(c);
        Cottage(g, c, Quaternion.Euler(0f, 90f, 0f), 7f, 5.5f, Slate);
        // a path of flat stones up from the beach
        for (int k = 0; k < 18; k++)
        {
            float t = k / 17f;
            Vector3 p = Vector3.Lerp(foot + new Vector3(-30f, 0f, -20f), Origin + new Vector3(ShoreX(230f) - 40f, 0f, 230f), t); p.y = Height(p) + 0.05f;
            Box(g, p, new Vector3(1.6f, 0.2f, 1.2f), new Color(0.6f, 0.58f, 0.53f), Quaternion.Euler(0f, Random.Range(0f, 40f), 0f), SurfaceLibrary.Stone, false);
        }
    }

    // ------------------------------------------------------------------ the fishing village

    static void Cottage(Transform g, Vector3 p, Quaternion rot, float w, float d, Color roof)
    {
        float wall = 3.2f;
        Box(g, p + Vector3.up * (wall * 0.5f - 0.6f), new Vector3(w, wall + 1.2f, d), Whitewash, rot, SurfaceLibrary.Plaster);
        // pitched roof: two slabs and gable ends
        float pitch = 38f, half = d * 0.5f + 0.4f, rl = half / Mathf.Cos(pitch * Mathf.Deg2Rad);
        Vector3 ridge = p + Vector3.up * (wall + half * Mathf.Tan(pitch * Mathf.Deg2Rad) - 0.55f);
        for (int s = -1; s <= 1; s += 2)
        {
            Quaternion q = rot * Quaternion.Euler(s * pitch, 0f, 0f);
            Box(g, ridge - Vector3.up * (rl * 0.5f * Mathf.Sin(pitch * Mathf.Deg2Rad)) + rot * Vector3.forward * (s * rl * 0.5f * Mathf.Cos(pitch * Mathf.Deg2Rad)), new Vector3(w + 0.8f, 0.3f, rl), roof, q, roof == Thatch ? SurfaceLibrary.Plain : SurfaceLibrary.RoofTile);
        }
        // door and windows
        Box(g, p + rot * new Vector3(0f, 1f, -d * 0.5f - 0.03f), new Vector3(1f, 2f, 0.08f), Tar, rot, SurfaceLibrary.Wood, false);
        Box(g, p + rot * new Vector3(w * 0.3f, 1.8f, -d * 0.5f - 0.03f), new Vector3(0.8f, 0.8f, 0.08f), new Color(0.15f, 0.2f, 0.25f), rot, SurfaceLibrary.Plain, false);
        Box(g, p + rot * new Vector3(-w * 0.3f, 1.8f, -d * 0.5f - 0.03f), new Vector3(0.8f, 0.8f, 0.08f), new Color(0.15f, 0.2f, 0.25f), rot, SurfaceLibrary.Plain, false);
        // chimney
        Box(g, p + rot * new Vector3(w * 0.38f, wall + 1.6f, 0f), new Vector3(0.7f, 2.4f, 0.7f), new Color(0.5f, 0.48f, 0.45f), rot, SurfaceLibrary.Stone);
        Rooftops.Add(ridge + Vector3.up * 0.3f);
    }

    static void BuildVillage()
    {
        var g = new GameObject("Village").transform; g.SetParent(Root, false);
        // cottages in two loose rows on the back of the beach, facing the sea
        for (int i = 0; i < 11; i++)
        {
            float z = -110f + i * 21f + Random.Range(-4f, 4f);
            float back = i % 2 == 0 ? -55f : -78f;
            Vector3 p = Origin + new Vector3(ShoreX(z) + back + Random.Range(-4f, 4f), 0f, z); p.y = Height(p);
            Cottage(g, p, Quaternion.Euler(0f, -90f + Random.Range(-8f, 8f), 0f), Random.Range(6f, 8.5f), Random.Range(5f, 6f), Random.value < 0.5f ? Thatch : Slate);
        }
        // the pier: planks on posts out over the water
        float pz = 10f;
        Vector3 start = Origin + new Vector3(ShoreX(pz) - 18f, 0f, pz); start.y = Height(start);
        Dock = start + Vector3.up * 0.4f;
        float deckY = 2.2f, len = 90f;
        for (int k = 0; k < 30; k++)
        {
            float x = k * 3f;
            Vector3 p = start + new Vector3(x, 0f, 0f); p.y = deckY;
            Box(g, p, new Vector3(3.05f, 0.25f, 4f), Plank, null, SurfaceLibrary.Wood);
            if (k % 2 == 0)
                for (int s = -1; s <= 1; s += 2)
                {
                    Vector3 post = start + new Vector3(x, 0f, s * 1.8f); float bed = Height(post);
                    Cyl(g, new Vector3(post.x, bed - 1f, post.z), new Vector3(post.x, deckY + 1f, post.z), 0.2f, 0.18f, Tar, 8, SurfaceLibrary.Wood, true);
                }
        }
        // a ramp from the sand up onto the deck
        Vector3 rampTop = start + new Vector3(-1.5f, deckY, 0f), rampFoot = start + new Vector3(-12f, 0f, 0f); rampFoot.y = Height(rampFoot);
        Vector3 rm = (rampTop + rampFoot) * 0.5f; float rlen = Vector3.Distance(rampTop, rampFoot);
        Box(g, rm, new Vector3(rlen, 0.25f, 4f), Plank, Quaternion.FromToRotation(Vector3.right, (rampTop - rampFoot).normalized), SurfaceLibrary.Wood);
        // boats: moored by the pier and pulled up on the sand
        for (int k = 0; k < 4; k++) Boat(g, start + new Vector3(25f + k * 16f, 0f, (k % 2 == 0 ? 5.2f : -5.2f)), Quaternion.Euler(0f, 90f + Random.Range(-10f, 10f), 0f), true);
        for (int k = 0; k < 5; k++)
        {
            float z = -90f + k * 30f + Random.Range(-6f, 6f);
            Vector3 p = Origin + new Vector3(ShoreX(z) - Random.Range(10f, 22f), 0f, z); p.y = Height(p);
            Boat(g, p, Quaternion.Euler(Random.Range(-6f, 6f), Random.Range(60f, 120f), Random.Range(8f, 16f)), false);
        }
        // net racks and barrels
        for (int k = 0; k < 8; k++)
        {
            float z = -100f + k * 28f;
            Vector3 p = Origin + new Vector3(ShoreX(z) - 34f, 0f, z + 8f); p.y = Height(p);
            Cyl(g, p, p + Vector3.up * 2.2f, 0.1f, 0.08f, Plank, 6, SurfaceLibrary.Wood, false);
            Cyl(g, p + Vector3.forward * 4f, p + Vector3.forward * 4f + Vector3.up * 2.2f, 0.1f, 0.08f, Plank, 6, SurfaceLibrary.Wood, false);
            Box(g, p + new Vector3(0f, 1.4f, 2f), new Vector3(0.05f, 1.5f, 4f), new Color(0.45f, 0.42f, 0.33f), null, SurfaceLibrary.Plain, false);
            for (int b = 0; b < 3; b++)
            {
                Vector3 bp = p + new Vector3(Random.Range(2f, 5f), 0f, Random.Range(-2f, 2f)); bp.y = Height(bp);
                Cyl(g, bp, bp + Vector3.up * 1.1f, 0.42f, 0.42f, Plank, 10, SurfaceLibrary.Wood, true);
            }
        }
    }

    /// <summary>A small wooden fishing boat: a hull of planks (a stretched half-shell), thwarts and a mast.</summary>
    static void Boat(Transform g, Vector3 p, Quaternion rot, bool afloat)
    {
        var go = new GameObject(afloat ? "BoatAfloat" : "Boat"); go.transform.SetParent(g, false);
        go.transform.position = afloat ? new Vector3(p.x, SeaLevel - 0.25f, p.z) : p + Vector3.up * 0.3f; go.transform.rotation = rot;
        int seg = 12, rings = 6; float L = 7f, B = 2.4f, D = 1.1f;
        var v = new List<Vector3>(); var t = new List<int>();
        for (int i = 0; i <= seg; i++)
        {
            float u = i / (float)seg, x = (u - 0.5f) * L, taper = Mathf.Sin(u * Mathf.PI);
            taper = Mathf.Pow(taper, 0.6f);
            for (int j = 0; j <= rings; j++)
            {
                float a = Mathf.Lerp(-Mathf.PI * 0.5f, Mathf.PI * 0.5f, j / (float)rings);
                float sheer = 0.25f * Mathf.Pow(Mathf.Abs(u - 0.5f) * 2f, 2f);
                v.Add(new Vector3(x, -Mathf.Cos(a) * D * (0.4f + 0.6f * taper) + D + sheer * Mathf.Abs(Mathf.Sin(a)), Mathf.Sin(a) * B * 0.5f * taper));
            }
        }
        for (int i = 0; i < seg; i++) for (int j = 0; j < rings; j++) { int a = i * (rings + 1) + j, b = a + rings + 1; t.AddRange(new[] { a, b, b + 1, a, b + 1, a + 1, a, b + 1, b, a, a + 1, b + 1 }); }
        var m = new Mesh { name = "Hull" }; m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds();
        go.AddComponent<MeshFilter>().sharedMesh = m;
        go.AddComponent<MeshRenderer>().sharedMaterial = Mat(Random.value < 0.5f ? new Color(0.35f, 0.42f, 0.5f) : new Color(0.55f, 0.2f, 0.15f), SurfaceLibrary.Wood);
        var bc = go.AddComponent<BoxCollider>(); bc.center = new Vector3(0f, D * 0.6f, 0f); bc.size = new Vector3(L * 0.9f, D * 1.2f, B * 0.85f);
        var thwart = Box(go.transform, go.transform.TransformPoint(new Vector3(0.6f, D * 0.85f, 0f)), new Vector3(0.3f, 0.08f, B * 0.9f), Plank, rot, SurfaceLibrary.Wood, false);
        if (afloat)
        {
            Cyl(go.transform, go.transform.TransformPoint(new Vector3(1f, D * 0.5f, 0f)), go.transform.TransformPoint(new Vector3(1f, D + 5f, 0f)), 0.09f, 0.06f, Plank, 6, SurfaceLibrary.Wood, false);
            go.AddComponent<Bob>();
        }
    }

    static void BuildWreck()
    {
        var g = new GameObject("Wreck").transform; g.SetParent(Root, false);
        float z = -330f;
        Vector3 p = Origin + new Vector3(ShoreX(z) + 55f, 0f, z); p.y = Height(p);
        Quaternion rot = Quaternion.Euler(0f, 30f, 22f);
        // the broken ribs of a big ship lying on its side on the rocks
        for (int k = 0; k < 11; k++)
        {
            Vector3 c = p + rot * new Vector3(k * 2.6f - 13f, 0f, 0f);
            float rr = 5f * Mathf.Sin((k + 1) / 12f * Mathf.PI);
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 a = c + rot * new Vector3(0f, 0f, s * rr * 0.2f), b = c + rot * new Vector3(0f, rr * 1.4f, s * rr);
                if (k > 7 && s > 0) continue;   // smashed open on one side
                Cyl(g, a, b, 0.28f, 0.2f, new Color(0.22f, 0.18f, 0.14f), 6, SurfaceLibrary.Wood, true);
            }
        }
        Cyl(g, p + rot * new Vector3(-14f, 0.3f, 0f), p + rot * new Vector3(14f, 0.3f, 0f), 0.6f, 0.5f, new Color(0.2f, 0.16f, 0.12f), 8, SurfaceLibrary.Wood, true);   // keel
        Cyl(g, p + rot * new Vector3(2f, 1f, 0f), p + Vector3.up * 2f + rot * new Vector3(10f, 14f, 6f), 0.45f, 0.3f, new Color(0.25f, 0.2f, 0.15f), 8, SurfaceLibrary.Wood, true);   // the broken mast
        StackTops.Add(p + Vector3.up * 8f);
    }
}

/// <summary>A camera-following grid for the sea: fine near the camera, big quads out to the horizon.</summary>
public class OceanSurface : MonoBehaviour
{
    public Material material;
    const float Step = 3f; const int Half = 120;   // 720 m of fine grid round the camera
    Mesh mesh; MeshRenderer mr;

    void Start()
    {
        mesh = BuildMesh();
        gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        mr = gameObject.AddComponent<MeshRenderer>(); mr.sharedMaterial = material;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = true;
    }

    static Mesh BuildMesh()
    {
        var v = new List<Vector3>(); var t = new List<int>();
        int n = Half * 2 + 1;
        for (int i = 0; i < n; i++) for (int j = 0; j < n; j++) v.Add(new Vector3((i - Half) * Step, 0f, (j - Half) * Step));
        for (int i = 0; i < n - 1; i++) for (int j = 0; j < n - 1; j++) { int a = i * n + j, b = a + n; t.AddRange(new[] { a, a + 1, b + 1, a, b + 1, b }); }
        // a skirt of big quads out to 6 km so the sea meets the sky
        float inner = Half * Step, outer = 6000f;
        int ring = 32, s0 = v.Count;
        for (int k = 0; k <= ring; k++)
        {
            float a = k / (float)ring * Mathf.PI * 2f;
            Vector3 d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            float sq = 1f / Mathf.Max(Mathf.Abs(d.x), Mathf.Abs(d.z));   // the fine grid is square: start the skirt on its edge
            v.Add(d * inner * sq * 0.98f); v.Add(d * outer);
        }
        for (int k = 0; k < ring; k++) { int a = s0 + k * 2; t.AddRange(new[] { a, a + 1, a + 3, a, a + 3, a + 2 }); }
        var m = new Mesh { name = "OceanGrid", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        m.SetVertices(v); m.SetTriangles(t, 0);
        var nrm = new Vector3[v.Count]; for (int i = 0; i < nrm.Length; i++) nrm[i] = Vector3.up; m.normals = nrm;
        m.bounds = new Bounds(Vector3.zero, new Vector3(12000f, 40f, 12000f));
        return m;
    }

    void LateUpdate()
    {
        var cam = Camera.main;
        if (cam == null) return;
        Vector3 c = cam.transform.position;
        transform.position = new Vector3(Mathf.Round(c.x / Step) * Step, SaltCoast.SeaLevel, Mathf.Round(c.z / Step) * Step);
    }
}

/// <summary>Gently rocks a moored boat on the swell.</summary>
public class Bob : MonoBehaviour
{
    Vector3 p0; Quaternion r0; float seed;
    void Start() { p0 = transform.position; r0 = transform.rotation; seed = Random.value * 10f; }
    void Update()
    {
        float t = Time.time + seed;
        transform.position = p0 + Vector3.up * (Mathf.Sin(t * 0.9f) * 0.18f);
        transform.rotation = r0 * Quaternion.Euler(Mathf.Sin(t * 0.7f) * 3f, 0f, Mathf.Sin(t * 1.1f + 1f) * 4f);
    }
}

/// <summary>The lighthouse lamp: dark by day, a slow sweeping beam once the sun goes low.</summary>
public class LighthouseBeam : MonoBehaviour
{
    Light lt;
    void Start() { lt = GetComponent<Light>(); }
    void Update()
    {
        transform.rotation = Quaternion.Euler(6f, Time.time * 24f, 0f);
        if (lt != null) lt.intensity = Mathf.Lerp(0.3f, 9f, DayNightCycle.Night);
    }
}
