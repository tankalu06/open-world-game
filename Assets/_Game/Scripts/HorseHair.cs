using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A real mane and tail for the horse: hundreds of strands of hair (alpha-cut hair cards) instead of the sculpted clumps.
/// The mane grows along the crest of the neck (found from the clump mesh itself), falls to the off side and rides on the
/// neck bones; there's a forelock over the brow. The tail hangs from the dock and lifts and streams out at speed.
/// </summary>
public class HorseHair : MonoBehaviour
{
    Transform tailPivot; Quaternion tailRest;
    readonly Dictionary<Transform, Quaternion> buildRot = new Dictionary<Transform, Quaternion>();
    Horse horse;
    float swish;

    public static Material HairMaterial()
    {
        var tex = Resources.Load<Texture2D>("Animals/Horse/Textures/HairStrands");
        var mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "HorseHairCards" };
        if (tex != null) mat.SetTexture("_BaseMap", tex);
        mat.SetColor("_BaseColor", new Color(0.3f, 0.26f, 0.24f));   // the strands carry their own near-black
        mat.SetFloat("_AlphaClip", 1f); mat.SetFloat("_Cutoff", 0.42f); mat.EnableKeyword("_ALPHATEST_ON");
        mat.SetFloat("_Cull", 0f); mat.SetFloat("_AlphaToMask", 1f);
        
