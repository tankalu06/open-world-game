using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Builds the Outer Ward, the lower-tier (Ashmarch) district from the brief: a dense walled town of
/// terraced houses and steep roofs in rings of streets around a market, a paved avenue to the gate,
/// churches with bell towers, an arcaded square, laundry and chimney smoke, then a belt of meadows,
/// fields, farms and pine woods at the foot of the 60 m pale-stone Ringwall (patched and under repair
/// in places), with the Sunder Bulwark cliff rising to the north towards the upper tiers.
/// Called by GreyboxCity when "Outer Ward Style" is on. Everything is original procedural art.
/// </summary>
public static partial class OuterWard
{
    // Palette (stylised, slightly muted).
    static readonly Color Mud = new Color(0.40f, 0.33f, 0.25f);
    static readonly Color GroundGrass = new Color(0.40f, 0.42f, 0.28f);   // the open ground between and around the districts: grass and stones
    static readonly Color Road = new Color(0.40f, 0.33f, 0.25f);
    static readonly Color[] Plaster = { new Color(0.86f, 0.80f, 0.68f), new Color(0.80f, 0.74f, 0.62f), new Color(0.74f, 0.70f, 0.62f), new Color(0.88f, 0.84f, 0.76f) };
    static readonly Color Wood = new Color(0.46f, 0.33f, 0.22f);
    static readonly Color DarkTimber = new Color(0.27f, 0.19f, 0.13f);
    static readonly Color[] RoofCols = { new Color(0.60f, 0.36f, 0.24f), new Color(0.47f, 0.31f, 0.26f), new Color(0.40f, 0.34f, 0.31f), new Color(0.66f, 0.42f, 0.27f), new Color(0.53f, 0.36f, 0.27f) };
    static readonly Color WallStone = new Color(0.87f, 0.85f, 0.79f);
    static readonly Color PatchStone = new Color(0.70f, 0.68f, 0.62f);
    static readonly Color Rock = new Color(0.50f, 0.47f, 0.44f);
    static readonly Color FoundationStone = new Color(0.52f, 0.50f, 0.47f);
    static readonly Color ChimneyStone = new Color(0.55f, 0.50f, 0.46f);
    static readonly Color PatchWood = new Color(0.36f, 0.27f, 0.19f);
    static readonly Color Brass = new Color(0.72f, 0.58f, 0.30f);
    static readonly Color[] ShutterCols = { new Color(0.25f, 0.36f, 0.27f), new Color(0.45f, 0.18f, 0.15f), new Color(0.24f, 0.32f, 0.45f), new Color(0.58f, 0.46f, 0.22f), new Color(0.32f, 0.24f, 0.18f) };
    static readonly Color[] FlowerCols = { new Color(0.78f, 0.20f, 0.20f), new Color(0.85f, 0.70f, 0.25f), new Color(0.30f, 0.50f, 0.22f) };
    static readonly Color[] SignCols = { new Color(0.55f, 0.20f, 0.16f), new Color(0.22f, 0.30f, 0.42f), new Color(0.62f, 0.50f, 0.28f) };
    static readonly Color Paving = new Color(0.66f, 0.62f, 0.55f);
    static readonly Color PilasterStone = new Color(0.80f, 0.78f, 0.72f);
    static readonly Color ChurchStone = new Color(0.72f, 0.69f, 0.63f);
    static readonly Color ClockFace = new Color(0.90f, 0.86f, 0.74f);
    static readonly Color Grass = new Color(0.42f, 0.52f, 0.30f);
    static readonly Color Bark = new Color(0.30f, 0.22f, 0.16f);
    static readonly Color[] StoneCols = { new Color(0.70f, 0.67f, 0.60f), new Color(0.64f, 0.61f, 0.56f), new Color(0.76f, 0.72f, 0.64f) };
    static readonly Color[] CropCols = { new Color(0.74f, 0.66f, 0.36f), new Color(0.50f, 0.58f, 0.30f), new Color(0.62f, 0.52f, 0.32f) };
    static readonly Color[] PineCols = { new Color(0.20f, 0.34f, 0.24f), new Color(0.24f, 0.38f, 0.26f), new Color(0.18f, 0.30f, 0.22f) };
    static readonly Color[] LeafCols = { new Color(0.34f, 0.48f, 0.26f), new Color(0.40f, 0.52f, 0.28f) };
    static readonly Color[] Cloth = { new Color(0.85f, 0.82f, 0.75f), new Color(0.55f, 0.20f, 0.18f), new Color(0.30f, 0.40f, 0.55f), new Color(0.75f, 0.65f, 0.35f), new Color(0.45f, 0.55f, 0.40f) };

    static readonly Dictionary<Color, Material> materials = new Dictionary<Color, Material>();
    static System.Random rng;
    static Transform root;
    static Vector3 cliffCentre;
    static float cliffRadius;
    /// <summary>Where the Sunder Bulwark cliff stands (titans keep away from it).</summary>
    public static Vector3 CliffCentre => cliffCentre;
    public static float CliffRadius => cliffRadius;
    static readonly List<Bounds> occupied = new List<Bounds>();
    static readonly List<Vector3> laundryAnchors = new List<Vector3>();
    static readonly List<Crushable> laundryOwners = new List<Crushable>();
    static int chimneySmokes;

    public const float WallHeight = 60f;   // brief: "The Ringwall: 60 m of pale stone"
    static readonly Color WindowColour = new Color(0.15f, 0.13f, 0.12f, 0f);   // alpha 0 = glows at night in merged meshes

    /// <summary>Night lighting: windows glow warm (0 = dark, 1 = fully lit). Called by DayNightCycle.</summary>
    public static void SetWindowGlow(float k)
    {
        Shader.SetGlobalFloat("_TG_WindowGlow", k);
        if (!materials.TryGetValue(WindowColour, out Material m) || m == null) return;
        if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", new Color(1.6f, 1.05f, 0.45f) * k);
    }

    public static void Build(Transform parent, int seed, float cityRadius)
    {
        // Materials made by an earlier run (the editor can keep statics between plays) may carry old surface choices.
        materials.Clear(); trimMaterials.Clear(); noOutline.Clear();
        // What each palette colour is made of, for the photo-scanned materials.
        SurfaceLibrary.Assign(SurfaceLibrary.Cobbles, Paving);
        SurfaceLibrary.Assign(SurfaceLibrary.ForestFloor, Road);   // Ashmarch's lanes are trodden mud, not cobbles
        SurfaceLibrary.Assign(SurfaceLibrary.ForestFloor, Mud);
        SurfaceLibrary.Assign(SurfaceLibrary.Stone, WallStone, PatchStone, ChimneyStone, PilasterStone, ChurchStone, ClockFace);
        SurfaceLibrary.Assign(SurfaceLibrary.Stone, StoneCols);
        SurfaceLibrary.Assign(SurfaceLibrary.Rock, Rock, FoundationStone);
        SurfaceLibrary.Assign(SurfaceLibrary.Plaster, Plaster);
        SurfaceLibrary.Assign(SurfaceLibrary.Wood, Wood, DarkTimber, PatchWood, Bark);
        SurfaceLibrary.Assign(SurfaceLibrary.Wood, ShutterCols);
        SurfaceLibrary.Assign(SurfaceLibrary.RoofTile, RoofCols);
        SurfaceLibrary.Assign(SurfaceLibrary.Grass, Grass, GroundGrass);
        SurfaceLibrary.Assign(SurfaceLibrary.Grass, PineCols);
        SurfaceLibrary.Assign(SurfaceLibrary.Grass, LeafCols);
        SurfaceLibrary.Assign(SurfaceLibrary.Grass, CropCols);
        SurfaceLibrary.Assign(SurfaceLibrary.Metal, Brass);

        rng = new System.Random(seed);
        root = parent;
        WardDetail.MergedMaterial = VertexColourMat;
        occupied.Clear();
        laundryAnchors.Clear();
        laundryOwners.Clear();
        laundryNormals.Clear();
        chimneySmokes = 0;
        cliffCentre = new Vector3(0f, 0f, cityRadius * 0.62f);
        cliffRadius = cityRadius * 0.3f;

        // Ground: packed earth. Streets, the paved avenue and the meadow belt are drawn on top.
        Box("Ground", new Vector3(0f, -0.5f, 0f), new Vector3(cityRadius * 2f + 160f, 1f, cityRadius * 2f + 160f), GroundGrass);

        float k = cityRadius / 240f;
        BuildMarket(Vector3.zero, RingRadii[0] * k - StreetW * 0.5f - 1f);
        BuildTiers(cityRadius);   // the Sunder Bulwark with Gildmere on it, and Crownreach above
        BuildRingwall(cityRadius);
        BuildDistricts(cityRadius);
        BuildBelt(cityRadius);
        BuildSlums(cityRadius);
        BuildLaundry();
        BuildWorldEdge(cityRadius);
        // Thousands of small static meshes: let Unity merge them into big batches (far fewer draw calls).
        // Houses can still be hidden one by one when a titan crushes them.
        if (Application.isPlaying) StaticBatchingUtility.Combine(root.gameObject);
        Townsfolk.Spawn(root);   // the people of all three tiers
    }

    // ------------------------------------------------------------------ landmarks

    static void BuildMarket(Vector3 centre, float radius)
    {
        Transform g = Group("MarketSquare");
        Reserve(centre, radius);
        BeginMerge(g);
        NoShadow(Box("Paving", centre + Vector3.up * 0.03f, new Vector3(radius * 2f, 0.06f, radius * 2f), new Color(0.62f, 0.56f, 0.46f), g, collider: false));
        // Bell tower: the tallest hook point in the ward (still well below the 60 m wall).
        Vector3 bt = centre + new Vector3(-radius * 0.55f, 0f, -radius * 0.4f);
        const float towerH = 52f;
        Box("BellTowerBase", bt + Vector3.up * 3f, new Vector3(9.4f, 6f, 9.4f), FoundationStone, g);
        Box("BellTower", bt + Vector3.up * towerH * 0.5f, new Vector3(8f, towerH, 8f), Plaster[3], g);
        Box("BellTowerTimber", bt + Vector3.up * towerH * 0.5f, new Vector3(8.4f, towerH, 0.6f), DarkTimber, g);
        Box("BellTowerTimber", bt + Vector3.up * towerH * 0.5f, new Vector3(0.6f, towerH, 8.4f), DarkTimber, g);
        Box("BellTowerDeck", bt + Vector3.up * (towerH + 0.4f), new Vector3(10f, 0.8f, 10f), Wood, g);
        var belfry = new WardDetail();
        for (int k = 0; k < 4; k++)
        {
            Quaternion r = Quaternion.Euler(0f, k * 90f, 0f);
            Vector3 n = r * Vector3.forward;
            for (float y = 8f; y < towerH - 4f; y += 7f)
            {
                belfry.Box(bt + n * 4.05f + Vector3.up * y, new Vector3(1.1f, 1.8f, 0.1f), WindowColour, r);
                belfry.Box(bt + n * 4.1f + Vector3.up * (y - 1.0f), new Vector3(1.5f, 0.15f, 0.3f), WallStone, r);
            }
            belfry.Box(bt + n * 4.05f + Vector3.up * (towerH - 2.2f), new Vector3(3.2f, 2.6f, 0.1f), WindowColour, r);   // belfry opening
            belfry.Box(bt + n * 4.1f + Vector3.up * (towerH - 0.6f), new Vector3(8.6f, 0.5f, 0.4f), DarkTimber, r);
        }
        belfry.Build(g, "BellTowerDetail", true, false);
        PitchedRoof(bt + Vector3.up * (towerH + 0.8f), new Vector3(10f, 6f, 10f), RoofCols[1], g);

        // Stalls with cloth awnings, crates and barrels.
        var clutter = new WardDetail();
        for (int i = 0; i < 14; i++)
        {
            float a = i / 14f * Mathf.PI * 2f;
            Vector3 p = centre + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * radius * 0.72f;
            if (Vector3.Distance(p, bt) < 11f) continue;
            Quaternion r = Quaternion.LookRotation(centre - p);
            Box("Stall", p + Vector3.up * 0.55f, new Vector3(4f, 1.1f, 2.6f), Wood, g, r);
            for (int k = 0; k < 4; k++)
                clutter.Box(p + r * new Vector3(k < 2 ? -1.9f : 1.9f, 1.5f, k % 2 == 0 ? -1.2f : 1.2f), new Vector3(0.15f, 3f, 0.15f), DarkTimber, r);
            Box("Awning", p + Vector3.up * 3.1f, new Vector3(4.6f, 0.12f, 3.4f), Pick(Cloth), g, r * Quaternion.Euler(12f, 0f, 0f));
            for (int k = 0; k < 3; k++)
                clutter.Box(p + r * new Vector3(R(-1.5f, 1.5f), 1.25f, R(-0.6f, 0.6f)), new Vector3(R(0.3f, 0.6f), R(0.2f, 0.4f), R(0.3f, 0.5f)), Pick(Cloth), r);
            if (rng.NextDouble() < 0.6)
                clutter.Box(p + r * new Vector3(2.6f, 0.45f, -0.8f), Vector3.one * 0.9f, Wood, Quaternion.Euler(0f, R(0f, 90f), 0f));
        }
        clutter.Build(g, "MarketClutter", true);
        // A well in the middle.
        Cylinder("Well", centre + Vector3.up * 0.6f, new Vector3(3f, 0.6f, 3f), WallStone, g);
        Box("WellBeam", centre + Vector3.up * 2.6f, new Vector3(3.4f, 0.25f, 0.25f), DarkTimber, g);
        EndMerge("Market");
    }

