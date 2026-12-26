using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Puts a real character model (a VRM exported from VRoid Studio) on the player and poses it from
/// PlayerAvatar's procedural rig. The rig stays as the animation source (invisible); every frame each
/// humanoid bone of the model is turned to match its rig joint.
///
/// The rig rests with its arms hanging down; a VRM rests in a T-pose. Each bone gets a fixed
/// correction ("align") that turns its rest direction onto the rig's, so a rig pose maps straight across.
/// The gear (blades, gas tanks, hook launchers, cloak) moves from the rig onto the model's hands, back and hips.
/// </summary>
public class VrmBody
{
    public GameObject Model { get; private set; }
    readonly Transform visual;
    readonly List<Map> maps = new List<Map>();

    struct Map
    {
        public Transform bone, joint, joint2;
        public float blend;                    // 0 = joint, 1 = joint2 (the neck sits between chest and head)
        public Quaternion align, restModel;    // bone world = joint.rotation * align * restModel
    }

    VrmBody(Transform visual) { this.visual = visual; }

    /// <summary>Moves the whole body (via the hips) this far from where it stands, in the visual's space:
    /// down to sit in a slide, or to crouch on a hard landing. Rotations still turn about the hips.</summary>
    public Vector3 HipsOffset;
    Transform hipsBone; Vector3 hipsRest;

