using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// The look of the gear in motion, as in the reference footage:
///  - GAS JETS: thick white jets blasting out of the two tank nozzles while you boost, a hard puff on every
///    burst and dash, and a thin hiss while reeling in on Shift.
///  - SPEED STREAKS: long white trails off the nozzles once you're really moving.
///  - MOTION BLUR: the world smears at speed (camera motion blur, fades in from 22 m/s).
/// Put it on the Player (GameBootstrap adds it). Reads GasThrusters, GearTricks and the ropes; changes no physics.
/// </summary>
[DefaultExecutionOrder(200)]
public class GearFX : MonoBehaviour
{
    [Header("Jets")]
    public float jetRate = 180f;
    public float jetSpeed = 9f;
    public float reelHissRate = 25f;
    [Header("Streaks")]
    public float streakFromSpeed = 24f;
    public float streakTime = 0.35f;
    [Header("Motion blur")]
    public float blurFromSpeed = 22f;
    public float blurFullSpeed = 50f;
    [Range(0f, 1f)] public float maxBlur = 0.45f;

    public float CurrentBlur { get; private set; }
    public bool JetsOn { get; private set; }
    public bool StreaksOn { get; private set; }
    public int LiveJetParticles { get { int n = 0; foreach (var j in jets) if (j != null) n += j.particleCount; return n; } }

    PlayerController player;
    GasThrusters thrusters;
    GearTricks tricks;
    InputReader input;
    GrappleHook[] hooks;
    PlayerAvatar avatar;
    readonly ParticleSystem[] jets = new ParticleSystem[2];
    readonly TrailRenderer[] streaks = new TrailRenderer[2];
    Transform[] nozzles;
    MotionBlur blur;
    bool built, wasDashing;

    void Start()
    {
        player = GetComponent<PlayerController>();
        thrusters = GetComponent<GasThrusters>();
        tricks = GetComponent<GearTricks>();
        avatar = GetComponent<PlayerAvatar>();
        input = FindFirstObjectByType<InputReader>();
        hooks = GetComponentsInChildren<GrappleHook>();
        if (thrusters != null) thrusters.Burst += () => Puff(30);
    }

    void Build()
    {
        built = true;
        nozzles = new Transform[2];
        for (int i = 0; i < 2; i++)
        {
            Transform n = avatar != null ? avatar.Nozzles[i] : null;
            if (n == null)
            {
                // No avatar: hang the nozzles off the player's back.
                n = new GameObject("Nozzle" + i).transform;
                n.SetParent(transform, false);
                n.localPosition = new Vector3((i == 0 ? -1f : 1f) * 0.1f, 0.95f, -0.3f);
            }
            nozzles[i] = n;
            jets[i] = MakeJet(n);
            streaks[i] = MakeStreak(n);
        }
        // Motion blur on the global volume (the runtime copy GraphicsStyle already made).
        foreach (Volume v in FindObjectsByType<Volume>(FindObjectsSortMode.None))
        {
            if (Application.isMobilePlatform) break;   // phones: no motion blur (costly, and it broke the phone's post-processing)
            if (!v.isGlobal || v.profile == null) continue;
            if (!v.profile.TryGet(out blur)) blur = v.profile.Add<MotionBlur>(true);
            blur.active = true;
            blur.mode.Override(MotionBlurMode.CameraOnly);
            blur.quality.Override(MotionBlurQuality.Medium);
            blur.intensity.Override(0f);
            blur.clamp.Override(0.08f);
            break;
        }
    }

