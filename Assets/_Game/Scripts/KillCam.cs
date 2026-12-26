using UnityEngine;

/// <summary>
/// The kill, played as three shots: (1) time all but stops and the camera cuts to a close-up of your face twisting
/// into a battle cry; (2) cut to the nape as the blades go through it, blood spraying out in slow motion; (3) a
/// wide shot of the titan toppling while time comes back up to speed, then back to the normal camera.
/// GameFeel calls KillCam.Play when a nape cut kills a titan. Lives on the main camera (added by GameBootstrap).
/// </summary>
[DefaultExecutionOrder(160)]   // after PlayerCamera and the grab close-up
public class KillCam : MonoBehaviour
{
    public static KillCam Instance { get; private set; }
    /// <summary>Off during bot simulations (they time fights); the kill-cam test turns it on.</summary>
    public static bool Enabled = true;
    public static int Played { get; private set; }
    public static bool TestForce;
    public static int Phase { get; private set; } = -1;   // -1 idle, 0 face, 1 nape, 2 fall, 3 blending back
    [Tooltip("Ordinary titans killed within this many seconds of the last kill shot skip it (no stop-start in a swarm)")]
    public float repeatGap = 10f;
    public float faceTime = 0.8f, napeTime = 0.9f, fallTime = 1.9f, blendBack = 0.45f;

    Camera cam;
    Renderer[] playerRenderers;
    TitanBody titan; Vector3 nape; Transform playerHead, playerVisual;
    float t = -1f, lastPlay = -100f, baseFov;
    bool bled;
    Vector3 camPos, holdPos; Quaternion camRot, holdRot;

    void Awake() { Instance = this; cam = GetComponent<Camera>(); }
    public float Elapsed => t;

    public static void Play(TitanBody t, Vector3 napePoint, bool boss)
    {
        if (Instance == null || !Enabled || t == null || InputReader.MenuOpen) return;
        if (InputReader.Bot != null && !TestForce) return;   // bot simulations time their fights: no cinematics there
        Instance.Begin(t, napePoint, boss);
    }

    void Begin(TitanBody tb, Vector3 napePoint, bool boss)
    {
        if (t >= 0f) return;
        if (!boss && Time.unscaledTime - lastPlay < repeatGap) return;
        var player = FindFirstObjectByType<PlayerController>();
        if (player == null) return;
        playerVisual = player.transform.Find("Visual");
        playerHead = null;
        foreach (var a in player.GetComponentsInChildren<Animator>()) if (a.isHuman) { playerHead = a.GetBoneTransform(HumanBodyBones.Head); break; }
        if (playerHead == null) return;
        playerRenderers = playerVisual != null ? playerVisual.GetComponentsInChildren<Renderer>() : new Renderer[0];
        titan = tb; nape = napePoint; t = 0f; bled = false; lastPlay = Time.unscaledTime; Played++;
        baseFov = cam != null ? cam.fieldOfView : 60f;
        holdPos = transform.position; holdRot = transform.rotation;
        PlayerAvatar.ShoutOverride = 0f;
        Phase = 0;
    }

    // One continuous move rather than three stills: each shot is worked out live every frame (everything keeps
    // moving in slow motion) and the camera glides from one to the next with a fast whip.
    const float AEnd = 0.6f, ABlend = 0.18f, BEnd = 1.45f, BBlend = 0.55f, CEnd = 2.85f, Back = 0.45f;

