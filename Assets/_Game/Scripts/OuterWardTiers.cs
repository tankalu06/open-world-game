using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Halvard's upper tiers (brief: "World, wall, day/night and weather"). The city climbs a mountain in three tiers, one per
/// class. Ashmarch, the base, is the Outer Ward (OuterWard.cs). Above it, on the Sunder Bulwark cliff:
///  - GILDMERE (middle tier, the terraces): merchants, guilds, officers. Detached stone townhouses round a canal ring,
///    a market square with a bell tower facing the city, terrace gardens, all behind the Bulwark's rampart.
///  - CROWNREACH (upper tier, the summit): the Queen, the Senate, nobles. A white marble summit with the Crown Palace
///    (colonnade, great dome, towers), the Senate Hall, mansions, spires joined by a sky bridge, golden lamps.
/// Lift cranes run up each cliff (and you can always swing).
/// </summary>
public static partial class OuterWard
{
    public const float GildmereY = 70f, CrownreachY = 112f;
    public static Vector3 GildmereCentre { get; private set; }
    public static float GildmereRadius { get; private set; }
    public static float CrownRadius { get; private set; }
    /// <summary>Points on each tier where people can stand and walk (for the townsfolk).</summary>
    public static readonly List<Vector3> GildmereWalk = new List<Vector3>();
    public static readonly List<Vector3> CrownWalk = new List<Vector3>();
    public static readonly List<Vector3> AshmarchWalk = new List<Vector3>();
    public static Vector3 PalaceDoor { get; private set; }
    public static Vector3 ThroneSpot { get; private set; }

    static readonly Color Marble = new Color(0.93f, 0.92f, 0.88f), MarbleShade = new Color(0.82f, 0.80f, 0.76f);
    static readonly Color Gold = new Color(0.86f, 0.68f, 0.28f);
    static readonly Color[] TownStone = { new Color(0.74f, 0.70f, 0.62f), new Color(0.68f, 0.64f, 0.58f), new Color(0.79f, 0.74f, 0.64f), new Color(0.71f, 0.68f, 0.64f) };
    static readonly Color[] Slate = { new Color(0.30f, 0.33f, 0.38f), new Color(0.26f, 0.28f, 0.32f), new Color(0.36f, 0.34f, 0.36f) };
    static readonly Color CliffRock = new Color(0.47f, 0.44f, 0.41f), SummitRock = new Color(0.78f, 0.76f, 0.71f);
    static readonly Color Hedge = new Color(0.22f, 0.34f, 0.20f), Lawn = new Color(0.36f, 0.48f, 0.26f);
    static readonly Color RoyalBlue = new Color(0.16f, 0.22f, 0.48f), Crimson = new Color(0.58f, 0.10f, 0.12f);
    static readonly Color[] Rags = { new Color(0.42f, 0.36f, 0.28f), new Color(0.36f, 0.33f, 0.30f), new Color(0.48f, 0.40f, 0.30f), new Color(0.33f, 0.30f, 0.26f) };
    static readonly Color RustRoof = new Color(0.36f, 0.31f, 0.28f), OldBoard = new Color(0.40f, 0.33f, 0.26f);

    static void AssignTierSurfaces()
    {
        SurfaceLibrary.Assign(SurfaceLibrary.Stone, Marble, MarbleShade, SummitRock);
        SurfaceLibrary.Assign(SurfaceLibrary.Stone, TownStone);
        SurfaceLibrary.Assign(SurfaceLibrary.RoofTile, Slate);
        SurfaceLibrary.Assign(SurfaceLibrary.Rock, CliffRock);
        SurfaceLibrary.Assign(SurfaceLibrary.Metal, Gold);
        SurfaceLibrary.Assign(SurfaceLibrary.Grass, Hedge, Lawn);
        SurfaceLibrary.Assign(SurfaceLibrary.Plain, RoyalBlue, Crimson);
        SurfaceLibrary.Assign(SurfaceLibrary.Wood, Rags);
        SurfaceLibrary.Assign(SurfaceLibrary.Metal, RustRoof); SurfaceLibrary.Assign(SurfaceLibrary.Wood, OldBoard);
    }

    // ------------------------------------------------------------------ the cliffs

    /// <summary>A craggy cliff: an irregular frustum of rock from yBottom to yTop, with a flat top. Solid (mesh collider).</summary>
    static GameObject RockFrustum(string name, Vector3 c, float rBottom, float rTop, float yBottom, float yTop, Color colour, int seed, Transform parent)
    {
        const int seg = 96, rings = 22;
        var v = new List<Vector3>(); var t = new List<int>();
        var rnd = new System.Random(seed);
        float[] lumps = new float[seg]; for (int i = 0; i < seg; i++) lumps[i] = (float)rnd.NextDouble();
        float Lump(int i) { float a = lumps[(i + seg) % seg], b = lumps[(i + 1) % seg], d = lumps[(i + seg - 1) % seg]; return (a * 2f + b + d) * 0.25f; }
        for (int j = 0; j <= rings; j++)
        {
            float k = j / (float)rings, y = Mathf.Lerp(yBottom, yTop, k);
            float r = Mathf.Lerp(rBottom, rTop, Mathf.Pow(k, 0.8f));
            for (int i = 0; i < seg; i++)
            {
                float a = i / (float)seg * Mathf.PI * 2f;
                // buttresses and gullies down the face, ledges every few rings; the top lip stays tidy for the rampart
                // buttresses (big lumps round the cliff), gullies and ledges that wander as they climb: a craggy face, not a drum
                float n = (Lump(i) - 0.5f) * 0.14f + Mathf.Sin(a * 7f + seed) * 0.03f
                        + (Mathf.PerlinNoise(a * 2.2f + seed, k * 3.5f) - 0.5f) * 0.16f
                        + (Mathf.PerlinNoise(a * 9f + seed * 2f, k * 11f) - 0.5f) * 0.06f
                        + (j % 4 == 2 ? 0.02f : 0f);
                float rr = r * (1f + n * (j == rings ? 0.15f : 1f));
                v.Add(c + new Vector3(Mathf.Sin(a) * rr, y, Mathf.Cos(a) * rr));
            }
        }
        for (int j = 0; j < rings; j++)
            for (int i = 0; i < seg; i++)
            {
                int a = j * seg + i, b = j * seg + (i + 1) % seg, d = a + seg, e = b + seg;
                t.AddRange(new[] { a, b, d, b, e, d });
            }
        int centreIdx = v.Count; v.Add(c + Vector3.up * yTop);
        int top = rings * seg;
        for (int i = 0; i < seg; i++) t.AddRange(new[] { centreIdx, top + i, top + (i + 1) % seg });
        var mesh = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        mesh.SetVertices(v); mesh.SetTriangles(t, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
        var go = new GameObject(name); go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        // a big cliff wants the rock scan at its real scale, not a 4 m repeat (that read as stripes)
        var m = new Material(Mat(colour)) { name = name + "Rock" };
        if (m.HasProperty("_TileScale")) m.SetFloat("_TileScale", 3.5f);
        go.AddComponent<MeshRenderer>().sharedMaterial = m;
        go.AddComponent<MeshCollider>().sharedMesh = mesh;
        go.isStatic = true;
        return go;
    }

    static Mesh primCyl, primSphere;
    static Mesh PrimMesh(PrimitiveType type)
    {
        if (type == PrimitiveType.Cylinder && primCyl != null) return primCyl;
        if (type == PrimitiveType.Sphere && primSphere != null) return primSphere;
        var g = GameObject.CreatePrimitive(type); var m = g.GetComponent<MeshFilter>().sharedMesh; Kill(g);
        if (type == PrimitiveType.Cylinder) primCyl = m; else primSphere = m;
        return m;
    }

    /// <summary>A smooth, round solid (column, tower, dome) as its own object.</summary>
    static GameObject Round(string name, PrimitiveType type, Vector3 pos, Vector3 size, Color colour, Transform parent, bool collider = true)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name; go.transform.SetParent(parent, false);
        go.transform.position = pos; go.transform.localScale = size;
        go.GetComponent<MeshRenderer>().sharedMaterial = Mat(colour);
        if (!collider) Kill(go.GetComponent<Collider>());
        go.isStatic = true;
        return go;
    }

