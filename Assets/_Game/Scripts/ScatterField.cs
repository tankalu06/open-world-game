using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Small ground detail drawn with GPU instancing round the camera, in layers: ferns, bushes, wild flowers,
/// fallen leaves, twigs, mushrooms and mossy stones. Like GrassField, the ground is cut into cells that are
/// scattered as the camera comes near and dropped as it leaves; each layer has its own reach and density.
/// </summary>
public class ScatterField : MonoBehaviour
{
    public class Layer
    {
        public string name;
        public Mesh[] meshes;               // variants: each instance picks one
        public Material[] materials;        // one per submesh
        public float radius = 80f, cell = 10f;
        public int perCell = 20;
        public float minScale = 0.8f, maxScale = 1.2f, sink = 0.02f;
        public bool alignToGround, castShadows;
        public System.Func<Vector3, float> density;   // 0..1 at a world point
        internal readonly Dictionary<Vector2Int, List<Matrix4x4>[]> cells = new Dictionary<Vector2Int, List<Matrix4x4>[]>();
        internal RenderParams[] rp;
    }

    public System.Func<Vector3, float> HeightAt;
    public readonly List<Layer> layers = new List<Layer>();
    readonly List<Vector2Int> drop = new List<Vector2Int>();
    static readonly Matrix4x4[] buffer = new Matrix4x4[1023];

    public void Add(Layer l)
    {
        l.rp = new RenderParams[l.materials.Length];
        for (int i = 0; i < l.materials.Length; i++)
        {
            l.materials[i].enableInstancing = true;
            l.rp[i] = new RenderParams(l.materials[i])
            {
                shadowCastingMode = l.castShadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off,
                receiveShadows = true,
                worldBounds = new Bounds(Vector3.zero, Vector3.one * 100000f)
            };
        }
        layers.Add(l);
    }

    List<Matrix4x4>[] Scatter(Layer l, Vector2Int c)
    {
        var rnd = new System.Random((c.x * 73856093) ^ (c.y * 19349663) ^ l.name.GetHashCode());
        var lists = new List<Matrix4x4>[l.meshes.Length];
        for (int i = 0; i < lists.Length; i++) lists[i] = new List<Matrix4x4>();
        for (int i = 0; i < l.perCell; i++)
        {
            Vector3 p = new Vector3((c.x + (float)rnd.NextDouble()) * l.cell, 0f, (c.y + (float)rnd.NextDouble()) * l.cell);
            float dens = l.density != null ? l.density(p) : 1f;
            double roll = rnd.NextDouble();
            int variant = rnd.Next(l.meshes.Length);
            float yaw = (float)rnd.NextDouble() * 360f, sc = Mathf.Lerp(l.minScale, l.maxScale, (float)rnd.NextDouble());
            if (roll > dens) continue;
            float h = HeightAt != null ? HeightAt(p) : 0f;
            p.y = h - l.sink;
            Quaternion q = Quaternion.Euler(0f, yaw, 0f);
            if (l.alignToGround && HeightAt != null)
            {
                float hx = HeightAt(p + Vector3.right) - HeightAt(p - Vector3.right), hz = HeightAt(p + Vector3.forward) - HeightAt(p - Vector3.forward);
                Vector3 n = new Vector3(-hx * 0.5f, 1f, -hz * 0.5f).normalized;
                q = Quaternion.FromToRotation(Vector3.up, n) * q;
            }
            sc *= Mathf.Lerp(0.75f, 1f, dens);
            lists[variant].Add(Matrix4x4.TRS(p, q, Vector3.one * sc));
        }
        return lists;
    }

    void Update()
    {
        var cam = Camera.main;
        if (cam == null) return;
        Vector3 cp = cam.transform.position;
        Vector3 fwd = cam.transform.forward; fwd.y = 0f; fwd = fwd.sqrMagnitude > 0f ? fwd.normalized : Vector3.forward;
        foreach (var l in layers)
        {
            int budget = 24;   // cells scattered per layer per frame
            int r = Mathf.CeilToInt(l.radius / l.cell);
            var cc = new Vector2Int(Mathf.FloorToInt(cp.x / l.cell), Mathf.FloorToInt(cp.z / l.cell));
            for (int i = -r; i <= r; i++)
                for (int j = -r; j <= r; j++)
                {
                    if (i * i + j * j > r * r) continue;
                    var k = new Vector2Int(cc.x + i, cc.y + j);
                    if (!l.cells.ContainsKey(k)) { if (budget <= 0) continue; l.cells[k] = Scatter(l, k); budget--; }
                }
            drop.Clear();
            foreach (var kv in l.cells)
            {
                int dx = kv.Key.x - cc.x, dz = kv.Key.y - cc.y;
                if (dx * dx + dz * dz > (r + 2) * (r + 2)) { drop.Add(kv.Key); continue; }
                Vector3 to = new Vector3((kv.Key.x + 0.5f) * l.cell - cp.x, 0f, (kv.Key.y + 0.5f) * l.cell - cp.z);
                if (to.sqrMagnitude > l.cell * l.cell * 4f && Vector3.Dot(to.normalized, fwd) < -0.4f) continue;   // behind the camera
                float d = to.magnitude;
                float keep = d < l.radius * 0.55f ? 1f : Mathf.Lerp(1f, 0.15f, Mathf.InverseLerp(l.radius * 0.55f, l.radius, d));
                var lists = kv.Value;
                for (int v = 0; v < lists.Length; v++)
                {
                    int count = Mathf.Min(1023, Mathf.RoundToInt(lists[v].Count * keep));
                    if (count <= 0) continue;
                    lists[v].CopyTo(0, buffer, 0, count);
                    var mesh = l.meshes[v];
                    for (int s = 0; s < mesh.subMeshCount && s < l.rp.Length; s++)
                        Graphics.RenderMeshInstanced(l.rp[s], mesh, s, buffer, count);
                }
            }
            foreach (var k in drop) l.cells.Remove(k);
        }
    }
}
