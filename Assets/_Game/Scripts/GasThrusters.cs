using UnityEngine;

/// <summary>
/// Gas boost. Put it on the Player.
///  - HOLD Space in the air: continuous thrust in your WASD direction (or where you're looking if no keys held).
///  - TAP Space in the air: a quick burst dash.
///  - Boosting near the BOTTOM of a swing pushes along the swing and gets a multiplier,
///    the same way pumping at the bottom of a playground swing adds the most speed.
/// </summary>
[DefaultExecutionOrder(60)] // after PlayerController (movement) and GrappleHook (ropes)
public class GasThrusters : MonoBehaviour
{
    [Header("Boost (hold Space in the air)")]
    [Tooltip("Thrust acceleration in m/s²")]
    public float thrustAcceleration = 26f;
    public float gasPerSecond = 14f;
    [Tooltip("Adds a little upward push so boosting forwards doesn't sink you")]
    public float liftBias = 0.25f;
    [Tooltip("How much of the boost can point upwards (0 = only flat, 1 = straight up like a jetpack)")]
    [Range(0f, 1f)] public float maxUpwardBoost = 0.2f;
    [Tooltip("Seconds after leaving the ground before boosting starts (so a jump stays a jump)")]
    public float boostDelay = 0.15f;

    [Header("Burst (tap Space in the air)")]
    public float burstSpeed = 8f;
    public float burstGasCost = 8f;
    public float burstCooldown = 0.35f;

    [Header("Swing pumping")]
    [Tooltip("Thrust multiplier when boosting right under your anchor")]
    public float bottomOfArcMultiplier = 1.8f;

    [Header("Limits")]
    public float maxSpeed = 80f;
    [Tooltip("Fastest you can travel UPWARDS (m/s). Stops swings and boosts from launching you into the sky.")]
    public float maxUpwardSpeed = 16f;

    [Header("References (auto-filled if left empty)")]
    public PlayerController player;
    public InputReader input;
    public GasTank gas;
    public Camera viewCamera;

    public bool IsBoosting { get; private set; }
    /// <summary>Fires on a tapped gas burst.</summary>
    public event System.Action Burst;

    GrappleHook[] hooks;
    ParticleSystem puffs;
    float airTime;
    float burstTimer;
    bool burstRequested;

    void Awake()
    {
        if (player == null) player = GetComponent<PlayerController>();
        if (input == null) input = FindFirstObjectByType<InputReader>();
        if (gas == null) gas = GetComponent<GasTank>();
        if (viewCamera == null) viewCamera = Camera.main;
        hooks = GetComponentsInChildren<GrappleHook>();
        BuildPuffs();
    }

    void Update()
    {
        if (input == null) return;
        // Tapping Space in the air (not just after a jump) asks for a burst.
        if (input.JumpPressed && !player.Grounded && airTime > boostDelay) burstRequested = true;

        var emission = puffs.emission;
        emission.rateOverTime = 0f;   // the jets themselves are drawn by GearFX, out of the tank nozzles
    }