    /// <summary>A gable roof at any rotation (two slabs, ridge along local z), into the current merge.</summary>
    static void RoofAt(WardDetail d, Vector3 baseCentre, Quaternion rot, Vector3 size, Color colour)
    {
        d.Prism(baseCentre, new Vector3(size.x, size.y, size.z * 0.98f), colour * 0.85f, rot);
        float half = size.x * 0.5f, slope = Mathf.Atan2(size.y, half) * Mathf.Rad2Deg, slab = Mathf.Sqrt(half * half + size.y * size.y);
        for (int s = -1; s <= 1; s += 2)
            d.Box(baseCentre + rot * new Vector3(s * half * 0.5f, size.y * 0.5f + 0.1f, 0f), new Vector3(slab + 0.4f, 0.22f, size.z + 0.5f), colour, rot * Quaternion.Euler(0f, 0f, -s * slope));
    }

    static void BuildTiers(float cityRadius)
    {
        AssignTierSurfaces();
        GildmereWalk.Clear(); CrownWalk.Clear(); lamps = 0;
        GildmereCentre = cliffCentre;
        GildmereRadius = cliffRadius;
        CrownRadius = cliffRadius * 0.42f;
        Transform g = Group("UpperTiers");
        Reserve(cliffCentre, cliffRadius * 1.12f + 6f);
        // The Sunder Bulwark: one great craggy cliff from the ward floor up to Gildmere...
        RockFrustum("SunderBulwark", cliffCentre, cliffRadius * 1.12f, cliffRadius, -2f, GildmereY, CliffRock, 11, g);
        // ...and the Crownreach summit above it, in paler stone.
        RockFrustum("CrownSummit", cliffCentre, CrownRadius * 1.2f, CrownRadius, GildmereY - 1f, CrownreachY, SummitRock, 23, g);
        BuildGildmere(g);
        BuildCrownreach(g);
        BuildLifts(g);
    }

    // ------------------------------------------------------------------ Gildmere

