using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The Sunken City (brief: "Beyond the Ringwall"): a fallen city half-flooded in a misty valley. Tall stone towers
/// stand up out of the water, broken bridges hang between them, house roofs poke above the surface and a great domed
/// hall sits half-drowned in the middle. The water is deadly: fall in and the current takes you. Built at run time far
/// from everything else, centred on <see cref="Origin"/>; the valley rim to the south is where expeditions arrive.
///
/// Story: the city's ruins hold the first clues to where titans come from (a scholar's ledger, a carved relief of
/// people becoming titans, and a vault door marked with the crest of the Warden of the Gate).
/// </summary>
public static class SunkenCity
{
    public static readonly Vector3 Origin = new Vector3(10000f, 0f, 0f);
    public const float WaterLevel = 0f;
    public static bool Built { get; private set; }
    public static Transform Root { get; private set; }
    public static Vector3 RimStart { get; private set; }      // where you arrive, on the southern rim
    public static Vector3 Overlook { get; private set; }      // the rim's edge above the water
    public static readonly List<Vector3> Clues = new List<Vector3>();   // ledger, relief, vault door
    public static readonly string[] ClueNames = { "the scholar's ledger", "the carved relief", "the sealed vault" };
    public static readonly List<Transform> ClueObjects = new List<Transform>();
    public static readonly List<Vector3> TowerTops = new List<Vector3>();
    static Material waterMat;
    static Texture2D waterNormal;

    static Vector3 W(float x, float z) { var p = Origin + new Vector3(x, 0f, z); p.y = Height(p); return p; }

    static float Fbm(float x, float z, int oct)
    {
        float s = 0f, a = 1f, f = 1f, n = 0f;
        for (int i = 0; i < oct; i++) { s += a * (Mathf.PerlinNoise(x * f + 11.3f * i, z * f + 7.9f * i) * 2f - 1f); n += a; a *= 0.5f; f *= 2.07f; }
        return s / n;
    }

    /// <summary>Ground height (the drowned valley floor under the water, the rim and the mountains round it).</summary>
    public static float Height(Vector3 world) => LocalHeight(world.x - Origin.x, world.z - Origin.z);

