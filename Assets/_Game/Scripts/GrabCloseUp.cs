using UnityEngine;

/// <summary>
/// When a titan grabs you, the camera swings round to a slow close-up of its face, so its
/// expression fills the screen as it lifts you (per the brief). Blends back out if you cut free.
/// Runs after PlayerCamera and only overrides it while you're held. Added by GameBootstrap.
/// </summary>
[DefaultExecutionOrder(150)]
public class GrabCloseUp : MonoBehaviour
{
    [Tooltip("Seconds to blend into the close-up")]
    public float blendIn = 0.7f;
    public float blendOut = 0.4f;
    [Tooltip("Field of view in the close-up (narrower = more claustrophobic)")]
    public float closeUpFov = 38f;

    PlayerHealth health;
    Camera cam;
    float weight;
    Vector3 lastPos;
    Quaternion lastRot;

    void Start()
    {
        cam = GetComponent<Camera>();
        var player = FindFirstObjectByType<PlayerController>();
        if (player != null) health = player.GetComponent<PlayerHealth>();
    }

    void LateUpdate()
    {
        if (health == null) return;
        TitanAI holder = health.Holder;
        bool held = holder != null;
        weight = Mathf.MoveTowards(weight, held ? 1f : 0f, Time.unscaledDeltaTime / (held ? blendIn : blendOut));
        if (weight <= 0.001f) return;

        if (held)
        {
            // Sit just beside the fist, looking up into the face.
            TitanBody body = holder.GetComponent<TitanBody>();
            Vector3 face = body.Head.position + body.Head.up * body.height * 0.04f;
            Vector3 fist = health.transform.position + Vector3.up * 0.9f;
            Vector3 fromFace = fist - face;
            Vector3 side = Vector3.Cross(Vector3.up, fromFace).normalized;
            Vector3 pos = fist + fromFace.normalized * 1.5f + side * 1.2f + Vector3.up * 0.4f;
            lastPos = pos;
            lastRot = Quaternion.LookRotation(face - pos, Vector3.up);
        }

        float w = Mathf.SmoothStep(0f, 1f, weight);
        transform.SetPositionAndRotation(Vector3.Lerp(transform.position, lastPos, w), Quaternion.Slerp(transform.rotation, lastRot, w));
        if (cam != null) cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, closeUpFov, w);
    }
}