    static void BuildGildmere(Transform parent)
    {
        Transform g = new GameObject("Gildmere").transform; g.SetParent(parent, false);
        Vector3 c = GildmereCentre; float y = GildmereY;
        float rIn = CrownRadius * 1.2f + 2f, rOut = GildmereRadius - 1f;
        float canalR = rIn + 4f, streetR = canalR + 7f, houseIn = streetR + 4f, houseOut = rOut - 6f;
        // paving over the whole terrace, a canal ring with low stone banks, and the street
        BeginMerge(g);
        var deco = new WardDetail();
        int n = 72;
        for (int i = 0; i < n; i++)
        {
            float a = (i + 0.5f) / n * 360f; Quaternion r = Quaternion.Euler(0f, a, 0f);
            float seg = 2f * Mathf.PI / n * 1.04f;
            deco.Box(c + r * new Vector3(0f, y + 0.03f, (streetR)), new Vector3(seg * streetR, 0.06f, 6f), Paving, r);
            deco.Box(c + r * new Vector3(0f, y + 0.02f, (rOut + houseOut) * 0.5f + 1f), new Vector3(seg * rOut, 0.05f, rOut - houseOut + 2f), Paving, r);
            // the canal: two banks, water between
            Box("CanalBank", c + r * new Vector3(0f, y + 0.45f, canalR - 2.2f), new Vector3(seg * canalR, 0.9f, 0.6f), PilasterStone, g, r);
            Box("CanalBank", c + r * new Vector3(0f, y + 0.45f, canalR + 2.2f), new Vector3(seg * canalR, 0.9f, 0.6f), PilasterStone, g, r);
            // the rampart along the lip: merlons every other segment
            Box("Rampart", c + r * new Vector3(0f, y + 1.6f, rOut - 0.4f), new Vector3(seg * rOut, 3.2f, 1.6f), WallStone, g, r);
            if (i % 2 == 0) Box("Merlon", c + r * new Vector3(0f, y + 3.8f, rOut - 0.4f), new Vector3(seg * rOut * 0.5f, 1.2f, 1.6f), WallStone, g, r);
        }
        EndMerge("GildmereGround");
        deco.Build(g, "GildmerePaving", true, false);
        Water("Canal", c + Vector3.up * (y + 0.25f), canalR, 3.8f, g);
        // four little bridges over the canal
        for (int b = 0; b < 4; b++)
        {
            Quaternion r = Quaternion.Euler(0f, 45f + b * 90f, 0f);
            Box("Bridge", c + r * new Vector3(0f, y + 0.75f, canalR), new Vector3(4f, 0.4f, 5.2f), PilasterStone, g, r);
            for (int s = -1; s <= 1; s += 2) Box("BridgeRail", c + r * new Vector3(s * 1.9f, y + 1.3f, canalR), new Vector3(0.25f, 0.8f, 5.2f), PilasterStone, g, r);
        }
        // The market square faces the city (south). Townhouses round the rest; terrace gardens in the east.
        float marketA = GateAngle, gardenA = 90f;
        BeginMerge(g);
        var trim = new WardDetail();
        float circ = 2f * Mathf.PI * (houseIn + houseOut) * 0.5f;
        int houses = Mathf.FloorToInt(circ / 13f);
        for (int i = 0; i < houses; i++)
        {
            float a = i / (float)houses * 360f + 3f;
            if (Mathf.Abs(Mathf.DeltaAngle(a, marketA)) < 26f) continue;
            if (Mathf.Abs(Mathf.DeltaAngle(a, gardenA)) < 18f) continue;
            Quaternion r = Quaternion.Euler(0f, a, 0f);
            float depth = Mathf.Min(10f, houseOut - houseIn), w = R(9f, 11f), h = R(8.5f, 12.5f);
            Vector3 p = c + r * new Vector3(0f, y, (houseIn + houseOut) * 0.5f);
            Stonehouse(trim, g, p, r * Quaternion.Euler(0f, 180f, 0f), w, depth, h);   // fronts face the street (inwards)
            GildmereWalk.Add(c + r * new Vector3(0f, y + 0.1f, streetR + R(-2f, 2f)));
        }
        EndMerge("GildmereHouses");
        trim.Build(g, "GildmereTrim", true);
        BuildMarketSquare(g, c, y, marketA, houseIn, houseOut);
        BuildTerraceGarden(g, c, y, gardenA, houseIn, houseOut);
        // trees between the canal and the summit cliff
        for (int i = 0; i < 18; i++)
        {
            Quaternion r = Quaternion.Euler(0f, i * 20f + 7f, 0f);
            LeafyTree(c + r * new Vector3(0f, y, (rIn + canalR - 2.2f) * 0.5f), g, R(6f, 8f));
        }
        for (int i = 0; i < 24; i++) GildmereWalk.Add(c + Quaternion.Euler(0f, i * 15f, 0f) * new Vector3(0f, y + 0.1f, (houseOut + rOut) * 0.5f));
    }

    /// <summary>A detached stone townhouse: plinth, string courses, tall windows with stone frames, a slate roof, chimneys.</summary>
    static void Stonehouse(WardDetail trim, Transform g, Vector3 p, Quaternion r, float w, float d, float h)
    {
        Color stone = Pick(TownStone), roof = Pick(Slate);
        Box("Townhouse", p + Vector3.up * h * 0.5f, new Vector3(w, h, d), stone, g, r);
        Box("Plinth", p + Vector3.up * 0.5f, new Vector3(w + 0.3f, 1f, d + 0.3f), FoundationStone, g, r, collider: false);
        float roofH = R(3.5f, 5f);
        var roofGo = new GameObject("TownhouseRoof"); roofGo.transform.SetParent(g, false); roofGo.transform.SetPositionAndRotation(p + Vector3.up * h, r * Quaternion.Euler(0f, 90f, 0f));
        roofGo.transform.localScale = new Vector3(d + 0.6f, roofH, w + 0.6f);
        var mc = roofGo.AddComponent<MeshCollider>(); mc.sharedMesh = Prism(); mc.convex = true;
        RoofAt(mergeInto, p + Vector3.up * h, r * Quaternion.Euler(0f, 90f, 0f), new Vector3(d + 0.6f, roofH, w + 0.6f), roof);
        int floors = Mathf.Max(2, Mathf.RoundToInt(h / 3.6f));
        float fh = h / floors;
        for (int f = 0; f < floors; f++)
        {
            float fy = f * fh;
            if (f > 0) trim.Box(p + r * new Vector3(0f, fy, d * 0.5f + 0.08f), new Vector3(w + 0.1f, 0.22f, 0.18f), PilasterStone, r);   // string course
            int wins = Mathf.Max(2, Mathf.RoundToInt(w / 3.2f));
            for (int k = 0; k < wins; k++)
            {
                float wx = -w * 0.5f + (k + 0.5f) * w / wins;
                if (f == 0 && k == wins / 2)
                {   // the front door, panelled, with a stone surround and a step
                    trim.Box(p + r * new Vector3(wx, 1.35f, d * 0.5f + 0.05f), new Vector3(1.4f, 2.7f, 0.12f), DarkTimber, r);
                    trim.Box(p + r * new Vector3(wx, 2.85f, d * 0.5f + 0.1f), new Vector3(1.9f, 0.3f, 0.2f), PilasterStone, r);
                    trim.Box(p + r * new Vector3(wx, 0.12f, d * 0.5f + 0.5f), new Vector3(2f, 0.24f, 0.8f), PilasterStone, r);
                    continue;
                }
                Vector3 wc = p + r * new Vector3(wx, fy + fh * 0.55f, d * 0.5f + 0.05f);
                trim.Box(wc, new Vector3(1.05f, fh * 0.52f, 0.1f), WindowColour, r);
                trim.Box(wc + r * new Vector3(0f, -fh * 0.29f, 0.06f), new Vector3(1.35f, 0.16f, 0.22f), PilasterStone, r);   // sill
                trim.Box(wc + r * new Vector3(0f, fh * 0.29f, 0.06f), new Vector3(1.35f, 0.2f, 0.18f), PilasterStone, r);    // lintel
                trim.Box(wc + r * new Vector3(0f, 0f, 0.03f), new Vector3(0.08f, fh * 0.52f, 0.06f), PilasterStone, r);     // mullion
            }
        }
        // quoins and chimneys
        for (int s = -1; s <= 1; s += 2)
            for (float qy = 0.6f; qy < h; qy += 1.1f)
                trim.Box(p + r * new Vector3(s * (w * 0.5f - 0.3f), qy, d * 0.5f + 0.06f), new Vector3(0.7f, 0.5f, 0.14f), PilasterStone, r);
        float cx = R(-w * 0.3f, w * 0.3f);
        Box("Chimney", p + r * new Vector3(cx, h + roofH * 0.6f, 0f), new Vector3(0.9f, roofH * 1.3f, 0.9f), ChimneyStone, g, r, collider: false);
        // a flower box under some windows
        if (rng.NextDouble() < 0.5) trim.Box(p + r * new Vector3(0f, fh + 0.2f, d * 0.5f + 0.35f), new Vector3(w * 0.6f, 0.3f, 0.4f), Pick(FlowerCols), r);
    }