    static void BuildCliff(float cityRadius)
    {
        // The Sunder Bulwark: the cliff the upper tiers stand on. Big, irregular rock masses.
        Transform g = Group("SunderBulwark");
        float k = cityRadius / 170f;
        Reserve(cliffCentre, cliffRadius + 6f);
        for (int i = 0; i < 9; i++)
        {
            float a = i / 9f * Mathf.PI * 2f;
            Vector3 p = cliffCentre + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * cliffRadius * 0.55f;
            float h = R(58f, 75f);
            Vector3 size = new Vector3(R(28f, 40f) * k, h, R(28f, 40f) * k);
            Box("Rock", p + Vector3.up * h * 0.5f, size, Rock, g, Quaternion.Euler(0f, R(0f, 90f), R(-3f, 3f)));
        }
        Cylinder("RockCore", cliffCentre + Vector3.up * 35f, new Vector3(cliffRadius * 1.5f, 35f, cliffRadius * 1.5f), Rock, g);
        // Rampart along the top edge.
        for (int i = 0; i < 32; i++)
        {
            float a = i / 32f * Mathf.PI * 2f;
            Vector3 p = cliffCentre + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * cliffRadius * 0.78f;
            Box("Rampart", p + Vector3.up * 73f, new Vector3(7f * k, 6f, 2f), WallStone, g, Quaternion.Euler(0f, a * Mathf.Rad2Deg, 0f));
        }
        // Lift cranes up the face (great for hooking).
        for (int i = 0; i < 2; i++)
        {
            float a = (i == 0 ? 200f : 160f) * Mathf.Deg2Rad;
            Vector3 p = cliffCentre + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * (cliffRadius + 3f);
            Box("LiftFrame", p + Vector3.up * 36f, new Vector3(3f, 72f, 3f), DarkTimber, g);
            Box("LiftArm", p + Vector3.up * 74f + (cliffCentre - p).normalized * -5f, new Vector3(2f, 2f, 12f), DarkTimber, g, Quaternion.LookRotation(p - cliffCentre));
        }
    }

    /// <summary>
    /// Invisible boundary a little way outside the Ringwall: you can stand on the wall and drop down
    /// outside, but you can't run off the edge of the world (the frontier comes later, in M7).
    /// </summary>
    static void BuildWorldEdge(float cityRadius)
    {
        Transform g = Group("WorldEdge");
        float r = cityRadius + 50f;
        int n = 48;
        for (int i = 0; i < n; i++)
        {
            float a = (i + 0.5f) / n * 360f;
            Quaternion rot = Quaternion.Euler(0f, a, 0f);
            var edge = new GameObject("Edge") { layer = 2 };   // Ignore Raycast: hooks can't bite the invisible boundary
            edge.transform.SetParent(g, false);
            edge.transform.SetPositionAndRotation(rot * new Vector3(0f, 100f, r), rot);
            edge.AddComponent<BoxCollider>().size = new Vector3(2f * Mathf.PI * r / n * 1.1f, 220f, 4f);
        }
        // A grass apron outside the wall up to the boundary.
        Ring("OuterMeadow", cityRadius + 28f, 46f, 0.015f, Grass, g);
    }

    static void BuildRingwall(float cityRadius)
    {
        // A smooth, sheer 60 m curtain of pale stone with shallow pilasters every few metres and a plain
        // cornice: from inside the ward it reads as one endless panelled cliff (brief: the Ringwall).
        Transform g = Group("Ringwall");
        int segments = 120;
        float r = cityRadius + 4f, thickness = 8f;
        float segLen = 2f * Mathf.PI * r / segments * 1.04f;
        var trim = new WardDetail();
        for (int i = 0; i < segments; i++)
        {
            if (i % 10 == 0) { EndMerge("WallChunk"); BeginMerge(g); }
            float a = (i + 0.5f) / segments * 360f;
            Quaternion rot = Quaternion.Euler(0f, a, 0f);
            Vector3 p = rot * new Vector3(0f, 0f, r);
            Vector3 inward = -(rot * Vector3.forward);
            bool patched = rng.NextDouble() < 0.1;
            bool gate = Mathf.Abs(Mathf.DeltaAngle(a, GateAngle)) < 2.2f;
            Box(gate ? "Gatehouse" : "WallSegment", p + Vector3.up * WallHeight * 0.5f, new Vector3(segLen, WallHeight, thickness), patched ? PatchStone : WallStone, g, rot);
            // Pilaster (solid: you can run up it) and cornice.
            Box("Pilaster", p + Vector3.up * WallHeight * 0.5f + inward * (thickness * 0.5f + 0.5f), new Vector3(2.2f, WallHeight, 1f), PilasterStone, g, rot);
            // Solid, so you stand on what you see (no sinking into the cornice).
            Box("Cornice", p + Vector3.up * (WallHeight + 0.5f) + inward * 0.6f, new Vector3(segLen, 1f, thickness + 1.4f), PilasterStone, g, rot);
            Box("WallPlinth", p + Vector3.up * 1.2f + inward * (thickness * 0.5f + 0.25f), new Vector3(segLen, 2.4f, 0.5f), FoundationStone, g, rot);
            if (gate)
            {
                // The inner gate: a tall timber door under a stone arch frame.
                Vector3 face = p + inward * (thickness * 0.5f + 0.06f);
                Box("Gate", face + Vector3.up * 11f, new Vector3(12f, 22f, 0.4f), DarkTimber, g, rot, collider: false);
                Box("GateArch", face + Vector3.up * 23.5f + inward * 0.3f, new Vector3(16f, 3f, 1.2f), PilasterStone, g, rot);
                for (int s = -1; s <= 1; s += 2)
                    Box("GateJamb", face + rot * Vector3.right * (s * 7f) + Vector3.up * 11f + inward * 0.3f, new Vector3(2f, 22f, 1.2f), PilasterStone, g, rot);
                for (int k = 0; k < 6; k++)
                    trim.Box(face + Vector3.up * (3f + k * 3.4f) + inward * 0.25f, new Vector3(12f, 0.25f, 0.2f), Wood, rot);
            }
            // Patched sections have scaffolding: the wall is under-manned and failing (brief).
            if (patched && !gate)
            {
                Vector3 inside = p + inward * (thickness * 0.5f + 3f);
                for (int k = 0; k < 3; k++)
                    Box("Scaffold", inside + rot * Vector3.right * (k - 1) * 4f + Vector3.up * 17f, new Vector3(0.5f, 34f, 0.5f), Wood, g, rot);
                Box("ScaffoldDeck", inside + Vector3.up * 34f, new Vector3(10f, 0.4f, 3f), Wood, g, rot);
                Box("ScaffoldDeck", inside + Vector3.up * 17f, new Vector3(10f, 0.4f, 3f), Wood, g, rot);
            }
        }
        EndMerge("WallChunk");
        trim.Build(g, "WallTrim", true);
    }

    static void Warehouse(Vector3 p, Quaternion rot, Transform parent)
    {
        Vector3 size = new Vector3(R(20f, 30f), R(13f, 18f), R(13f, 17f));
        Reserve(p, Mathf.Max(size.x, size.z) * 0.6f);
        var wh = new GameObject("Warehouse");
        wh.transform.SetParent(parent, false);
        wh.transform.SetPositionAndRotation(p, rot);
        Transform t = wh.transform;
        var shell = new WardDetail();
        Solid("Walls", t, shell, new Vector3(0f, size.y * 0.5f, 0f), size, Wood);
        float roofH = size.x * 0.22f;
        SolidGable("Gable", t, shell, new Vector3(0f, size.y, 0f), Quaternion.identity, new Vector3(size.x + 1.2f, roofH + 0.14f, size.z), Wood);
        RoofSlabs(shell, new Vector3(0f, size.y, 0f), Quaternion.identity, new Vector3(size.x + 1.2f, roofH, size.z + 1.2f), RoofCols[2]);
        shell.Build(t, "Shell", false, false);
        var d = new WardDetail();
        d.Box(new Vector3(0f, size.y + roofH + 0.05f, 0f), new Vector3(0.45f, 0.4f, size.z + 1.3f), DarkTimber);
        for (int face = 0; face < 4; face++)
        {
            Quaternion r = Quaternion.Euler(0f, face * 90f, 0f);
            Vector3 n = r * Vector3.forward, u = r * Vector3.right;
            float len = face % 2 == 0 ? size.x : size.z, depth = face % 2 == 0 ? size.z : size.x;
            Vector3 o = n * (depth * 0.5f);
            // Posts and two rails.
            int posts = Mathf.Max(2, Mathf.RoundToInt(len / 4f));
            for (int k = 0; k <= posts; k++)
                d.Box(o + n * 0.06f + u * Mathf.Lerp(-len * 0.5f, len * 0.5f, k / (float)posts) + Vector3.up * size.y * 0.5f, new Vector3(0.4f, size.y, 0.14f), DarkTimber, r);
            d.Box(o + n * 0.07f + Vector3.up * (size.y * 0.45f), new Vector3(len, 0.35f, 0.14f), DarkTimber, r);
            d.Box(o + n * 0.07f + Vector3.up * (size.y - 0.2f), new Vector3(len, 0.4f, 0.14f), DarkTimber, r);
            // Upper loft windows.
            for (int k = 1; k < posts; k++)
                d.Box(o + n * 0.05f + u * Mathf.Lerp(-len * 0.5f, len * 0.5f, (k + 0.5f) / posts) + Vector3.up * (size.y * 0.72f), new Vector3(1f, 1.4f, 0.1f), WindowColour, r);
            // Big double doors on the long sides.
            if (face % 2 == 0)
            {
                d.Box(o + n * 0.05f + Vector3.up * 3f, new Vector3(5f, 6f, 0.12f), DarkTimber, r);
                d.Box(o + n * 0.1f + Vector3.up * 3f, new Vector3(0.2f, 6f, 0.12f), Wood, r);
                d.Box(o + n * 0.1f + Vector3.up * 2f, new Vector3(5f, 0.25f, 0.12f), Wood, r);
            }
        }
        d.Build(t);
        var whc = wh.AddComponent<Crushable>();
        whc.wallMaterial = Mat(Wood);
        whc.roofMaterial = Mat(RoofCols[2]);
    }

    // ------------------------------------------------------------------ districts
    //
    // Layout (after the classic walled-town look): a market at the centre, rings of streets around it,
    // short side streets between them, and every block lined with terraced houses wall to wall, so the
    // ward is a sea of steep roofs. A wide paved avenue runs straight from the market to the gate, a
    // few churches with tall bell towers rise above the roofs, one block is an arcaded square, and a
    // belt of meadows, fields and pine woods separates the last houses from the foot of the wall.

    static readonly float[] RingRadii = { 45f, 82f, 119f, 156f, 193f };   // street centre lines (for a 240 m ward)
    const float StreetW = 10f, AvenueW = 18f, GateAngle = 180f;
    static readonly List<Vector3> laundryNormals = new List<Vector3>();

    static void BuildDistricts(float cityRadius)
    {
        float k = cityRadius / 240f;
        Transform roads = Group("Streets");
        Transform g = Group("Districts");
        foreach (float rr in RingRadii) Ring("RingStreet", rr * k, StreetW, 0.04f, Road, roads);
        Quaternion ar = Quaternion.Euler(0f, GateAngle, 0f);
        float a0 = RingRadii[0] * k - StreetW * 0.5f, a1 = cityRadius;
        NoShadow(Box("Avenue", ar * new Vector3(0f, 0.06f, (a0 + a1) * 0.5f), new Vector3(AvenueW, 0.06f, a1 - a0), Paving, roads, ar, collider: false));

        int bands = RingRadii.Length - 1;
        for (int b = 0; b < bands; b++)
        {
            float rIn = RingRadii[b] * k + StreetW * 0.5f, rOut = RingRadii[b + 1] * k - StreetW * 0.5f;
            float mid = (rIn + rOut) * 0.5f;
            int n = Mathf.Max(6, Mathf.RoundToInt(2f * Mathf.PI * mid / 72f));
            float step = 360f / n;
            var angles = new float[n];
            var widths = new float[n];
            for (int i = 0; i < n; i++)
            {
                angles[i] = GateAngle + i * step + (i == 0 ? 0f : R(-0.15f, 0.15f) * step);
                widths[i] = i == 0 ? AvenueW : StreetW;
                if (i > 0)
                {
                    Quaternion sr = Quaternion.Euler(0f, angles[i], 0f);
                    float s0 = rIn - StreetW * 0.5f, s1 = rOut + StreetW * 0.5f;
                    NoShadow(Box("Street", sr * new Vector3(0f, 0.05f, (s0 + s1) * 0.5f), new Vector3(StreetW, 0.06f, s1 - s0), Road, roads, sr, collider: false));
                }
            }
            // Special blocks: churches in the middle rings, one arcaded square.
            var churches = new HashSet<int>();
            if (b >= 1) churches.Add(rng.Next(1, n));
            if (b == 2) churches.Add((rng.Next(1, n) + n / 2) % n);
            int arcade = b == 1 ? (rng.Next(1, n) + n / 3) % n : -1;
            if (churches.Contains(arcade)) arcade = -1;

            for (int i = 0; i < n; i++)
            {
                float aStart = angles[i], aEnd = i + 1 < n ? angles[i + 1] : angles[0] + 360f;
                Block(g, b, rIn, rOut, aStart, aEnd, widths[i], widths[(i + 1) % n], churches.Contains(i), i == arcade);
            }
        }
    }