    /// <summary>Loads Resources/{path} and fits it to the rig. Returns null if there is no model to load.</summary>
    public static VrmBody TryCreate(string path, Transform visual, Transform hips, Transform chest, Transform head,
                                    Transform[] shoulder, Transform[] elbow, Transform[] hip, Transform[] knee, bool fitToRig = false)
    {
        var prefab = Resources.Load<GameObject>(path);
        if (prefab == null) return null;
        var body = new VrmBody(visual);
        body.Model = Object.Instantiate(prefab, visual);
        body.Model.name = "CharacterModel";
        body.Model.transform.localPosition = Vector3.zero;
        body.Model.transform.localRotation = Quaternion.identity;
        // The model's own feet should sit on the ground where the rig's do.
        foreach (var c in body.Model.GetComponentsInChildren<Collider>()) Object.Destroy(c);
        var anim = body.Model.GetComponent<Animator>();
        if (anim != null) anim.applyRootMotion = false;
        if (fitToRig && anim != null && anim.isHuman)
        {
            // Scale the model so its hips sit at the rig's hip height (titans: the rig is built 1 unit tall).
            var mh = anim.GetBoneTransform(HumanBodyBones.Hips);
            float modelHip = mh != null ? visual.InverseTransformPoint(mh.position).y : 0f;
            float rigHip = visual.InverseTransformPoint(hips.position).y;
            if (modelHip > 0.01f && rigHip > 0.01f) body.Model.transform.localScale = Vector3.one * (rigHip / modelHip);
        }

        Transform Bone(HumanBodyBones b) => anim != null && anim.isHuman ? anim.GetBoneTransform(b) : FindVroidBone(body.Model.transform, b);

        // Parents first, so each bone is set after the one it hangs from.
        body.Add(Bone(HumanBodyBones.Hips), hips, null, 0f, null, null);
        body.hipsBone = Bone(HumanBodyBones.Hips);
        if (body.hipsBone != null) body.hipsRest = visual.InverseTransformPoint(body.hipsBone.position);
        body.Add(Bone(HumanBodyBones.Spine), chest, null, 0f, null, null);
        body.Add(Bone(HumanBodyBones.Chest), chest, null, 0f, null, null);
        body.Add(Bone(HumanBodyBones.UpperChest), chest, null, 0f, null, null);
        body.Add(Bone(HumanBodyBones.Neck), chest, head, 0.5f, null, null);
        body.Add(Bone(HumanBodyBones.Head), head, null, 0f, null, null);
        for (int i = 0; i < 2; i++)
        {
            bool left = i == 0;   // the rig's index 0 is on the -x side: the character's left
            Transform ua = Bone(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
            Transform la = Bone(left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
            Transform hd = Bone(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
            Transform ul = Bone(left ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg);
            Transform ll = Bone(left ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg);
            Transform ft = Bone(left ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot);
            body.Add(ua, shoulder[i], null, 0f, ua, la);
            body.Add(la, elbow[i], null, 0f, la, hd);
            body.Add(hd, elbow[i], null, 0f, la, hd);
            body.Add(ul, hip[i], null, 0f, ul, ll);
            body.Add(ll, knee[i], null, 0f, ll, ft);
            body.Add(ft, knee[i], null, 0f, null, null);
        }
        return body;
    }

    void Add(Transform bone, Transform joint, Transform joint2, float blend, Transform dirFrom, Transform dirTo)
    {
        if (bone == null || joint == null) return;
        Quaternion visualRot = visual.rotation;
        Quaternion align = Quaternion.identity;
        if (dirFrom != null && dirTo != null)
        {
            // Turn this limb's rest direction (T-pose) onto the rig's rest direction (hanging straight down).
            Vector3 d = Quaternion.Inverse(visualRot) * (dirTo.position - dirFrom.position);
            if (d.sqrMagnitude > 1e-6f) align = Quaternion.FromToRotation(d.normalized, Vector3.down);
        }
        maps.Add(new Map
        {
            bone = bone, joint = joint, joint2 = joint2, blend = blend,
            align = align,
            restModel = Quaternion.Inverse(visualRot) * bone.rotation,
        });
    }

    /// <summary>Call after the rig has been posed for this frame.</summary>
    public void Pose()
    {
        foreach (var m in maps)
        {
            Quaternion j = m.joint2 != null ? Quaternion.Slerp(m.joint.rotation, m.joint2.rotation, m.blend) : m.joint.rotation;
            m.bone.rotation = j * m.align * m.restModel;
        }
        if (hipsBone != null) hipsBone.position = visual.TransformPoint(hipsRest + HipsOffset);
    }

    /// <summary>
    /// A holder on the model's bone whose axes follow the rig joint exactly: anything moved into it keeps the
    /// placement it had on the rig. 'at' places the holder (world position at rest).
    /// </summary>
    public Transform Holder(string name, HumanBodyBones boneType, Vector3 at)
    {
        var anim = Model.GetComponent<Animator>();
        Transform bone = anim != null && anim.isHuman ? anim.GetBoneTransform(boneType) : FindVroidBone(Model.transform, boneType);
        if (bone == null) return null;
        Quaternion align = Quaternion.identity;
        foreach (var m in maps) if (m.bone == bone) align = m.align;
        var h = new GameObject(name).transform;
        h.SetParent(bone, false);
        h.position = at;
        // bone world = joint * align * restModel, so this local makes the holder's world rotation = joint.
        h.localRotation = Quaternion.Inverse(bone.rotation) * visual.rotation * Quaternion.Inverse(align);
        return h;
    }

    public Transform BoneOf(HumanBodyBones b)
    {
        var anim = Model.GetComponent<Animator>();
        return anim != null && anim.isHuman ? anim.GetBoneTransform(b) : FindVroidBone(Model.transform, b);
    }

    /// <summary>Fallback when the model has no humanoid Animator: VRoid's bone names.</summary>
    static Transform FindVroidBone(Transform root, HumanBodyBones b)
    {
        string n;
        switch (b)
        {
            case HumanBodyBones.Hips: n = "J_Bip_C_Hips"; break;
            case HumanBodyBones.Spine: n = "J_Bip_C_Spine"; break;
            case HumanBodyBones.Chest: n = "J_Bip_C_Chest"; break;
            case HumanBodyBones.UpperChest: n = "J_Bip_C_UpperChest"; break;
            case HumanBodyBones.Neck: n = "J_Bip_C_Neck"; break;
            case HumanBodyBones.Head: n = "J_Bip_C_Head"; break;
            case HumanBodyBones.LeftUpperArm: n = "J_Bip_L_UpperArm"; break;
            case HumanBodyBones.RightUpperArm: n = "J_Bip_R_UpperArm"; break;
            case HumanBodyBones.LeftLowerArm: n = "J_Bip_L_LowerArm"; break;
            case HumanBodyBones.RightLowerArm: n = "J_Bip_R_LowerArm"; break;
            case HumanBodyBones.LeftHand: n = "J_Bip_L_Hand"; break;
            case HumanBodyBones.RightHand: n = "J_Bip_R_Hand"; break;
            case HumanBodyBones.LeftUpperLeg: n = "J_Bip_L_UpperLeg"; break;
            case HumanBodyBones.RightUpperLeg: n = "J_Bip_R_UpperLeg"; break;
            case HumanBodyBones.LeftLowerLeg: n = "J_Bip_L_LowerLeg"; break;
            case HumanBodyBones.RightLowerLeg: n = "J_Bip_R_LowerLeg"; break;
            case HumanBodyBones.LeftFoot: n = "J_Bip_L_Foot"; break;
            case HumanBodyBones.RightFoot: n = "J_Bip_R_Foot"; break;
            default: return null;
        }
        foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == n) return t;
        return null;
    }
}
