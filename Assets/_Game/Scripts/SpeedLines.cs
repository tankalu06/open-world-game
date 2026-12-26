using UnityEngine;

/// <summary>
/// Anime-style speed lines around the edge of the screen that fade in as you go faster.
/// Placeholder for M1 (drawn as a flickering screen overlay); M3 replaces it with a proper effect.
/// Put it on the Main Camera.
/// </summary>
public class SpeedLines : MonoBehaviour
{
    public PlayerController player;
    [Tooltip("Speed (m/s) where lines start to appear")]
    public float startSpeed = 22f;
    [Tooltip("Speed (m/s) where lines are fully visible")]
    public float fullSpeed = 50f;
    [Range(0f, 1f)] public float maxOpacity = 0.55f;
    [Tooltip("How often the line pattern changes (seconds)")]
    public float flickerInterval = 0.05f;

    Texture2D[] frames;
    int frame;
    float flickerTimer;
    float opacity;

    void Start()
    {
        if (player == null) player = FindFirstObjectByType<PlayerController>();
        frames = new Texture2D[3];
        for (int i = 0; i < frames.Length; i++) frames[i] = MakeLinesTexture(i * 97 + 13);
    }

    void Update()
    {
        if (player == null) return;
        float target = Mathf.InverseLerp(startSpeed, fullSpeed, player.Speed) * maxOpacity;
        opacity = Mathf.Lerp(opacity, target, 1f - Mathf.Exp(-6f * Time.deltaTime));

        flickerTimer -= Time.deltaTime;
        if (flickerTimer <= 0f)
        {
            flickerTimer = flickerInterval;
            frame = (frame + 1) % frames.Length;
        }
    }

    void OnGUI()
    {
        if (opacity < 0.01f || frames == null) return;
        Color old = GUI.color;
        GUI.color = new Color(1f, 1f, 1f, opacity);
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), frames[frame], ScaleMode.StretchToFill);
        GUI.color = old;
    }

    /// <summary>Thin white streaks pointing at the screen centre, only near the edges.</summary>
    static Texture2D MakeLinesTexture(int seed)
    {
        const int size = 512;
        const int buckets = 360;
        var random = new System.Random(seed);
        var hasLine = new bool[buckets];
        var innerRadius = new float[buckets];
        for (int b = 0; b < buckets; b++)
        {
            hasLine[b] = random.NextDouble() < 0.3;
            innerRadius[b] = 0.55f + (float)random.NextDouble() * 0.3f;
        }

        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f;
                float dy = (y + 0.5f) / size * 2f - 1f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float angle = Mathf.Atan2(dy, dx) + Mathf.PI;            // 0..2π
                int b = Mathf.Min(buckets - 1, (int)(angle / (2f * Mathf.PI) * buckets));
                byte a = 0;
                if (hasLine[b] && r > innerRadius[b])
                {
                    float fade = Mathf.Clamp01((r - innerRadius[b]) / 0.25f);
                    a = (byte)(fade * 200f);
                }
                pixels[y * size + x] = new Color32(255, 255, 255, a);
            }
        }
        tex.SetPixels32(pixels);
        tex.Apply();
        return tex;
    }
}