    static void Block(Transform g, int band, float rIn, float rOut, float aStart, float aEnd, float wStart, float wEnd, bool church, bool arcade)
    {
        float depth = rOut - rIn;
        float d1 = Mathf.Round(R(0.45f, 0.55f) * depth * 2f) * 0.5f;     // inner row (faces the inner street)
        float d2 = depth - d1 + 2f;                                         // outer row; rows overlap at the back: no gaps
        int minF = band == 0 ? 3 : 2, maxF = band <= 1 ? 4 : 3;
        float midA = (aStart + aEnd) * 0.5f;
        var style = new RowStyle();

        float gapHalf = 0f;   // metres of row left free around midA (church)
        if (church)
        {
            Vector3 dir = Quaternion.Euler(0f, midA, 0f) * Vector3.forward;
            if (!IsReserved(dir * (rIn + depth * 0.5f), depth * 0.6f))
            {
                Church(g, midA, rIn, depth);
                gapHalf = 12f;
            }
        }

        if (arcade)
        {
            // An arcaded hall along the back of the block, facing a paved square with a monument.
            float dA = Mathf.Min(14f, depth - 10f);
            float rF = rOut - dA;
            float[] hallEdges = Partition(rIn, rF, aStart, aEnd, wStart, wEnd);
            Row(g, rF, true, dA, hallEdges, rOut, aStart, aEnd, wStart, wEnd, 3, 3, style, 0f, midA, true);
            Transform sq = Group("ArcadeSquare");
            Vector3 dir = Quaternion.Euler(0f, midA, 0f) * Vector3.forward;
            float sqDepth = depth - dA;
            float arc = (aEnd - aStart) * Mathf.Deg2Rad * rIn - wStart * 0.5f - wEnd * 0.5f - 4f;
            NoShadow(Box("SquarePaving", dir * (rIn + sqDepth * 0.5f) + Vector3.up * 0.05f, new Vector3(arc, 0.06f, sqDepth), Paving, sq, Quaternion.LookRotation(dir), collider: false));
            Vector3 c = dir * (rIn + sqDepth * 0.5f);
            Box("MonumentBase", c + Vector3.up * 1f, new Vector3(4f, 2f, 4f), FoundationStone, sq);
            Box("Monument", c + Vector3.up * 6f, new Vector3(1.6f, 8f, 1.6f), PilasterStone, sq);
            Box("MonumentCap", c + Vector3.up * 10.4f, new Vector3(2.2f, 0.8f, 2.2f), Brass, sq);
            Vector3 side = Vector3.Cross(Vector3.up, dir);
            for (int s = -1; s <= 1; s += 2)
                for (int q = -1; q <= 1; q += 2)
                    LeafyTree(c + side * (s * arc * 0.3f) + dir * (q * sqDepth * 0.25f), sq, R(5f, 7f));
            return;
        }

        // Both rows share one set of house boundaries (laid out where the rows meet), so every house in
        // the inner row lines up with the one behind it: no notches or slots between the rows.
        float seam = rIn + d1 - 1f;
        float[] edges = Partition(rIn, seam, aStart, aEnd, wStart, wEnd);
        Row(g, rIn, true, d1, edges, seam, aStart, aEnd, wStart, wEnd, minF, maxF, style, gapHalf, midA, false);
        Row(g, rOut, false, d2, edges, seam, aStart, aEnd, wStart, wEnd, minF, maxF, style, gapHalf, midA, false);
    }

    /// <summary>
    /// House boundaries (angles, degrees) across a block: clear of the side streets at the block's
    /// innermost radius, about 8.5 m apart where the rows meet, with a little variety.
    /// </summary>
    static float[] Partition(float rMin, float rSeam, float aStart, float aEnd, float wStart, float wEnd)
    {
        float aS = aStart + Mathf.Asin(Mathf.Clamp01((wStart * 0.5f + 1.5f) / rMin)) * Mathf.Rad2Deg;
        float aE = aEnd - Mathf.Asin(Mathf.Clamp01((wEnd * 0.5f + 1.5f) / rMin)) * Mathf.Rad2Deg;
        if (aE <= aS) return new float[0];
        float arc = (aE - aS) * Mathf.Deg2Rad * rSeam;
        int count = Mathf.Max(1, Mathf.RoundToInt(arc / 8.5f));
        var share = new float[count];
        float sum = 0f;
        for (int i = 0; i < count; i++) { share[i] = R(0.75f, 1.25f); sum += share[i]; }
        var edges = new float[count + 1];
        edges[0] = aS;
        for (int i = 0; i < count; i++) edges[i + 1] = edges[i] + (aE - aS) * share[i] / sum;
        edges[count] = aE;
        return edges;
    }

    /// <summary>Shared look for one block: neighbouring houses vary, but within a family of colours.</summary>
    sealed class RowStyle
    {
        public readonly Color roofA = Pick(RoofCols), roofB = Pick(RoofCols);
        public readonly Color shutter = Pick(ShutterCols);
        public readonly bool timbered = rng.NextDouble() < 0.45;
    }

    /// <summary>
    /// A terrace of houses along one edge of a block. rFront is the radius of the street-facing fronts;
    /// facesIn = the fronts face the centre of the ward (the row runs outwards from rFront by depth).
    /// edges = shared house boundaries; rSeam = where this row meets the other row (houses are made wide
    /// enough to meet their neighbours there and at their fronts).
    /// </summary>
    static void Row(Transform g, float rFront, bool facesIn, float depth, float[] edges, float rSeam, float aStart, float aEnd, float wStart, float wEnd,
                    int minF, int maxF, RowStyle style, float gapHalf, float midA, bool arcade)
    {
        int count = edges.Length - 1;
        if (count < 1) return;
        float gapA = gapHalf > 0f ? gapHalf / rFront * Mathf.Rad2Deg : 0f;
        for (int i = 0; i < count; i++)
        {
            float th0 = edges[i], th1 = edges[i + 1];
            float dA = th1 - th0;
            float thc = (th0 + th1) * 0.5f;
            bool nearGap = gapA > 0f && Mathf.Abs(Mathf.DeltaAngle(thc, midA)) < gapA + dA * 0.5f;
            if (nearGap) continue;
            float half = dA * 0.5f * Mathf.Deg2Rad;
            Vector3 dirC = Quaternion.Euler(0f, thc, 0f) * Vector3.forward;
            float chord = 2f * rFront * Mathf.Sin(half);
            Vector3 frontMid = dirC * (rFront * Mathf.Cos(half));
            Vector3 fwd = facesIn ? -dirC : dirC;
            // Wide enough to meet the neighbours both at the front and where the rows meet.
            float w = Mathf.Max(chord, 2f * Mathf.Max(rFront, rSeam) * Mathf.Tan(half)) + 0.1f;
            Vector3 centre = frontMid - fwd * (depth * 0.5f);
            // End houses: square the block off along the side street, with no pocket behind the end wall.
            Vector3 rightAxis = Vector3.Cross(Vector3.up, fwd);
            if (i == 0) ReachStreet(ref centre, ref w, rightAxis, fwd, depth, aStart, wStart, +1f);
            if (i == count - 1) ReachStreet(ref centre, ref w, rightAxis, fwd, depth, aEnd, wEnd, -1f);
            if (IsReserved(centre, Mathf.Max(w, depth) * 0.5f)) continue;

            // Which of the house's own sides face open street (first/last in the row, or beside the church).
            Vector3 tangent = Quaternion.Euler(0f, thc, 0f) * Vector3.right;
            bool rightIsUp = Vector3.Dot(rightAxis, tangent) > 0f;      // right side faces increasing angle
            bool openLow = i == 0 || (gapA > 0f && Mathf.Abs(Mathf.DeltaAngle(th0 - dA * 0.5f, midA)) < gapA + dA * 0.5f);
            bool openHigh = i == count - 1 || (gapA > 0f && Mathf.Abs(Mathf.DeltaAngle(th1 + dA * 0.5f, midA)) < gapA + dA * 0.5f);
            bool exposedRight = rightIsUp ? openHigh : openLow;
            bool exposedLeft = rightIsUp ? openLow : openHigh;

            int floors = rng.Next(minF, maxF + 1);
            Color wall = rng.NextDouble() < 0.35 ? Pick(StoneCols) : Pick(Plaster);
            Townhouse(g, centre, Quaternion.LookRotation(fwd), w, chord, depth, floors, exposedLeft, exposedRight, arcade,
                      wall, rng.NextDouble() < 0.5 ? style.roofA : style.roofB, style.shutter, style.timbered && System.Array.IndexOf(StoneCols, wall) < 0 && rng.NextDouble() < 0.8);
        }
    }

    /// <summary>
    /// Extends a house sideways (keeping its far side fixed) so that the side facing a radial street
    /// sits on that street's clearance line along the whole depth, with no pocket behind it.
    /// side = +1 for the street at the low-angle end of the row, -1 for the high-angle end.
    /// </summary>
    static void ReachStreet(ref Vector3 centre, ref float w, Vector3 rightAxis, Vector3 fwd, float depth, float streetAngle, float streetWidth, float side)
    {
        Vector3 into = Quaternion.Euler(0f, streetAngle, 0f) * Vector3.right * side;   // from the street towards the block
        float clearance = streetWidth * 0.5f + 1.5f;
        // Which of the house's sides faces the street?
        float s = Vector3.Dot(rightAxis, into) > 0f ? -1f : 1f;             // +1: the right side faces the street
        Vector3 edge = centre + rightAxis * (s * w * 0.5f);
        float dFront = Vector3.Dot(edge + fwd * depth * 0.5f, into);
        float dBack = Vector3.Dot(edge - fwd * depth * 0.5f, into);
        float gap = Mathf.Max(dFront, dBack) - clearance;                  // how far the far corner sits back from the line
        float cos = Mathf.Abs(Vector3.Dot(rightAxis, into));
        if (gap <= 0.05f || cos < 0.3f) return;
        float e = Mathf.Min(gap / cos, 4f);
        w += e;
        centre += rightAxis * (s * e * 0.5f);
    }