    void LateUpdate()
    {
        if (t < 0f) return;
        if (InputReader.MenuOpen || titan == null) { End(); return; }
        float dt = Time.unscaledDeltaTime;
        t += dt;
        foreach (var r in playerRenderers) if (r != null && r.GetComponent<ParticleSystem>() == null) r.enabled = true;
        float h = Mathf.Max(6f, titan.height);
        Vector3 tFwd = titan.transform.forward; tFwd.y = 0f; tFwd = tFwd.sqrMagnitude > 0.01f ? tFwd.normalized : Vector3.forward;
        Vector3 tRight = Vector3.Cross(Vector3.up, tFwd);
        Vector3 side = tRight * (Vector3.Dot(holdPos - nape, tRight) >= 0f ? 1f : -1f);

        if (t >= CEnd + Back) { End(); return; }

        // Slow motion that never quite stops: the body, hair and blades keep moving the whole time.
        float ts = t < AEnd ? 0.32f : t < BEnd ? Mathf.Lerp(0.32f, 0.16f, Mathf.Clamp01((t - AEnd) / ABlend)) : Mathf.Lerp(0.2f, 1f, Mathf.SmoothStep(0f, 1f, (t - BEnd) / (CEnd - BEnd)));
        Time.timeScale = t < CEnd ? ts : 1f;

        // The battle cry builds through the first shot and fades as the titan falls.
        PlayerAvatar.ShoutOverride = t < CEnd ? Mathf.Clamp01(t / 0.3f) * Mathf.Clamp01(1f - (t - BEnd - 0.3f) / 0.6f) : -1f;

        // Shot A: on your face, pushing in and drifting round it as you fly.
        Vector3 f = playerVisual != null ? playerVisual.forward : playerHead.forward; f.y = 0f; f = f.sqrMagnitude > 0.01f ? f.normalized : tFwd;
        Vector3 face = playerHead.position + Vector3.up * 0.06f;
        float ka = Mathf.Clamp01(t / AEnd);
        Vector3 aDir = Quaternion.AngleAxis(Mathf.Lerp(-28f, 12f, ka), Vector3.up) * f;
        Vector3 aPos = face + aDir * Mathf.Lerp(1.05f, 0.62f, Mathf.SmoothStep(0f, 1f, ka)) + Vector3.up * Mathf.Lerp(-0.05f, 0.04f, ka);
        Quaternion aRot = Quaternion.LookRotation(face - aPos, Vector3.up) * Quaternion.Euler(0f, 0f, Mathf.Lerp(-4f, 3f, ka));

        // Shot B: round the back of the neck as the blades go through, the spray blooming towards the lens.
        float kb = Mathf.Clamp01((t - AEnd) / (BEnd - AEnd));
        Vector3 bDir = Quaternion.AngleAxis(Mathf.Lerp(-35f, 5f, kb), Vector3.up) * (-tFwd + side * 0.6f).normalized;
        Vector3 bPos = nape + bDir * h * Mathf.Lerp(0.33f, 0.25f, kb) + Vector3.up * h * Mathf.Lerp(0.14f, 0.1f, kb);
        if (Physics.Linecast(nape - tFwd * 0.5f, bPos, out RaycastHit nh, ~(1 << 2), QueryTriggerInteraction.Ignore) && nh.collider.attachedRigidbody == null)
            bPos = nh.point + (nape - bPos).normalized * 1f;
        Quaternion bRot = Quaternion.LookRotation(nape + Vector3.down * h * 0.02f - bPos, Vector3.up);

        // Shot C: pulling back and away to see the whole body go down.
        float kc = Mathf.Clamp01((t - BEnd) / (CEnd - BEnd));
        Vector3 body = titan.transform.position + Vector3.up * h * 0.3f + tFwd * h * 0.25f;
        Vector3 cDir = Quaternion.AngleAxis(Mathf.Lerp(-30f, 5f, kc), Vector3.up) * (side * 0.8f - tFwd * 0.6f).normalized;
        Vector3 cPos = body + cDir * h * Mathf.Lerp(0.6f, 1.25f, Mathf.SmoothStep(0f, 1f, kc)) + Vector3.up * h * Mathf.Lerp(0.3f, 0.22f, kc);
        if (Physics.Linecast(body, cPos, out RaycastHit hit, ~(1 << 2), QueryTriggerInteraction.Ignore) && hit.collider.attachedRigidbody == null) cPos = hit.point + (body - cPos).normalized * 1.5f;
        Quaternion cRot = Quaternion.LookRotation(body - cPos, Vector3.up);

        // Glide between them: a quick whip from the face to the neck, a smooth pull-back to the wide.
        float wAB = Mathf.SmoothStep(0f, 1f, (t - AEnd) / ABlend);
        float wBC = Mathf.SmoothStep(0f, 1f, (t - BEnd) / BBlend);
        Vector3 pos = Vector3.Lerp(Vector3.Lerp(aPos, bPos, wAB), cPos, wBC);
        Quaternion rot = Quaternion.Slerp(Quaternion.Slerp(aRot, bRot, wAB), cRot, wBC);
        float fov = Mathf.Lerp(Mathf.Lerp(34f, 46f, wAB), 56f, wBC);
        // A touch of hand-held movement so it never feels like a still.
        float n = Time.unscaledTime * 7f;
        rot *= Quaternion.Euler((Mathf.PerlinNoise(n, 1.3f) - 0.5f) * 1.6f, (Mathf.PerlinNoise(2.1f, n) - 0.5f) * 1.6f, 0f);

        Phase = t < AEnd + ABlend * 0.5f ? 0 : t < BEnd + BBlend * 0.5f ? 1 : t < CEnd ? 2 : 3;

        if (!bled && t >= AEnd - 0.05f)
        {
            // The cut: blades through the nape just as the camera whips round to it.
            bled = true;
            PlayerAvatar.SlashNow();
            float size = 1.6f * Mathf.Sqrt(h / 9f);
            BloodFX.Spray(nape, -tFwd + Vector3.up * 0.6f + tRight * 0.3f, size, 320);
            BloodFX.Spray(nape, -tFwd + Vector3.up * 0.2f - tRight * 0.4f, size * 0.8f, 220);
            BloodFX.Spray(nape, Vector3.up, size * 0.6f, 140);
            SteamFX.Burst(nape, h * 0.05f, 16);
            SoundFX.Play(SoundFX.Clip.Slice, nape, 1f, 0.8f, false);
            CameraShake.Add(0.25f);
        }

        if (t < CEnd) { Apply(pos, rot, fov); holdPos = pos; holdRot = rot; }
        else
        {
            // Back to the normal camera (which has already placed itself this frame).
            float w = Mathf.SmoothStep(1f, 0f, (t - CEnd) / Back);
            transform.SetPositionAndRotation(Vector3.Lerp(transform.position, holdPos, w), Quaternion.Slerp(transform.rotation, holdRot, w));
            if (cam != null) cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, 56f, w);
        }
    }

    void Apply(Vector3 pos, Quaternion rot, float fov)
    {
        transform.SetPositionAndRotation(pos, rot);
        if (cam != null) cam.fieldOfView = fov;
    }

    void End()
    {
        t = -1f; Phase = -1;
        var pc = GetComponent<PlayerCamera>(); if (pc != null) pc.ReapplyBodyHiding();
        PlayerAvatar.ShoutOverride = -1f;
        if (!InputReader.MenuOpen) Time.timeScale = 1f;
    }
}