    static void BuildMarketSquare(Transform g, Vector3 c, float y, float angle, float rIn, float rOut)
    {
        Quaternion r = Quaternion.Euler(0f, angle, 0f);
        Vector3 sq = c + r * new Vector3(0f, y, (rIn + rOut) * 0.5f);
        // bell tower at the back of the square
        Vector3 bt = c + r * new Vector3(0f, y, rIn + 1f);
        Box("BellTower", bt + Vector3.up * 14f, new Vector3(5f, 28f, 5f), Pick(TownStone), g, r);
        Box("BellChamber", bt + Vector3.up * 30f, new Vector3(5.6f, 4f, 5.6f), PilasterStone, g, r);
        var spire = new GameObject("BellSpire"); spire.transform.SetParent(g, false);
        Pyramid(spire.transform, bt + Vector3.up * 32f, new Vector3(5.8f, 7f, 5.8f), Pick(Slate));
        // fountain
        Round("Fountain", PrimitiveType.Cylinder, sq + Vector3.up * 0.4f, new Vector3(6f, 0.4f, 6f), PilasterStone, g);
        Water("FountainWater", sq + Vector3.up * 0.82f, 0f, 2.7f, g);
        Round("FountainColumn", PrimitiveType.Cylinder, sq + Vector3.up * 1.8f, new Vector3(0.6f, 1.4f, 0.6f), PilasterStone, g);
        // market stalls with striped awnings
        var clutter = new WardDetail();
        for (int i = 0; i < 8; i++)
        {
            float a = angle + (i - 3.5f) * 6f;
            Quaternion sr = Quaternion.Euler(0f, a, 0f);
            Vector3 p = c + sr * new Vector3(0f, y, rOut - 3f);
            Box("Stall", p + Vector3.up * 0.5f, new Vector3(3.6f, 1f, 1.8f), Wood, g, sr);
            Box("Awning", p + Vector3.up * 2.6f, new Vector3(4.2f, 0.12f, 2.6f), Pick(Cloth), g, sr * Quaternion.Euler(-10f, 0f, 0f), collider: false);
            for (int k = 0; k < 4; k++) clutter.Box(p + sr * new Vector3(R(-1.4f, 1.4f), 1.15f, R(-0.5f, 0.5f)), new Vector3(R(0.3f, 0.6f), R(0.2f, 0.4f), R(0.3f, 0.5f)), Pick(Cloth), sr);
            GildmereWalk.Add(p + sr * new Vector3(0f, 0.1f, -2.4f));
        }
        clutter.Build(g, "MarketGoods", true, false);
        for (int i = 0; i < 10; i++) GildmereWalk.Add(sq + new Vector3(R(-8f, 8f), 0.1f, R(-6f, 6f)));
    }

    static void BuildTerraceGarden(Transform g, Vector3 c, float y, float angle, float rIn, float rOut)
    {
        var d = new WardDetail();
        for (int i = 0; i < 3; i++)
        {
            Quaternion r = Quaternion.Euler(0f, angle + (i - 1) * 8f, 0f);
            Vector3 p = c + r * new Vector3(0f, y, (rIn + rOut) * 0.5f);
            d.Box(p + Vector3.up * 0.05f, new Vector3(8f, 0.1f, rOut - rIn), Lawn, r);
            for (int s = -1; s <= 1; s += 2) d.Box(p + r * new Vector3(s * 4.2f, 0.55f, 0f), new Vector3(0.8f, 1.1f, rOut - rIn - 1f), Hedge, r);
            LeafyTree(p + r * new Vector3(0f, 0f, R(-2f, 2f)), g, R(5f, 7f));
            GildmereWalk.Add(p + Vector3.up * 0.1f);
        }
        d.Build(g, "TerraceGarden", true, false);
    }

    /// <summary>Still water: a ring (canal) or, with rInner 0, a disc of width = radius (a fountain basin).</summary>
    static void Water(string name, Vector3 centre, float rMid, float width, Transform parent)
    {
        const int seg = 96;
        var v = new List<Vector3>(); var t = new List<int>();
        float r0 = rMid <= 0f ? 0f : rMid - width * 0.5f, r1 = rMid <= 0f ? width : rMid + width * 0.5f;
        for (int i = 0; i <= seg; i++)
        {
            float a = i / (float)seg * Mathf.PI * 2f;
            Vector3 dir = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
            v.Add(dir * r0); v.Add(dir * r1);
            if (i < seg) { int b = i * 2; t.AddRange(new[] { b, b + 1, b + 2, b + 2, b + 1, b + 3 }); }
        }
        var mesh = new Mesh { name = name }; mesh.SetVertices(v); mesh.SetTriangles(t, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
        var go = new GameObject(name); go.transform.SetParent(parent, false); go.transform.position = centre;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        if (waterMat == null)
        {
            waterMat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "TierWater" };
            waterMat.SetColor("_BaseColor", new Color(0.10f, 0.16f, 0.17f)); waterMat.SetFloat("_Smoothness", 0.95f);
        }
        var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = waterMat; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }
    static Material waterMat;

    // ------------------------------------------------------------------ Crownreach