    /// <summary>
    /// One terraced town house. Local +z faces the street. w is the structural width (walls, roof),
    /// facadeW the visible street frontage. Party walls (the sides) are plain unless exposed.
    /// Every solid part has a collider sized exactly to what you see.
    /// </summary>
    static float Townhouse(Transform parent, Vector3 centre, Quaternion rot, float w, float facadeW, float dep, int floors,
                          bool exposedLeft, bool exposedRight, bool arcade, Color wall, Color roof, Color shutter, bool timbered)
    {
        var house = new GameObject(arcade ? "ArcadeHouse" : "House");
        house.transform.SetParent(parent, false);
        house.transform.SetPositionAndRotation(centre, rot);
        Transform t = house.transform;
        var d = new WardDetail();       // small trim: culled at distance, no outline, no shadows
        var shell = new WardDetail();   // walls, roofs, chimneys: one mesh for the whole house

        float floorH = R(3.3f, 3.7f);
        const float plinth = 0.6f;
        float jetty = !arcade && floors >= 2 && rng.NextDouble() < 0.5 ? 0.5f : 0f;
        float zF = dep * 0.5f, zB = -dep * 0.5f;
        const float arcadeDepth = 3.6f, arcadeH = 4.8f;
        Quaternion front = Quaternion.identity, back = Quaternion.Euler(0f, 180f, 0f);

        // ---- Ground floor
        float y0;
        if (arcade)
        {
            float coreD = dep - arcadeDepth;
            Solid("Walls", t, shell, new Vector3(0f, arcadeH * 0.5f, zB + coreD * 0.5f), new Vector3(w, arcadeH, coreD), wall);
            d.Box(new Vector3(0f, 0.06f, zF - arcadeDepth * 0.5f), new Vector3(w, 0.12f, arcadeDepth), FoundationStone);
            int bays = Mathf.Max(1, Mathf.RoundToInt(facadeW / 3.8f));
            float bay = facadeW / bays;
            for (int i = 0; i <= bays; i++)
            {
                float x = -facadeW * 0.5f + i * bay;
                Solid("Pillar", t, shell, new Vector3(x, arcadeH * 0.5f, zF - 0.4f), new Vector3(0.75f, arcadeH, 0.75f), PilasterStone);
            }
            Solid("ArcadeBeam", t, shell, new Vector3(0f, arcadeH - 0.5f, zF - 0.4f), new Vector3(facadeW, 1f, 0.8f), PilasterStone);
            for (int i = 0; i < bays; i++)
            {
                float x = -facadeW * 0.5f + (i + 0.5f) * bay;
                // Arch: a deep lintel with stepped haunches either side.
                for (int s = -1; s <= 1; s += 2)
                {
                    d.Box(new Vector3(x + s * (bay * 0.5f - 0.6f), arcadeH - 1.25f, zF - 0.4f), new Vector3(0.5f, 0.5f, 0.78f), PilasterStone);
                    d.Box(new Vector3(x + s * (bay * 0.5f - 0.45f), arcadeH - 1.7f, zF - 0.4f), new Vector3(0.25f, 0.4f, 0.76f), PilasterStone);
                }
                // Shopfront at the back of the arcade.
                Vector3 shop = new Vector3(x, 0f, zF - arcadeDepth + 0.04f);
                d.Box(shop + Vector3.up * 1.3f, new Vector3(1.2f, 2.6f, 0.1f), DarkTimber);
                d.Box(shop + Vector3.up * 2.2f + Vector3.right * (bay * 0.28f), new Vector3(1.1f, 1.2f, 0.08f), WindowColour);
            }
            y0 = arcadeH;
        }
        else
        {
            Solid("Walls", t, shell, new Vector3(0f, (plinth + floorH) * 0.5f, 0f), new Vector3(w, plinth + floorH, dep), wall);
            d.Box(new Vector3(0f, plinth * 0.5f, 0.1f), new Vector3(w - 0.02f, plinth, dep + 0.2f), FoundationStone);
            float doorX = R(-facadeW * 0.25f, facadeW * 0.25f);
            Facade(d, new Vector3(0f, 0f, zF), front, facadeW, plinth, floorH, true, doorX, timbered, shutter, true);
            y0 = plinth + floorH;
        }

        // ---- Upper floors (all in one solid box; jettied out over the street)
        int upper = floors - 1;
        float zc = 0f, dU = dep;
        if (upper > 0)
        {
            dU = dep + jetty; zc = jetty * 0.5f;
            Solid("Walls", t, shell, new Vector3(0f, y0 + upper * floorH * 0.5f, zc), new Vector3(w, upper * floorH, dU), wall);
            for (int f = 0; f < upper; f++)
            {
                float y = y0 + f * floorH;
                d.Box(new Vector3(0f, y + 0.14f, zF + jetty + 0.03f), new Vector3(facadeW, 0.28f, 0.1f), DarkTimber);   // floor beam
                Facade(d, new Vector3(0f, 0f, zF + jetty), front, facadeW, y, floorH, false, float.NaN, timbered, shutter, true);
                Facade(d, new Vector3(0f, 0f, zB), back, facadeW, y, floorH, false, float.NaN, false, shutter, false);
            }
            if (jetty > 0f)
                for (int k = -2; k <= 2; k++)
                    d.Box(new Vector3(k * facadeW * 0.22f, y0 - 0.25f, zF + jetty * 0.5f), new Vector3(0.22f, 0.5f, jetty + 0.1f), DarkTimber);
        }
        float top = y0 + upper * floorH;
        // Corner posts where this house meets its neighbours.
        if (timbered)
            for (int s = -1; s <= 1; s += 2)
                d.Box(new Vector3(s * facadeW * 0.5f, top * 0.5f, zF + (upper > 0 ? jetty : 0f) + 0.05f), new Vector3(0.3f, top, 0.12f), DarkTimber);

        // Exposed side walls get windows too.
        for (int s = -1; s <= 1; s += 2)
        {
            if (s > 0 ? !exposedRight : !exposedLeft) continue;
            Quaternion sr = Quaternion.Euler(0f, s * 90f, 0f);
            Vector3 o = new Vector3(s * w * 0.5f, 0f, 0f);
            if (!arcade) Facade(d, o, sr, dep, plinth, floorH, false, float.NaN, timbered, shutter, true);
            for (int f = 0; f < upper; f++) Facade(d, o + new Vector3(0f, 0f, zc), sr, dU, y0 + f * floorH, floorH, false, float.NaN, timbered, shutter, true);
        }

        // ---- Roof: ridge along the street (most houses) or gable end to the street.
        bool parallel = arcade || rng.NextDouble() < 0.68;
        float roofH = parallel ? dU * R(0.3f, 0.4f) : w * R(0.45f, 0.6f);
        Quaternion q = parallel ? Quaternion.Euler(0f, 90f, 0f) : Quaternion.identity;
        float across = parallel ? dU + 1f : w;
        float length = parallel ? w : dU;
        float slabLen = parallel ? w : dU + 1f;
        Vector3 rb = new Vector3(0f, top, zc);
        SolidGable("Gable", t, shell, rb, q, new Vector3(across, roofH + 0.14f, length), wall);
        RoofSlabs(shell, rb, q, new Vector3(across, roofH, slabLen), roof);
        // Tile courses and the ridge.
        Color tile = roof * 0.82f; tile.a = 1f;
        float halfAcross = across * 0.5f;
        float slope = Mathf.Sqrt(halfAcross * halfAcross + roofH * roofH);
        int courses = Mathf.Clamp(Mathf.RoundToInt(slope / 0.7f), 3, 12);
        for (int s = -1; s <= 1; s += 2)
            for (int c = 1; c <= courses; c++)
            {
                float u = c / (courses + 0.5f);
                Vector3 lp = new Vector3(s * halfAcross * u, roofH * (1f - u) + 0.14f, 0f);
                d.Box(rb + q * lp, new Vector3(0.16f, 0.08f, slabLen), tile, q);
            }
        d.Box(rb + q * new Vector3(0f, roofH + 0.08f, 0f), new Vector3(0.34f, 0.26f, slabLen + 0.04f), tile, q);
        if (!parallel)
        {
            // Gable end facing the street: timbers and an attic window.
            float z = zc + dU * 0.5f + 0.04f;
            if (timbered)
            {
                d.Box(new Vector3(0f, top + roofH * 0.42f, z), new Vector3(0.26f, roofH * 0.84f, 0.1f), DarkTimber);
                d.Box(new Vector3(0f, top + roofH * 0.36f, z), new Vector3(w * 0.62f, 0.24f, 0.1f), DarkTimber);
            }
            d.Box(new Vector3(0f, top + roofH * 0.22f, z), new Vector3(0.8f, 1f, 0.08f), WindowColour);
            d.Box(new Vector3(0f, top + roofH * 0.22f - 0.56f, z + 0.06f), new Vector3(1f, 0.1f, 0.18f), DarkTimber);
        }
        else if (upper >= 1 && rng.NextDouble() < 0.4)
        {
            // Dormer on the street-side slope.
            float dx = R(-w * 0.22f, w * 0.22f), dz = zc + dU * 0.16f;
            float dTop = top + roofH * 0.82f, dBase = top + 0.2f;
            Solid("Dormer", t, shell, new Vector3(dx, (dTop + dBase) * 0.5f, dz), new Vector3(1.8f, dTop - dBase, 2f), wall);
            SolidGable("DormerRoof", t, shell, new Vector3(dx, dTop, dz), Quaternion.identity, new Vector3(2.3f, 0.9f, 2.2f), roof);
            d.Box(new Vector3(dx, dTop - 0.6f, dz + 1.02f), new Vector3(0.8f, 0.8f, 0.08f), WindowColour);
            d.Box(new Vector3(dx, dTop - 1.05f, dz + 1.06f), new Vector3(1.1f, 0.1f, 0.14f), DarkTimber);
        }

        // Chimney: solid all the way up, smoking now and then.
        if (rng.NextDouble() < 0.45)
        {
            float cx = (rng.NextDouble() < 0.5 ? -1f : 1f) * w * 0.3f, cz = zc - 0.8f;
            float cBase = top - 0.5f, cTop = top + roofH + 1.3f;
            Solid("Chimney", t, shell, new Vector3(cx, (cBase + cTop) * 0.5f, cz), new Vector3(0.9f, cTop - cBase, 0.9f), ChimneyStone);
            d.Box(new Vector3(cx, cTop + 0.1f, cz), new Vector3(1.15f, 0.2f, 1.15f), FoundationStone);
            if (chimneySmokes < 45 && rng.NextDouble() < 0.35) { Smoke(t.TransformPoint(new Vector3(cx, cTop + 0.4f, cz))).transform.SetParent(t, true); chimneySmokes++; }
        }

        shell.Build(t, "Shell", false, false);
        d.Build(t);
        var crush = house.AddComponent<Crushable>();
        crush.wallMaterial = Mat(wall);
        crush.roofMaterial = Mat(roof);
        if (upper > 0 && !arcade && rng.NextDouble() < 0.5)
        {
            laundryAnchors.Add(t.TransformPoint(new Vector3(R(-facadeW * 0.3f, facadeW * 0.3f), y0 + floorH * 0.55f, zF + jetty + 0.05f)));
            laundryNormals.Add(t.forward);
            laundryOwners.Add(crush);
        }
        return top;
    }

    /// <summary>
    /// Windows (with frames, sills, shutters, flower boxes), studs, braces and an optional door along one
    /// wall of one storey. o = wall centre at floor level, r = wall's facing, len = wall length.
    /// </summary>
    static void Facade(WardDetail d, Vector3 o, Quaternion r, float len, float y, float floorH, bool ground, float doorX, bool timbered, Color shutter, bool shutters)
    {
        Vector3 n = r * Vector3.forward, u = r * Vector3.right;
        bool door = !float.IsNaN(doorX);
        int count = Mathf.Max(1, Mathf.FloorToInt((len - 1.2f) / 2.5f));
        float spacing = len / count;
        float wy = y + floorH * 0.55f;
        for (int i = 0; i < count; i++)
        {
            float x = -len * 0.5f + spacing * (i + 0.5f);
            if (door && Mathf.Abs(x - doorX) < 1.4f) continue;
            Vector3 c = o + u * x + Vector3.up * wy;
            d.Box(c + n * 0.03f, new Vector3(0.95f, 1.3f, 0.08f), WindowColour, r);
            d.Box(c + n * 0.07f + Vector3.up * 0.7f, new Vector3(1.2f, 0.12f, 0.1f), DarkTimber, r);
            d.Box(c + n * 0.07f, new Vector3(0.08f, 1.3f, 0.1f), DarkTimber, r);
            d.Box(c + n * 0.12f - Vector3.up * 0.72f, new Vector3(1.25f, 0.12f, 0.24f), PilasterStone, r);
            if (shutters && rng.NextDouble() < 0.6)
                for (int s = -1; s <= 1; s += 2)
                    d.Box(c + n * 0.06f + u * (s * 0.76f), new Vector3(0.48f, 1.32f, 0.07f), shutter, r);
            if (shutters && !ground && rng.NextDouble() < 0.2)
            {
                d.Box(c + n * 0.25f - Vector3.up * 0.95f, new Vector3(1.05f, 0.3f, 0.3f), Wood, r);
                d.Box(c + n * 0.25f - Vector3.up * 0.72f, new Vector3(0.95f, 0.18f, 0.24f), Pick(FlowerCols), r);
            }
            if (timbered && i < count - 1 && !(door && Mathf.Abs(x + spacing * 0.5f - doorX) < 1.1f))
                d.Box(o + n * 0.04f + u * (x + spacing * 0.5f) + Vector3.up * (y + floorH * 0.5f), new Vector3(0.22f, floorH, 0.08f), DarkTimber, r);
        }
        if (timbered && !ground && spacing > 3.1f)
            for (int s = -1; s <= 1; s += 2)
            {
                float bx = s * (len * 0.5f - 0.5f);
                d.Box(o + n * 0.04f + u * bx + Vector3.up * (y + floorH * 0.5f), new Vector3(0.2f, floorH * 1.05f, 0.08f), DarkTimber, r * Quaternion.Euler(0f, 0f, s * 14f));
            }
        if (door)
        {
            Vector3 dc = o + u * doorX;
            d.Box(dc + n * 0.04f + Vector3.up * (y + 1.2f), new Vector3(1.3f, 2.4f, 0.1f), DarkTimber, r);
            d.Box(dc + n * 0.09f + Vector3.up * (y + 1.25f), new Vector3(1.7f, 2.6f, 0.06f), PilasterStone, r);
            d.Box(dc + n * 0.1f + Vector3.up * (y + 1.25f), new Vector3(1.2f, 2.3f, 0.07f), DarkTimber, r);
            d.Box(dc + n * 0.45f + Vector3.up * (y - 0.15f), new Vector3(1.8f, 0.3f, 0.8f), FoundationStone, r);
            d.Box(dc + n * 0.14f + u * 0.4f + Vector3.up * (y + 1.1f), new Vector3(0.08f, 0.08f, 0.08f), Brass, r);
        }
    }

    // ------------------------------------------------------------------ churches