    static float LocalHeight(float x, float z)
    {
        // a bowl: the floor 14-22 m under the water, rising steeply to a rim at ~550 m, mountains behind
        float r = Mathf.Sqrt(x * x / 1.15f + z * z);
        float floor = -17f + 4f * Fbm(x / 120f, z / 120f, 3);
        float rim = 28f + 8f * Fbm(x / 90f + 3f, z / 90f, 3);
        float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((r - 430f) / 120f));
        float h = Mathf.Lerp(floor, rim, k);
        if (r > 600f) h += (r - 600f) * (r - 600f) * 0.003f + (r - 600f) * 0.3f * (1f + 0.6f * Fbm(x / 40f, z / 40f, 2));
        // the southern arrival plateau and the old road down to a drowned quay
        float plateau = Mathf.Clamp01(1f - Vector2.Distance(new Vector2(x, z), new Vector2(0f, -560f)) / 120f);
        h = Mathf.Lerp(h, 30f, Mathf.SmoothStep(0f, 1f, plateau * 1.4f));
        return h;
    }

    static readonly Color Ashlar = new Color(0.62f, 0.62f, 0.58f), Weathered = new Color(0.46f, 0.47f, 0.44f), Algae = new Color(0.22f, 0.30f, 0.22f);
    static readonly Color Slate = new Color(0.30f, 0.32f, 0.34f), Bronze = new Color(0.38f, 0.45f, 0.36f), Rotten = new Color(0.25f, 0.21f, 0.17f);
    static readonly Dictionary<Color, Material> mats = new Dictionary<Color, Material>();
    static Material Mat(Color c, int layer) { var key = new Color(c.r, c.g, c.b, layer / 100f); if (!mats.TryGetValue(key, out var m)) { m = SurfaceLibrary.Make(c, layer); mats[key] = m; } return m; }

    static GameObject Box(Transform parent, Vector3 pos, Vector3 size, Color c, Quaternion? rot = null, int layer = SurfaceLibrary.Stone, bool collide = true)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.transform.SetParent(parent, false);
        go.transform.position = pos; go.transform.rotation = rot ?? Quaternion.identity; go.transform.localScale = size;
        go.GetComponent<MeshRenderer>().sharedMaterial = Mat(c, layer);
        if (!collide) Object.Destroy(go.GetComponent<Collider>());
        go.isStatic = true;
        return go;
    }

    static GameObject Cyl(Transform parent, Vector3 bottom, float h, float r0, float r1, Color c, int sides = 16, int layer = SurfaceLibrary.Stone)
    {
        var v = new List<Vector3>(); var t = new List<int>();
        int rings = Mathf.Max(2, Mathf.CeilToInt(h / 4f));
        for (int i = 0; i <= rings; i++)
            for (int s = 0; s <= sides; s++)
            {
                float a = s * Mathf.PI * 2f / sides, k = i / (float)rings, rr = Mathf.Lerp(r0, r1, k);
                v.Add(new Vector3(Mathf.Cos(a) * rr, k * h, Mathf.Sin(a) * rr));
            }
        for (int i = 0; i < rings; i++) for (int s = 0; s < sides; s++) { int a = i * (sides + 1) + s, b = a + sides + 1; t.Add(a); t.Add(b); t.Add(a + 1); t.Add(a + 1); t.Add(b); t.Add(b + 1); }
        int top = v.Count; v.Add(new Vector3(0f, h, 0f));
        for (int s = 0; s < sides; s++) { int a = rings * (sides + 1) + s; t.Add(a); t.Add(top); t.Add(a + 1); }
        var m = new Mesh { name = "Tower" }; m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds();
        var go = new GameObject("RoundTower"); go.transform.SetParent(parent, false); go.transform.position = bottom;
        go.AddComponent<MeshFilter>().sharedMesh = m; go.AddComponent<MeshRenderer>().sharedMaterial = Mat(c, layer);
        go.AddComponent<MeshCollider>().sharedMesh = m;
        go.isStatic = true;
        return go;
    }

    public static void Build()
    {
        if (Built) return;
        SurfaceLibrary.Init();
        Root = new GameObject("SunkenCity").transform;
        Random.State saved = Random.state; Random.InitState(3313);
        BuildGround();
        BuildWater();
        BuildBoundary();
        BuildTowers();
        BuildDome();
        BuildDrownedHouses();
        BuildBridges();
        BuildClues();
        BuildRimCamp();
        Random.state = saved;
        Physics.SyncTransforms();
        Built = true;
        Debug.Log($"[SunkenCity] built: {TowerTops.Count} towers, {Clues.Count} clues");
    }

    public static void Destroy()
    {
        if (Root != null) Object.Destroy(Root.gameObject);
        Built = false; Clues.Clear(); ClueObjects.Clear(); TowerTops.Clear();
    }

    // ------------------------------------------------------------------ ground and water
    static void BuildGround()
    {
        var ts = Shader.Find("TitanGame/Terrain");
        var mat = new Material(ts != null ? ts : SurfaceLibrary.Shader) { name = "SunkenGround" };
        if (mat.HasProperty("_RockTint")) mat.SetColor("_RockTint", new Color(0.40f, 0.40f, 0.38f));
        if (mat.HasProperty("_GrassTint")) mat.SetColor("_GrassTint", new Color(0.30f, 0.38f, 0.24f));
        if (mat.HasProperty("_DirtTint")) mat.SetColor("_DirtTint", new Color(0.33f, 0.30f, 0.25f));
        const float x0 = -1000f, z0 = -1000f, size = 2000f, step = 6.25f; const int chunks = 8;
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
                        float rock = Mathf.Clamp01((slope - 22f) / 14f) + Mathf.Clamp01((h - 60f) / 40f);
                        float mud = Mathf.Clamp01((1.5f - h) / 3f);   // the drowned floor and the shore
                        rock = Mathf.Clamp01(rock); mud *= 1f - rock;
                        float grass = Mathf.Max(0f, 1f - rock - mud);
                        col[i * n + j] = new Color(grass, mud, rock, 0f);
                        uv[i * n + j] = new Vector2(Mathf.PerlinNoise(x / 40f, z / 40f), 0.35f);
                    }
                var tris = new int[per * per * 6]; int t = 0;
                for (int i = 0; i < per; i++) for (int j = 0; j < per; j++)
                    { int a = i * n + j, b = (i + 1) * n + j, c = (i + 1) * n + j + 1, d = i * n + j + 1; tris[t++] = a; tris[t++] = d; tris[t++] = c; tris[t++] = a; tris[t++] = c; tris[t++] = b; }
                var mesh = new Mesh { name = $"SunkenGround_{cx}_{cz}" };
                mesh.vertices = v; mesh.colors = col; mesh.uv2 = uv; mesh.triangles = tris; mesh.RecalculateNormals(); mesh.RecalculateBounds();
                var go = new GameObject(mesh.name); go.transform.SetParent(g, false); go.transform.position = Origin;
                go.AddComponent<MeshFilter>().sharedMesh = mesh; go.AddComponent<MeshRenderer>().sharedMaterial = mat; go.AddComponent<MeshCollider>().sharedMesh = mesh;
                go.isStatic = true;
            }
    }

    static void BuildWater()
    {
        if (waterNormal == null)
        {
            const int S = 256; waterNormal = new Texture2D(S, S, TextureFormat.RGBA32, true, true) { wrapMode = TextureWrapMode.Repeat, name = "WaterNormal" };
            var px = new Color[S * S];
            float H(int x, int y) { float u = x / (float)S, w = y / (float)S; float s = 0f; for (int o = 1; o <= 4; o++) s += Mathf.Sin((u * 3f + w * 2f) * Mathf.PI * 2f * o + o * 1.3f) / o + Mathf.Sin((u * -2f + w * 5f) * Mathf.PI * 2f * o + o) / (o * 1.4f); return s; }
            for (int y = 0; y < S; y++) for (int x = 0; x < S; x++)
                {
                    float dx = H((x + 1) % S, y) - H((x + S - 1) % S, y), dy = H(x, (y + 1) % S) - H(x, (y + S - 1) % S);
                    var nrm = new Vector3(-dx * 0.25f, -dy * 0.25f, 1f).normalized;
                    px[y * S + x] = new Color(nrm.x * 0.5f + 0.5f, nrm.y * 0.5f + 0.5f, nrm.z * 0.5f + 0.5f, 1f);
                }
            waterNormal.SetPixels(px); waterNormal.Apply(true);
        }
        waterMat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "SunkenWater" };
        waterMat.SetFloat("_Surface", 1f); waterMat.SetFloat("_Blend", 0f);
        waterMat.SetOverrideTag("RenderType", "Transparent");
        waterMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha); waterMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        waterMat.SetInt("_ZWrite", 0); waterMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        waterMat.renderQueue = 3000;
        waterMat.SetColor("_BaseColor", new Color(0.06f, 0.10f, 0.09f, 0.92f));
        waterMat.SetFloat("_Smoothness", 0.86f); waterMat.SetFloat("_Metallic", 0f);
        waterMat.SetTexture("_BumpMap", waterNormal); waterMat.EnableKeyword("_NORMALMAP"); waterMat.SetFloat("_BumpScale", 0.6f);
        waterMat.SetTextureScale("_BumpMap", new Vector2(90f, 90f));
        var w = GameObject.CreatePrimitive(PrimitiveType.Plane);
        w.name = "Water"; w.transform.SetParent(Root, false);
        w.transform.position = Origin + Vector3.up * WaterLevel; w.transform.localScale = new Vector3(130f, 1f, 130f);
        Object.Destroy(w.GetComponent<Collider>());   // you go in, not stand on it
        w.GetComponent<MeshRenderer>().sharedMaterial = waterMat;
        w.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        w.AddComponent<WaterDrift>().mat = waterMat;
    }

    class WaterDrift : MonoBehaviour
    {
        public Material mat;
        void Update() { if (mat != null) mat.SetTextureOffset("_BumpMap", new Vector2(Time.time * 0.004f, Time.time * 0.0027f)); }
    }

    static void BuildBoundary()
    {
        var g = new GameObject("Boundary").transform; g.SetParent(Root, false);
        void Wall(Vector3 c, Vector3 s) { var go = new GameObject("Edge"); go.transform.SetParent(g, false); go.transform.position = Origin + c; go.AddComponent<BoxCollider>().size = s; }
        Wall(new Vector3(-720f, 200f, 0f), new Vector3(4f, 500f, 1500f)); Wall(new Vector3(720f, 200f, 0f), new Vector3(4f, 500f, 1500f));
        Wall(new Vector3(0f, 200f, 700f), new Vector3(1500f, 500f, 4f)); Wall(new Vector3(0f, 200f, -700f), new Vector3(1500f, 500f, 4f));
    }

    // ------------------------------------------------------------------ the city
    static void BuildTowers()
    {
        var g = new GameObject("Towers").transform; g.SetParent(Root, false);
        var placed = new List<Vector2>();
        int tries = 0;
        while (placed.Count < 34 && tries < 3000)
        {
            tries++;
            // denser towards the centre; a clear channel on the south so the arrival view opens up
            float r = Mathf.Sqrt(Random.value) * 380f, a = Random.Range(0f, Mathf.PI * 2f);
            var p2 = new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r);
            if (p2.magnitude < 75f) continue;   // the dome's plaza
            bool ok = true; foreach (var q in placed) if ((q - p2).sqrMagnitude < 46f * 46f) { ok = false; break; }
            if (!ok) continue;
            placed.Add(p2);
        }
        int i = 0;
        foreach (var p2 in placed)
        {
            Vector3 b = Origin + new Vector3(p2.x, 0f, p2.y); b.y = Height(b) - 2f;
            float above = Random.Range(18f, 62f) * (1f - p2.magnitude / 700f) + 10f;   // height above the water: taller near the centre
            float h = above - b.y;
            bool round = i % 3 == 0;
            Color c = Color.Lerp(Ashlar, Weathered, Random.value);
            Quaternion lean = Quaternion.Euler(Random.Range(-4f, 4f), Random.Range(0f, 360f), Random.Range(-4f, 4f));
            if (round)
            {
                float rad = Random.Range(4f, 7f);
                var t = Cyl(g, b, h, rad, rad * 0.88f, c, 18);
                t.transform.rotation = lean;
                // a band of algae at the waterline
                Cyl(g, new Vector3(b.x, WaterLevel - 0.6f, b.z), 2.2f, rad * 1.02f, rad * 0.99f, Algae, 18, SurfaceLibrary.Rock).GetComponent<Collider>().enabled = false;
                TowerTops.Add(t.transform.position + lean * Vector3.up * h);
            }
            else
            {
                float wdt = Random.Range(8f, 13f);
                var t = Box(g, b + lean * Vector3.up * (h * 0.5f), new Vector3(wdt, h, wdt), c, lean);
                t.name = "Tower";
                // corner buttresses and window rows: dark recesses on every face, so it reads as a building
                for (float y = WaterLevel + 4f - b.y; y < h - 3f; y += 5.5f)
                    for (int f = 0; f < 4; f++)
                    {
                        Quaternion face = lean * Quaternion.Euler(0f, f * 90f, 0f);
                        for (int k = -1; k <= 1; k++)
                            Box(t.transform.parent, b + lean * Vector3.up * y + face * new Vector3(k * wdt * 0.3f, 1.4f, wdt * 0.5f + 0.02f), new Vector3(1.0f, 2.2f, 0.12f), new Color(0.08f, 0.08f, 0.09f), face, SurfaceLibrary.Plain, false);
                    }
                Box(g, new Vector3(b.x, WaterLevel + 0.4f, b.z), new Vector3(wdt + 0.3f, 2.2f, wdt + 0.3f), Algae, lean, SurfaceLibrary.Rock, false);
                // a broken crown: two corner stubs and a cornice slab
                Vector3 top = b + lean * Vector3.up * h;
                Box(g, top + lean * new Vector3(wdt * 0.38f, 1.6f, wdt * 0.38f), new Vector3(wdt * 0.24f, 3.2f, wdt * 0.24f), c, lean);
                if (Random.value < 0.6f) Box(g, top + lean * new Vector3(-wdt * 0.38f, 1.0f, -wdt * 0.38f), new Vector3(wdt * 0.24f, 2.0f, wdt * 0.24f), c, lean);
                Box(g, top + lean * new Vector3(0f, 0.15f, 0f), new Vector3(wdt + 1f, 0.5f, wdt + 1f), Weathered, lean);
                TowerTops.Add(top + Vector3.up * 0.4f);
            }
            i++;
        }
    }

    static void BuildDome()
    {
        // The great hall: a drowned drum with a cracked dome, half its ribs bare, and a bronze lantern on top.
        var g = new GameObject("Dome").transform; g.SetParent(Root, false);
        Vector3 c = Origin; c.y = Height(c) - 2f;
        float drumH = 16f - c.y, R = 34f;
        Cyl(g, c, drumH, R, R, Ashlar, 40);
        // dome: stacked shrinking rings, a missing slice on the east
        for (int k = 0; k < 9; k++)
        {
            float a0 = k / 9f * Mathf.PI * 0.5f, a1 = (k + 1) / 9f * Mathf.PI * 0.5f;
            float y0 = drumH + Mathf.Sin(a0) * R * 0.8f, r0 = Mathf.Cos(a0) * R, r1 = Mathf.Cos(a1) * R;
            Cyl(g, c + Vector3.up * y0, Mathf.Sin(a1) * R * 0.8f - Mathf.Sin(a0) * R * 0.8f + 0.3f, r0, r1, k % 2 == 0 ? Bronze : Color.Lerp(Bronze, Weathered, 0.4f), 40, SurfaceLibrary.Metal);
        }
        Box(g, c + new Vector3(0f, drumH + R * 0.8f + 2f, 0f), new Vector3(5f, 4f, 5f), Bronze, null, SurfaceLibrary.Metal);
        TowerTops.Add(c + new Vector3(0f, drumH + R * 0.8f + 4.2f, 0f));
        // a ring of columns round the drum, some fallen
        for (int k = 0; k < 24; k++)
        {
            float a = k / 24f * Mathf.PI * 2f; Vector3 p = c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (R + 6f);
            if (Random.value < 0.3f) { Box(g, new Vector3(p.x, WaterLevel + 0.3f, p.z), new Vector3(1.6f, 1.6f, 12f), Ashlar, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f)); continue; }
            Cyl(g, p, drumH - 4f, 1.0f, 0.9f, Ashlar, 12);
        }
    }

    static void BuildDrownedHouses()
    {
        // Rooftops just above the water: somewhere to land, never safe for long.
        var g = new GameObject("Rooftops").transform; g.SetParent(Root, false);
        for (int k = 0; k < 70; k++)
        {
            float r = Random.Range(60f, 420f), a = Random.Range(0f, Mathf.PI * 2f);
            Vector3 p = Origin + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
            float ground = Height(p); if (ground > -2f) continue;
            Quaternion rot = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            float w = Random.Range(7f, 11f), d = Random.Range(6f, 9f), eaves = Random.Range(0.6f, 2.4f);
            Box(g, new Vector3(p.x, (ground + eaves) * 0.5f, p.z), new Vector3(w, eaves - ground, d), Weathered, rot);
            float roofH = d * 0.4f, slope = Mathf.Atan2(roofH, d * 0.5f) * Mathf.Rad2Deg, slab = Mathf.Sqrt(roofH * roofH + d * d * 0.25f) + 0.4f;
            for (int side = -1; side <= 1; side += 2)
            {
                if (Random.value < 0.25f) continue;   // fallen in
                Box(g, new Vector3(p.x, eaves, p.z) + rot * new Vector3(0f, roofH * 0.5f, -side * d * 0.25f), new Vector3(w + 0.5f, 0.25f, slab), Slate, rot * Quaternion.Euler(side * -slope, 0f, 0f), SurfaceLibrary.RoofTile);
            }
        }
    }

    static void BuildBridges()
    {
        // Broken stone bridges between neighbouring towers: a deck from each end that stops short of the middle.
        var g = new GameObject("Bridges").transform; g.SetParent(Root, false);
        int made = 0;
        for (int i = 0; i < TowerTops.Count && made < 14; i++)
            for (int j = i + 1; j < TowerTops.Count && made < 14; j++)
            {
                Vector3 a = TowerTops[i], b = TowerTops[j];
                float d = Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));
                if (d < 50f || d > 75f) continue;
                float y = Mathf.Min(a.y, b.y) - 6f; if (y < 10f) continue;
                Vector3 dir = (new Vector3(b.x, 0f, b.z) - new Vector3(a.x, 0f, a.z)).normalized;
                Quaternion r = Quaternion.LookRotation(dir);
                float gap = Random.Range(6f, 14f), seg = (d - gap) * 0.5f;
                Vector3 pa = new Vector3(a.x, y, a.z), pb = new Vector3(b.x, y, b.z);
                Box(g, pa + dir * seg * 0.5f, new Vector3(4f, 1.2f, seg), Ashlar, r);
                Box(g, pb - dir * seg * 0.5f, new Vector3(4f, 1.2f, seg), Ashlar, r * Quaternion.Euler(Random.Range(-6f, 2f), 0f, 0f));
                made++;
            }
    }

    // ------------------------------------------------------------------ story
    static void BuildClues()
    {
        Clues.Clear(); ClueObjects.Clear();
        var g = new GameObject("Clues").transform; g.SetParent(Root, false);
        // 1. The ledger: a scholar's desk on the highest tower, a lantern still hanging there.
        Vector3 best = TowerTops[0]; foreach (var t in TowerTops) if (t.y > best.y) best = t;
        var ledger = new GameObject("Ledger").transform; ledger.SetParent(g, false); ledger.position = best;
        Box(ledger, best + new Vector3(0f, 0.55f, 0f), new Vector3(1.6f, 0.1f, 0.9f), Rotten, null, SurfaceLibrary.Wood);
        foreach (var o in new[] { new Vector3(-0.7f, 0.25f, -0.35f), new Vector3(0.7f, 0.25f, -0.35f), new Vector3(-0.7f, 0.25f, 0.35f), new Vector3(0.7f, 0.25f, 0.35f) })
            Box(ledger, best + o, new Vector3(0.1f, 0.5f, 0.1f), Rotten, null, SurfaceLibrary.Wood, false);
        Box(ledger, best + new Vector3(0.1f, 0.63f, 0f), new Vector3(0.5f, 0.06f, 0.36f), new Color(0.45f, 0.2f, 0.12f), Quaternion.Euler(0f, 12f, 0f), SurfaceLibrary.Plain, false);
        Lamp(ledger, best + new Vector3(-0.5f, 0.9f, 0.2f));
        Clues.Add(best + Vector3.up * 0.5f); ClueObjects.Add(ledger);
        // 2. The relief: a carved wall on a tower near the dome, figures walking into a rising giant.
        Vector3 nearDome = TowerTops[0]; float bd = float.MaxValue;
        foreach (var t in TowerTops) { float d = Vector2.Distance(new Vector2(t.x, t.z), new Vector2(Origin.x, Origin.z)); if (d > 80f && d < bd && t.y > 18f && t != best) { bd = d; nearDome = t; } }
        var relief = new GameObject("Relief").transform; relief.SetParent(g, false); relief.position = nearDome;
        Box(relief, nearDome + new Vector3(0f, 1.8f, 2.5f), new Vector3(5f, 3.4f, 0.5f), Ashlar, null, SurfaceLibrary.Stone);
        for (int k = 0; k < 6; k++)   // small figures in a line...
            Box(relief, nearDome + new Vector3(-2f + k * 0.45f, 1.0f + k * 0.1f, 2.22f), new Vector3(0.16f, 0.55f + k * 0.12f, 0.08f), Weathered, null, SurfaceLibrary.Stone, false);
        Box(relief, nearDome + new Vector3(1.6f, 1.9f, 2.22f), new Vector3(0.7f, 2.6f, 0.1f), Weathered, null, SurfaceLibrary.Stone, false);   // ...into a giant
        Lamp(relief, nearDome + new Vector3(2.3f, 1.2f, 1.6f));
        Clues.Add(nearDome + Vector3.up * 0.5f); ClueObjects.Add(relief);
        // 3. The vault: an iron door in the dome's lantern housing, stamped with a crest (the Warden's: a gate and key).
        Vector3 v = TowerTops[TowerTops.Count - 1];   // the dome's top
        var vault = new GameObject("Vault").transform; vault.SetParent(g, false); vault.position = v;
        Box(vault, v + new Vector3(0f, 1.2f, -2.4f), new Vector3(2.2f, 2.8f, 0.3f), new Color(0.22f, 0.22f, 0.23f), null, SurfaceLibrary.Metal);
        Box(vault, v + new Vector3(0f, 1.6f, -2.6f), new Vector3(0.9f, 0.9f, 0.08f), new Color(0.55f, 0.45f, 0.22f), Quaternion.Euler(0f, 0f, 45f), SurfaceLibrary.Metal, false);
        Lamp(vault, v + new Vector3(1.3f, 1.0f, -2.8f));
        Clues.Add(v + new Vector3(0f, 0.2f, -1.2f)); ClueObjects.Add(vault);
    }

    static void Lamp(Transform parent, Vector3 p)
    {
        var go = new GameObject("ClueLamp"); go.transform.SetParent(parent, false); go.transform.position = p;
        var l = go.AddComponent<Light>(); l.type = LightType.Point; l.color = new Color(1f, 0.72f, 0.4f); l.range = 9f; l.intensity = 2.2f;
        Box(parent, p, new Vector3(0.22f, 0.3f, 0.22f), new Color(1f, 0.8f, 0.5f), null, SurfaceLibrary.Plain, false)
            .GetComponent<MeshRenderer>().sharedMaterial.SetColor("_EmissionColor", new Color(2f, 1.3f, 0.6f));
    }

    static void BuildRimCamp()
    {
        // The southern rim: the plateau where the old road comes over the pass, and a lookout over the valley.
        var g = new GameObject("Rim").transform; g.SetParent(Root, false);
        RimStart = W(0f, -600f) + Vector3.up * 0.2f;
        // the lookout: the last solid ground before the drop, looking north over the city
        Vector3 edge = W(0f, -505f); for (float z = -560f; z < -380f; z += 4f) { var q = W(0f, z); if (q.y < 20f) break; edge = q; }
        Overlook = edge;
        // a ruined gatehouse arch on the plateau
        Box(g, RimStart + new Vector3(-6f, 4f, 30f), new Vector3(2.5f, 8f, 3f), Weathered);
        Box(g, RimStart + new Vector3(6f, 3f, 30f), new Vector3(2.5f, 6f, 3f), Weathered);
        Box(g, RimStart + new Vector3(-2f, 8.5f, 30f), new Vector3(9f, 1.5f, 3f), Weathered, Quaternion.Euler(0f, 0f, -8f));
        // a Hookwarden waystation flag and resupply at the overlook
        var st = new GameObject("RimResupply"); st.transform.SetParent(g, false); st.transform.position = Overlook - new Vector3(0f, 0f, 10f) + Vector3.up * 0.2f;
        st.AddComponent<BoxCollider>(); st.AddComponent<ResupplyStation>();
    }
}