    void FixedUpdate()
    {
        if (player == null || input == null || player.Body.isKinematic) return;
        float dt = Time.fixedDeltaTime;
        airTime = player.Grounded ? 0f : airTime + dt;
        burstTimer -= dt;

        Rigidbody rb = player.Body;
        Vector3 v = rb.linearVelocity;
        Vector3 dir = BoostDirection();

        // ---- Burst dash ----
        if (burstRequested)
        {
            burstRequested = false;
            if (burstTimer <= 0f && HasGas(burstGasCost))
            {
                UseGas(burstGasCost);
                v += dir * burstSpeed;
                burstTimer = burstCooldown;
                Burst?.Invoke();
            }
        }

        // ---- Continuous boost ----
        IsBoosting = input.JumpHeld && !player.Grounded && airTime > boostDelay && !GasEmpty();
        if (IsBoosting)
        {
            float multiplier = 1f;
            GrappleHook hook = FirstAttachedHook();
            if (hook != null)
            {
                Vector3 toAnchor = (hook.AnchorPoint - rb.position).normalized;
                // 1 when the anchor is straight above you (bottom of the arc), 0 when it's level or below.
                float bottomness = Mathf.Clamp01((Vector3.Dot(toAnchor, Vector3.up) - 0.5f) / 0.5f);
                // Push along the swing (perpendicular to the rope) rather than into the rope.
                Vector3 tangent = Vector3.ProjectOnPlane(v, toAnchor);
                if (tangent.sqrMagnitude > 1f) dir = Vector3.Lerp(dir, tangent.normalized, 0.6f).normalized;
                multiplier = Mathf.Lerp(1f, bottomOfArcMultiplier, bottomness);
            }

            v += dir * (thrustAcceleration * multiplier * dt);
            UseGas(gasPerSecond * dt);
        }

        if (v.magnitude > maxSpeed) v = v.normalized * maxSpeed;
        if (v.y > maxUpwardSpeed) v.y = maxUpwardSpeed;
        rb.linearVelocity = v;
    }

    Vector3 BoostDirection()
    {
        Vector3 wish = player.WishDirection;
        Vector3 d = wish.sqrMagnitude > 0.01f
            ? (wish.normalized + Vector3.up * liftBias).normalized
            : (viewCamera != null ? viewCamera.transform.forward : Vector3.forward);

        // Gas is for speed, not flying: limit how much of it can push you upwards.
        if (d.y > maxUpwardBoost)
        {
            Vector3 flat = new Vector3(d.x, 0f, d.z);
            if (flat.sqrMagnitude < 0.0001f) flat = player.transform.forward;
            flat = flat.normalized * Mathf.Sqrt(1f - maxUpwardBoost * maxUpwardBoost);
            d = flat + Vector3.up * maxUpwardBoost;
        }
        return d.normalized;
    }

    GrappleHook FirstAttachedHook()
    {
        foreach (GrappleHook h in hooks) if (h != null && h.IsAttached) return h;
        return null;
    }

    // If there's no GasTank on the player, gas is treated as unlimited.
    bool HasGas(float amount) => gas == null || gas.Has(amount);
    bool GasEmpty() => gas != null && gas.IsEmpty;
    void UseGas(float amount) { if (gas != null) gas.TryUse(amount); }

    void BuildPuffs()
    {
        var go = new GameObject("GasPuffs");
        go.transform.SetParent(transform, false);
        go.transform.localPosition = new Vector3(0f, 0.95f, 0f);

        puffs = go.AddComponent<ParticleSystem>();
        puffs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = puffs.main;
        main.loop = true;
        main.startLifetime = 0.6f;
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 2f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.3f, 0.6f);
        { Color tc = Profile.EquippedColour(Profile.Slot.Trail); main.startColor = new Color(tc.r, tc.g, tc.b, 0.6f); }
        main.simulationSpace = ParticleSystemSimulationSpace.World; // puffs stay behind as you fly off
        main.maxParticles = 300;

        var emission = puffs.emission;
        emission.rateOverTime = 0f;

        var shape = puffs.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.2f;

        var sizeOverLife = puffs.sizeOverLifetime;
        sizeOverLife.enabled = true;
        sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 2f));

        var colourOverLife = puffs.colorOverLifetime;
        colourOverLife.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0.7f, 0f), new GradientAlphaKey(0f, 1f) });
        colourOverLife.color = gradient;

        go.GetComponent<ParticleSystemRenderer>().sharedMaterial = MakePuffMaterial();
        puffs.Play();
    }

    static Material MakePuffMaterial()
    {
        // Soft round white texture made in code
        const int size = 64;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f;
                float dy = (y + 0.5f) / size * 2f - 1f;
                float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
            }
        }
        tex.Apply();

        Shader shader = Shader.Find("Sprites/Default");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        var mat = new Material(shader) { name = "GasPuff", mainTexture = tex };
        return mat;
    }
}