    /// <summary>A stone church: a long nave across the block, its door on the inner street, and a tall bell tower.</summary>
    static void Church(Transform g, float angleDeg, float rIn, float depth)
    {
        Vector3 dir = Quaternion.Euler(0f, angleDeg, 0f) * Vector3.forward;
        Vector3 centre = dir * (rIn + depth * 0.5f);
        Reserve(centre, depth * 0.5f);
        var go = new GameObject("Church");
        go.transform.SetParent(g, false);
        go.transform.SetPositionAndRotation(centre, Quaternion.LookRotation(-dir));   // local +z faces the inner street
        Transform t = go.transform;
        var d = new WardDetail();
        float nw = 12f, nl = depth + 1f, nh = 13f, rh = 7f;
        Color stone = ChurchStone;
        LocalBox("Walls", t, new Vector3(0f, nh * 0.5f, 0f), new Vector3(nw, nh, nl), stone);
        Gable(t, new Vector3(0f, nh, 0f), new Vector3(nw + 1f, rh + 0.14f, nl), stone);
        PitchedRoofLocal(t, new Vector3(0f, nh, 0f), new Vector3(nw + 1f, rh, nl + 1f), RoofCols[1]);
        d.Box(new Vector3(0f, nh + rh + 0.08f, 0f), new Vector3(0.36f, 0.28f, nl + 1.05f), RoofCols[2]);
        // Buttresses and tall windows down both sides.
        for (int s = -1; s <= 1; s += 2)
            for (float z = -nl * 0.5f + 2.5f; z < nl * 0.5f - 1f; z += 4f)
            {
                LocalBox("Buttress", t, new Vector3(s * (nw * 0.5f + 0.5f), nh * 0.4f, z), new Vector3(1f, nh * 0.8f, 1.1f), stone);
                d.Box(new Vector3(s * (nw * 0.5f + 0.04f), nh * 0.55f, z + 2f), new Vector3(0.08f, 5.5f, 1.4f), WindowColour);
                d.Box(new Vector3(s * (nw * 0.5f + 0.08f), nh * 0.55f + 2.9f, z + 2f), new Vector3(0.1f, 0.5f, 0.9f), WindowColour);
            }
        // Front: big doors, a round-ish rose window, the gable timber-free.
        float zf = nl * 0.5f + 0.04f;
        d.Box(new Vector3(0f, 2.4f, zf), new Vector3(3f, 4.8f, 0.1f), DarkTimber);
        d.Box(new Vector3(0f, 2.6f, zf + 0.05f), new Vector3(4f, 5.2f, 0.06f), PilasterStone);
        d.Box(new Vector3(0f, 2.4f, zf + 0.08f), new Vector3(3f, 4.8f, 0.06f), DarkTimber);
        d.Box(new Vector3(0f, nh - 3f, zf), new Vector3(2.6f, 2.6f, 0.08f), WindowColour);
        d.Box(new Vector3(0f, nh - 3f, zf), new Vector3(2.6f, 2.6f, 0.08f), WindowColour, Quaternion.Euler(0f, 0f, 45f));
        d.Box(new Vector3(0f, 0.15f, zf + 1.5f), new Vector3(6f, 0.3f, 3f), FoundationStone);

        // Bell tower at the front corner.
        float ts = 7f, th = R(36f, 46f);
        Vector3 tc = new Vector3(-(nw * 0.5f + ts * 0.5f - 0.5f), 0f, nl * 0.5f - ts * 0.5f);
        LocalBox("BellTower", t, tc + Vector3.up * th * 0.5f, new Vector3(ts, th, ts), stone);
        for (int s = -1; s <= 1; s += 2)
            for (int q = -1; q <= 1; q += 2)
                d.Box(tc + new Vector3(s * ts * 0.5f, th * 0.5f, q * ts * 0.5f), new Vector3(0.9f, th, 0.9f), PilasterStone);
        for (int face = 0; face < 4; face++)
        {
            Quaternion r = Quaternion.Euler(0f, face * 90f, 0f);
            Vector3 n = r * Vector3.forward;
            Vector3 o = tc + n * (ts * 0.5f + 0.04f);
            for (float y = 6f; y < th - 9f; y += 6.5f)
                d.Box(o + Vector3.up * y, new Vector3(0.7f, 1.6f, 0.08f), WindowColour, r);
            // Belfry: two tall arched openings, string courses, a clock face below.
            for (int s = -1; s <= 1; s += 2)
            {
                d.Box(o + r * Vector3.right * (s * 1.3f) + Vector3.up * (th - 4f), new Vector3(1.4f, 4f, 0.08f), WindowColour, r);
                d.Box(o + r * Vector3.right * (s * 1.3f) + Vector3.up * (th - 1.8f), new Vector3(0.9f, 0.5f, 0.08f), WindowColour, r);
            }
            d.Box(o + Vector3.up * (th - 6.8f), new Vector3(ts + 0.3f, 0.4f, 0.3f), PilasterStone, r);
            d.Box(o + Vector3.up * (th - 0.3f), new Vector3(ts + 0.5f, 0.6f, 0.4f), PilasterStone, r);
            d.Box(o + Vector3.up * (th - 9.5f), new Vector3(2.2f, 2.2f, 0.08f), ClockFace, r);
            d.Box(o + n * 0.05f + Vector3.up * (th - 9.5f), new Vector3(0.12f, 0.9f, 0.06f), DarkTimber, r);
            d.Box(o + n * 0.05f + Vector3.up * (th - 9.5f) + r * Vector3.right * 0.3f, new Vector3(0.6f, 0.12f, 0.06f), DarkTimber, r);
        }
        Pyramid(t, tc + Vector3.up * th, new Vector3(ts + 1f, ts * 1.6f, ts + 1f), RoofCols[2]);
        d.Build(t, "ChurchDetail", false, false);   // visible from afar
    }

    static Mesh pyramid;

    /// <summary>A unit four-sided pyramid (base 1x1 on y=0, apex at y=1), flat-shaded.</summary>
    static Mesh PyramidMesh()
    {
        if (pyramid != null) return pyramid;
        Vector3 apex = new Vector3(0f, 1f, 0f);
        Vector3[] b = { new Vector3(-0.5f, 0f, -0.5f), new Vector3(0.5f, 0f, -0.5f), new Vector3(0.5f, 0f, 0.5f), new Vector3(-0.5f, 0f, 0.5f) };
        var v = new List<Vector3>();
        var tris = new List<int>();
        Vector3 centroid = new Vector3(0f, 0.25f, 0f);
        void Tri(Vector3 p, Vector3 q, Vector3 r)
        {
            // Wind each face so it points away from the middle of the pyramid.
            if (Vector3.Dot(Vector3.Cross(q - p, r - p), (p + q + r) / 3f - centroid) < 0f) { Vector3 tmp = q; q = r; r = tmp; }
            int i = v.Count; v.Add(p); v.Add(q); v.Add(r); tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
        }
        for (int i = 0; i < 4; i++) Tri(b[i], b[(i + 1) % 4], apex);
        Tri(b[0], b[1], b[2]); Tri(b[0], b[2], b[3]);
        pyramid = new Mesh { name = "Spire" };
        pyramid.SetVertices(v);
        pyramid.SetTriangles(tris, 0);
        pyramid.RecalculateNormals();
        pyramid.RecalculateBounds();
        return pyramid;
    }

    static void Pyramid(Transform parent, Vector3 basePos, Vector3 size, Color colour)
    {
        var go = new GameObject("Spire");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = basePos;
        go.transform.localScale = size;
        go.AddComponent<MeshFilter>().sharedMesh = PyramidMesh();
        go.AddComponent<MeshRenderer>().sharedMaterial = Mat(colour);
        var mc = go.AddComponent<MeshCollider>();
        mc.sharedMesh = PyramidMesh();
        mc.convex = true;
    }

    // ------------------------------------------------------------------ the belt inside the wall

    /// <summary>Meadows, fields, pine woods, a few farms, watchtowers and warehouses by the gate.</summary>
    static void BuildBelt(float cityRadius)
    {
        float k = cityRadius / 240f;
        float r0 = RingRadii[RingRadii.Length - 1] * k + StreetW * 0.5f + 2f;
        float r1 = cityRadius - 2f;
        Transform g = Group("Belt");
        Ring("Meadow", (r0 + r1) * 0.5f, r1 - r0, 0.02f, Grass, g);
        // Repaint the avenue over the meadow.
        Quaternion ar = Quaternion.Euler(0f, GateAngle, 0f);
        NoShadow(Box("AvenueOuter", ar * new Vector3(0f, 0.07f, (r0 + r1) * 0.5f), new Vector3(AvenueW, 0.06f, r1 - r0 + 2f), Paving, g, ar, collider: false));
        bool OnAvenue(Vector3 p, float margin) => Mathf.Abs(Mathf.DeltaAngle(Mathf.Atan2(p.x, p.z) * Mathf.Rad2Deg, GateAngle)) * Mathf.Deg2Rad * p.magnitude < AvenueW * 0.5f + margin;
        Vector3 BeltPoint(float inset)
        {
            float a = R(0f, Mathf.PI * 2f), rr = R(r0 + inset, r1 - inset);
            return new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * rr;
        }

        // Warehouses and a granary by the gate.
        int placed = 0;
        for (int tries = 0; tries < 60 && placed < 6; tries++)
        {
            float a = (GateAngle + R(-35f, 35f)) * Mathf.Deg2Rad;
            Vector3 p = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * R(r0 + 12f, r1 - 14f);
            if (OnAvenue(p, 16f) || IsReserved(p, 16f)) continue;
            Warehouse(p, Quaternion.LookRotation(-p), g);
            placed++;
        }
        // Watchtowers: hook points between the roofs and the wall, above the tallest titans' heads.
        placed = 0;
        for (int tries = 0; tries < 300 && placed < 12; tries++)
        {
            Vector3 p = BeltPoint(6f);
            if (OnAvenue(p, 8f) || IsReserved(p, 14f)) continue;
            Watchtower(p, g);
            placed++;
        }
        // Fields with crop rows, and farms beside them.
        var crops = new WardDetail();
        placed = 0;
        for (int tries = 0; tries < 200 && placed < 16; tries++)
        {
            Vector3 p = BeltPoint(12f);
            Vector2 size = new Vector2(R(14f, 24f), R(12f, 18f));
            if (OnAvenue(p, 14f) || IsReserved(p, Mathf.Max(size.x, size.y) * 0.6f)) continue;
            Reserve(p, Mathf.Max(size.x, size.y) * 0.5f);
            Quaternion r = Quaternion.LookRotation(-p) * Quaternion.Euler(0f, R(-10f, 10f), 0f);
            Color crop = Pick(CropCols);
            crops.Box(p + Vector3.up * 0.04f, new Vector3(size.x, 0.05f, size.y), crop, r);
            for (float z = -size.y * 0.5f + 0.8f; z < size.y * 0.5f; z += 1.4f)
                crops.Box(p + r * new Vector3(0f, 0.18f, z), new Vector3(size.x - 0.6f, 0.3f, 0.5f), crop * 0.8f + Color.black * 0.2f, r);
            Vector3 farm = p + r * new Vector3(size.x * 0.5f + 7f, 0f, 0f);
            if (!IsReserved(farm, 6f) && !OnAvenue(farm, 8f))
            {
                Reserve(farm, 6f);
                if (rng.NextDouble() < 0.6)
                    { float fw = R(8f, 10f); Townhouse(g, farm, r, fw, fw, R(8f, 10f), rng.Next(1, 3), true, true, false, Pick(Plaster), Pick(RoofCols), Pick(ShutterCols), rng.NextDouble() < 0.5); }
                else
                    Shanty(farm, g);
            }
            placed++;
        }
        crops.Build(g, "Fields", true, false);
        // Pine woods in clumps along the foot of the wall, and a few loose trees.
        for (int c = 0; c < 22; c++)
        {
            float a = R(0f, Mathf.PI * 2f);
            Vector3 centre = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * R(r1 - 22f, r1 - 6f);
            if (OnAvenue(centre, 14f)) continue;
            int trees = rng.Next(5, 13);
            for (int i = 0; i < trees; i++)
            {
                Vector2 off = Random2(10f);
                Vector3 p = centre + new Vector3(off.x, 0f, off.y);
                if (p.magnitude > r1 - 3f || IsReserved(p, 2f) || OnAvenue(p, 6f)) continue;
                Pine(p, g, R(9f, 17f));
            }
        }
        for (int i = 0; i < 40; i++)
        {
            Vector3 p = BeltPoint(3f);
            if (IsReserved(p, 3f) || OnAvenue(p, 6f)) continue;
            if (rng.NextDouble() < 0.6) Pine(p, g, R(8f, 15f)); else LeafyTree(p, g, R(6f, 9f));
        }
    }

    static void Watchtower(Vector3 p, Transform g)
    {
        float h = R(32f, 46f);
        Reserve(p, 8f);
        BeginMerge(g);
        for (int k = 0; k < 4; k++)
        {
            Vector3 corner = p + new Vector3(k < 2 ? -2.6f : 2.6f, 0f, k % 2 == 0 ? -2.6f : 2.6f);
            Box("Leg", corner + Vector3.up * h * 0.5f, new Vector3(0.85f, h, 0.85f), DarkTimber, g);
        }
        for (float y = 7f; y < h - 2f; y += 7f)
            Box("Brace", p + Vector3.up * y, new Vector3(6f, 0.45f, 6f), Wood, g);
        Box("Deck", p + Vector3.up * h, new Vector3(7.6f, 0.6f, 7.6f), Wood, g);      // flat: resupply stations can land here
        Box("Rail", p + Vector3.up * (h + 0.9f) + Vector3.forward * 3.7f, new Vector3(7.6f, 1.2f, 0.2f), Wood, g);
        Box("Rail", p + Vector3.up * (h + 0.9f) - Vector3.forward * 3.7f, new Vector3(7.6f, 1.2f, 0.2f), Wood, g);
        PitchedRoof(p + Vector3.up * (h + 3.4f), new Vector3(8.4f, 3f, 8.4f), RoofCols[rng.Next(RoofCols.Length)], g);
        EndMerge("Watchtower");
    }

    static Mesh cone;

    /// <summary>A unit cone (radius 0.5 at y=0, tip at y=1), 8 sides, flat-shaded.</summary>
    static Mesh ConeMesh()
    {
        if (cone != null) return cone;
        const int sides = 8;
        var v = new List<Vector3>();
        var tris = new List<int>();
        Vector3 tip = Vector3.up, mid = new Vector3(0f, 0.25f, 0f);
        void Tri(Vector3 p, Vector3 q, Vector3 r)
        {
            if (Vector3.Dot(Vector3.Cross(q - p, r - p), (p + q + r) / 3f - mid) < 0f) { Vector3 tmp = q; q = r; r = tmp; }
            int i = v.Count; v.Add(p); v.Add(q); v.Add(r); tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
        }
        for (int i = 0; i < sides; i++)
        {
            float a0 = i / (float)sides * Mathf.PI * 2f, a1 = (i + 1) / (float)sides * Mathf.PI * 2f;
            Vector3 p0 = new Vector3(Mathf.Sin(a0) * 0.5f, 0f, Mathf.Cos(a0) * 0.5f), p1 = new Vector3(Mathf.Sin(a1) * 0.5f, 0f, Mathf.Cos(a1) * 0.5f);
            Tri(p0, p1, tip);
            Tri(p0, p1, Vector3.zero);
        }
        cone = new Mesh { name = "Cone" };
        cone.SetVertices(v);
        cone.SetTriangles(tris, 0);
        cone.RecalculateNormals();
        cone.RecalculateBounds();
        return cone;
    }

