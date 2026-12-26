using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// All game sounds, synthesised in code when the game starts (no audio files needed).
/// Call SoundFX.Play(SoundFX.Clip.Whoosh, position, volume). Real recorded sounds can replace these later.
/// </summary>
public static class SoundFX
{
    public enum Clip { Whoosh, Slice, NapeKill, Clank, HookFire, Thud, BigImpact, Hiss, Steam, Growl, Roar, Hurt, Grip, Crunch, Chime, Death, Wind, Bell, Hum, Giggle, Drone, Heartbeat, Breath }

    const int Rate = 44100;
    static Dictionary<Clip, AudioClip> clips;
    static readonly List<AudioSource> pool = new List<AudioSource>();
    static GameObject root;
    static System.Random rng = new System.Random(1234);

    public static void Play(Clip clip, Vector3 position, float volume = 1f, float pitch = 1f, bool spatial = true)
    {
        Ensure();
        if ((clip == Clip.Roar || clip == Clip.Growl || clip == Clip.Breath) && TitanAt != null)
        {
            TitanBody t = TitanAt(position);
            if (t != null)
            {
                if (clip == Clip.Breath) TitanVoices.Breath(t, Random.value < 0.5f, volume);
                else TitanVoices.Say(t, clip == Clip.Roar ? "scream" : "moan", Mathf.Max(volume, 0.85f));
                return;
            }
        }
        AudioSource src = GetSource();
        src.transform.position = position;
        src.clip = clips[clip];
        src.volume = Mathf.Clamp01(volume);
        src.pitch = pitch * Random.Range(0.94f, 1.06f);
        src.spatialBlend = spatial ? 1f : 0f;
        src.minDistance = 4f;
        src.maxDistance = 220f;
        src.rolloffMode = AudioRolloffMode.Logarithmic;
        src.Play();
    }

    static readonly Dictionary<string, AudioClip> files = new Dictionary<string, AudioClip>();
    /// <summary>Plays a recorded sound from Resources/Audio/Titans. minDistance: how far it stays at full loudness (big things are loud).</summary>
    public static void PlayFile(string name, Vector3 position, float volume = 1f, float pitch = 1f, float minDistance = 8f)
    {
        Ensure();
        if (!files.TryGetValue(name, out AudioClip c)) { c = Resources.Load<AudioClip>("Audio/Titans/" + name); if (c == null) c = Resources.Load<AudioClip>("Audio/World/" + name); files[name] = c; }
        if (c == null) return;
        AudioSource src = GetSource();
        src.transform.position = position;
        src.clip = c;
        src.volume = Mathf.Clamp01(volume);
        src.pitch = pitch * Random.Range(0.97f, 1.03f);
        src.spatialBlend = 1f;
        src.minDistance = minDistance;
        src.maxDistance = 420f;
        src.rolloffMode = AudioRolloffMode.Logarithmic;
        src.Play();
        LastFile = name;
    }
    public static string LastFile { get; private set; } = "";

    /// <summary>Set by GameFeel: the titan whose head is near a point, so roars and growls come out in that titan's own voice.</summary>
    public static System.Func<Vector3, TitanBody> TitanAt;

    /// <summary>A looping source for continuous sounds (gas hiss). Caller controls volume.</summary>
    public static AudioSource CreateLoop(Clip clip, Transform parent)
    {
        Ensure();
        var go = new GameObject("Loop_" + clip);
        go.transform.SetParent(parent, false);
        var src = go.AddComponent<AudioSource>();
        src.clip = clips[clip];
        src.loop = true;
        src.volume = 0f;
        src.spatialBlend = 0f;
        src.Play();
        return src;
    }

    static AudioSource GetSource()
    {
        foreach (AudioSource s in pool) if (s != null && !s.isPlaying) return s;
        var go = new GameObject("SFX");
        go.transform.SetParent(root.transform, false);
        var src = go.AddComponent<AudioSource>();
        src.playOnAwake = false;
        src.dopplerLevel = 0f;
        pool.Add(src);
        return src;
    }

