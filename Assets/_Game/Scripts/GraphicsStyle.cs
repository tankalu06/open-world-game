using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Switches the whole game between two drawing styles (both use the TitanGame/Toon shader):
///  Bold Cel     - clean thick ink lines, strong contrast, hard shadows, bright highlights.
///  Gritty Hatch - rough uneven lines, cross-hatched shadows, muted war-torn palette.
/// Press V in Play mode to flip. The choice is remembered. Added by GameBootstrap.
/// </summary>
public class GraphicsStyle : MonoBehaviour
{
    public enum Style { BoldCel, GrittyHatch, Realistic }

    const string Key = "TitanGame.GraphicsStyle3";
    public Style style = Style.Realistic;
    static Material skyMat;
    float labelTimer;

    public static Style Current { get; private set; }

    void Start()
    {
        style = (Style)PlayerPrefs.GetInt(Key, (int)Style.Realistic);
        SurfaceLibrary.Init();
        Apply();
    }

    void OnValidate() { if (Application.isPlaying) Apply(); }

    void Update()
    {
        labelTimer -= Time.unscaledDeltaTime;
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb != null && kb.vKey.wasPressedThisFrame)
        {
            style = style == Style.Realistic ? Style.BoldCel : style == Style.BoldCel ? Style.GrittyHatch : Style.Realistic;
            PlayerPrefs.SetInt(Key, (int)style);
            PlayerPrefs.Save();
            Apply();
            labelTimer = 2.5f;
        }
    }

    void OnDisable()
    {
        // Leave the editor looking normal.
        Set(0f, 0f, 0f, 0f, 0f, 0f);
    }

    public void Apply()
    {
        Current = style;
        if (style == Style.Realistic) Set(highlight: 0f, hatch: 0f, outline: 0f, jitter: 0f, contrast: 0f, desaturate: 0f);
        else if (style == Style.BoldCel) Set(highlight: 1f, hatch: 0f, outline: 0.6f, jitter: 0f, contrast: 0.6f, desaturate: 0f);
        else Set(highlight: 0.15f, hatch: 1f, outline: 0.35f, jitter: 1f, contrast: 0.85f, desaturate: 1f);
        if (Application.isPlaying) ApplyPostProcessing();
    }

    VolumeProfile runtimeProfile;

    /// <summary>
    /// Colour grading to match: Bold Cel is punchy and bright with a soft bloom; Gritty Hatch is
    /// darker, desaturated and grainy. Works on a runtime copy, so the project's profile is untouched.
    /// </summary>
    void ApplyPostProcessing()
    {
        Camera cam = Camera.main;
        if (cam != null && cam.TryGetComponent(out UniversalAdditionalCameraData data))
        {
            data.renderPostProcessing = !GameBootstrap.PostOff;
            // crisp edges on PC: MSAA (asset) plus SMAA on top for the thin things MSAA misses (wires, ropes, far rooftops)
            if (!Application.isMobilePlatform) { data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing; data.antialiasingQuality = AntialiasingQuality.High; }
        }   // off only if it failed on this device (the safety net)

        if (runtimeProfile == null)
        {
            Volume volume = null;
            foreach (Volume v in FindObjectsByType<Volume>(FindObjectsSortMode.None)) if (v.isGlobal) { volume = v; break; }
            if (volume == null)
            {
                volume = new GameObject("StyleVolume").AddComponent<Volume>();
                volume.isGlobal = true;
            }
            runtimeProfile = volume.profile; // .profile makes a per-scene copy of the shared profile
            if (runtimeProfile == null) { runtimeProfile = ScriptableObject.CreateInstance<VolumeProfile>(); volume.profile = runtimeProfile; }
        }

        if (style == Style.Realistic) { ApplyRealistic(); return; }
        bool bold = style == Style.BoldCel;
        var bloom = Get<Bloom>();
        bloom.threshold.Override(bold ? 0.95f : 1.1f);
        bloom.intensity.Override(bold ? 0.7f : 0.35f);
        bloom.scatter.Override(0.6f);

        var tone = Get<Tonemapping>();
        tone.mode.Override(bold ? TonemappingMode.Neutral : TonemappingMode.ACES);

        var colour = Get<ColorAdjustments>();
        colour.saturation.Override(bold ? 18f : -28f);
        colour.contrast.Override(bold ? 14f : 22f);
        colour.postExposure.Override(bold ? 0.1f : -0.25f);
        colour.colorFilter.Override(bold ? Color.white : new Color(1f, 0.95f, 0.86f));

        var vignette = Get<Vignette>();
        vignette.intensity.Override(bold ? 0.22f : 0.42f);
        vignette.smoothness.Override(0.45f);

        var grain = Get<FilmGrain>();
        grain.active = !bold;
        grain.intensity.Override(0.35f);
        grain.type.Override(FilmGrainLookup.Medium3);
    }

    /// <summary>
    /// Film-like grading for the realistic look: ACES tone mapping, gentle bloom on bright sky and metal,
    /// natural colour, light vignette. The sky is a real photographed sky (HDRI) that also lights the scene.
    /// </summary>
    void ApplyRealistic()
    {
        var bloom = Get<Bloom>();
        bloom.threshold.Override(1.05f);
        bloom.intensity.Override(0.3f);
        bloom.scatter.Override(0.72f);
        var tone = Get<Tonemapping>();
        tone.mode.Override(TonemappingMode.ACES);
        var colour = Get<ColorAdjustments>();
        colour.saturation.Override(4f);
        colour.contrast.Override(8f);
        colour.postExposure.Override(0.35f);
        colour.colorFilter.Override(Color.white);
        var wb = Get<WhiteBalance>();
        wb.temperature.Override(4f);
        var vignette = Get<Vignette>();
        vignette.intensity.Override(0.16f);
        vignette.smoothness.Override(0.5f);
        var grain = Get<FilmGrain>();
        grain.active = false;

        if (skyMat == null)
        {
            var hdr = Resources.Load<Texture>("Sky/TG_sky_kloofendal_2k");
            var sh = Shader.Find("Skybox/Panoramic");
            if (hdr != null && sh != null)
            {
                skyMat = new Material(sh) { name = "PhotoSky" };
                skyMat.SetTexture("_MainTex", hdr);
                skyMat.SetFloat("_Mapping", 1f);       // latitude-longitude
                skyMat.SetFloat("_ImageType", 0f);     // 360 degrees
                skyMat.SetFloat("_Exposure", 1f);
            }
        }
        if (skyMat != null)
        {
            RenderSettings.skybox = skyMat;
            Camera cam = Camera.main;
            if (cam != null) cam.clearFlags = CameraClearFlags.Skybox;
        }
    }

    /// <summary>The photographed sky material (DayNightCycle dims it at night and turns it with the sun).</summary>
    public static Material SkyMaterial => skyMat;

    T Get<T>() where T : VolumeComponent
    {
        if (!runtimeProfile.TryGet(out T c)) c = runtimeProfile.Add<T>(true);
        c.active = true;
        return c;
    }

    static void Set(float highlight, float hatch, float outline, float jitter, float contrast, float desaturate)
    {
        Shader.SetGlobalFloat("_TG_HighlightBoost", highlight);
        Shader.SetGlobalFloat("_TG_Hatch", hatch);
        Shader.SetGlobalFloat("_TG_OutlineScale", outline);
        Shader.SetGlobalFloat("_TG_OutlineJitter", jitter);
        Shader.SetGlobalFloat("_TG_Contrast", contrast);
        Shader.SetGlobalFloat("_TG_Desaturate", desaturate);
    }

    void OnGUI()
    {
        if (labelTimer <= 0f) return;
        var s = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp01(labelTimer));
        GUI.Label(new Rect(0, Screen.height * 0.12f, Screen.width, 30f), style == Style.BoldCel ? "STYLE: BOLD CEL" : "STYLE: GRITTY HATCH", s);
        GUI.color = Color.white;
    }
}