    void LateUpdate()
    {
        if (player == null || player.Body == null) return;
        if (!built) Build();
        float dt = Time.deltaTime;
        Vector3 v = player.Body.isKinematic ? Vector3.zero : player.Body.linearVelocity;
        float speed = v.magnitude;

        bool boosting = thrusters != null && thrusters.IsBoosting;
        bool reeling = false;
        if (input != null && input.ReelHeld) foreach (var h in hooks) if (h != null && h.IsAttached) reeling = true;
        JetsOn = boosting || reeling;

        // Jets blow backwards out of the nozzles, opposite the way the gas is pushing you.
        Vector3 back = speed > 1f ? -v / speed : -transform.forward;
        float rate = boosting ? jetRate : reeling ? reelHissRate : 0f;
        for (int i = 0; i < 2; i++)
        {
            if (jets[i] == null) continue;
            jets[i].transform.rotation = Quaternion.LookRotation(Vector3.Lerp(back, Vector3.down, 0.25f).normalized);
            var em = jets[i].emission;
            em.rateOverTime = rate;
            var main = jets[i].main;
            main.startSize = boosting ? new ParticleSystem.MinMaxCurve(0.45f, 0.75f) : new ParticleSystem.MinMaxCurve(0.12f, 0.2f);
            main.startSpeed = boosting ? new ParticleSystem.MinMaxCurve(jetSpeed * 0.8f, jetSpeed * 1.2f) : new ParticleSystem.MinMaxCurve(2f, 4f);
        }

        // A dash or a gas spin: one hard blast.
        bool dashing = tricks != null && tricks.IsDashing;
        if (dashing && !wasDashing) Puff(40);
        wasDashing = dashing;

        // Streaks once you're flying fast.
        StreaksOn = speed > streakFromSpeed && !player.Grounded;
        foreach (var s in streaks) if (s != null) s.emitting = StreaksOn;

        // Motion blur rises with speed.
        float target = Mathf.Clamp01((speed - blurFromSpeed) / (blurFullSpeed - blurFromSpeed)) * maxBlur;
        CurrentBlur = Mathf.Lerp(CurrentBlur, target, 1f - Mathf.Exp(-6f * dt));
        if (blur != null) blur.intensity.Override(CurrentBlur);
    }

    void Puff(int count)
    {
        foreach (var j in jets)
        {
            if (j == null) continue;
            var ep = new ParticleSystem.EmitParams { startSize = 0.6f, startLifetime = 0.7f };
            for (int k = 0; k < count / 2; k++)
            {
                ep.velocity = (j.transform.forward + Random.insideUnitSphere * 0.5f) * jetSpeed * Random.Range(0.4f, 1f);
                j.Emit(ep, 1);
            }
        }
    }

    ParticleSystem MakeJet(Transform nozzle)
    {
        var go = new GameObject("GasJet");
        go.transform.SetParent(nozzle, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.55f);
        main.startSpeed = jetSpeed;
        main.startSize = new ParticleSystem.MinMaxCurve(0.28f, 0.45f);
        { Color tc = Profile.EquippedColour(Profile.Slot.Trail); main.startColor = new Color(tc.r, tc.g, tc.b, 0.9f); }
        main.simulationSpace = ParticleSystemSimulationSpace.World;   // the jet hangs in the air behind you
        main.maxParticles = 400;
        main.gravityModifier = -0.05f;
        var em = ps.emission; em.rateOverTime = 0f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 12f;
        shape.radius = 0.03f;
        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.6f, 1f, 3.8f));   // billows out
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.92f, 0.93f, 0.95f), 1f) },
                  new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0.6f, 0.4f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var limit = ps.limitVelocityOverLifetime;   // the gas slows quickly once it leaves the nozzle
        limit.enabled = true; limit.limit = 1.5f; limit.dampen = 0.15f;
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = PuffMaterial();
        r.sortingFudge = -10f;
        ps.Play();
        return ps;
    }

    TrailRenderer MakeStreak(Transform nozzle)
    {
        var go = new GameObject("SpeedStreak");
        go.transform.SetParent(nozzle, false);
        var t = go.AddComponent<TrailRenderer>();
        t.time = streakTime;
        t.minVertexDistance = 0.2f;
        t.widthCurve = new AnimationCurve(new Keyframe(0f, 0.09f), new Keyframe(1f, 0f));
        var g = new Gradient();
        Color trailC = Profile.EquippedColour(Profile.Slot.Trail);
        g.SetKeys(new[] { new GradientColorKey(trailC, 0f), new GradientColorKey(trailC, 1f) },
                  new[] { new GradientAlphaKey(0.75f, 0f), new GradientAlphaKey(0f, 1f) });
        t.colorGradient = g;
        Shader sh = Shader.Find("Sprites/Default");
        if (sh == null) sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        t.sharedMaterial = new Material(sh) { name = "SpeedStreak" };
        t.shadowCastingMode = ShadowCastingMode.Off;
        t.emitting = false;
        return t;
    }

    static Material puffMat;
    static Material PuffMaterial()
    {
        if (puffMat != null) return puffMat;
        const int size = 64;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.SmoothStep(0f, 1f, a)));
            }
        tex.Apply();
        Shader sh = Shader.Find("Sprites/Default");
        if (sh == null) sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        puffMat = new Material(sh) { name = "GasJet", mainTexture = tex };
        return puffMat;
    }
}