        mat.SetFloat("_Smoothness", 0.05f); mat.SetFloat("_SpecularHighlights", 0f); mat.EnableKeyword("_SPECULARHIGHLIGHTS_OFF"); mat.SetFloat("_EnvironmentReflections", 0f); mat.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
        mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
        return mat;
    }

    public void Build(Horse h, Transform model, SkinnedMeshRenderer clumps, SkinnedMeshRenderer body, Transform head, Transform neck2, Transform neck1, Transform pelvis)
    {
        horse = h;
        if (clumps == null || head == null || neck1 == null) return;
        var mat = HairMaterial();
        // Where the clumps are, in the world, at rest.
        var mane = new List<Vector3>(); var tail = new List<Vector3>();
        Vector3 pel = pelvis != null ? pelvis.position : transform.position - transform.forward;
        foreach (var w in WorldVerts(clumps)) (Vector3.Distance(w, head.position) < Vector3.Distance(w, pel) ? mane : tail).Add(w);
        var skin = body != null ? WorldVerts(body) : new List<Vector3>();
        Vector3 up = transform.up, fwd = transform.forward, right = transform.right;
        var rnd = new System.Random(17);
        float R(float lo, float hi) => lo + (float)rnd.NextDouble() * (hi - lo);

        // ---- mane: crest line from the withers to the poll
        Vector3 w0 = neck1.position, w1 = head.position;
        if (mane.Count > 10)
        {
            var bones = new[] { neck1, neck2 != null ? neck2 : neck1, head };
            var builders = new Dictionary<Transform, CardMesh>();
            const int slices = 30;
            Vector3 axis = w1 - w0;
            for (int i = 0; i < slices; i++)
            {
                float t0 = i / (float)slices, t1 = (i + 1) / (float)slices;
                // the crest of the neck itself (the skin, not the old clumps on it): the highest skin point on the centre line
                Vector3 best = Vector3.zero; float by = float.MinValue; bool found = false;
                // a thin vertical slab across the neck at this point along it (slabs by forward distance, not along the
                // tilted neck axis, or the top of each slab is the next one's crest further up)
                float zc = Vector3.Dot(Vector3.Lerp(w0, w1, (t0 + t1) * 0.5f), fwd);
                float cx = Vector3.Dot(w0, right);
                foreach (var p in skin)
                {
                    if (Mathf.Abs(Vector3.Dot(p, fwd) - zc) > 0.025f) continue;
                    if (Mathf.Abs(Vector3.Dot(p, right) - cx) > 0.05f) continue;
                    float hgt = Vector3.Dot(p, up);
                    if (hgt > by) { by = hgt; best = p; found = true; }
                }
                if (!found) continue;
                float tm = (t0 + t1) * 0.5f;
                for (int k = 0; k < 3; k++)
                {
                    Vector3 root = best - up * 0.01f + axis.normalized * R(-0.03f, 0.03f) + right * R(-0.02f, 0.02f);
                    float len = Mathf.Lerp(0.42f, 0.3f, tm) * R(0.8f, 1.15f);
                    // falls to the off (right) side, back a little; a few strands to the near side
                    float side = rnd.NextDouble() < 0.18 ? -0.55f : 1f;
                    Vector3 dir = (-up * 0.55f + right * side * R(0.45f, 0.7f) - fwd * 0.12f).normalized;
                    Vector3 across = Vector3.Cross(dir, right * side).normalized;
                    if (across.sqrMagnitude < 0.01f) across = axis.normalized;
                    across = axis.normalized;
                    var bone = Nearest(bones, root);
                    if (!builders.TryGetValue(bone, out var cm)) builders[bone] = cm = new CardMesh();
                    if (i == 12 && k == 0) Debug.Log($"[HorseHair] sample card: root {root - transform.position}, dir {dir}, up {up}, bone {bone.name} lossy {bone.lossyScale}, tip local {bone.InverseTransformPoint(root + dir * len)}");
                    cm.Card(bone, root, dir, across, len, R(0.09f, 0.13f), up * -0.06f, rnd);
                }
            }
            // forelock: a few strands over the brow
            for (int k = 0; k < 5; k++)
            {
                Vector3 root = head.position + up * 0.06f + right * R(-0.04f, 0.04f);
                Vector3 dir = (fwd * 0.75f - up * 0.65f + right * R(-0.2f, 0.2f)).normalized;
                if (!builders.TryGetValue(head, out var cm)) builders[head] = cm = new CardMesh();
                cm.Card(head, root, dir, right, R(0.2f, 0.28f), R(0.07f, 0.1f), Vector3.zero, rnd);
            }
            var dbgMat = new Material(mat); dbgMat.SetColor("_BaseColor", DebugRed ? new Color(4f, 0.2f, 0.2f) : mat.GetColor("_BaseColor"));
            foreach (var kv in builders) { kv.Value.Make("ManeCards", kv.Key, dbgMat); buildRot[kv.Key] = kv.Key.rotation; }
        }

        // ---- tail: from the dock, a full fan of long strands
        if (tail.Count > 10)
        {
            // the dock: the top of the tail, where it leaves the rump
            Vector3 root = tail[0]; float bd = float.MinValue;
            foreach (var p in tail) { float hgt = Vector3.Dot(p, up) - Vector3.Dot(p, fwd) * 0.3f; if (hgt > bd) { bd = hgt; root = p; } }
            Vector3 tip = root; float fd = 0f;
            foreach (var p in tail) { float d = Vector3.Distance(p, root); if (d > fd) { fd = d; tip = p; } }
            float len = Mathf.Max(0.75f, fd * 1.15f);
            tailPivot = new GameObject("TailPivot").transform;
            tailPivot.SetParent(pelvis != null ? pelvis : transform, true);
            tailPivot.position = root; tailPivot.rotation = transform.rotation;
            tailRest = tailPivot.localRotation;
            var cm = new CardMesh();
            Vector3 dir0 = (tip - root).normalized;
            // hangs back and down from the dock, then falls straight
            dir0 = (-fwd * 0.35f - up * 1f).normalized;
            for (int k = 0; k < 60; k++)
            {
                float ang = k / 60f * Mathf.PI * 2f;
                Vector3 off = (right * Mathf.Cos(ang) + Vector3.Cross(dir0, right).normalized * Mathf.Sin(ang)) * R(0.01f, 0.045f);
                Vector3 d = (dir0 + right * R(-0.1f, 0.1f) - fwd * R(-0.05f, 0.08f)).normalized;
                Vector3 across = Vector3.Cross(d, Mathf.Abs(Mathf.Cos(ang)) > 0.5f ? fwd : right).normalized;
                cm.Card(tailPivot, root + off, d, across, len * R(0.8f, 1.05f), R(0.07f, 0.11f), -fwd * 0.12f, rnd, 5);
            }
            cm.Make("TailCards", tailPivot, mat);
        }
        clumps.enabled = false;
        Debug.Log($"[HorseHair] mane from {mane.Count} crest points, tail from {tail.Count}");
    }

    List<Vector3> WorldVerts(SkinnedMeshRenderer r)
    {
        var baked = new Mesh();
        r.BakeMesh(baked, true);
        var lv = baked.vertices;
        Matrix4x4 a = Matrix4x4.TRS(r.transform.position, r.transform.rotation, Vector3.one);
        Matrix4x4 b = r.transform.localToWorldMatrix;
        Vector3 ca = Vector3.zero, cb = Vector3.zero;
        foreach (var v in lv) { ca += a.MultiplyPoint3x4(v); cb += b.MultiplyPoint3x4(v); }
        ca /= Mathf.Max(1, lv.Length); cb /= Mathf.Max(1, lv.Length);
        Matrix4x4 m = Vector3.Distance(ca, r.bounds.center) < Vector3.Distance(cb, r.bounds.center) ? a : b;
        var list = new List<Vector3>(lv.Length);
        foreach (var v in lv) list.Add(m.MultiplyPoint3x4(v));
        Object.Destroy(baked);
        return list;
    }

    static Transform Nearest(Transform[] bones, Vector3 p)
    {
        Transform best = bones[0]; float bd = float.MaxValue;
        foreach (var b in bones) { if (b == null) continue; float d = Vector3.Distance(b.position, p); if (d < bd) { bd = d; best = b; } }
        return best;
    }

    int dbg;
    public static bool DebugRed = false;
    void LateUpdate()
    {
        if (dbg == 30) { string st = ""; foreach (var r in GetComponentsInChildren<Renderer>(true)) st += $"{r.name}:{(r.enabled ? "on" : "off")}:{r.bounds.min.y - transform.position.y:0.00}..{r.bounds.max.y - transform.position.y:0.00} "; Debug.Log("[HorseHair] renderers " + st); }
        if (dbg++ == 30) foreach (var mf in GetComponentsInChildren<MeshFilter>()) if (mf.name == "ManeCards")
        {
            var vv = mf.sharedMesh.vertices; int upC = 0, downC = 0; string ex = "";
            for (int c = 0; c + 9 < vv.Length; c += 10) { float dy = mf.transform.TransformPoint(vv[c + 8]).y - mf.transform.TransformPoint(vv[c]).y; if (dy > 0) upC++; else downC++; if (c < 30) ex += $"{dy:0.00} "; }
            Debug.Log($"[HorseHair] {mf.transform.parent.name}: {upC} cards point up, {downC} down; e.g. {ex}; bone rot now {mf.transform.parent.rotation.eulerAngles}, at build {buildRot[mf.transform.parent].eulerAngles}");
        }
        if (tailPivot == null || horse == null) return;
        // at speed the tail lifts and streams back; at rest it swishes now and then
        float s = Mathf.Clamp01(horse.Speed / Horse.SprintSpeed);
        swish += Time.deltaTime * Mathf.Lerp(0.9f, 4f, s);
        float lift = Mathf.Lerp(0f, 22f, s * s), sway = Mathf.Sin(swish) * Mathf.Lerp(9f, 4f, s) + Mathf.Sin(swish * 2.3f) * 3f;
        tailPivot.localRotation = tailRest;
        tailPivot.Rotate(transform.right, lift, Space.World);
        tailPivot.Rotate(transform.up, sway, Space.World);
    }

    /// <summary>Builds strips (a few segments each, drooping a little) into one mesh, in a bone's space.</summary>
    class CardMesh
    {
        readonly List<Vector3> v = new List<Vector3>(); readonly List<Vector2> uv = new List<Vector2>(); readonly List<int> tri = new List<int>();
        public void Card(Transform bone, Vector3 root, Vector3 dir, Vector3 across, float len, float width, Vector3 droop, System.Random rnd, int segs = 4)
        {
            float u0 = (float)rnd.NextDouble() * 0.6f, u1 = u0 + 0.4f;
            int start = v.Count;
            for (int i = 0; i <= segs; i++)
            {
                float k = i / (float)segs;
                Vector3 c = root + dir * len * k + droop * k * k;
                float w = width * Mathf.Lerp(1f, 0.55f, k);
                v.Add(bone.InverseTransformPoint(c - across * w * 0.5f)); v.Add(bone.InverseTransformPoint(c + across * w * 0.5f));
                uv.Add(new Vector2(u0, 0.01f + k * 0.98f)); uv.Add(new Vector2(u1, 0.01f + k * 0.98f));
            }
            for (int i = 0; i < segs; i++)
            {
                int a = start + i * 2; tri.AddRange(new[] { a, a + 2, a + 1, a + 1, a + 2, a + 3 });
            }
        }
        public void Make(string name, Transform bone, Material mat)
        {
            var go = new GameObject(name); go.transform.SetParent(bone, false);
            var mesh = new Mesh { name = name }; mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(tri, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mat;
            // the bone's scale is baked into the points; undo it on the object so the strands keep their length
        }
    }
}
