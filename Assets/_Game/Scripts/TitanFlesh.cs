using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The titans' lifelike bodies: MakeHuman models built in Blender (muscle, skin, faces; nine distinct Primal
/// Titans and four kinds of ordinary titan) laid over TitanBody's hit-zone rig. The rig's shapes stay where
/// they are, invisible, so collisions, cuts, the nape and lock-on work exactly as before; this only
/// draws. Each frame the model's bones copy the rig's joints. A severed limb shrinks away on the model
/// too, and grows back with the rig.
/// </summary>
[DefaultExecutionOrder(500)]   // after TitanBody has moved the rig
public class TitanFlesh : MonoBehaviour
{
    TitanBody body;
    VrmBody model;
    Transform lowerArmL, lowerArmR, lowerLegL, lowerLegR, upperArmL, upperArmR;

    // Which skin each body wears (textures in Resources/Characters/TitanTextures).
    static string SkinOf(string model)
    {
        switch (model)
        {
            case "TitanLanky": return "middleage_caucasian_male";
            case "TitanBelly": return "old_caucasian_male";
            case "TitanBrute": return "middleage_african_male";
            case "TitanBlank": return "young_asian_male";
            case "PrimalTide": return "middleage_african_male";
            case "PrimalWeaver": return "middleage_asian_male";
            case "PrimalLantern": return "old_caucasian_male";
            case "PrimalHollow": return "old_asian_male";
            case "PrimalGlass": return "young_caucasian_female";
            case "PrimalWarden": return "middleage_caucasian_male";
            case "PrimalBurrower": return "old_african_male";
            case "PrimalMimic": return "young_caucasian_male2";
            case "PrimalSovereign": return "middleage_caucasian_male";
        }
        return "middleage_caucasian_male";
    }

    static string PickFor(TitanTraits t)
    {
        switch (t.build)
        {
            case Build.Lanky: case Build.Skeletal: case Build.Hunched: return "TitanLanky";
            case Build.PotBellied: case Build.Obese: return "TitanBelly";
            case Build.Muscular: case Build.Stocky: case Build.TopHeavy: return "TitanBrute";
        }
        return "TitanBlank";
    }

    public static void Attach(TitanBody b)
    {
        string name = string.IsNullOrEmpty(b.modelName) ? PickFor(b.traits) : b.modelName;
        b.modelName = name;   // remembered: the voice goes with the body
        var shoulder = new[] { b.ShoulderLeft, b.ShoulderRight };
        var elbow = new[] { b.ElbowLeft, b.ElbowRight };
        var hip = new[] { b.HipLeft, b.HipRight };
        var knee = new[] { b.KneeLeft, b.KneeRight };
        var m = VrmBody.TryCreate("Characters/Titans/" + name + "Real", b.transform, b.Hips, b.Chest, b.Head, shoulder, elbow, hip, knee, fitToRig: true);
        if (m == null) { Debug.LogWarning($"[TitanFlesh] no model {name}"); return; }
        m.Model.name = "Flesh_" + name;
        var f = b.gameObject.AddComponent<TitanFlesh>();
        f.body = b; f.model = m;
        Materials(m.Model, SkinOf(name), b.traits, name);
        f.lowerArmL = m.BoneOf(HumanBodyBones.LeftLowerArm); f.lowerArmR = m.BoneOf(HumanBodyBones.RightLowerArm);
        f.lowerLegL = m.BoneOf(HumanBodyBones.LeftLowerLeg); f.lowerLegR = m.BoneOf(HumanBodyBones.RightLowerLeg);
        f.hipsRest = b.transform.InverseTransformPoint(b.Hips.position);
        f.HideRigShapes();
    }
    Vector3 hipsRest;

    /// <summary>The rig's own body shapes stop drawing (they still collide). Boss add-ons (ridges, crystals, lamps) keep drawing.</summary>
    void HideRigShapes()
    {
        foreach (var r in body.GetComponentsInChildren<Renderer>(true))
        {
            if (model != null && r.transform.IsChildOf(model.Model.transform)) continue;
            if (body.IsFleshMaterial(r.sharedMaterial)) r.forceRenderingOff = true;
        }
    }

