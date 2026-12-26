using UnityEngine;

/// <summary>
/// The world's real materials: photo-scanned surfaces from Poly Haven (CC0), packed into two texture
/// arrays (colour; normal + roughness) in Resources/Surfaces and used by the TitanGame/Realistic shader.
/// Also decides which material a surface of a given palette colour is made of (stone, plaster, timber...).
/// </summary>
public static class SurfaceLibrary
{
    public const int Plaster = 0, Stone = 1, Wood = 2, RoofTile = 3, Mud = 4, Grass = 5, Cobbles = 6, Metal = 7, Rock = 8, ForestFloor = 9, Sand = 10, Plain = 11;
    // Metres per texture repeat, per layer (real-world scale of each scan).
    static readonly float[] Tiling = { 2.5f, 2.2f, 2.0f, 2.0f, 3.0f, 2.5f, 2.5f, 1.5f, 4.0f, 3.0f, 4.0f, 2.0f };
    public static bool Ready { get; private set; }
    static Shader shader;

    public static Shader Shader
    {
        get
        {
            if (shader == null) shader = Shader.Find("TitanGame/Realistic");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
            return shader;
        }
    }

    /// <summary>Loads the arrays and sets them as global shader inputs. Safe to call more than once.</summary>
    // Held here so a scene load (which unloads assets nothing references) can't throw the arrays away:
    // shader globals don't count as a reference.
    static Texture2DArray albArray, nrmArray;

    public static void Init()
    {
        if (Ready && albArray != null && nrmArray != null)
        {
            Shader.SetGlobalTexture("_TG_SurfAlbedo", albArray);
            Shader.SetGlobalTexture("_TG_SurfNormal", nrmArray);
            Shader.SetGlobalFloat("_TG_SurfacesReady", 1f);
            return;
        }
        var alb = albArray = Resources.Load<Texture2DArray>("Surfaces/SurfaceAlbedoArray");
        var nrm = nrmArray = Resources.Load<Texture2DArray>("Surfaces/SurfaceNormalArray");
        var meansTxt = Resources.Load<TextAsset>("Surfaces/SurfaceMeans");
        if (alb == null || nrm == null) { Debug.LogWarning("[Surfaces] texture arrays missing: plain colours only"); Shader.SetGlobalFloat("_TG_SurfacesReady", 0f); return; }
        Shader.SetGlobalTexture("_TG_SurfAlbedo", alb);
        Shader.SetGlobalTexture("_TG_SurfNormal", nrm);
        var means = new Vector4[12];
        for (int i = 0; i < 12; i++) means[i] = new Vector4(0.5f, 0.5f, 0.5f, 1f);
        if (meansTxt != null)
        {
            var lines = meansTxt.text.Split('\n');
            for (int i = 0; i < lines.Length && i < 12; i++)
            {
                var p = lines[i].Trim().Split(' ');
                if (p.Length >= 3 && float.TryParse(p[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float r)
                    && float.TryParse(p[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float g)
                    && float.TryParse(p[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float b))
                    means[i] = new Vector4(Mathf.GammaToLinearSpace(r), Mathf.GammaToLinearSpace(g), Mathf.GammaToLinearSpace(b), 1f);
            }
        }
        Shader.SetGlobalVectorArray("_TG_SurfMean", means);
        Shader.SetGlobalFloatArray("_TG_SurfTiling", Tiling);
        Shader.SetGlobalFloat("_TG_PhotoBlend", 0.3f);
        Shader.SetGlobalFloat("_TG_SurfacesReady", 1f);
        Ready = true;
        Debug.Log($"[Surfaces] loaded {alb.depth} photo materials ({alb.width}px)");
    }

    static readonly System.Collections.Generic.Dictionary<Color, int> assigned = new System.Collections.Generic.Dictionary<Color, int>();
    /// <summary>Say outright what a palette colour is made of (overrides the guess from its hue).</summary>
    public static void Assign(int layer, params Color[] colours) { foreach (var c in colours) assigned[c] = layer; }

    /// <summary>What a surface of this palette colour is made of.</summary>
    public static int Classify(Color c)
    {
        if (assigned.TryGetValue(c, out int known)) return known;
        if (c.a < 0.5f) return Plain;   // windows
        Color.RGBToHSV(c, out float h, out float s, out float v);
        h *= 360f;
        // Greens: grass and foliage.
        if (h > 70f && h < 170f && s > 0.2f) return Grass;
        // Reds / terracotta oranges, fairly saturated: roof tiles.
        if ((h < 28f || h > 345f) && s > 0.4f && v > 0.35f && v < 0.75f) return RoofTile;
        // Dark browns: timber.
        if (h >= 15f && h < 45f && s > 0.3f && v < 0.5f) return Wood;
        // Bright, low saturation: plaster render.
        if (v > 0.73f && s < 0.25f) return Plaster;
        // Mid-dark earthy browns: mud / road dirt.
        if (h >= 20f && h < 45f && s > 0.3f && v >= 0.38f && v < 0.6f) return Mud;
        // Light warm sandy tones.
        if (h >= 30f && h < 55f && s > 0.35f && v >= 0.6f) return Sand;
        // Pale earthy beiges (squares, paving): cobbles.
        if (h >= 20f && h < 60f && s < 0.35f && v > 0.45f && v < 0.75f) return Cobbles;
        // Greys: stone.
        if (s < 0.25f) return v < 0.55f ? Rock : Stone;
        return Plain;
    }

    /// <summary>A world material of this colour and kind.</summary>
    public static Material Make(Color c, int layer = -1)
    {
        Init();
        var m = new Material(Shader) { name = "Real_" + ColorUtility.ToHtmlStringRGB(c) };
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        if (m.HasProperty("_SurfaceId")) m.SetFloat("_SurfaceId", layer >= 0 ? layer : Classify(c));
        return m;
    }
}