    /// <summary>A pine: a trunk and two stacked cones. Solid, so it's something to hook onto.</summary>
    static void Pine(Vector3 p, Transform g, float h)
    {
        Reserve(p, 1.5f);
        var tree = new GameObject("Pine").transform;
        tree.SetParent(g, false);
        tree.position = p;
        tree.rotation = Quaternion.Euler(0f, R(0f, 360f), 0f);
        var savedMerge = mergeInto; mergeInto = null;   // each tree its own pieces, so it can break on its own
        Box("Trunk", p + Vector3.up * h * 0.2f, new Vector3(0.6f, h * 0.4f, 0.6f), Bark, tree);
        Color leaf = Pick(PineCols);
        tree.gameObject.AddComponent<BreakableTree>().leafColour = leaf;
        tree.gameObject.AddComponent<Crushable>();
        if (mergeInto != null)   // (no longer used: trees are never merged now)
        {
            for (int i = 0; i < 2; i++)
            {
                var c = new GameObject("Needles");
                c.transform.SetParent(tree, false);
                c.transform.localPosition = Vector3.up * (h * (0.18f + 0.3f * i));
                Vector3 cs = new Vector3(h * (0.42f - 0.12f * i), h * (0.62f - 0.12f * i), h * (0.42f - 0.12f * i));
                c.transform.localScale = cs;
                var cmc = c.AddComponent<MeshCollider>();
                cmc.sharedMesh = ConeMesh();
                cmc.convex = true;
                mergeInto.AddMesh(ConeMesh(), c.transform.position, tree.rotation, cs, leaf);
            }
            return;
        }
        for (int i = 0; i < 2; i++)
        {
            var c = new GameObject("Needles");
            c.transform.SetParent(tree, false);
            c.transform.localPosition = Vector3.up * (h * (0.18f + 0.3f * i));
            c.transform.localScale = new Vector3(h * (0.42f - 0.12f * i), h * (0.62f - 0.12f * i), h * (0.42f - 0.12f * i));
            c.AddComponent<MeshFilter>().sharedMesh = ConeMesh();
            c.AddComponent<MeshRenderer>().sharedMaterial = Mat(leaf);
            var mc = c.AddComponent<MeshCollider>();
            mc.sharedMesh = ConeMesh();
            mc.convex = true;
        }
        mergeInto = savedMerge;
    }

    static void LeafyTree(Vector3 p, Transform g, float h)
    {
        Reserve(p, 2f);
        var tree = new GameObject("LeafTree").transform;
        tree.SetParent(g, false); tree.position = p;
        Box("Trunk", p + Vector3.up * h * 0.3f, new Vector3(0.55f, h * 0.6f, 0.55f), Bark, tree);
        var crown = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        crown.name = "Crown";
        crown.transform.SetParent(tree, false);
        Color lc = Pick(LeafCols);
        tree.gameObject.AddComponent<BreakableTree>().leafColour = lc;
        tree.gameObject.AddComponent<Crushable>();
        crown.transform.position = p + Vector3.up * h * 0.7f;
        crown.transform.localScale = new Vector3(h * 0.6f, h * 0.55f, h * 0.6f);
        crown.GetComponent<MeshRenderer>().sharedMaterial = Mat(lc);
    }

    static void Shanty(Vector3 p, Transform parent)
    {
        float w = R(5f, 7.5f), l = R(5f, 7.5f), h = R(3.4f, 4.4f);
        Quaternion rot = Quaternion.Euler(0f, R(-20f, 20f), 0f);
        var shack = new GameObject("Shanty");
        shack.transform.SetParent(parent, false);
        shack.transform.SetPositionAndRotation(p, rot);
        Transform t = shack.transform;
        var d = new WardDetail();
        Color wall = rng.NextDouble() < 0.5 ? Wood : new Color(0.5f, 0.45f, 0.38f);
        LocalBox("Walls", t, new Vector3(0f, h * 0.5f, 0f), new Vector3(w, h, l), wall);
        Color roof = Pick(RoofCols);
        float roofH = R(1f, 1.6f);
        Gable(t, new Vector3(0f, h, 0f), new Vector3(w + 0.8f, roofH + 0.14f, l), wall);
        PitchedRoofLocal(t, new Vector3(0f, h, 0f), new Vector3(w + 0.8f, roofH, l + 0.8f), roof);
        for (float py = 0.5f; py < h; py += 0.5f)
            d.Box(new Vector3(0f, py, 0f), new Vector3(w + 0.05f, 0.05f, l + 0.05f), DarkTimber);
        d.Box(new Vector3(-w * 0.2f, 1.1f, l * 0.5f + 0.04f), new Vector3(1.1f, 2.2f, 0.08f), DarkTimber);
        d.Box(new Vector3(w * 0.5f + 0.03f, h * 0.6f, 0f), new Vector3(0.07f, 0.8f, 0.9f), WindowColour);
        d.Build(t);
        if (rng.NextDouble() < 0.5) LocalBox("Crate", t, new Vector3(w * 0.5f + 0.7f, 0.45f, -l * 0.25f), Vector3.one * 0.9f, Wood);
        if (rng.NextDouble() < 0.4) LocalBox("HayBale", t, new Vector3(-w * 0.5f - 0.9f, 0.6f, l * 0.2f), new Vector3(1.2f, 1.2f, 1.6f), new Color(0.8f, 0.68f, 0.38f));
        shack.AddComponent<Crushable>();
    }

    static void BuildLaundry()
    {
        // Lines strung across the street between facing houses, with washing hanging off them.
        Transform g = Group("Laundry");
        int lines = 0;
        for (int i = 0; i < laundryAnchors.Count && lines < 70; i++)
        {
            if (rng.NextDouble() > 0.35) continue;
            Vector3 a = laundryAnchors[i];
            Vector3 b = Vector3.zero; float best = float.MaxValue; int bi = -1;
            for (int j = 0; j < laundryAnchors.Count; j++)
            {
                if (j == i) continue;
                // Only straight across the street to a house facing this one.
                Vector3 to = laundryAnchors[j] - a;
                float d = to.magnitude;
                if (d < 6f || d > 18f || d >= best) continue;
                if (Vector3.Dot(to / d, laundryNormals[i]) < 0.85f || Vector3.Dot(laundryNormals[j], laundryNormals[i]) > -0.7f) continue;
                best = d; b = laundryAnchors[j]; bi = j;
            }
            if (best == float.MaxValue) continue;
            Vector3 mid = (a + b) * 0.5f;
            Quaternion rot = Quaternion.LookRotation(b - a);
            var line = NoShadow(Box("Line", mid, new Vector3(0.05f, 0.05f, best), new Color(0.3f, 0.28f, 0.25f), g, rot, collider: false));
            laundryOwners[i].attached.Add(line);
            if (bi >= 0) laundryOwners[bi].attached.Add(line);
            int clothes = rng.Next(2, 6);
            for (int k = 0; k < clothes; k++)
            {
                float f = (k + 1f) / (clothes + 1f);
                Vector3 cp = Vector3.Lerp(a, b, f) + Vector3.down * 0.45f;
                var washing = Box("Washing", cp, new Vector3(0.05f, R(0.6f, 1f), R(0.5f, 0.9f)), Pick(Cloth), g, rot, collider: false);
                laundryOwners[i].attached.Add(washing);
                if (bi >= 0) laundryOwners[bi].attached.Add(washing);
            }
            lines++;
        }
    }

