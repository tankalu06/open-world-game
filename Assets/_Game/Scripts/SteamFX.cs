using UnityEngine;

/// <summary>
/// Quick steam bursts for cuts and titan deaths. Call SteamFX.Burst(position, size) from anywhere.
/// Each burst is a small particle system that deletes itself when finished.
/// Placeholder look for M2; M3 makes it pretty.
/// </summary>
public static class SteamFX
{
    static Material material, smokeMaterial;

    public static void Burst(Vector3 position, float size, int count = 40) => Burst(position, size, count, Color.white);

    /// <summary>A burst in any colour: dark smoke, embers, dust.</summary>
    public static void Burst(Vector3 position, float size, int count, Color tint)
    {
        var go = new GameObject("SteamBurst");
        go.transform.position = position;

        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.loop = false;
        main.duration = 0.5f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.2f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1f * size, 4f * size);
        main.startSize = new ParticleSystem.MinMaxCurve(0.8f * size, 1.8f * size);
        main.startColor = new Color(tint.r, tint.g, tint.b, 0.75f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = -0.05f; // steam drifts upwards
        main.maxParticles = 300;
        main.stopAction = ParticleSystemStopAction.Destroy;

        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.3f * size;

        var sizeOverLife = ps.sizeOverLifetime;
        sizeOverLife.enabled = true;
        sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 2.2f));

        var colourOverLife = ps.colorOverLifetime;
        colourOverLife.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0.8f, 0f), new GradientAlphaKey(0f, 1f) });
        colourOverLife.color = gradient;

        bool dark = tint.r + tint.g + tint.b < 1.5f;
        go.GetComponent<ParticleSystemRenderer>().sharedMaterial = dark ? GetSmokeMaterial() : GetMaterial();
        ps.Play();
    }

    /// <summary>A looping trail of smoke that pours off a moving part (a Primal Titan made of smoke, say).</summary>
    public static ParticleSystem CreateTrail(Transform parent, float size, Color tint, float rate)
    {
        var go = new GameObject("SmokeTrail");
        go.transform.SetParent(parent, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1f, 1.8f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f * size, 1f * size);
        main.startSize = new ParticleSystem.MinMaxCurve(1f * size, 2.2f * size);
        main.startColor = new Color(tint.r, tint.g, tint.b, 0.9f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = -0.03f;
        main.maxParticles = 60;
        main.scalingMode = ParticleSystemScalingMode.Shape;   // a scaled parent bone doesn't squash the smoke
        main.prewarm = true;                                  // already billowing the moment it appears
        var emission = ps.emission;
        emission.rateOverTime = rate;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.5f * size;
        var sizeOverLife = ps.sizeOverLifetime;
        sizeOverLife.enabled = true;
        sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.7f, 1f, 2f));
        var colourOverLife = ps.colorOverLifetime;
        colourOverLife.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0.6f, 0.5f), new GradientAlphaKey(0f, 1f) });
        colourOverLife.color = gradient;
        go.GetComponent<ParticleSystemRenderer>().sharedMaterial = GetSmokeMaterial();
        ps.Play();
        return ps;
    }

    /// <summary>Thick, lumpy smoke: a dense core with a ragged edge, so dark smoke reads as smoke, not haze.</summary>
    static Material GetSmokeMaterial()
    {
        if (smokeMaterial != null) return smokeMaterial;
        const int size = 64;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float lump = Mathf.PerlinNoise(x * 0.12f, y * 0.12f) * 0.35f;
                float a = Mathf.Clamp01((1f - r - lump * r) * 1.8f);
                float shade = 0.75f + 0.25f * Mathf.PerlinNoise(x * 0.2f + 7f, y * 0.2f + 3f);
                tex.SetPixel(x, y, new Color(shade, shade, shade, Mathf.Pow(a, 0.8f)));
            }
        tex.Apply();
        Shader shader = Shader.Find("Sprites/Default");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        smokeMaterial = new Material(shader) { name = "Smoke", mainTexture = tex };
        return smokeMaterial;
    }

    /// <summary>A soft round particle material (a copy, so callers can tint it): smoke = lumpy cloud, else a soft dot.</summary>
    public static Material SoftMaterial(bool smoke) => new Material(smoke ? GetSmokeMaterial() : GetMaterial());

    static Material GetMaterial()
    {
        if (material != null) return material;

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
        material = new Material(shader) { name = "Steam", mainTexture = tex };
        return material;
    }
}
