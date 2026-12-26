using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The Greenwake's living floor: ferns, bushes, wild flowers, fallen leaves, twigs, mushrooms and mossy
/// stones (instanced round the camera by ScatterField), plus solid pieces you can hook onto or bump into:
/// saplings, stumps, boulders and broken branches. Soft beams of sun come down through gaps in the canopy
/// and dust drifts in the air.
/// </summary>
public static partial class Frontier
{
    /// <summary>0 outside the forest .. 1 deep inside it (same shape as the forest floor on the ground).</summary>
    public static float ForestMask(Vector3 world)
    {
        float x = world.x - Origin.x, z = world.z - Origin.z;
        return Mathf.Clamp01((z - (ForestStart - 50f)) / 60f) * Mathf.Clamp01((ForestEnd + 90f - z) / 60f) * Mathf.Clamp01((560f - Mathf.Abs(x)) / 40f);
    }

    /// <summary>Distance to the nearest giant trunk's centre, in metres (flat).</summary>
    static float NearestGiant(Vector3 world)
    {
        float best = 1e9f;
        foreach (var t in GiantTrees) { float dx = t.x - world.x, dz = t.z - world.z; float d = dx * dx + dz * dz; if (d < best) best = d; }
        return Mathf.Sqrt(best);
    }

    static float FloorNoise(Vector3 w, float scale, float seed) => Mathf.PerlinNoise(w.x * scale + seed, w.z * scale - seed);

    /// <summary>Where undergrowth may grow: in the forest, clear of the giant trunks and their roots, off the road.</summary>
    static float Undergrowth(Vector3 w)
    {
        float m = ForestMask(w);
        if (m <= 0.01f) return 0f;
        float g = NearestGiant(w);
        m *= Mathf.Clamp01((g - 9f) / 4f);
        m *= Mathf.Clamp01((RoadDistance(w.x - Origin.x, w.z - Origin.z) - 4f) / 4f);
        return m;
    }