    static GameObject Smoke(Vector3 at)
    {
        var go = new GameObject("ChimneySmoke");
        go.transform.SetParent(root, false);
        go.transform.position = at;
        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(4f, 7f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 1.6f);
        main.startSize = new ParticleSystem.MinMaxCurve(1f, 2f);
        main.startColor = new Color(0.55f, 0.53f, 0.52f, 0.35f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 40;
        var emission = ps.emission;
        emission.rateOverTime = 4f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 8f;
        shape.radius = 0.2f;
        go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.5f, 1f, 3f));
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                     new[] { new GradientAlphaKey(0.5f, 0f), new GradientAlphaKey(0f, 1f) });
        col.color = grad;
        var force = ps.forceOverLifetime;
        force.enabled = true;
        force.x = new ParticleSystem.MinMaxCurve(0.4f);   // a light breeze
        // Reuse the soft steam texture.
        go.GetComponent<ParticleSystemRenderer>().sharedMaterial = SteamMaterial();
        return go;
    }

    static Material steamMat;
    static Material SteamMaterial()
    {
        if (steamMat != null) return steamMat;
        const int size = 32;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
            }
        tex.Apply();
        Shader shader = Shader.Find("Sprites/Default");
        steamMat = new Material(shader) { name = "Smoke", mainTexture = tex };
        return steamMat;
    }

    // ------------------------------------------------------------------ helpers

    static Transform Group(string name)
    {
        var g = new GameObject(name).transform;
        g.SetParent(root, false);
        return g;
    }

    /// <summary>
    /// While set, Box / PitchedRoof / Pine draw into this merged mesh (world space) and only create
    /// invisible colliders. Flush with EndMerge. Cuts thousands of renderers down to a few.
    /// </summary>
    static WardDetail mergeInto;
    static Transform mergeParent;

    static void BeginMerge(Transform parent) { mergeInto = new WardDetail(); mergeParent = parent; }

    static void EndMerge(string name)
    {
        if (mergeInto != null && mergeParent != null) mergeInto.Build(mergeParent, name, true, false);
        mergeInto = null; mergeParent = null;
    }

    /// <summary>Flat road overlays and thin washing lines cast no shadow and get no outline: in the shadow map they only made
    /// long, broken black lines that crawled across the ground as the camera moved.</summary>
    static readonly Dictionary<Material, Material> noOutline = new Dictionary<Material, Material>();
    static GameObject NoShadow(GameObject go)
    {
        if (go == null || !go.TryGetComponent(out MeshRenderer mr)) return go;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        // No ink outline either: round a 6 cm-thick road slab it drew black lines along every edge.
        Material m = mr.sharedMaterial;
        if (m != null)
        {
            if (!noOutline.TryGetValue(m, out Material t) || t == null)
            {
                t = new Material(m) { name = m.name + "_Flat" };   // same surface and colour, no outline
                t.SetShaderPassEnabled("SRPDefaultUnlit", false);
                if (t.HasProperty("_OutlinePixels")) t.SetFloat("_OutlinePixels", 0f);
                noOutline[m] = t;
            }
            mr.sharedMaterial = t;
        }
        return go;
    }

    static GameObject Box(string name, Vector3 pos, Vector3 size, Color colour, Transform parent = null, Quaternion? rot = null, bool collider = true)
    {
        if (mergeInto != null)
        {
            mergeInto.Box(pos, size, colour, rot);
            if (!collider) return null;
            var solid = new GameObject(name);
            solid.transform.SetParent(parent != null ? parent : root, false);
            solid.transform.SetPositionAndRotation(pos, rot ?? Quaternion.identity);
            solid.AddComponent<BoxCollider>().size = size;
            return solid;
        }
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent != null ? parent : root, false);
        go.transform.SetPositionAndRotation(pos, rot ?? Quaternion.identity);
        go.transform.localScale = size;
        go.GetComponent<MeshRenderer>().sharedMaterial = Mat(colour);
        if (!collider) Kill(go.GetComponent<Collider>());
        return go;
    }

    static GameObject LocalBox(string name, Transform parent, Vector3 localPos, Vector3 size, Color colour, bool collider = true)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = size;
        go.GetComponent<MeshRenderer>().sharedMaterial = Mat(colour);
        if (!collider) Kill(go.GetComponent<Collider>());
        return go;
    }

    static void Cylinder(string name, Vector3 pos, Vector3 size, Color colour, Transform parent)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        go.transform.localScale = size;
        go.GetComponent<MeshRenderer>().sharedMaterial = Mat(colour);
    }

    static void Ring(string name, float radius, float width, float y, Color colour, Transform parent)
    {
        int n = 64;
        for (int i = 0; i < n; i++)
        {
            float a = (i + 0.5f) / n * 360f;
            Quaternion r = Quaternion.Euler(0f, a, 0f);
            NoShadow(Box(name, r * new Vector3(0f, y, radius), new Vector3(2f * Mathf.PI * radius / n * 1.05f, 0.06f, width), colour, parent, r, collider: false));
        }
    }

    /// <summary>A gable roof: two sloped slabs meeting at a ridge.</summary>
    static void PitchedRoof(Vector3 baseCentre, Vector3 size, Color colour, Transform parent)
    {
        if (mergeInto != null)
        {
            var wedge = new GameObject("Roof");
            wedge.transform.SetParent(parent, false);
            wedge.transform.position = baseCentre;
            Vector3 gs = new Vector3(size.x, size.y + 0.14f, size.z * 0.95f);
            wedge.transform.localScale = gs;
            var wmc = wedge.AddComponent<MeshCollider>();
            wmc.sharedMesh = Prism();
            wmc.convex = true;
            mergeInto.Prism(baseCentre, gs, colour * 0.8f, Quaternion.identity);
            RoofSlabs(mergeInto, baseCentre, Quaternion.identity, size, colour);
            return;
        }
        var holder = new GameObject("Roof").transform;
        holder.SetParent(parent, false);
        holder.position = baseCentre;
        Gable(holder, Vector3.zero, new Vector3(size.x, size.y + 0.14f, size.z * 0.95f), colour * 0.8f);
        PitchedRoofLocal(holder, Vector3.zero, size, colour);
    }

    static void PitchedRoofLocal(Transform parent, Vector3 basePos, Vector3 size, Color colour)
    {
        float half = size.x * 0.5f;
        float slope = Mathf.Atan2(size.y, half) * Mathf.Rad2Deg;
        float slabLen = Mathf.Sqrt(half * half + size.y * size.y);
        for (int i = 0; i < 2; i++)
        {
            float s = i == 0 ? -1f : 1f;
            var slab = LocalBox("RoofSlab", parent, basePos + new Vector3(s * half * 0.5f, size.y * 0.5f, 0f), new Vector3(slabLen, 0.25f, size.z), colour, false);
            slab.transform.localRotation = Quaternion.Euler(0f, 0f, -s * slope);
        }
    }

    /// <summary>An invisible box collider (the visible box goes into the building's shell mesh).</summary>
    static void Solid(string name, Transform parent, WardDetail shell, Vector3 localPos, Vector3 size, Color colour)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.AddComponent<BoxCollider>().size = size;
        shell.Box(localPos, size, colour);
    }

    /// <summary>An invisible solid roof wedge, drawn as part of the shell mesh.</summary>
    static void SolidGable(string name, Transform parent, WardDetail shell, Vector3 basePos, Quaternion rot, Vector3 size, Color colour)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = basePos;
        go.transform.localRotation = rot;
        go.transform.localScale = size;
        var mc = go.AddComponent<MeshCollider>();
        mc.sharedMesh = Prism();
        mc.convex = true;
        shell.Prism(basePos, size, colour, rot);
    }

    /// <summary>The two sloped roof boards of a gable roof, drawn into a shell mesh (same shape as PitchedRoofLocal).</summary>
    static void RoofSlabs(WardDetail shell, Vector3 basePos, Quaternion rot, Vector3 size, Color colour)
    {
        float half = size.x * 0.5f;
        float slope = Mathf.Atan2(size.y, half) * Mathf.Rad2Deg;
        float slabLen = Mathf.Sqrt(half * half + size.y * size.y);
        for (int i = 0; i < 2; i++)
        {
            float s = i == 0 ? -1f : 1f;
            shell.Box(basePos + rot * new Vector3(s * half * 0.5f, size.y * 0.5f, 0f), new Vector3(slabLen, 0.25f, size.z), colour, rot * Quaternion.Euler(0f, 0f, -s * slope));
        }
    }

    static Mesh prism;

    /// <summary>A unit triangular prism (base 1 wide on y=0, ridge at y=1, 1 long), flat-shaded.</summary>
    static Mesh Prism()
    {
        if (prism != null) return prism;
        Vector3 a = new Vector3(-0.5f, 0f, -0.5f), b = new Vector3(0.5f, 0f, -0.5f), c = new Vector3(0f, 1f, -0.5f);
        Vector3 a2 = new Vector3(-0.5f, 0f, 0.5f), b2 = new Vector3(0.5f, 0f, 0.5f), c2 = new Vector3(0f, 1f, 0.5f);
        var v = new List<Vector3>();
        var tris = new List<int>();
        void Tri(Vector3 p, Vector3 q, Vector3 r) { int i = v.Count; v.Add(p); v.Add(q); v.Add(r); tris.Add(i); tris.Add(i + 1); tris.Add(i + 2); }
        void Quad(Vector3 p, Vector3 q, Vector3 r, Vector3 u) { Tri(p, q, r); Tri(p, r, u); }
        Tri(a, c, b);            // front end
        Tri(a2, b2, c2);         // back end
        Quad(a, a2, c2, c);      // left slope
        Quad(b, c, c2, b2);      // right slope
        Quad(a, b, b2, a2);      // bottom
        prism = new Mesh { name = "RoofPrism" };
        prism.SetVertices(v);
        prism.SetTriangles(tris, 0);
        prism.RecalculateNormals();
        prism.RecalculateBounds();
        return prism;
    }

    /// <summary>A solid roof wedge: closes the gable ends and leaves no gap to get stuck in.</summary>
    static void Gable(Transform parent, Vector3 basePos, Vector3 size, Color colour)
    {
        var go = new GameObject("Gable");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = basePos;
        go.transform.localScale = size;
        go.AddComponent<MeshFilter>().sharedMesh = Prism();
        go.AddComponent<MeshRenderer>().sharedMaterial = Mat(colour);
        var mc = go.AddComponent<MeshCollider>();
        mc.sharedMesh = Prism();
        mc.convex = true;
    }

    static void Kill(Object o)
    {
        if (o == null) return;
        if (Application.isPlaying) Object.Destroy(o); else Object.DestroyImmediate(o);
    }

    static readonly Dictionary<Color, Material> trimMaterials = new Dictionary<Color, Material>();

    /// <summary>Material for small trim: same colour, but no ink outline (at a distance outlines on tiny
    /// parts turn into noisy dots, and they double the drawing cost).</summary>
    static Material TrimMat(Color c)
    {
        if (trimMaterials.TryGetValue(c, out Material m) && m != null) return m;
        m = new Material(Mat(c)) { name = "WardTrim_" + ColorUtility.ToHtmlStringRGB(c) };
        m.SetShaderPassEnabled("SRPDefaultUnlit", false);
        if (m.HasProperty("_OutlinePixels")) m.SetFloat("_OutlinePixels", 0f);
        trimMaterials[c] = m;
        return m;
    }

    static Material vertexColourMat, vertexColourTrimMat;

    /// <summary>One shared material for all merged building meshes: colour comes from the mesh itself,
    /// so thousands of houses can be drawn in a handful of batches.</summary>
    static Material VertexColourMat(bool trim)
    {
        if (trim && vertexColourTrimMat != null) return vertexColourTrimMat;
        if (!trim && vertexColourMat != null) return vertexColourMat;
        var m = new Material(Mat(Color.white)) { name = trim ? "WardMergedTrim" : "WardMerged" };
        if (m.HasProperty("_UseVertexColor")) m.SetFloat("_UseVertexColor", 1f);
        m.enableInstancing = false;
        if (trim)
        {
            m.SetShaderPassEnabled("SRPDefaultUnlit", false);
            if (m.HasProperty("_OutlinePixels")) m.SetFloat("_OutlinePixels", 0f);
            vertexColourTrimMat = m;
        }
        else vertexColourMat = m;
        return m;
    }

    static Material Mat(Color c)
    {
        if (materials.TryGetValue(c, out Material m) && m != null) return m;
        // Real photo-scanned materials (stone, plaster, timber, tiles...) with physically based lighting.
        m = SurfaceLibrary.Make(c);
        m.name = "Ward_" + ColorUtility.ToHtmlStringRGB(c);
        materials[c] = m;
        return m;
    }

    static void Reserve(Vector3 p, float radius) => occupied.Add(new Bounds(new Vector3(p.x, 0f, p.z), new Vector3(radius * 2f, 1f, radius * 2f)));

    static bool IsReserved(Vector3 p, float margin)
    {
        var b = new Bounds(new Vector3(p.x, 0f, p.z), new Vector3(margin * 2f, 1f, margin * 2f));
        foreach (Bounds o in occupied) if (o.Intersects(b)) return true;
        return false;
    }

    static float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
    static T Pick<T>(T[] a) => a[rng.Next(a.Length)];
    static Vector2 Random2(float radius)
    {
        float a = R(0f, Mathf.PI * 2f), r = Mathf.Sqrt((float)rng.NextDouble()) * radius;
        return new Vector2(Mathf.Sin(a) * r, Mathf.Cos(a) * r);
    }
}

/// <summary>
/// A low building a big titan can walk straight through: it collapses into a rubble heap with
/// dust. TitanAI calls Crush(); its avoidance ignores crushable buildings that are below its waist.
/// </summary>
public class Crushable : MonoBehaviour
{
    public bool Crushed { get; private set; }
    /// <summary>Things strung from this building (laundry lines) that fall with it.</summary>
    public readonly List<GameObject> attached = new List<GameObject>();
    /// <summary>Materials for the rubble (houses drawn as one merged mesh have no separate wall renderer).</summary>
    public Material wallMaterial, roofMaterial;
    Bounds bounds;
    bool boundsReady;

    public Bounds WorldBounds
    {
        get
        {
            if (!boundsReady)
            {
                bounds = new Bounds(transform.position, Vector3.zero);
                foreach (Renderer r in GetComponentsInChildren<Renderer>()) bounds.Encapsulate(r.bounds);
                boundsReady = true;
            }
            return bounds;
        }
    }

    public void Crush(Vector3 from)
    {
        if (Crushed) return;
        var watch = System.Diagnostics.Stopwatch.StartNew();
        CrushNow(from);
        if (watch.ElapsedMilliseconds > 8) Debug.Log($"[Perf] house collapse took {watch.ElapsedMilliseconds} ms");
    }

    void CrushNow(Vector3 from)
    {
        Crushed = true;
        var tree = GetComponent<BreakableTree>();
        if (tree != null) { tree.Break(from); return; }   // trees snap and topple instead of becoming a heap
        Bounds b = WorldBounds;
        SteamFX.Burst(b.center, Mathf.Max(b.extents.x, b.extents.z) * 0.6f, 30);
        SoundFX.Play(SoundFX.Clip.BigImpact, b.center, 0.6f, 1.4f);
        CameraShake.Add(0.05f);
        // Collapse into a rubble heap: a low mound with broken beams and roof slabs sticking out.
        Material wallMat = wallMaterial, roofMat = roofMaterial;
        foreach (Renderer r in GetComponentsInChildren<Renderer>())
        {
            if (wallMat == null && r.name == "Walls") wallMat = r.sharedMaterial;
            if (roofMat == null && (r.name == "RoofSlab" || r.name == "LeanRoof")) roofMat = r.sharedMaterial;
            r.enabled = false;
        }
        foreach (Collider c in GetComponentsInChildren<Collider>()) c.enabled = false;
        foreach (ParticleSystem ps in GetComponentsInChildren<ParticleSystem>()) ps.Stop();
        foreach (GameObject a in attached) if (a != null) Destroy(a);

        if (roofMat == null) roofMat = wallMat;
        // Broken masonry: cut stone and dusty rock (the house's own wall material is drawn per vertex, which loose pieces don't carry).
        if (rubbleStone == null) rubbleStone = SurfaceLibrary.Make(new Color(0.66f, 0.62f, 0.56f), 1);
        if (rubbleHeap == null) rubbleHeap = SurfaceLibrary.Make(new Color(0.58f, 0.54f, 0.48f), 8);
        wallMat = rubbleStone;
        Vector3 away = b.center - from; away.y = 0f;
        away = away.sqrMagnitude > 0.01f ? away.normalized : Vector3.forward;
        float w = Mathf.Max(b.extents.x, b.extents.z);
        Vector3 ground = new Vector3(b.center.x, b.min.y, b.center.z) + away * w * 0.3f;
        // The heap itself: solid, with sloping sides you can walk up and over.
        Mound(ground, Quaternion.LookRotation(away), new Vector2(w * 1.7f, w * 1.4f), Mathf.Clamp(w * 0.3f, 0.9f, 1.6f), rubbleHeap);
        // Chunks of wall and roof break away and tumble down onto the heap (real physics; they settle, then freeze).
        StartCoroutine(Chunks(b, away, wallMat, roofMat));
        StartCoroutine(DropRoofProps(b));
        StartCoroutine(DustCloud(b));
        for (int i = 0; i < 5; i++)
        {
            Vector3 p = ground + new Vector3(Random.Range(-w, w) * 0.7f, Random.Range(0.3f, 0.7f), Random.Range(-w, w) * 0.6f);
            Quaternion r = Quaternion.Euler(Random.Range(-25f, 25f), Random.Range(0f, 360f), Random.Range(-25f, 25f));
            bool slab = i < 2;
            // Roof slabs are solid (you land on them); thin beams are just for looks, so they never snag you.
            Debris(p, slab ? new Vector3(w * 0.9f, 0.2f, w * 0.7f) : new Vector3(0.3f, 0.3f, w * Random.Range(0.8f, 1.4f)), r, slab ? roofMat : wallMat, slab);
        }
    }

    public static int LiveChunks { get; private set; }
    static Material rubbleStone, rubbleHeap;
    static Collider[] playerColliders;

    System.Collections.IEnumerator Chunks(Bounds b, Vector3 away, Material wallMat, Material roofMat)
    {
        if (playerColliders == null || playerColliders.Length == 0 || playerColliders[0] == null)
        {
            var pc = FindFirstObjectByType<PlayerController>();
            playerColliders = pc != null ? pc.GetComponentsInChildren<Collider>() : new Collider[0];
        }
        int n = Mathf.Clamp(Mathf.RoundToInt(b.size.y * 0.9f), 6, 14);
        var bodies = new List<Rigidbody>();
        for (int i = 0; i < n; i++)
        {
            bool roof = i < n / 3;
            float h = roof ? Random.Range(0.75f, 0.95f) : Random.Range(0.25f, 0.8f);
            Vector3 p = new Vector3(Random.Range(b.min.x, b.max.x), Mathf.Lerp(b.min.y, b.max.y, h), Random.Range(b.min.z, b.max.z));
            Vector3 size = roof ? new Vector3(Random.Range(1.2f, 2.6f), 0.22f, Random.Range(1f, 2.2f))
                                : new Vector3(Random.Range(0.6f, 1.8f), Random.Range(0.5f, 1.4f), Random.Range(0.35f, 0.6f));
            var c = GameObject.CreatePrimitive(PrimitiveType.Cube);
            c.name = "RubbleChunk"; c.layer = 2;   // hooks and wall checks ignore it
            c.transform.SetParent(transform, true);
            c.transform.SetPositionAndRotation(p, Random.rotation);
            c.transform.localScale = size;
            var mr = c.GetComponent<MeshRenderer>();
            if ((roof ? roofMat : wallMat) != null) mr.sharedMaterial = roof ? roofMat : wallMat;
            var col = c.GetComponent<Collider>();
            foreach (var pcol in playerColliders) if (pcol != null) Physics.IgnoreCollision(col, pcol);
            var rb = c.AddComponent<Rigidbody>();
            rb.mass = size.x * size.y * size.z * 1800f;
            rb.linearVelocity = (away * Random.Range(1f, 4f) + Random.insideUnitSphere * 2f) + Vector3.up * Random.Range(0f, 2f);
            rb.angularVelocity = Random.insideUnitSphere * 3f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            bodies.Add(rb);
            LiveChunks++;
            if (i % 4 == 3) yield return null;   // spread the cost over a few frames
        }
        // Settle, then freeze in place as part of the heap (no more physics, no collider to snag on). A titan's foot can
        // still kick a chunk, so speeds are capped, and nothing freezes until it's resting on something.
        float t = 0f;
        while (t < 20f)
        {
            t += Time.deltaTime;
            bool allDone = t > 1.5f;
            foreach (var rb in bodies)
            {
                if (rb == null) continue;
                if (rb.linearVelocity.sqrMagnitude > 196f) rb.linearVelocity = rb.linearVelocity.normalized * 14f;
                if (!(rb.IsSleeping() || rb.linearVelocity.sqrMagnitude < 0.05f) || !Resting(rb)) allDone = false;
            }
            if (allDone) break;
            yield return null;
        }
        foreach (var rb in bodies)
        {
            if (rb == null) continue;
            // Anything that fell through the world, or is still not lying on something, is removed rather than left hanging.
            bool lost = rb.position.y < b.min.y - 3f || !Resting(rb);
            var go = rb.gameObject;
            Destroy(rb);
            var col = go.GetComponent<Collider>(); if (col != null) Destroy(col);
            if (lost) Destroy(go);
            LiveChunks--;
        }
    }