    static void BuildCrownreach(Transform parent)
    {
        Transform g = new GameObject("Crownreach").transform; g.SetParent(parent, false);
        Vector3 c = GildmereCentre + Vector3.up * CrownreachY;
        float R0 = CrownRadius;
        // white paving, a balustrade round the edge with golden lamps
        var pave = new WardDetail();
        pave.AddMesh(PrimMesh(PrimitiveType.Cylinder), c + Vector3.up * 0.04f, Quaternion.identity, new Vector3(R0 * 2f - 0.5f, 0.04f, R0 * 2f - 0.5f), MarbleShade);
        pave.Build(g, "CrownPaving", true, false);
        BeginMerge(g);
        int n = 48;
        for (int i = 0; i < n; i++)
        {
            float a = (i + 0.5f) / n * 360f; Quaternion r = Quaternion.Euler(0f, a, 0f);
            Box("Balustrade", c + r * new Vector3(0f, 0.6f, R0 - 0.5f), new Vector3(2f * Mathf.PI * R0 / n * 1.04f, 1.2f, 0.4f), Marble, g, r);
            if (i % 4 == 0) Lamp(g, c + r * new Vector3(0f, 0f, R0 - 1.6f));
        }
        EndMerge("Balustrade");
        // The Crown Palace, facing south over the city
        Quaternion pr = Quaternion.Euler(0f, GateAngle, 0f);
        Vector3 pc = c + pr * new Vector3(0f, 0f, -R0 * 0.18f);   // a little north of centre, the forecourt in front
        Palace(g, pc, pr);
        // The Senate Hall to the east, mansions to the west, two spires behind with a sky bridge
        Quaternion er = Quaternion.Euler(0f, GateAngle + 90f, 0f);
        // either side of the forecourt, facing it (clear of the palace's towers)
        Vector3 sp = c + Quaternion.Euler(0f, 128f, 0f) * new Vector3(0f, 0f, R0 * 0.6f), mp = c + Quaternion.Euler(0f, 232f, 0f) * new Vector3(0f, 0f, R0 * 0.6f);
        SenateHall(g, sp, Quaternion.LookRotation(Flat(c - sp)));
        Mansion(g, mp, Quaternion.LookRotation(Flat(c - mp)));
        Vector3 s1 = c + Quaternion.Euler(0f, -28f, 0f) * new Vector3(0f, 0f, R0 * 0.72f), s2 = c + Quaternion.Euler(0f, 28f, 0f) * new Vector3(0f, 0f, R0 * 0.72f);
        Spire(g, s1, 46f); Spire(g, s2, 40f);
        Vector3 bridgeY = Vector3.up * 30f;
        Vector3 mid = (s1 + s2) * 0.5f + bridgeY;
        Box("SkyBridge", mid, new Vector3(1.8f, 0.6f, Vector3.Distance(s1, s2) - 5f), Marble, g, Quaternion.LookRotation(s2 - s1));
        for (int s = -1; s <= 1; s += 2) Box("SkyBridgeRail", mid + Quaternion.LookRotation(s2 - s1) * new Vector3(s * 0.85f, 0.7f, 0f), new Vector3(0.12f, 0.8f, Vector3.Distance(s1, s2) - 5f), Gold, g, Quaternion.LookRotation(s2 - s1), collider: false);
        // the forecourt garden and fountain
        Vector3 fc = c + pr * new Vector3(0f, 0f, R0 * 0.45f);
        Round("CrownFountain", PrimitiveType.Cylinder, fc + Vector3.up * 0.45f, new Vector3(7f, 0.45f, 7f), Marble, g);
        Water("CrownFountainWater", fc + Vector3.up * 0.92f, 0f, 3.2f, g);
        Round("CrownFountainStatue", PrimitiveType.Cylinder, fc + Vector3.up * 2.4f, new Vector3(0.9f, 2f, 0.9f), Gold, g);
        for (int s = -1; s <= 1; s += 2)
        {
            var hd = new WardDetail();
            hd.Box(fc + pr * new Vector3(s * 7f, 0.6f, 0f), new Vector3(1f, 1.2f, 9f), Hedge, pr);
            hd.Build(g, "ForecourtHedge", true, false);
        }
        for (int i = 0; i < 30; i++)
        {
            float a = R(0f, 360f), rr = R(4f, R0 - 4f);
            Vector3 p = c + Quaternion.Euler(0f, a, 0f) * new Vector3(0f, 0.1f, rr);
            if (Vector3.Distance(Flat(p), Flat(pc)) < 17f) continue;
            CrownWalk.Add(p);
        }
        for (int i = 0; i < 8; i++) CrownWalk.Add(fc + new Vector3(R(-6f, 6f), 0.1f, R(-6f, 6f)));
    }

    static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

    static void Lamp(Transform g, Vector3 p)
    {
        Box("LampPost", p + Vector3.up * 2f, new Vector3(0.18f, 4f, 0.18f), Gold, g, collider: false);
        Box("LampHead", p + Vector3.up * 4.15f, new Vector3(0.5f, 0.55f, 0.5f), new Color(1f, 0.9f, 0.6f, 0f), g, collider: false);
        if (lamps < 10)
        {
            lamps++;
            var l = new GameObject("GoldenLamp").AddComponent<Light>(); l.transform.SetParent(g, false); l.transform.position = p + Vector3.up * 4.1f;
            l.type = LightType.Point; l.color = new Color(1f, 0.78f, 0.45f); l.range = 14f; l.intensity = 2.2f; l.shadows = LightShadows.None;
            l.gameObject.AddComponent<NightLamp>();
        }
    }
    static int lamps;

