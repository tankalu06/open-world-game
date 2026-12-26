using UnityEngine;

/// <summary>
/// First day/night pass (brief: "a moving sun and moon, golden-hour and night lighting, lit windows").
/// Moves the sun across the sky, changes light colour, ambient and fog, swaps to cool moonlight at
/// night, lights the windows of the Outer Ward, and tells titans how dark it is: they slow down and
/// grow sluggish at night (TitanAI reads DayNightCycle.Night).
/// Added automatically by GameBootstrap. Press N in Play mode to skip forward a few hours.
/// </summary>
public class DayNightCycle : MonoBehaviour
{
    [Tooltip("Hour of the day when Play starts (0-24). 16.5 = golden late afternoon.")]
    [Range(0f, 24f)] public float startHour = 14.5f;
    [Tooltip("Real minutes for a full 24-hour day")]
    public float dayLengthMinutes = 48f;
    public bool cycle = true;

    [Header("Look")]
    public Gradient sunColour;
    public AnimationCurve sunIntensity;
    public Color moonColour = new Color(0.55f, 0.65f, 0.9f);
    public float moonIntensity = 0.35f;
    public Color daySky = new Color(0.55f, 0.65f, 0.8f);
    public Color nightSky = new Color(0.06f, 0.08f, 0.15f);
    public Color dayFog = new Color(0.75f, 0.78f, 0.8f);
    public Color duskFog = new Color(0.85f, 0.6f, 0.45f);
    public Color nightFog = new Color(0.08f, 0.1f, 0.16f);

    /// <summary>0 in full daylight, 1 at full night.</summary>
    public static float Night { get; private set; }
    public static float Hour { get; private set; }

    Light sun;
    [Tooltip("Turns the photographed sky so the sun in the photo sits where the scene's sun is (degrees)")]
    public float skySunOffset = 90f;
    float hour;

    void Reset() => SetDefaults();

    void Awake()
    {
        if (sunColour == null || sunColour.colorKeys.Length < 2 || sunIntensity == null || sunIntensity.length < 2) SetDefaults();
        sun = RenderSettings.sun;
        if (sun == null)
            foreach (Light l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Directional) { sun = l; break; }
        hour = startHour;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
    }

    /// <summary>Jump to a time of day (missions use this, e.g. Night Hunt starts at 22:00).</summary>
    public void SetHour(float h) { hour = Mathf.Repeat(h, 24f); Hour = hour; Apply(); }

    void SetDefaults()
    {
        sunColour = new Gradient();
        sunColour.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(1f, 0.45f, 0.25f), 0.0f),   // sunrise / sunset (low sun)
                new GradientColorKey(new Color(1f, 0.78f, 0.55f), 0.25f),  // golden hour
                new GradientColorKey(new Color(1f, 0.97f, 0.9f), 1.0f),    // midday
            },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
        sunIntensity = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.08f, 0.8f), new Keyframe(0.4f, 1.35f), new Keyframe(1f, 1.5f));
    }

    void Update()
    {
        if (cycle) hour += 24f * Time.deltaTime / Mathf.Max(0.1f, dayLengthMinutes * 60f);
        if (UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.nKey.wasPressedThisFrame) hour += 3f;
        hour = Mathf.Repeat(hour, 24f);
        Hour = hour;
        Apply();
    }

    void Apply()
    {
        // Sun angle: rises at 6, sets at 18. Elevation follows a sine.
        float dayT = (hour - 6f) / 12f;                       // 0 at sunrise, 1 at sunset
        float elevation = Mathf.Sin(dayT * Mathf.PI);          // -ve at night
        float sunHeight01 = Mathf.Clamp01(elevation);
        Night = Mathf.Clamp01(1f - Mathf.InverseLerp(-0.12f, 0.15f, elevation));

        if (sun != null)
        {
            if (Night < 0.5f)
            {
                float az = Mathf.Lerp(-80f, 80f, Mathf.Clamp01(dayT));
                sun.transform.rotation = Quaternion.Euler(Mathf.Max(4f, sunHeight01 * 65f), az + 30f, 0f);
                sun.color = sunColour.Evaluate(sunHeight01);
                sun.intensity = sunIntensity.Evaluate(sunHeight01) * (1f - Night * 2f);
            }
            else
            {
                // Moonlight: a cool, dim light from high up.
                float moonT = Mathf.Repeat(hour - 18f, 24f) / 12f;
                sun.transform.rotation = Quaternion.Euler(Mathf.Lerp(20f, 55f, Mathf.Sin(moonT * Mathf.PI)), Mathf.Lerp(-70f, 70f, moonT) + 200f, 0f);
                sun.color = moonColour;
                sun.intensity = moonIntensity * (Night - 0.5f) * 2f;
            }
        }

        bool dusk = elevation > -0.1f && elevation < 0.3f;
        float duskK = dusk ? 1f - Mathf.Abs(elevation - 0.1f) / 0.2f : 0f;
        Color sky = Color.Lerp(daySky, nightSky, Night);
        RenderSettings.ambientSkyColor = Color.Lerp(sky, new Color(0.9f, 0.6f, 0.45f), duskK * 0.4f);
        RenderSettings.ambientEquatorColor = Color.Lerp(sky * 0.8f, nightSky * 0.7f, Night);
        RenderSettings.ambientGroundColor = Color.Lerp(new Color(0.35f, 0.3f, 0.25f), new Color(0.04f, 0.04f, 0.06f), Night);
        RenderSettings.fogColor = Color.Lerp(Color.Lerp(dayFog, duskFog, Mathf.Clamp01(duskK)), nightFog, Night);
        RenderSettings.fogDensity = Mathf.Lerp(0.0009f, 0.0022f, Night);

        // The photographed sky: darkens at night, warms at dusk, and turns with the sun so its light matches.
        var skyMat = GraphicsStyle.SkyMaterial;
        if (skyMat != null && RenderSettings.skybox == skyMat)
        {
            skyMat.SetFloat("_Exposure", Mathf.Lerp(1.05f, 0.035f, Night));
            skyMat.SetColor("_Tint", Color.Lerp(new Color(0.5f, 0.5f, 0.5f), new Color(0.62f, 0.45f, 0.36f), duskK * 0.8f));
            if (sun != null) skyMat.SetFloat("_Rotation", Mathf.Repeat(-sun.transform.eulerAngles.y + skySunOffset, 360f));
            RenderSettings.fogDensity = Mathf.Lerp(0.0014f, 0.0024f, Night);   // a little haze for distance, like real air
        }

        // Lit windows at night.
        OuterWard.SetWindowGlow(Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 0.9f, Night)));
    }

    void OnGUI()
    {
        int h = (int)hour, m = (int)((hour - h) * 60f);
        var style = new GUIStyle(GUI.skin.label) { fontSize = 14, alignment = TextAnchor.UpperRight };
        GUI.Label(new Rect(Screen.width - 300f, 86f, 280f, 20f), $"{h:00}:{m:00}  {(Night > 0.5f ? "NIGHT: titans sluggish" : "")}", style);
    }
}