    /// <summary>Is this piece lying on something (the street, the heap, another piece)?</summary>
    public static bool Resting(Rigidbody rb)
    {
        var col = rb.GetComponent<Collider>();
        Bounds bb = col != null ? col.bounds : new Bounds(rb.position, Vector3.one * 0.3f);
        var hits = Physics.RaycastAll(new Vector3(bb.center.x, bb.min.y + 0.15f, bb.center.z), Vector3.down, 0.6f, ~0, QueryTriggerInteraction.Ignore);
        foreach (var h in hits) if (h.collider != col && !h.collider.transform.IsChildOf(rb.transform)) return true;
        return Physics.OverlapBox(bb.center + Vector3.down * 0.1f, bb.extents + Vector3.one * 0.05f, rb.rotation, ~0, QueryTriggerInteraction.Ignore).Length > 1;
    }

    System.Collections.IEnumerator DropRoofProps(Bounds b)
    {
        yield return new WaitForFixedUpdate();   // the rubble heap's collider is in by now
        Bounds above = b; above.Expand(new Vector3(1f, 6f, 1f));
        foreach (var st in FindObjectsByType<ResupplyStation>(FindObjectsSortMode.None))
        {
            Vector3 p = st.transform.position;
            if (!above.Contains(p) || p.y < b.min.y + 1f) continue;
            var own = st.GetComponentsInChildren<Collider>();
            foreach (var c in own) c.enabled = false;
            Vector3 to = new Vector3(p.x, b.min.y, p.z);
            if (Physics.Raycast(p + Vector3.up * 0.5f, Vector3.down, out RaycastHit hit, 80f, ~(1 << 2), QueryTriggerInteraction.Ignore)) to = hit.point;
            foreach (var c in own) c.enabled = true;
            // A short fall rather than a teleport.
            float t = 0f, dur = Mathf.Clamp(Mathf.Sqrt(2f * Mathf.Max(0f, p.y - to.y) / 9.81f), 0.1f, 1.5f);
            while (t < dur && st != null) { t += Time.deltaTime; float k = t / dur; st.transform.position = Vector3.Lerp(p, to, k * k); yield return null; }
            if (st != null) { st.transform.position = to; SteamFX.Burst(to + Vector3.up * 0.3f, 1f, 8, new Color(0.62f, 0.56f, 0.48f, 0.8f)); }
        }
    }

    System.Collections.IEnumerator DustCloud(Bounds b)
    {
        Color dust = new Color(0.62f, 0.56f, 0.48f, 0.85f);
        float w = Mathf.Max(b.extents.x, b.extents.z);
        for (int k = 0; k < 6; k++)
        {
            for (int i = 0; i < 4; i++)
            {
                float a = Random.value * Mathf.PI * 2f, d = w * (0.4f + k * 0.25f);
                SteamFX.Burst(new Vector3(b.center.x + Mathf.Cos(a) * d, b.min.y + 0.8f + Random.value * 1.5f, b.center.z + Mathf.Sin(a) * d), w * 0.45f, 8, dust);
            }
            yield return new WaitForSeconds(0.18f);
        }
    }

    /// <summary>A rubble mound: a squashed, slightly irregular frustum, solid, sides no steeper than about 35 degrees.</summary>
    void Mound(Vector3 groundCentre, Quaternion rot, Vector2 baseSize, float height, Material m)
    {
        const int sides = 8;
        var verts = new List<Vector3>();
        var tris = new List<int>();
        float topScale = 0.35f;
        for (int i = 0; i < sides; i++)
        {
            float a = i * Mathf.PI * 2f / sides;
            float jitter = Random.Range(0.85f, 1.1f);
            Vector3 b = new Vector3(Mathf.Cos(a) * baseSize.x * 0.5f * jitter, 0f, Mathf.Sin(a) * baseSize.y * 0.5f * jitter);
            verts.Add(b);
            verts.Add(new Vector3(b.x * topScale, height * Random.Range(0.85f, 1.1f), b.z * topScale));
        }
        int top = verts.Count; verts.Add(new Vector3(0f, height, 0f));
        for (int i = 0; i < sides; i++)
        {
            int b0 = i * 2, t0 = b0 + 1, b1 = ((i + 1) % sides) * 2, t1 = b1 + 1;
            tris.AddRange(new[] { b0, t0, t1, b0, t1, b1, t0, top, t1 });   // wound to face outwards
        }
        var mesh = new Mesh { name = "RubbleMound" };
        mesh.SetVertices(verts);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        var go = new GameObject("RubbleMound");
        go.transform.SetParent(transform, true);
        go.transform.SetPositionAndRotation(groundCentre, rot);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        if (m != null) mr.sharedMaterial = m;
        var mc = go.AddComponent<MeshCollider>();
        mc.sharedMesh = mesh;
        mc.convex = true;
    }

    void Debris(Vector3 pos, Vector3 size, Quaternion rot, Material m, bool solid = false)
    {
        var d = GameObject.CreatePrimitive(PrimitiveType.Cube);
        d.name = "Rubble";
        if (!solid) Destroy(d.GetComponent<Collider>());
        d.transform.SetParent(transform, true);
        d.transform.SetPositionAndRotation(pos, rot);
        d.transform.localScale = size;
        if (m != null) d.GetComponent<MeshRenderer>().sharedMaterial = m;
    }
}

/// <summary>
/// Collects the boxes and roof wedges of one building (or one group of trim) into a single mesh with
/// the colour stored per vertex, drawn with one shared material. A detailed house costs one or two
/// renderers instead of hundreds, and Unity can batch the whole ward together. Visual only: solid
/// parts get their own invisible colliders.
/// </summary>
public sealed class WardDetail
{
    readonly List<Vector3> v = new List<Vector3>();
    readonly List<Vector3> n = new List<Vector3>();
    readonly List<Color> c = new List<Color>();
    readonly List<Vector2> u1 = new List<Vector2>();   // x: which photo material the surface is (SurfaceLibrary layer)
    readonly List<int> t = new List<int>();
    /// <summary>Shared material for merged meshes (argument: trim or not). Set by OuterWard.</summary>
    public static System.Func<bool, Material> MergedMaterial;
    /// <summary>Layer for small trim. The player camera stops drawing it beyond a set distance.</summary>
    public const int TrimLayer = 29;

    static readonly Vector3[] Normals = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };

    // Colours are written into the mesh as-is, but material colours are converted to linear space by
    // Unity: convert here too, or merged buildings look washed out next to everything else.
    static Color ToMesh(Color c)
    {
        Color l = QualitySettings.activeColorSpace == ColorSpace.Linear ? c.linear : c;
        l.a = c.a < 0.01f ? 0f : 1f;    // alpha 0 marks windows (glow at night); everything else is solid
        return l;
    }

    /// <summary>Adds any mesh (flat-shaded triangles), scaled, rotated and placed.</summary>
    public void AddMesh(Mesh m, Vector3 position, Quaternion rotation, Vector3 scale, Color colour)
    {
        var mv = m.vertices; var mt = m.triangles;
        for (int i = 0; i < mt.Length; i += 3)
        {
            Vector3 a = position + rotation * Vector3.Scale(mv[mt[i]], scale);
            Vector3 b = position + rotation * Vector3.Scale(mv[mt[i + 1]], scale);
            Vector3 c2 = position + rotation * Vector3.Scale(mv[mt[i + 2]], scale);
            Vector3 nrm = Vector3.Cross(b - a, c2 - a).normalized;
            Tri(a, b, c2, nrm, colour);
        }
    }

    void Quad(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 normal, Color colour)
    {
        var layer = new Vector2(SurfaceLibrary.Classify(colour), 0f);
        u1.Add(layer); u1.Add(layer); u1.Add(layer); u1.Add(layer);
        colour = ToMesh(colour);
        if (Vector3.Dot(Vector3.Cross(p1 - p0, p2 - p0), normal) < 0f) { Vector3 tmp = p1; p1 = p3; p3 = tmp; }
        int i = v.Count;
        v.Add(p0); v.Add(p1); v.Add(p2); v.Add(p3);
        n.Add(normal); n.Add(normal); n.Add(normal); n.Add(normal);
        c.Add(colour); c.Add(colour); c.Add(colour); c.Add(colour);
        t.Add(i); t.Add(i + 1); t.Add(i + 2);
        t.Add(i); t.Add(i + 2); t.Add(i + 3);
    }

    void Tri(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 normal, Color colour)
    {
        var layer = new Vector2(SurfaceLibrary.Classify(colour), 0f);
        u1.Add(layer); u1.Add(layer); u1.Add(layer);
        colour = ToMesh(colour);
        if (Vector3.Dot(Vector3.Cross(p1 - p0, p2 - p0), normal) < 0f) { Vector3 tmp = p1; p1 = p2; p2 = tmp; }
        int i = v.Count;
        v.Add(p0); v.Add(p1); v.Add(p2);
        n.Add(normal); n.Add(normal); n.Add(normal);
        c.Add(colour); c.Add(colour); c.Add(colour);
        t.Add(i); t.Add(i + 1); t.Add(i + 2);
    }

    public void Box(Vector3 centre, Vector3 size, Color colour, Quaternion? rotation = null)
    {
        Quaternion r = rotation ?? Quaternion.identity;
        Vector3 h = size * 0.5f;
        foreach (Vector3 nrm in Normals)
        {
            Vector3 a = Mathf.Abs(nrm.x) > 0.5f ? Vector3.up : Vector3.right;
            Vector3 b = Vector3.Cross(nrm, a);
            Vector3 ctr = Vector3.Scale(nrm, h);
            Vector3 ha = Vector3.Scale(a, h), hb = Vector3.Scale(b, h);
            Quad(centre + r * (ctr - ha - hb), centre + r * (ctr + ha - hb), centre + r * (ctr + ha + hb), centre + r * (ctr - ha + hb), r * nrm, colour);
        }
    }

    /// <summary>A roof wedge: base size.x wide on y=0, ridge at y=size.y, size.z long (same as OuterWard's prism).</summary>
    public void Prism(Vector3 basePos, Vector3 size, Color colour, Quaternion rotation)
    {
        Vector3 P(float x, float y, float z) => basePos + rotation * new Vector3(x * size.x, y * size.y, z * size.z);
        Vector3 a = P(-0.5f, 0f, -0.5f), b = P(0.5f, 0f, -0.5f), top = P(0f, 1f, -0.5f);
        Vector3 a2 = P(-0.5f, 0f, 0.5f), b2 = P(0.5f, 0f, 0.5f), top2 = P(0f, 1f, 0.5f);
        Vector3 back = rotation * Vector3.back, fwd = rotation * Vector3.forward;
        Tri(a, b, top, back, colour);
        Tri(a2, b2, top2, fwd, colour);
        Vector3 left = Vector3.Cross(top2 - top, a - top).normalized; if (Vector3.Dot(left, rotation * Vector3.left) < 0f) left = -left;
        Vector3 right = Vector3.Cross(top2 - top, b - top).normalized; if (Vector3.Dot(right, rotation * Vector3.right) < 0f) right = -right;
        Quad(a, a2, top2, top, left, colour);
        Quad(b, top, top2, b2, right, colour);
    }

    /// <summary>Creates the merged mesh under parent (positions are in parent's local space, or world space).</summary>
    public void Build(Transform parent, string name = "WardDetail", bool worldSpace = false, bool trim = true)
    {
        if (v.Count == 0) return;
        var mesh = new Mesh { name = name };
        if (v.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.SetVertices(v);
        mesh.SetNormals(n);
        mesh.SetColors(c);
        mesh.SetUVs(1, u1);
        mesh.SetTriangles(t, 0);
        mesh.RecalculateBounds();
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        if (worldSpace) go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        if (MergedMaterial != null) mr.sharedMaterial = MergedMaterial(trim);
        if (trim)
        {
            go.layer = TrimLayer;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        v.Clear(); n.Clear(); c.Clear(); u1.Clear(); t.Clear();
    }
}