    /// <summary>The Crown Palace: a white marble block with a colonnaded portico, a great gilded dome on a drum,
    /// two corner towers with domed tops and spires, tall windows, a crimson and gold banner.</summary>
    static void Palace(Transform g, Vector3 p, Quaternion r)
    {
        float W = 30f, D = 17f, H = 15f;
        BeginMerge(g);
        var trim = new WardDetail();
        Box("Palace", p + Vector3.up * H * 0.5f, new Vector3(W, H, D), Marble, g, r);
        Box("PalacePlinth", p + Vector3.up * 0.75f, new Vector3(W + 2f, 1.5f, D + 2f), MarbleShade, g, r);
        Box("PalaceCornice", p + Vector3.up * (H + 0.5f), new Vector3(W + 1.2f, 1f, D + 1.2f), MarbleShade, g, r);
        trim.Box(p + Vector3.up * (H + 0.02f), new Vector3(W + 1.3f, 0.25f, D + 1.3f), Gold, r);
        // tall windows, two floors, front and back
        for (int side = -1; side <= 1; side += 2)
            for (int f = 0; f < 2; f++)
                for (int k = 0; k < 9; k++)
                {
                    float wx = -W * 0.5f + (k + 0.5f) * W / 9f;
                    if (side == 1 && f == 0 && Mathf.Abs(wx) < 4f) continue;   // the great door
                    Vector3 wc = p + r * new Vector3(wx, 4f + f * 6.5f, side * (D * 0.5f + 0.05f));
                    trim.Box(wc, new Vector3(1.4f, 4f, 0.1f), WindowColour, r);
                    trim.Box(wc + r * new Vector3(0f, 2.3f, side * 0.08f), new Vector3(2f, 0.35f, 0.2f), Gold, r);
                }
        // the portico: steps, eight columns, a pediment
        Vector3 front = p + r * new Vector3(0f, 0f, D * 0.5f);
        for (int st = 0; st < 4; st++) Box("PalaceStep", front + r * new Vector3(0f, 0.2f + st * 0.4f, 6f - st * 0.9f), new Vector3(18f, 0.4f, 1f), MarbleShade, g, r);
        Box("Portico", front + r * new Vector3(0f, 1.7f, 3f), new Vector3(16f, 0.4f, 6f), MarbleShade, g, r);
        Box("PorticoRoof", front + r * new Vector3(0f, 12.6f, 3f), new Vector3(17f, 1.2f, 7f), Marble, g, r);
        mergeInto.Prism(front + r * new Vector3(0f, 13.2f, 3f), new Vector3(7f, 3f, 17f), Marble, r * Quaternion.Euler(0f, 90f, 0f));   // pediment: ridge across the front
        trim.Box(front + r * new Vector3(0f, 6f, 0.15f), new Vector3(5f, 8f, 0.2f), Gold * 0.7f, r);   // the great door, bronze
        EndMerge("PalaceShell");
        trim.Build(g, "PalaceTrim", true);
        for (int k = 0; k < 8; k++)
        {
            float x = -7f + k * 2f;
            Round("Column", PrimitiveType.Cylinder, front + r * new Vector3(x, 1.9f + 5.1f, 5.5f), new Vector3(1.1f, 5.1f, 1.1f), Marble, g);
            Round("ColumnCap", PrimitiveType.Cylinder, front + r * new Vector3(x, 12f, 5.5f), new Vector3(1.5f, 0.2f, 1.5f), Gold, g, false);
        }
        // the drum and the great dome
        Vector3 top = p + Vector3.up * (H + 1f);
        Round("DomeDrum", PrimitiveType.Cylinder, top + Vector3.up * 3f, new Vector3(13f, 3f, 13f), Marble, g);
        for (int k = 0; k < 16; k++)
        {
            Quaternion q = Quaternion.Euler(0f, k * 22.5f, 0f);
            Box("DrumWindow", top + Vector3.up * 3f + q * new Vector3(0f, 0f, 6.55f), new Vector3(0.9f, 2.6f, 0.1f), WindowColour, g, q, collider: false);
        }
        Round("Dome", PrimitiveType.Sphere, top + Vector3.up * 6f, new Vector3(12.6f, 13f, 12.6f), Gold, g);
        Round("DomeLantern", PrimitiveType.Cylinder, top + Vector3.up * 13f, new Vector3(2f, 1.2f, 2f), Marble, g);
        Round("DomeLanternCap", PrimitiveType.Sphere, top + Vector3.up * 14.6f, new Vector3(2.2f, 2.2f, 2.2f), Gold, g);
        Box("DomeSpire", top + Vector3.up * 17.5f, new Vector3(0.25f, 4f, 0.25f), Gold, g, collider: false);
        // corner towers with domed caps
        for (int s = -1; s <= 1; s += 2)
        {
            Vector3 tp = p + r * new Vector3(s * (W * 0.5f + 1.5f), 0f, D * 0.5f - 1f);
            Round("PalaceTower", PrimitiveType.Cylinder, tp + Vector3.up * 13f, new Vector3(6f, 13f, 6f), Marble, g);
            Round("PalaceTowerRing", PrimitiveType.Cylinder, tp + Vector3.up * 26.2f, new Vector3(6.6f, 0.3f, 6.6f), Gold, g, false);
            Round("PalaceTowerDome", PrimitiveType.Sphere, tp + Vector3.up * 27f, new Vector3(6f, 6f, 6f), RoyalBlue, g);
            Box("PalaceTowerSpire", tp + Vector3.up * 32f, new Vector3(0.2f, 5f, 0.2f), Gold, g, collider: false);
            Box("Banner", tp + Vector3.up * 33.2f + r * new Vector3(s * 0.9f, 0f, 0f), new Vector3(1.6f, 1f, 0.05f), Crimson, g, r, collider: false);
            for (int f = 0; f < 3; f++) Box("TowerWindow", tp + Vector3.up * (6f + f * 6.5f) + r * new Vector3(0f, 0f, 3.02f), new Vector3(0.9f, 2.6f, 0.1f), WindowColour, g, r, collider: false);
        }
        PalaceDoor = front + r * new Vector3(0f, 1.9f, 6.5f);
        ThroneSpot = front + r * new Vector3(0f, 1.95f, 2.5f);   // under the portico, where the Queen appears
        // keep the townsfolk out of the palace's footprint
        CrownWalk.Add(PalaceDoor + r * new Vector3(-6f, 0f, 3f)); CrownWalk.Add(PalaceDoor + r * new Vector3(6f, 0f, 3f));
    }

