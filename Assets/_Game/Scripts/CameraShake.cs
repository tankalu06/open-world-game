using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Screen shake. Anything can call CameraShake.Add(0..1). The shake is applied only while the camera
/// renders and removed straight after, so it never disturbs PlayerCamera's own maths.
/// Added to the main camera automatically by GameBootstrap.
/// </summary>
public class CameraShake : MonoBehaviour
{
    [Tooltip("Maximum shake angle in degrees at full trauma")]
    public float maxAngle = 4f;
    [Tooltip("Maximum positional shake in metres at full trauma")]
    public float maxOffset = 0.35f;
    [Tooltip("How fast the shake dies away (trauma per second)")]
    public float decay = 1.6f;
    public float frequency = 22f;

    static float trauma;
    Camera cam;
    Vector3 appliedOffset;
    Quaternion appliedRotation = Quaternion.identity;
    bool applied;

    /// <summary>Add shake: 0.1 = bump, 0.5 = big hit, 1 = huge impact.</summary>
    public static void Add(float amount) => trauma = Mathf.Clamp01(trauma + amount);

    void OnEnable()
    {
        cam = GetComponent<Camera>();
        RenderPipelineManager.beginCameraRendering += Begin;
        RenderPipelineManager.endCameraRendering += End;
    }

    void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= Begin;
        RenderPipelineManager.endCameraRendering -= End;
    }

    void Update() => trauma = Mathf.MoveTowards(trauma, 0f, decay * Time.unscaledDeltaTime);

    void Begin(ScriptableRenderContext ctx, Camera c)
    {
        if (c != cam || trauma <= 0.001f) return;
        float s = trauma * trauma; // feels better squared
        float t = Time.unscaledTime * frequency;
        appliedRotation = Quaternion.Euler(
            (Mathf.PerlinNoise(t, 0.1f) * 2f - 1f) * maxAngle * s,
            (Mathf.PerlinNoise(0.2f, t) * 2f - 1f) * maxAngle * s,
            (Mathf.PerlinNoise(t, t) * 2f - 1f) * maxAngle * 0.5f * s);
        appliedOffset = new Vector3(Mathf.PerlinNoise(t, 3.3f) * 2f - 1f, Mathf.PerlinNoise(5.1f, t) * 2f - 1f, 0f) * maxOffset * s;
        transform.localRotation = transform.localRotation * appliedRotation;
        transform.position += transform.rotation * appliedOffset;
        applied = true;
    }

    void End(ScriptableRenderContext ctx, Camera c)
    {
        if (c != cam || !applied) return;
        transform.position -= transform.rotation * appliedOffset;
        transform.localRotation = transform.localRotation * Quaternion.Inverse(appliedRotation);
        applied = false;
    }
}