    float hideTimer;
    void LateUpdate()
    {
        if (model == null || body == null) return;
        // Kneeling, crouching, crawling: the body drops with the rig's hips.
        model.HipsOffset = body.transform.InverseTransformPoint(body.Hips.position) - hipsRest;
        model.Pose();
        // Cut limbs vanish from the lifelike body too, and regrow with the rig.
        Shrink(lowerArmL, body.ElbowLeft); Shrink(lowerArmR, body.ElbowRight);
        Shrink(lowerLegL, body.KneeLeft); Shrink(lowerLegR, body.KneeRight);
        // Parts the rig adds later (a regrown limb, a fresh wound) get hidden too.
        hideTimer -= Time.deltaTime;
        if (hideTimer <= 0f) { hideTimer = 0.5f; HideRigShapes(); }
    }

    /// <summary>
    /// A severed forearm or shin as a piece of the lifelike body itself: the skin over that bone and everything below
    /// it is baked out of the posed body into its own mesh, so the limb that falls is the real arm or leg, not the
    /// rig's placeholder shape. Returns null if this titan has no lifelike body.
    /// </summary>
    public static GameObject BakeLimb(TitanBody b, Transform joint)
    {
        var f = b != null ? b.GetComponent<TitanFlesh>() : null;
        if (f == null || f.model == null || f.model.Model == null) return null;
        Transform bone = joint == b.ElbowLeft ? f.lowerArmL : joint == b.ElbowRight ? f.lowerArmR : joint == b.KneeLeft ? f.lowerLegL : joint == b.KneeRight ? f.lowerLegR : null;
        if (bone == null || bone.localScale.x < 0.5f) return null;
        GameObject root = null;
        foreach (var smr in f.model.Model.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            var src = smr.sharedMesh;
            if (src == null || !src.isReadable || smr.bones == null || smr.bones.Length == 0) continue;
            // Which of this mesh's bones are the cut one or below it.
            var inLimb = new bool[smr.bones.Length];
            bool any = false;
            for (int i = 0; i < smr.bones.Length; i++) if (smr.bones[i] != null && smr.bones[i].IsChildOf(bone)) { inLimb[i] = true; any = true; }
            if (!any) continue;
            var weights = src.boneWeights;
            if (weights == null || weights.Length != src.vertexCount) continue;
            var keep = new bool[src.vertexCount];
            int kept = 0;
            for (int v = 0; v < keep.Length; v++)
            {
                var w = weights[v];
                float limb = (inLimb[w.boneIndex0] ? w.weight0 : 0f) + (inLimb[w.boneIndex1] ? w.weight1 : 0f) + (inLimb[w.boneIndex2] ? w.weight2 : 0f) + (inLimb[w.boneIndex3] ? w.weight3 : 0f);
                if (limb > 0.5f) { keep[v] = true; kept++; }
            }
            if (kept < 12) continue;
            var baked = new Mesh();
            smr.BakeMesh(baked, true);
            var verts = baked.vertices; var norms = baked.normals; var uvs = src.uv;
            var map = new int[verts.Length]; var nv = new List<Vector3>(); var nn = new List<Vector3>(); var nu = new List<Vector2>();
            for (int v = 0; v < verts.Length; v++) { map[v] = -1; if (!keep[v]) continue; map[v] = nv.Count; nv.Add(verts[v]); nn.Add(norms.Length > v ? norms[v] : Vector3.up); nu.Add(uvs.Length > v ? uvs[v] : Vector2.zero); }
            var piece = new Mesh { name = "SeveredFlesh" };
            if (nv.Count > 65000) piece.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            piece.SetVertices(nv); piece.SetNormals(nn); piece.SetUVs(0, nu);
            piece.subMeshCount = src.subMeshCount;
            var mats = new List<Material>();
            int sub = 0;
            for (int s = 0; s < src.subMeshCount; s++)
            {
                var tris = baked.GetTriangles(s); var nt = new List<int>();
                for (int k = 0; k < tris.Length; k += 3)
                {
                    int a = map[tris[k]], c = map[tris[k + 1]], d = map[tris[k + 2]];
                    if (a >= 0 && c >= 0 && d >= 0) { nt.Add(a); nt.Add(c); nt.Add(d); }
                }
                if (nt.Count == 0) continue;
                piece.SetTriangles(nt, sub); mats.Add(smr.sharedMaterials[Mathf.Min(s, smr.sharedMaterials.Length - 1)]); sub++;
            }
            piece.subMeshCount = Mathf.Max(1, sub);
            piece.RecalculateBounds();
            Object.Destroy(baked);
            if (root == null)
            {
                root = new GameObject("SeveredLimb");
                root.transform.SetPositionAndRotation(smr.transform.position, smr.transform.rotation);
            }
            var go = new GameObject("Flesh");
            go.transform.SetParent(root.transform, false);
            go.transform.SetPositionAndRotation(smr.transform.position, smr.transform.rotation);
            go.AddComponent<MeshFilter>().sharedMesh = piece;
            go.AddComponent<MeshRenderer>().sharedMaterials = mats.ToArray();
        }
        return root;
    }