    static void Ensure()
    {
        if (root == null)
        {
            root = new GameObject("SoundFX");
            Object.DontDestroyOnLoad(root);
            pool.Clear();
        }
        if (clips != null) return;
        clips = new Dictionary<Clip, AudioClip>
        {
            { Clip.Whoosh, Make("Whoosh", 0.28f, Whoosh) },
            { Clip.Slice, Make("Slice", 0.35f, Slice) },
            { Clip.NapeKill, Make("NapeKill", 0.9f, NapeKill) },
            { Clip.Clank, Make("Clank", 0.4f, Clank) },
            { Clip.HookFire, Make("HookFire", 0.25f, HookFire) },
            { Clip.Thud, Make("Thud", 0.7f, Thud) },
            { Clip.BigImpact, Make("BigImpact", 1.6f, BigImpact) },
            { Clip.Hiss, Make("Hiss", 1f, Hiss) },
            { Clip.Steam, Make("Steam", 1.8f, Steam) },
            { Clip.Growl, Make("Growl", 1.6f, Growl) },
            { Clip.Roar, Make("Roar", 2.4f, Roar) },
            { Clip.Hurt, Make("Hurt", 0.35f, Hurt) },
            { Clip.Grip, Make("Grip", 0.5f, Grip) },
            { Clip.Crunch, Make("Crunch", 0.8f, Crunch) },
            { Clip.Chime, Make("Chime", 0.9f, Chime) },
            { Clip.Death, Make("Death", 2.5f, Death) },
            { Clip.Wind, Make("Wind", 6f, Wind) },
            { Clip.Bell, Make("Bell", 4f, Bell) },
            { Clip.Hum, Make("Hum", 2.6f, Hum) },
            { Clip.Giggle, Make("Giggle", 1.4f, Giggle) },
            { Clip.Drone, Make("Drone", 8f, Drone) },
            { Clip.Heartbeat, Make("Heartbeat", 0.9f, Heartbeat) },
            { Clip.Breath, Make("Breath", 2.2f, Breath) },
        };
    }

    // ------------------------------------------------------------------ synthesis

    delegate float Gen(float t, float dur);