    static void SenateHall(Transform g, Vector3 p, Quaternion r)
    {
        BeginMerge(g);
        var trim = new WardDetail();
        Box("SenateHall", p + Vector3.up * 6f, new Vector3(14f, 12f, 11f), Marble, g, r);
        Box("SenateCornice", p + Vector3.up * 12.4f, new Vector3(14.8f, 0.8f, 11.8f), MarbleShade, g, r);
        for (int k = 0; k < 5; k++) trim.Box(p + r * new Vector3(-5f + k * 2.5f, 6.5f, 5.55f), new Vector3(1.2f, 6f, 0.1f), WindowColour, r);
        for (int st = 0; st < 3; st++) Box("SenateStep", p + r * new Vector3(0f, 0.2f + st * 0.4f, 7.2f - st * 0.8f), new Vector3(10f, 0.4f, 1f), MarbleShade, g, r);
        EndMerge("SenateShell");
        trim.Build(g, "SenateTrim", true);
        Round("SenateDrum", PrimitiveType.Cylinder, p + Vector3.up * 14f, new Vector3(7f, 1.6f, 7f), Marble, g);
        Round("SenateDome", PrimitiveType.Sphere, p + Vector3.up * 15.5f, new Vector3(7f, 6.5f, 7f), MarbleShade, g);
        for (int k = 0; k < 4; k++) Round("SenateColumn", PrimitiveType.Cylinder, p + r * new Vector3(-4.5f + k * 3f, 5f, 6.4f), new Vector3(0.8f, 5f, 0.8f), Marble, g);
    }

    static void Mansion(Transform g, Vector3 p, Quaternion r)
    {
        BeginMerge(g);
        var trim = new WardDetail();
        float W = R(11f, 14f), D = R(9f, 11f), H = R(11f, 14f);
        Box("Mansion", p + Vector3.up * H * 0.5f, new Vector3(W, H, D), Marble, g, r);
        RoofAt(mergeInto, p + Vector3.up * H, r, new Vector3(W + 0.8f, 4.5f, D + 0.8f), RoyalBlue);
        var roofGo = new GameObject("MansionRoof"); roofGo.transform.SetParent(g, false); roofGo.transform.SetPositionAndRotation(p + Vector3.up * H, r);
        roofGo.transform.localScale = new Vector3(W + 0.8f, 4.5f, D + 0.8f); var mc = roofGo.AddComponent<MeshCollider>(); mc.sharedMesh = Prism(); mc.convex = true;
        for (int f = 0; f < 3; f++)
            for (int k = 0; k < 4; k++)
            {
                Vector3 wc = p + r * new Vector3(-W * 0.5f + (k + 0.5f) * W / 4f, 2.2f + f * (H / 3f), D * 0.5f + 0.05f);
                trim.Box(wc, new Vector3(1.2f, 2.4f, 0.1f), WindowColour, r);
                trim.Box(wc + r * new Vector3(0f, 1.4f, 0.06f), new Vector3(1.6f, 0.22f, 0.18f), Gold, r);
            }
        trim.Box(p + r * new Vector3(0f, H * 0.33f, D * 0.5f + 0.8f), new Vector3(W * 0.5f, 0.25f, 1.6f), MarbleShade, r);   // balcony
        trim.Box(p + r * new Vector3(0f, H * 0.33f + 0.55f, D * 0.5f + 1.55f), new Vector3(W * 0.5f, 0.85f, 0.12f), Gold, r);
        EndMerge("MansionShell");
        trim.Build(g, "MansionTrim", true);
        CrownWalk.Add(p + r * new Vector3(0f, 0.1f, D * 0.5f + 3f));
    }

    static void Spire(Transform g, Vector3 p, float h)
    {
        Round("Spire", PrimitiveType.Cylinder, p + Vector3.up * h * 0.5f, new Vector3(5f, h * 0.5f, 5f), Marble, g);
        Round("SpireRing", PrimitiveType.Cylinder, p + Vector3.up * h, new Vector3(5.8f, 0.3f, 5.8f), Gold, g, false);
        var cap = new GameObject("SpireCap"); cap.transform.SetParent(g, false);
        Pyramid(cap.transform, p + Vector3.up * (h + 0.3f), new Vector3(5f, 9f, 5f), RoyalBlue);
        Box("SpireTip", p + Vector3.up * (h + 11f), new Vector3(0.18f, 4f, 0.18f), Gold, g, collider: false);
        for (int f = 0; f < 5; f++)
        {
            Quaternion q = Quaternion.Euler(0f, f * 73f, 0f);
            Box("SpireWindow", p + Vector3.up * (5f + f * h / 6f) + q * new Vector3(0f, 0f, 2.52f), new Vector3(0.7f, 2f, 0.1f), WindowColour, g, q, collider: false);
        }
    }

    // ------------------------------------------------------------------ lifts between tiers

    static void BuildLifts(Transform g)
    {
        Vector3 c = GildmereCentre;
        // Ashmarch -> Gildmere: two crane towers on the cliff face that looks over the city
        foreach (float a in new[] { 160f, 200f })
        {
            Quaternion q = Quaternion.Euler(0f, a, 0f);
            Vector3 p = c + q * new Vector3(0f, 0f, GildmereRadius * 1.12f + 2.5f);
            Box("LiftFrame", p + Vector3.up * (GildmereY * 0.5f + 2f), new Vector3(2.6f, GildmereY + 4f, 2.6f), DarkTimber, g, q);
            Box("LiftArm", p + Vector3.up * (GildmereY + 4f) + q * new Vector3(0f, 0f, -4f), new Vector3(1.6f, 1.6f, 11f), DarkTimber, g, q);
            Box("LiftCage", p + Vector3.up * 1.6f + q * new Vector3(0f, 0f, 2.2f), new Vector3(2.6f, 3.2f, 2.6f), Wood, g, q);
        }
        // Gildmere -> Crownreach: the Spire Gate lift on the summit's south face
        {
            Quaternion q = Quaternion.Euler(0f, GateAngle, 0f);
            Vector3 p = c + q * new Vector3(0f, 0f, CrownRadius * 1.2f + 2f);
            float hh = CrownreachY - GildmereY;
            Box("SpireGateLift", p + Vector3.up * (GildmereY + hh * 0.5f + 1f), new Vector3(2.4f, hh + 2f, 2.4f), Marble, g, q);
            Box("SpireGateArm", p + Vector3.up * (CrownreachY + 2f) + q * new Vector3(0f, 0f, -3f), new Vector3(1.4f, 1.4f, 8f), Gold, g, q, collider: false);
            Box("SpireGateGuardhouse", p + Vector3.up * (GildmereY + 2f) + q * new Vector3(0f, 0f, 4f), new Vector3(5f, 4f, 4f), Marble, g, q);
        }
    }

    // ------------------------------------------------------------------ Ashmarch: the slums