    static Material Foliage(string tex, Color tint, float cutoff = 0.4f)
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = tex };
        var t = Resources.Load<Texture2D>("Nature/" + tex);
        if (t != null) { t.wrapMode = TextureWrapMode.Clamp; m.SetTexture("_BaseMap", t); }
        m.SetColor("_BaseColor", tint);
        m.SetFloat("_AlphaClip", 1f); m.SetFloat("_Cutoff", cutoff); m.EnableKeyword("_ALPHATEST_ON");
        m.SetFloat("_Cull", 0f); m.SetFloat("_AlphaToMask", 1f);
        m.SetFloat("_Smoothness", 0.12f); m.SetFloat("_SpecularHighlights", 0f); m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
        m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
        m.doubleSidedGI = true;
        return m;
    }

    static Material Solid(Color c, float smooth = 0.2f)
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth);
        return m;
    }

    // ------------------------------------------------------------------ meshes

    class MeshBuilder
    {
        public readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
        public readonly List<Vector2> uv = new List<Vector2>();
        public readonly List<List<int>> sub = new List<List<int>> { new List<int>() };
        public List<int> T(int s) { while (sub.Count <= s) sub.Add(new List<int>()); return sub[s]; }
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 uv0, Vector2 uv1, Vector3 normal, int s = 0)
        {
            int i = v.Count;
            v.Add(a); v.Add(b); v.Add(c); v.Add(d);
            for (int k = 0; k < 4; k++) n.Add(normal);
            uv.Add(new Vector2(uv0.x, uv0.y)); uv.Add(new Vector2(uv1.x, uv0.y)); uv.Add(new Vector2(uv1.x, uv1.y)); uv.Add(new Vector2(uv0.x, uv1.y));
            T(s).AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
        }
        /// <summary>A tapered tube from a to b (closed at neither end), for stems and twigs.</summary>
        public void Tube(Vector3 a, Vector3 b, float r0, float r1, int sides, int s)
        {
            Vector3 dir = (b - a).normalized;
            Vector3 x = Vector3.Cross(dir, Mathf.Abs(dir.y) > 0.9f ? Vector3.right : Vector3.up).normalized, y = Vector3.Cross(dir, x);
            int start = v.Count;
            for (int k = 0; k <= sides; k++)
            {
                float ang = k / (float)sides * Mathf.PI * 2f;
                Vector3 o = x * Mathf.Cos(ang) + y * Mathf.Sin(ang);
                v.Add(a + o * r0); n.Add(o); uv.Add(new Vector2(k / (float)sides, 0f));
                v.Add(b + o * r1); n.Add(o); uv.Add(new Vector2(k / (float)sides, 1f));
            }
            var t = T(s);
            for (int k = 0; k < sides; k++)
            {
                int i = start + k * 2;
                t.AddRange(new[] { i, i + 1, i + 3, i, i + 3, i + 2 });
            }
        }
        /// <summary>A squashed dome (a mushroom cap), open underneath.</summary>
        public void Dome(Vector3 c, float r, float h, int sides, int s)
        {
            int rings = 4, start = v.Count;
            for (int ri = 0; ri <= rings; ri++)
            {
                float t = ri / (float)rings, ang = t * Mathf.PI * 0.5f;
                float rr = Mathf.Cos(ang) * r, yy = Mathf.Sin(ang) * h;
                for (int k = 0; k <= sides; k++)
                {
                    float a2 = k / (float)sides * Mathf.PI * 2f;
                    Vector3 o = new Vector3(Mathf.Cos(a2) * rr, yy, Mathf.Sin(a2) * rr);
                    v.Add(c + o); n.Add(new Vector3(o.x / r, o.y / h, o.z / r).normalized); uv.Add(new Vector2(k / (float)sides, t));
                }
            }
            var tl = T(s);
            for (int ri = 0; ri < rings; ri++)
                for (int k = 0; k < sides; k++)
                {
                    int i = start + ri * (sides + 1) + k, j = i + sides + 1;
                    tl.AddRange(new[] { i, j, j + 1, i, j + 1, i + 1 });
                }
        }
        public Mesh Build(string name)
        {
            var m = new Mesh { name = name };
            if (v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv);
            m.subMeshCount = sub.Count;
            for (int i = 0; i < sub.Count; i++) m.SetTriangles(sub[i], i);
            m.RecalculateBounds();
            return m;
        }
    }

    /// <summary>A fern: fronds arching out from the middle, each a card bent in three lengths.</summary>
    static Mesh FernMesh(int seed)
    {
        var rnd = new System.Random(seed);
        var b = new MeshBuilder();
        int fronds = 7 + rnd.Next(3);
        for (int f = 0; f < fronds; f++)
        {
            float yaw = f / (float)fronds * 360f + (float)rnd.NextDouble() * 25f;
            Quaternion q = Quaternion.Euler(0f, yaw, 0f);
            float len = 0.9f + (float)rnd.NextDouble() * 0.5f, w = len * 0.42f, lift = 55f + (float)rnd.NextDouble() * 20f;
            Vector3 p = Vector3.zero; float pitch = lift;
            for (int seg = 0; seg < 3; seg++)
            {
                Vector3 dir = q * (Quaternion.Euler(-pitch, 0f, 0f) * Vector3.forward);
                Vector3 nxt = p + dir * len / 3f;
                Vector3 side = q * Vector3.right * w * 0.5f * (seg == 2 ? 0.75f : 1f);
                Vector3 sideP = q * Vector3.right * w * 0.5f * (seg == 0 ? 0.6f : seg == 1 ? 1f : 0.75f);
                float v0 = seg / 3f, v1 = (seg + 1) / 3f;
                b.Quad(p - sideP, p + sideP, nxt + side, nxt - side, new Vector2(0f, v0), new Vector2(1f, v1), Vector3.up);
                p = nxt; pitch -= 38f;
            }
        }
        return b.Build("Fern");
    }

    /// <summary>A bush: leafy cards scattered through a low dome, normals pointing out so it lights as a round mass.</summary>
    static Mesh BushMesh(int seed)
    {
        var rnd = new System.Random(seed);
        var b = new MeshBuilder();
        int cards = 22;
        for (int i = 0; i < cards; i++)
        {
            Vector3 d = Random.onUnitSphere; d = new Vector3((float)rnd.NextDouble() * 2f - 1f, (float)rnd.NextDouble() * 0.9f + 0.1f, (float)rnd.NextDouble() * 2f - 1f).normalized;
            Vector3 c = Vector3.Scale(d, new Vector3(1f, 0.7f, 1f)) * (0.35f + (float)rnd.NextDouble() * 0.6f) + Vector3.up * 0.15f;
            float s = 0.55f + (float)rnd.NextDouble() * 0.35f;
            Vector3 face = (d + new Vector3((float)rnd.NextDouble() - 0.5f, 0.3f, (float)rnd.NextDouble() - 0.5f)).normalized;
            Vector3 r = Vector3.Cross(Vector3.up, face); if (r.sqrMagnitude < 0.01f) r = Vector3.right; r = r.normalized * s;
            Vector3 u = Vector3.Cross(face, r).normalized * s;
            int i0 = b.v.Count;
            b.Quad(c - r - u, c + r - u, c + r + u, c - r + u, Vector2.zero, Vector2.one, d);
            for (int k = 0; k < 4; k++) b.n[i0 + k] = ((b.v[i0 + k] - Vector3.up * 0.2f).normalized * 0.7f + Vector3.up * 0.3f).normalized;
        }
        return b.Build("Bush");
    }

    /// <summary>A clump of wild flowers: two crossed cards showing one quarter of the flower sheet.</summary>
    static Mesh FlowerMesh(int quadrant)
    {
        var b = new MeshBuilder();
        Vector2 uv0 = new Vector2((quadrant % 2) * 0.5f, 0.5f - (quadrant / 2) * 0.5f), uv1 = uv0 + new Vector2(0.5f, 0.5f);
        for (int k = 0; k < 2; k++)
        {
            Vector3 d = Quaternion.Euler(0f, k * 90f + 20f, 0f) * Vector3.right * 0.4f;
            b.Quad(-d, d, d + Vector3.up * 0.75f, -d + Vector3.up * 0.75f, uv0, uv1, Vector3.up);
        }
        return b.Build("Flowers" + quadrant);
    }

    /// <summary>A patch of fallen leaves lying flat (a little proud of the ground).</summary>
    static Mesh LitterMesh()
    {
        var b = new MeshBuilder();
        float s = 1.4f;
        b.Quad(new Vector3(-s, 0.035f, -s), new Vector3(s, 0.035f, -s), new Vector3(s, 0.035f, s), new Vector3(-s, 0.035f, s), Vector2.zero, Vector2.one, Vector3.up);
        return b.Build("Litter");
    }

    /// <summary>A few fallen twigs and a forked stick.</summary>
    static Mesh TwigMesh(int seed)
    {
        var rnd = new System.Random(seed);
        var b = new MeshBuilder();
        int n = 3 + rnd.Next(3);
        for (int i = 0; i < n; i++)
        {
            float yaw = (float)rnd.NextDouble() * 360f, len = 0.6f + (float)rnd.NextDouble() * 1.4f;
            Vector3 a = new Vector3((float)rnd.NextDouble() - 0.5f, 0.03f, (float)rnd.NextDouble() - 0.5f);
            Vector3 dir = Quaternion.Euler(-3f, yaw, 0f) * Vector3.forward;
            float r = 0.018f + (float)rnd.NextDouble() * 0.025f;
            b.Tube(a, a + dir * len, r, r * 0.4f, 5, 0);
            if (rnd.NextDouble() < 0.6)
            {
                Vector3 at = a + dir * len * 0.5f, d2 = Quaternion.Euler(0f, rnd.NextDouble() < 0.5 ? 35f : -35f, 0f) * dir;
                b.Tube(at, at + d2 * len * 0.4f, r * 0.6f, r * 0.25f, 4, 0);
            }
        }
        return b.Build("Twigs");
    }

    /// <summary>A little cluster of mushrooms: pale stems (submesh 0) and brown or red caps (submesh 1).</summary>
    static Mesh MushroomMesh(int seed)
    {
        var rnd = new System.Random(seed);
        var b = new MeshBuilder();
        int n = 3 + rnd.Next(4);
        for (int i = 0; i < n; i++)
        {
            Vector3 p = new Vector3((float)rnd.NextDouble() * 0.5f - 0.25f, 0f, (float)rnd.NextDouble() * 0.5f - 0.25f);
            float h = 0.06f + (float)rnd.NextDouble() * 0.12f, r = 0.04f + (float)rnd.NextDouble() * 0.06f;
            b.Tube(p, p + Vector3.up * h, r * 0.3f, r * 0.22f, 6, 0);
            b.Dome(p + Vector3.up * h * 0.92f, r, r * 0.6f, 9, 1);
        }
        return b.Build("Mushrooms");
    }

    /// <summary>A rounded lumpy stone.</summary>
    static Mesh StoneMesh(int seed)
    {
        var rnd = new System.Random(seed);
        var b = new MeshBuilder();
        int sides = 10, rings = 6;
        float sx = 0.8f + (float)rnd.NextDouble() * 0.5f, sz = 0.7f + (float)rnd.NextDouble() * 0.5f, sy = 0.45f + (float)rnd.NextDouble() * 0.3f;
        for (int ri = 0; ri <= rings; ri++)
            for (int k = 0; k <= sides; k++)
            {
                float t = ri / (float)rings, a = k / (float)sides * Mathf.PI * 2f, el = Mathf.Lerp(-0.25f, 1f, t) * Mathf.PI * 0.5f;
                float wob = 1f + 0.18f * Mathf.Sin(a * 3f + seed) * Mathf.Cos(el * 2f) + 0.08f * Mathf.Sin(a * 7f + seed * 2f);
                Vector3 o = new Vector3(Mathf.Cos(a) * Mathf.Cos(el) * sx, Mathf.Sin(el) * sy, Mathf.Sin(a) * Mathf.Cos(el) * sz) * wob;
                b.v.Add(o); b.n.Add(o.normalized); b.uv.Add(new Vector2(k / (float)sides, t));
            }
        var tl = b.T(0);
        for (int ri = 0; ri < rings; ri++)
            for (int k = 0; k < sides; k++)
            {
                int i = ri * (sides + 1) + k, j = i + sides + 1;
                tl.AddRange(new[] { i, j + 1, j, i, i + 1, j + 1 });
            }
        var m = b.Build("Stone"); m.RecalculateNormals();
        return m;
    }

    // ------------------------------------------------------------------ build

    static void BuildForestFloor(Transform g)
    {
        var sf = Root.gameObject.AddComponent<ScatterField>();
        sf.HeightAt = Height;

        sf.Add(new ScatterField.Layer
        {
            name = "Ferns", meshes = new[] { FernMesh(1), FernMesh(2), FernMesh(3) },
            materials = new[] { Foliage("Fern", new Color(0.85f, 0.95f, 0.8f)) },
            radius = 90f, cell = 8f, perCell = 34, minScale = 0.8f, maxScale = 1.9f, sink = 0.05f,
            density = w => Undergrowth(w) * (0.3f + 0.7f * Mathf.Clamp01(FloorNoise(w, 0.03f, 11f) * 1.8f - 0.05f))
        });
        sf.Add(new ScatterField.Layer
        {
            name = "Bushes", meshes = new[] { BushMesh(4), BushMesh(5), BushMesh(6) },
            materials = new[] { Foliage("BushLeaves", new Color(0.8f, 0.88f, 0.75f), 0.45f) },
            radius = 160f, cell = 14f, perCell = 12, minScale = 0.9f, maxScale = 2.0f, sink = 0.15f, castShadows = true,
            density = w => Undergrowth(w) * (0.25f + 0.75f * Mathf.Clamp01(FloorNoise(w, 0.02f, 37f) * 1.6f - 0.1f))
        });
        sf.Add(new ScatterField.Layer
        {
            name = "Flowers", meshes = new[] { FlowerMesh(0), FlowerMesh(1), FlowerMesh(2), FlowerMesh(3) },
            materials = new[] { Foliage("Flowers", Color.white, 0.45f) },
            radius = 75f, cell = 8f, perCell = 18, minScale = 0.6f, maxScale = 1.1f, sink = 0.02f,
            // in sunny clearings and along the forest edge, in drifts
            density = w => Mathf.Clamp01(Undergrowth(w) * 1.2f) * Mathf.Clamp01(FloorNoise(w, 0.05f, 71f) * 2.2f - 1.1f) * (0.6f + 0.4f * Mathf.Clamp01(NearestGiant(w) / 40f))
                         + 0.5f * Mathf.Clamp01(1f - Mathf.Abs(ForestMask(w) - 0.35f) * 4f) * Mathf.Clamp01(FloorNoise(w, 0.05f, 13f) * 2f - 0.9f)
        });
        sf.Add(new ScatterField.Layer
        {
            name = "Litter", meshes = new[] { LitterMesh() },
            materials = new[] { Foliage("LeafLitter", new Color(0.85f, 0.85f, 0.85f), 0.5f) },
            radius = 55f, cell = 6f, perCell = 7, minScale = 0.7f, maxScale = 1.5f, sink = 0f, alignToGround = true,
            density = w => ForestMask(w) * Mathf.Clamp01((NearestGiant(w) - 6f) / 4f) * 0.9f
        });
        sf.Add(new ScatterField.Layer
        {
            name = "Twigs", meshes = new[] { TwigMesh(8), TwigMesh(9), TwigMesh(10) },
            materials = new[] { Solid(new Color(0.26f, 0.2f, 0.14f), 0.15f) },
            radius = 50f, cell = 6f, perCell = 4, minScale = 0.8f, maxScale = 1.4f, sink = 0f, alignToGround = true,
            density = w => ForestMask(w) * 0.8f
        });
        sf.Add(new ScatterField.Layer
        {
            name = "Mushrooms", meshes = new[] { MushroomMesh(12), MushroomMesh(13) },
            materials = new[] { Solid(new Color(0.86f, 0.82f, 0.72f), 0.3f), Solid(new Color(0.52f, 0.3f, 0.16f), 0.45f) },
            radius = 40f, cell = 6f, perCell = 3, minScale = 1f, maxScale = 2.2f, sink = 0f,
            // round the giants' roots and in the damp
            density = w => ForestMask(w) * (Mathf.Clamp01(1f - Mathf.Abs(NearestGiant(w) - 18f) / 6f) * 0.9f + 0.15f)
        });
        sf.Add(new ScatterField.Layer
        {
            name = "Mushrooms red", meshes = new[] { MushroomMesh(14) },
            materials = new[] { Solid(new Color(0.9f, 0.88f, 0.8f), 0.3f), Solid(new Color(0.7f, 0.08f, 0.05f), 0.5f) },
            radius = 40f, cell = 10f, perCell = 1, minScale = 1.2f, maxScale = 2.4f, sink = 0f,
            density = w => ForestMask(w) * 0.25f
        });
        sf.Add(new ScatterField.Layer
        {
            name = "Stones", meshes = new[] { StoneMesh(20), StoneMesh(21), StoneMesh(22) },
            materials = new[] { Solid(new Color(0.36f, 0.38f, 0.3f), 0.25f) },
            radius = 160f, cell = 16f, perCell = 5, minScale = 0.3f, maxScale = 1.3f, sink = 0.2f, castShadows = true, alignToGround = true,
            density = w => Undergrowth(w) * 0.8f + Mathf.Clamp01(ForestMask(w) - Undergrowth(w)) * 0.3f
        });

        BuildForestSolids(g);
        BuildLightShafts(g);
        Root.gameObject.AddComponent<ForestAir>();
    }

    /// <summary>Saplings, stumps, boulders and snapped branches: solid, so nothing passes through them.</summary>
    static void BuildForestSolids(Transform g)
    {
        var solids = Group("ForestSolids");
        int saplings = 0, stumps = 0, boulders = 0;
        for (int k = 0; k < 2600 && saplings < 340; k++)
        {
            Vector3 p = Origin + new Vector3(Random.Range(-540f, 540f), 0f, Random.Range(ForestStart - 30f, ForestEnd + 60f));
            if (Undergrowth(p) < 0.5f || Random.value > 0.5f) continue;
            p.y = Height(p) - 0.3f;
            float h = Random.Range(7f, 16f), r = h * 0.02f;
            Vector3 lean = new Vector3(Random.Range(-0.08f, 0.08f), 1f, Random.Range(-0.08f, 0.08f)).normalized;
            Vector3 top = p + lean * h;
            Cyl(solids, p, top, r, r * 0.35f, Color.Lerp(Bark, Moss, Random.Range(0.1f, 0.4f)), 7, SurfaceLibrary.Wood, true);
            var cards = new Cards();
            // two or three layered crowns, conifer-ish or round
            bool round = Random.value < 0.55f;
            for (int c = 0; c < (round ? 2 : 3); c++)
            {
                float t = round ? 0.72f + c * 0.18f : 0.45f + c * 0.22f;
                float cr = round ? h * 0.3f : h * (0.34f - c * 0.08f);
                cards.Crown(p + lean * h * t, cr, round ? 26 : 18, round ? 0.75f : 0.45f);
            }
            cards.Build(solids, saplings);
            saplings++;
        }
        for (int k = 0; k < 900 && stumps < 70; k++)
        {
            Vector3 p = Origin + new Vector3(Random.Range(-540f, 540f), 0f, Random.Range(ForestStart, ForestEnd + 40f));
            if (Undergrowth(p) < 0.4f) continue;
            p.y = Height(p) - 0.2f;
            float r = Random.Range(0.4f, 1.1f);
            Cyl(solids, p, p + Vector3.up * Random.Range(0.6f, 1.6f), r, r * 0.9f, Color.Lerp(Bark, Moss, 0.35f), 9, SurfaceLibrary.Wood, true);
            for (int j = 0; j < 4; j++)
            {
                Vector3 d = Quaternion.Euler(0f, j * 90f + Random.Range(-25f, 25f), 0f) * Vector3.forward;
                Cyl(solids, p + Vector3.up * 0.3f + d * r * 0.6f, p + d * r * 2f - Vector3.up * 0.2f, r * 0.3f, r * 0.12f, Bark, 6, SurfaceLibrary.Wood, false);
            }
            stumps++;
        }
        for (int k = 0; k < 900 && boulders < 55; k++)
        {
            Vector3 p = Origin + new Vector3(Random.Range(-540f, 540f), 0f, Random.Range(ForestStart, ForestEnd + 40f));
            if (Undergrowth(p) < 0.3f) continue;
            p.y = Height(p);
            float s = Random.Range(1.6f, 4.5f);
            var go = BlobAt(solids, p + Vector3.up * s * 0.15f, new Vector3(s, s * 0.6f, s * Random.Range(0.8f, 1.2f)), Color.Lerp(RockC, Moss, Random.Range(0.35f, 0.6f)), SurfaceLibrary.Rock, true);
            boulders++;
        }
        // Branches snapped off the giants, lying at their feet among the roots.
        foreach (var t in GiantTrees)
        {
            int n = Random.Range(1, 4);
            for (int j = 0; j < n; j++)
            {
                Vector3 d = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward;
                Vector3 a = t + d * Random.Range(16f, 30f); a.y = Height(a) + 0.25f;
                Vector3 dir = Quaternion.Euler(0f, Random.Range(-70f, 70f), 0f) * d;
                Vector3 b = a + dir * Random.Range(5f, 11f); b.y = Height(b) + 0.15f;
                float r = Random.Range(0.18f, 0.35f);
                Cyl(solids, a, b, r, r * 0.4f, Color.Lerp(Bark, Moss, 0.3f), 7, SurfaceLibrary.Wood, true);
                Vector3 mid = Vector3.Lerp(a, b, 0.55f), side = Vector3.Cross(Vector3.up, dir).normalized * (Random.value < 0.5f ? 1f : -1f);
                Cyl(solids, mid, mid + (dir + side).normalized * Random.Range(1.5f, 3f) + Vector3.up * 0.4f, r * 0.4f, r * 0.15f, Bark, 5, SurfaceLibrary.Wood, false);
            }
        }
        Debug.Log($"[Frontier] forest floor: {saplings} saplings, {stumps} stumps, {boulders} boulders");
    }

    /// <summary>Beams of sun slanting down through gaps in the canopy (soft additive cards, no collision).</summary>
    static void BuildLightShafts(Transform g)
    {
        var tex = Resources.Load<Texture2D>("Nature/LightShaft");
        Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (tex == null || sh == null) return;
        var m = new Material(sh) { name = "LightShaft" };
        m.SetTexture("_BaseMap", tex);
        m.SetColor("_BaseColor", new Color(1f, 0.93f, 0.75f, 0.11f));
        m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 2f);   // transparent, additive
        m.SetOverrideTag("RenderType", "Transparent");
        m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha); m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
        m.SetInt("_ZWrite", 0); m.SetFloat("_Cull", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.EnableKeyword("_BLENDMODE_ADD");
        m.renderQueue = 3000;
        var shafts = Group("LightShafts");
        var b = new MeshBuilder();
        Vector3 sunDir = Quaternion.Euler(62f, 35f, 0f) * Vector3.forward;   // slanting, roughly with the scene's sun
        for (int k = 0; k < 70; k++)
        {
            Vector3 p = Origin + new Vector3(Random.Range(-500f, 500f), 0f, Random.Range(ForestStart + 30f, ForestEnd));
            if (NearestGiant(p) < 20f) continue;
            p.y = Height(p);
            float len = Random.Range(45f, 80f), w = Random.Range(3f, 7f);
            Vector3 top = p - sunDir * len;
            for (int c = 0; c < 2; c++)
            {
                Vector3 side = Quaternion.AngleAxis(c * 90f, sunDir) * Vector3.Cross(sunDir, Vector3.up).normalized * w * 0.5f;
                b.Quad(p - side, p + side, top + side * 1.4f, top - side * 1.4f, Vector2.zero, Vector2.one, Vector3.up);
            }
        }
        var go = new GameObject("Shafts"); go.transform.SetParent(shafts, false);
        go.AddComponent<MeshFilter>().sharedMesh = b.Build("LightShafts");
        var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = m; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
    }
}

