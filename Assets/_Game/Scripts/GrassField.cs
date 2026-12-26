using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Real grass round the camera: clumps of blades (crossed alpha-cut cards) drawn with GPU instancing on the ground, thick
/// where the ground is grass and thinning out on the road, rock and forest floor. Cells of ground are scattered as the
/// camera comes near and dropped as it leaves, so the whole plain is grassy wherever you look from.
/// </summary>
public class GrassField : MonoBehaviour
{
    public System.Func<Vector3, float> HeightAt;     // world ground height
    public System.Func<Vector3, float> DensityAt;    // 0 bare .. 1 thick grass
    public float radius = 115f, cell = 8f;
    public int perCell = 150;
    public float minScale = 0.45f, maxScale = 0.95f;

    Mesh clump; Material mat;
    readonly Dictionary<Vector2Int, Matrix4x4[]> cells = new Dictionary<Vector2Int, Matrix4x4[]>();
    readonly List<Vector2Int> drop = new List<Vector2Int>();
    RenderParams rp;

    public static Material GrassMaterial()
    {
        var tex = Resources.Load<Texture2D>("Nature/GrassBlades");
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "GrassBlades", enableInstancing = true };
        if (tex != null) { tex.wrapMode = TextureWrapMode.Clamp; m.SetTexture("_BaseMap", tex); }
        m.SetColor("_BaseColor", new Color(1.05f, 1.05f, 0.95f));
        m.SetFloat("_AlphaClip", 1f); m.SetFloat("_Cutoff", 0.45f); m.EnableKeyword("_ALPHATEST_ON");
        m.SetFloat("_Cull", 0f); m.SetFloat("_AlphaToMask", 1f);   // soft blade edges under MSAA
        
        m.SetFloat("_Smoothness", 0.08f); m.SetFloat("_SpecularHighlights", 0f); m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
        m.SetFloat("_EnvironmentReflections", 0f); m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
        m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
        return m;
    }

    void Start()
    {
        clump = ClumpMesh();
        mat = GrassMaterial();
        rp = new RenderParams(mat) { shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off, receiveShadows = true, worldBounds = new Bounds(Vector3.zero, Vector3.one * 100000f) };
    }

    /// <summary>Three cards crossed at 60 degrees, 1 m wide and 0.5 m tall, normals bent up so they light like a lawn, not like walls.</summary>
    static Mesh ClumpMesh()
    {
        var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
        for (int k = 0; k < 3; k++)
        {
            float a = k * 60f * Mathf.Deg2Rad;
            Vector3 d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.5f;
            int s = v.Count;
            v.Add(-d); v.Add(d); v.Add(d + Vector3.up * 0.5f + Vector3.forward * 0.02f); v.Add(-d + Vector3.up * 0.5f);
            for (int i = 0; i < 4; i++) n.Add(Vector3.up);
            uv.Add(new Vector2(k / 3f, 0f)); uv.Add(new Vector2(k / 3f + 0.34f, 0f)); uv.Add(new Vector2(k / 3f + 0.34f, 1f)); uv.Add(new Vector2(k / 3f, 1f));
            t.AddRange(new[] { s, s + 2, s + 1, s, s + 3, s + 2 });
        }
        var m = new Mesh { name = "GrassClump" }; m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateBounds();
        return m;
    }

    Matrix4x4[] Scatter(Vector2Int c)
    {
        var rnd = new System.Random(c.x * 73856093 ^ c.y * 19349663);
        var list = new List<Matrix4x4>(perCell);
        for (int i = 0; i < perCell; i++)
        {
            Vector3 p = new Vector3((c.x + (float)rnd.NextDouble()) * cell, 0f, (c.y + (float)rnd.NextDouble()) * cell);
            float dens = DensityAt != null ? DensityAt(p) : 1f;
            if (rnd.NextDouble() > dens) continue;
            p.y = (HeightAt != null ? HeightAt(p) : 0f) - 0.03f;
            float s = Mathf.Lerp(minScale, maxScale, (float)rnd.NextDouble()) * Mathf.Lerp(0.7f, 1f, dens);
            list.Add(Matrix4x4.TRS(p, Quaternion.Euler(0f, (float)rnd.NextDouble() * 360f, 0f), new Vector3(s, s * Mathf.Lerp(0.8f, 1.3f, (float)rnd.NextDouble()), s)));
        }
        return list.ToArray();
    }

    void Update()
    {
        var cam = Camera.main;
        if (cam == null || clump == null) return;
        Vector3 cp = cam.transform.position;
        int r = Mathf.CeilToInt(radius / cell);
        Vector2Int cc = new Vector2Int(Mathf.FloorToInt(cp.x / cell), Mathf.FloorToInt(cp.z / cell));
        int made = 0;
        for (int i = -r; i <= r; i++)
            for (int j = -r; j <= r; j++)
            {
                if (i * i + j * j > r * r) continue;
                var k = new Vector2Int(cc.x + i, cc.y + j);
                if (!cells.ContainsKey(k)) { if (made > 60) continue; cells[k] = Scatter(k); made++; }
            }
        drop.Clear();
        foreach (var kv in cells)
        {
            int dx = kv.Key.x - cc.x, dz = kv.Key.y - cc.y;
            if (dx * dx + dz * dz > (r + 2) * (r + 2)) { drop.Add(kv.Key); continue; }
            if (kv.Value.Length == 0) continue;
            // skip cells behind the camera
            Vector3 centre = new Vector3((kv.Key.x + 0.5f) * cell, cp.y, (kv.Key.y + 0.5f) * cell);
            Vector3 to = centre - cp; to.y = 0f;
            if (to.sqrMagnitude > cell * cell * 4f && Vector3.Dot(to.normalized, Flat(cam.transform.forward)) < -0.35f) continue;
            // thinner with distance (the ground's own colour takes over), so there's no edge where the grass stops
            float d = Mathf.Sqrt(dx * dx + dz * dz) * cell;
            float keep = d < radius * 0.45f ? 1f : Mathf.Lerp(1f, 0.12f, Mathf.InverseLerp(radius * 0.45f, radius, d));
            int count = Mathf.Clamp(Mathf.RoundToInt(kv.Value.Length * keep), 0, kv.Value.Length);
            if (count > 0) Graphics.RenderMeshInstanced(rp, clump, 0, kv.Value, count);
        }
        foreach (var k in drop) cells.Remove(k);
    }

    static Vector3 Flat(Vector3 v) { v.y = 0f; return v.sqrMagnitude > 0f ? v.normalized : Vector3.forward; }
}