    static AudioClip Make(string name, float seconds, Gen gen)
    {
        int n = Mathf.CeilToInt(seconds * Rate);
        var data = new float[n];
        lp1 = lp2 = hpPrev = hpOut = 0f;
        for (int i = 0; i < n; i++) data[i] = Mathf.Clamp(gen(i / (float)Rate, seconds), -1f, 1f);
        // Tiny fades so nothing clicks.
        int f = Mathf.Min(64, n / 4);
        for (int i = 0; i < f; i++) { float k = i / (float)f; data[i] *= k; data[n - 1 - i] *= k; }
        var clip = AudioClip.Create(name, n, 1, Rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    static float lp1, lp2, hpPrev, hpOut;
    static float Noise() => (float)(rng.NextDouble() * 2.0 - 1.0);
    static float LowPass(ref float state, float x, float cutoff)
    {
        float a = 1f - Mathf.Exp(-2f * Mathf.PI * cutoff / Rate);
        state += a * (x - state);
        return state;
    }
    static float HighPass(float x, float cutoff)
    {
        float rc = 1f / (2f * Mathf.PI * cutoff), a = rc / (rc + 1f / Rate);
        hpOut = a * (hpOut + x - hpPrev);
        hpPrev = x;
        return hpOut;
    }
    static float Env(float t, float attack, float decay) => t < attack ? t / attack : Mathf.Exp(-(t - attack) / decay);
    static float Sine(float t, float f) => Mathf.Sin(2f * Mathf.PI * f * t);

    static float Whoosh(float t, float d)
    {
        float k = t / d;
        float cutoff = Mathf.Lerp(600f, 3500f, Mathf.Sin(k * Mathf.PI));
        float v = LowPass(ref lp1, Noise(), cutoff);
        return HighPass(v, 300f) * Mathf.Sin(k * Mathf.PI) * 1.6f;
    }

    static float Slice(float t, float d)
    {
        float ring = (Sine(t, 2300f) + 0.6f * Sine(t, 3470f)) * Env(t, 0.002f, 0.05f) * 0.35f;
        float wet = LowPass(ref lp1, Noise(), 900f) * Env(t, 0.005f, 0.09f) * 1.4f;
        return ring + wet;
    }

    static float NapeKill(float t, float d)
    {
        float cut = Slice(t, d) * (t < 0.3f ? 1f : 0f);
        float thump = Sine(t, Mathf.Lerp(90f, 40f, t / d)) * Env(t, 0.01f, 0.25f) * 0.8f;
        float steam = HighPass(Noise(), 2000f) * Env(t, 0.15f, 0.5f) * 0.45f;
        return cut + thump + steam;
    }

    static float Clank(float t, float d)
    {
        float[] f = { 820f, 1290f, 1930f, 2710f };
        float v = 0f;
        for (int i = 0; i < f.Length; i++) v += Sine(t, f[i]) * Mathf.Exp(-t / (0.08f + 0.03f * i)) / (i + 1);
        return v * 0.7f + Noise() * Env(t, 0.001f, 0.01f) * 0.3f;
    }

    static float HookFire(float t, float d)
    {
        float zip = HighPass(Noise(), 1500f) * Env(t, 0.005f, 0.08f) * 0.6f;
        float twang = Sine(t, Mathf.Lerp(500f, 260f, t / d)) * Env(t, 0.002f, 0.06f) * 0.4f;
        return zip + twang;
    }

    static float Thud(float t, float d)
    {
        float body = Sine(t, Mathf.Lerp(70f, 32f, t / d)) * Env(t, 0.008f, 0.18f);
        float grit = LowPass(ref lp1, Noise(), 400f) * Env(t, 0.004f, 0.08f) * 1.5f;
        return body + grit;
    }

    static float BigImpact(float t, float d)
    {
        float body = Sine(t, Mathf.Lerp(55f, 25f, t / d)) * Env(t, 0.01f, 0.45f);
        float rumble = LowPass(ref lp1, Noise(), 250f) * Env(t, 0.01f, 0.5f) * 2.2f;
        float debris = HighPass(Noise(), 1200f) * Env(t, 0.05f, 0.3f) * 0.25f;
        return body + rumble + debris;
    }

    static float Hiss(float t, float d) => HighPass(LowPass(ref lp1, Noise(), 7000f), 1800f) * 0.8f;

    static float Steam(float t, float d)
    {
        float k = t / d;
        float v = HighPass(LowPass(ref lp1, Noise(), Mathf.Lerp(8000f, 2500f, k)), 900f);
        return v * Env(t, 0.05f, 0.6f) * 0.9f;
    }

    static float Growl(float t, float d)
    {
        // Low, wet, uneven: two detuned saws with slow wobble, heavily low-passed.
        float f = 62f + 6f * Mathf.Sin(t * 5.3f) + 3f * Mathf.Sin(t * 13.1f);
        float saw = ((t * f) % 1f) * 2f - 1f + (((t * f * 1.013f) % 1f) * 2f - 1f);
        float rough = 0.6f + 0.4f * Mathf.Abs(Mathf.Sin(t * 23f));
        float v = LowPass(ref lp1, saw * rough, 380f);
        v = LowPass(ref lp2, v, 520f);
        return v * Mathf.Sin(Mathf.PI * t / d) * 1.4f;
    }

    static float Roar(float t, float d)
    {
        float f = Mathf.Lerp(85f, 140f, Mathf.Sin(Mathf.PI * t / d)) + 8f * Mathf.Sin(t * 7f);
        float saw = ((t * f) % 1f) * 2f - 1f;
        float breath = LowPass(ref lp2, Noise(), 1400f) * 0.5f;
        float v = LowPass(ref lp1, saw + breath, 900f);
        return v * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / d)) * 1.3f;
    }

    static float Hurt(float t, float d)
    {
        float punch = Sine(t, Mathf.Lerp(160f, 60f, t / d)) * Env(t, 0.003f, 0.08f);
        return punch + LowPass(ref lp1, Noise(), 1200f) * Env(t, 0.002f, 0.05f) * 1.2f;
    }

    static float Grip(float t, float d)
    {
        float squeeze = LowPass(ref lp1, Noise(), 600f) * Env(t, 0.02f, 0.2f) * 1.5f;
        float creak = Sine(t, 180f + 40f * Mathf.Sin(t * 30f)) * Env(t, 0.05f, 0.25f) * 0.3f;
        return squeeze + creak;
    }