    static void Shrink(Transform bone, Transform joint)
    {
        if (bone == null || joint == null) return;
        var r = joint.GetComponentInChildren<Renderer>(true);
        bool gone = r != null && !r.enabled;
        float s = gone ? 0.001f : joint.localScale.x;
        bone.localScale = Vector3.one * s;
    }

    /// <summary>Physically based skin, eyes, teeth and hair with the textures that ship beside the models.</summary>
    static void Materials(GameObject m, string skinName, TitanTraits t, string model = "")
    {
        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        if (lit == null) return;
        foreach (var r in m.GetComponentsInChildren<Renderer>(true))
        {
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                string n = ((mats[i] != null ? mats[i].name : "") + " " + r.name).ToLowerInvariant();
                string key; string folder = "Characters/TitanTextures/";
                bool cut = false; float smooth = 0.42f; Color tint = Color.white;
                if (n.Contains("eyebrow")) { key = "eyebrow001"; folder = "Characters/LeadTextures/"; cut = true; }
                else if (n.Contains("eyelash")) { key = "eyelashes01"; folder = "Characters/LeadTextures/"; cut = true; }
                else if (n.Contains("low-poly") || n.Contains("lowpoly")) { key = t != null && t.milkyEyes ? "grey_eye" : "brown_eye"; smooth = 0.92f; }
                else if (n.Contains("teeth")) { key = "teeth"; smooth = 0.6f; }
                else if (n.Contains("tongue")) { key = "tongue01_diffuse"; smooth = 0.55f; }
                else if (n.Contains("long01")) { key = "long01_diffuse"; cut = true; }
                else if (n.Contains("short01")) { key = "short01_diffuse"; cut = true; }
                else if (n.Contains("short02")) { key = "short02_diffuse"; folder = "Characters/LeadTextures/"; cut = true; }
                else if (n.Contains("short03")) { key = "short03_diffuse"; cut = true; }
                else if (n.Contains("short04")) { key = "short04_diffuse"; cut = true; }
                else if (n.Contains("bob02")) { key = "bob02_diffuse"; cut = true; }
                else { key = "Titan_" + skinName; smooth = 0.45f; }   // skin: a little sheen, like sweat on hot skin
                var nm = new Material(lit) { name = "Titan_" + key };
                var tex = Resources.Load<Texture2D>(folder + key);
                if (key.StartsWith("Titan_"))
                {
                    // Lean titans have their own skin with the sculpted abs, chest and V-lines shaded in, and a normal map.
                    var own = Resources.Load<Texture2D>(folder + "TitanSkin_" + model);
                    if (own != null) tex = own;
                    var bump = Resources.Load<Texture2D>(folder + "TitanNormal_" + model + "_normal");
                    if (bump != null) { nm.SetTexture("_BumpMap", bump); nm.SetFloat("_BumpScale", 1.3f); nm.EnableKeyword("_NORMALMAP"); }
                }
                if (tex != null) nm.SetTexture("_BaseMap", tex);
                nm.SetColor("_BaseColor", tint);
                nm.SetFloat("_Smoothness", smooth);
                if (cut)
                {
                    nm.SetFloat("_AlphaClip", 1f); nm.SetFloat("_Cutoff", 0.45f); nm.EnableKeyword("_ALPHATEST_ON");
                    nm.SetFloat("_Cull", 0f); nm.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
                }
                mats[i] = nm;
            }
            r.sharedMaterials = mats;
            if (r is SkinnedMeshRenderer smr) { smr.updateWhenOffscreen = true; smr.quality = SkinQuality.Bone4; }
        }
    }
}