/// <summary>Dust and seeds drifting in the forest air round the camera, catching the light.</summary>
public class ForestAir : MonoBehaviour
{
    ParticleSystem ps;
    void Start()
    {
        var go = new GameObject("ForestAir");
        ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true; main.startLifetime = 9f; main.startSpeed = 0.15f; main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.07f);
        main.startColor = new Color(1f, 0.95f, 0.8f, 0.55f); main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = 500;
        var em = ps.emission; em.rateOverTime = 50f;
        var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(40f, 14f, 40f);
        var noise = ps.noise; noise.enabled = true; noise.strength = 0.25f; noise.frequency = 0.2f;
        var col = ps.colorOverLifetime; col.enabled = true;
        var gr = new Gradient(); gr.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(0f, 1f) });
        col.color = gr;
        var r = go.GetComponent<ParticleSystemRenderer>();
        Shader s = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        var dot = new Texture2D(32, 32, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < 32; y++) for (int x = 0; x < 32; x++) { float d = Mathf.Clamp01(1f - Vector2.Distance(new Vector2(x, y), new Vector2(15.5f, 15.5f)) / 15.5f); dot.SetPixel(x, y, new Color(1f, 1f, 1f, d * d)); }
        dot.Apply();
        if (s != null) { var m = new Material(s); m.SetTexture("_BaseMap", dot); m.SetColor("_BaseColor", Color.white); m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 2f); m.SetInt("_ZWrite", 0); m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha); m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.EnableKeyword("_BLENDMODE_ADD"); m.renderQueue = 3000; r.sharedMaterial = m; }
    }

    void LateUpdate()
    {
        var cam = Camera.main;
        if (cam == null || ps == null) return;
        float k = Frontier.ForestMask(cam.transform.position);
        ps.transform.position = cam.transform.position;
        var em = ps.emission; em.rateOverTime = 50f * k;
        if (k > 0.05f && !ps.isPlaying) ps.Play();
    }
}