    /// <summary>Shanty towns packed against the foot of the wall: lean-to shacks of mismatched boards and rusted roofing,
    /// leaning on each other, laundry strung between them, cooking smoke, mud underfoot.</summary>
    static void BuildSlums(float cityRadius)
    {
        AshmarchWalk.Clear();
        Transform g = Group("Slums");
        float rWall = cityRadius - 4f;
        var d = new WardDetail();
        int clusters = 0;
        for (int tries = 0; tries < 400 && clusters < 14; tries++)
        {
            float a = R(0f, 360f);
            if (Mathf.Abs(Mathf.DeltaAngle(a, GateAngle)) < 12f) continue;
            Vector3 centre = Quaternion.Euler(0f, a, 0f) * new Vector3(0f, 0f, R(rWall - 26f, rWall - 12f));
            if (IsReserved(centre, 9f)) continue;
            if (Vector3.Distance(Flat(centre), Flat(cliffCentre)) < cliffRadius * 1.25f) continue;
            clusters++;
            Reserve(centre, 12f);
            // a mud yard
            d.Box(centre + Vector3.up * 0.03f, new Vector3(24f, 0.05f, 20f), Mud * 0.72f, Quaternion.Euler(0f, a, 0f));
            int shacks = rng.Next(7, 13);
            for (int s = 0; s < shacks; s++)
            {
                Vector2 o = Random2(11f);
                Vector3 p = centre + new Vector3(o.x, 0f, o.y);
                if (p.magnitude > rWall - 3f) continue;
                Shack(d, g, p, Quaternion.Euler(0f, a + R(-25f, 25f) + (rng.NextDouble() < 0.5 ? 0f : 90f), 0f));
            }
            if (rng.NextDouble() < 0.7) { var sm = Smoke(centre + Vector3.up * 0.8f); sm.transform.SetParent(g, true); Box("FireBarrel", centre + Vector3.up * 0.5f, new Vector3(0.7f, 1f, 0.7f), DarkTimber, g); }
            for (int k = 0; k < 3; k++)
            {
                Vector3 p0 = centre + new Vector3(R(-8f, 8f), 2.6f, R(-8f, 8f)), p1 = p0 + new Vector3(R(-6f, 6f), R(-0.4f, 0.4f), R(-6f, 6f));
                LaundryLine(d, p0, p1);
            }
            for (int k = 0; k < 5; k++) AshmarchWalk.Add(centre + new Vector3(R(-9f, 9f), 0.05f, R(-9f, 9f)));
        }
        d.Build(g, "SlumShacks", true, false);
        // walking routes along every ring lane, a point every ~7 m
        foreach (float rr0 in RingRadii)
        {
            float rr = rr0 * (cityRadius / 240f);
            int pts = Mathf.RoundToInt(2f * Mathf.PI * rr / 7f);
            for (int i = 0; i < pts; i++)
            {
                Vector3 p = Quaternion.Euler(0f, i * 360f / pts, 0f) * new Vector3(0f, 0.05f, rr + R(-2f, 2f));
                if (Vector3.Distance(Flat(p), Flat(cliffCentre)) < cliffRadius * 1.2f + 4f) continue;
                AshmarchWalk.Add(p);
            }
        }
    }

    static void Shack(WardDetail d, Transform g, Vector3 p, Quaternion r)
    {
        float w = R(3f, 4.6f), l = R(3f, 4.2f), hBack = R(2.2f, 2.7f), hFront = hBack + R(0.5f, 1f);
        Color board = Pick(Rags);
        // walls (one solid box for the collider), then patched planks over them
        Box("Shack", p + Vector3.up * hBack * 0.5f, new Vector3(w, hBack, l), board, g, r);
        for (int k = 0; k < 5; k++) d.Box(p + r * new Vector3(R(-w * 0.45f, w * 0.45f), R(0.4f, hBack - 0.3f), l * 0.5f + 0.03f), new Vector3(R(0.6f, 1.6f), R(0.18f, 0.35f), 0.05f), Pick(Rags) * R(0.85f, 1.1f), r);
        d.Box(p + r * new Vector3(w * 0.15f, 0.95f, l * 0.5f + 0.06f), new Vector3(0.9f, 1.9f, 0.06f), DarkTimber, r);   // door
        // a single sloping roof of rusted sheets, overhanging, a little skew
        float slope = Mathf.Atan2(hFront - hBack, l) * Mathf.Rad2Deg;
        Vector3 rc = p + r * new Vector3(0f, (hBack + hFront) * 0.5f + 0.08f, 0f);
        Quaternion rr = r * Quaternion.Euler(-slope + R(-3f, 3f), 0f, R(-4f, 4f));
        d.Box(rc, new Vector3(w + 0.7f, 0.08f, l + 0.8f), RustRoof * R(0.8f, 1.15f), rr);
        d.Box(rc + rr * new Vector3(R(-0.5f, 0.5f), 0.06f, R(-0.5f, 0.5f)), new Vector3(R(0.8f, 1.5f), 0.04f, R(0.8f, 1.4f)), OldBoard, rr);   // patch
        if (rng.NextDouble() < 0.35) d.Box(p + r * new Vector3(w * 0.5f + 0.5f, 0.4f, 0f), new Vector3(0.8f, 0.8f, 0.8f), Wood, r);
    }

    static void LaundryLine(WardDetail d, Vector3 a, Vector3 b)
    {
        Vector3 dir = b - a; float len = dir.magnitude; if (len < 1f) return;
        Quaternion q = Quaternion.LookRotation(dir);
        d.Box((a + b) * 0.5f, new Vector3(0.03f, 0.03f, len), DarkTimber, q);
        for (float t = 0.8f; t < len - 0.6f; t += R(0.9f, 1.4f))
            d.Box(a + dir / len * t - Vector3.up * 0.4f, new Vector3(R(0.4f, 0.8f), R(0.5f, 0.8f), 0.03f), Pick(Cloth) * R(0.7f, 0.95f), q * Quaternion.Euler(0f, 90f, 0f));
    }
}

/// <summary>Golden lamps on Crownreach: lit at night, out by day.</summary>
public class NightLamp : MonoBehaviour
{
    Light l; float baseI;
    void Awake() { l = GetComponent<Light>(); baseI = l.intensity; }
    void Update() { if (l != null) l.intensity = baseI * Mathf.Clamp01(DayNightCycle.Night * 1.5f); }
}