    static float Crunch(float t, float d)
    {
        // Muffled, granular: sparse crackles under a low thump. Kept non-graphic.
        float grain = (rng.NextDouble() < 0.02 ? Noise() * 0.9f : 0f);
        float v = LowPass(ref lp1, grain + Noise() * 0.1f, 1500f) * Env(t, 0.01f, 0.3f) * 3f;
        return v + Sine(t, 55f) * Env(t, 0.01f, 0.2f) * 0.6f;
    }

    static float Chime(float t, float d)
    {
        return (Sine(t, 1318.5f) * Env(t, 0.003f, 0.35f) + Sine(t, 1975.5f) * Env(t, 0.003f, 0.25f) * 0.6f
              + Sine(t, 2637f) * Env(t, 0.003f, 0.15f) * 0.3f) * 0.45f;
    }

    static float Wind(float t, float d)
    {
        // Slowly gusting, band-limited noise. Loops (fades are tiny).
        float gust = 0.55f + 0.45f * Mathf.Sin(t * 0.9f) * Mathf.Sin(t * 0.37f + 1f);
        float v = LowPass(ref lp1, Noise(), 500f + 700f * gust);
        return HighPass(v, 120f) * gust * 1.8f;
    }

    static float Bell(float t, float d)
    {
        // A distant, slightly out-of-tune town bell.
        float[] f = { 220f, 440.7f, 553f, 661f, 880.4f };
        float v = 0f;
        for (int i = 0; i < f.Length; i++) v += Sine(t, f[i]) * Mathf.Exp(-t / (1.6f - i * 0.25f)) / (i + 1.5f);
        return v * 0.6f;
    }

    static float Hum(float t, float d)
    {
        // A wordless, contented hum: unsettling coming from a giant.
        float f = 130f + 18f * Mathf.Sin(t * 1.7f) + 6f * Mathf.Sin(t * 5.1f);
        float v = Sine(t, f) + 0.4f * Sine(t, f * 2f) + 0.15f * Sine(t, f * 3f);
        return LowPass(ref lp1, v, 900f) * Mathf.Sin(Mathf.PI * t / d) * 0.7f;
    }

    static float Giggle(float t, float d)
    {
        // Short breathy pulses rising in pitch.
        float pulse = Mathf.Max(0f, Mathf.Sin(t * 2f * Mathf.PI * 7f));
        float f = Mathf.Lerp(260f, 380f, t / d);
        float voice = Sine(t, f) * 0.6f + LowPass(ref lp1, Noise(), 1800f) * 0.5f;
        return voice * pulse * pulse * Mathf.Sin(Mathf.PI * t / d) * 0.9f;
    }

    static float Drone(float t, float d)
    {
        // A low, uneasy bed: detuned sines beating slowly against each other. Loops.
        float v = Sine(t, 55f) + Sine(t, 55.5f) * 0.8f + Sine(t, 82.4f) * 0.35f + Sine(t, 116.8f) * 0.15f;
        float swell = 0.7f + 0.3f * Mathf.Sin(2f * Mathf.PI * t / d);
        return LowPass(ref lp1, v * swell, 300f) * 0.45f;
    }

    static float Heartbeat(float t, float d)
    {
        float beat(float at) => Mathf.Max(0f, Mathf.Exp(-(t - at) * 18f) * (t >= at ? 1f : 0f));
        float env = beat(0f) + 0.7f * beat(0.28f);
        return Sine(t, 48f) * env * 1.2f;
    }

    static float Breath(float t, float d)
    {
        // A huge, wet inhale and exhale.
        float shape = Mathf.Sin(Mathf.PI * t / d);
        float v = LowPass(ref lp1, Noise(), 450f + 300f * shape);
        return v * shape * shape * 2.2f;
    }

    static float Death(float t, float d)
    {
        float f = Mathf.Lerp(110f, 45f, t / d);
        return (Sine(t, f) + 0.5f * Sine(t, f * 1.5f)) * Env(t, 0.2f, 0.9f) * 0.5f
             + LowPass(ref lp1, Noise(), 300f) * Env(t, 0.1f, 0.8f) * 0.8f;
    }
}
