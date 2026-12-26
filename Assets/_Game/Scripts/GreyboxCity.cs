using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Generates a grey-box walled city out of plain boxes: streets, buildings 8–30 m tall,
/// wide boulevards for swinging, a central bell tower and a 50 m ring wall.
/// Put it on an empty GameObject called "City". It builds when you press Play,
/// or right-click the component header > "Build City" to see it without playing.
/// </summary>
public class GreyboxCity : MonoBehaviour
{
    [Header("Layout")]
    public int seed = 12345;
    [Tooltip("Radius of the city inside the wall, in metres")]
    public float cityRadius = 240f;
    [Tooltip("One block plus its street")]
    public float cellSize = 22f;
    public float streetWidth = 8f;
    [Tooltip("Every Nth row and column is left empty as a wide boulevard")]
    public int boulevardEvery = 4;
    public float plazaRadius = 30f;

    [Header("Buildings")]
    public Vector2 buildingHeight = new Vector2(8f, 30f);
    [Range(0f, 1f)] public float roofCapChance = 0.6f;

    [Header("Landmarks")]
    public float towerHeight = 45f;
    public float wallHeight = 50f;
    public float wallThickness = 6f;
    public int wallSegments = 96;

    [Header("Materials (optional: grey ones are made if empty)")]
    public Material buildingMaterial;
    public Material roofMaterial;
    public Material groundMaterial;
    public Material wallMaterial;

    [Tooltip("Build the Outer Ward district (timber houses, lanes, watchtowers, 60 m Ringwall, cliff). Off = the old grey boxes.")]
    public bool outerWardStyle = true;

    [Tooltip("Rebuild the city every time you press Play")]
    public bool buildOnStart = true;

    /// <summary>Radius of the city that was last built (0 before any build). Titans and spawning use it.</summary>
    public static float Radius { get; private set; }

    readonly List<Material> buildingShades = new List<Material>();

    void Start()
    {
        if (buildOnStart) Build();
    }

    [ContextMenu("Build City")]
    public void Build()
    {
        Clear();
        Radius = cityRadius;
        if (outerWardStyle)
        {
            OuterWard.Build(transform, seed, cityRadius);
            return;
        }
        EnsureMaterials();

        Random.State previous = Random.state;
        Random.InitState(seed);

        // Ground slab
        float groundSize = cityRadius * 2f + 120f;
        MakeBox("Ground", new Vector3(0f, -0.5f, 0f), new Vector3(groundSize, 1f, groundSize), groundMaterial);

        // Bell tower in the central plaza: a tall anchor for your first swings
        MakeBox("BellTower", new Vector3(0f, towerHeight * 0.5f, 0f), new Vector3(8f, towerHeight, 8f), wallMaterial);

        // Building grid
        int n = Mathf.CeilToInt(cityRadius / cellSize);
        float block = cellSize - streetWidth;
        for (int gx = -n; gx <= n; gx++)
        {
            for (int gz = -n; gz <= n; gz++)
            {
                if (boulevardEvery > 0 && (gx % boulevardEvery == 0 || gz % boulevardEvery == 0)) continue;

                Vector3 centre = new Vector3(gx * cellSize, 0f, gz * cellSize);
                float d = new Vector2(centre.x, centre.z).magnitude;
                if (d < plazaRadius || d > cityRadius - cellSize * 0.6f) continue;

                int split = Random.value < 0.4f ? 2 : 1;
                for (int i = 0; i < split; i++)
                {
                    float width = split == 2 ? block * 0.5f - 0.5f : block * Random.Range(0.75f, 1f);
                    float depth = block * Random.Range(0.75f, 1f);
                    float x = centre.x + (split == 2 ? (i == 0 ? -block * 0.25f : block * 0.25f) : 0f);

                    // Taller in the middle of the city, lower near the wall
                    float h = Random.Range(buildingHeight.x, buildingHeight.y) * Mathf.Lerp(1.15f, 0.7f, d / cityRadius);
                    h = Mathf.Max(buildingHeight.x, h);

                    Material shade = buildingShades[Random.Range(0, buildingShades.Count)];
                    MakeBox("Building", new Vector3(x, h * 0.5f, centre.z), new Vector3(width, h, depth), shade);

                    if (Random.value < roofCapChance)
                    {
                        MakeBox("RoofCap", new Vector3(x, h + 0.75f, centre.z), new Vector3(width * 0.8f, 1.5f, depth * 0.8f), roofMaterial);
                    }
                }
            }
        }

        // Ring wall made of straight segments
        float ringRadius = cityRadius + wallThickness * 0.5f;
        float segmentLength = 2f * Mathf.PI * ringRadius / wallSegments * 1.03f;
        for (int i = 0; i < wallSegments; i++)
        {
            float a = i / (float)wallSegments * Mathf.PI * 2f;
            Vector3 p = new Vector3(Mathf.Sin(a) * ringRadius, wallHeight * 0.5f, Mathf.Cos(a) * ringRadius);
            GameObject seg = MakeBox("Wall", p, new Vector3(segmentLength, wallHeight, wallThickness), wallMaterial);
            seg.transform.rotation = Quaternion.Euler(0f, a * Mathf.Rad2Deg, 0f);
        }

        Random.state = previous;
    }

    [ContextMenu("Clear City")]
    public void Clear()
    {
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            GameObject child = transform.GetChild(i).gameObject;
            if (Application.isPlaying) Destroy(child);
            else DestroyImmediate(child);
        }
    }

    GameObject MakeBox(string objectName, Vector3 position, Vector3 size, Material material)
    {
        GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube); // comes with a BoxCollider
        box.name = objectName;
        box.transform.SetParent(transform, false);
        box.transform.localPosition = position;
        box.transform.localScale = size;
        box.GetComponent<MeshRenderer>().sharedMaterial = material;
        return box;
    }

    void EnsureMaterials()
    {
        if (groundMaterial == null) groundMaterial = MakeMaterial("Ground", new Color(0.33f, 0.33f, 0.33f));
        if (wallMaterial == null) wallMaterial = MakeMaterial("Wall", new Color(0.56f, 0.53f, 0.48f));
        if (roofMaterial == null) roofMaterial = MakeMaterial("Roof", new Color(0.45f, 0.38f, 0.36f));

        buildingShades.Clear();
        if (buildingMaterial != null)
        {
            buildingShades.Add(buildingMaterial);
        }
        else
        {
            // Three slightly different greys so you can judge depth while flying
            buildingShades.Add(MakeMaterial("BuildingA", new Color(0.78f, 0.78f, 0.78f)));
            buildingShades.Add(MakeMaterial("BuildingB", new Color(0.68f, 0.69f, 0.71f)));
            buildingShades.Add(MakeMaterial("BuildingC", new Color(0.72f, 0.70f, 0.66f)));
        }
    }

    static Material MakeMaterial(string materialName, Color colour)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        var mat = new Material(shader) { name = materialName, enableInstancing = true };
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", colour);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", colour);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.1f);
        return mat;
    }
}
