using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Each titan's voice: the nine Primals each have their own (a deep furious roar, a thin shriek with a laugh in it,
/// an old man's cracked cry, a hollow breathy howl, a woman's piercing scream, a chesty bellow, a wet gurgling snarl,
/// a calm man's voice that tears into a scream, a choir of screams), and ordinary titans borrow one by body type.
/// The recordings live in Resources/Audio/Titans (voice_[voice]_scream_N / moan_N / pain_N / death_0, titan_step_N,
/// titan_breath_in_N / out_N).
/// </summary>
public static class TitanVoices
{
    public static string VoiceOf(TitanBody b)
    {
        if (b == null) return "deep";
        switch (b.modelName)
        {
            case "PrimalTide": return "deep";
            case "PrimalWeaver": return "shriek";
            case "PrimalLantern": return "old";
            case "PrimalHollow": return "hollow";
            case "PrimalGlass": return "glass";
            case "PrimalWarden": return "bellow";
            case "PrimalBurrower": return "wet";
            case "PrimalMimic": return "human";
            case "PrimalSovereign": return "choir";
            case "TitanLanky": return "shriek";
            case "TitanBelly": return "wet";
            case "TitanBrute": return "bellow";
            case "TitanBlank": return (b.GetInstanceID() & 1) == 0 ? "hollow" : "human";
        }
        return "deep";
    }

    static readonly Dictionary<string, int> lastPick = new Dictionary<string, int>();
    static string Pick(string stem, int count)
    {
        lastPick.TryGetValue(stem, out int last);
        int k = Random.Range(0, count);
        if (count > 1 && k == last) k = (k + 1) % count;
        lastPick[stem] = k;
        return stem + k;
    }

    /// <summary>Plays one of this titan's sounds: kind is "scream", "moan", "pain" or "death".</summary>
    public static void Say(TitanBody b, string kind, float volume)
    {
        if (b == null) return;
        int n = kind == "scream" ? 3 : kind == "death" ? 1 : 2;
        // Bigger throats a touch lower; every titan its own fixed little detune so two of a kind differ.
        float size = Mathf.Max(0.3f, b.height / 18f);
        float pitch = Mathf.Clamp(1f / Mathf.Pow(size, 0.18f), 0.8f, 1.15f) * (0.95f + 0.1f * ((b.GetInstanceID() * 7919 & 255) / 255f));
        Vector3 at = b.Head != null ? b.Head.position : b.transform.position + Vector3.up * b.height * 0.9f;
        SoundFX.PlayFile(Pick("voice_" + VoiceOf(b) + "_" + kind + "_", n), at, volume, pitch, 10f + b.height * 0.6f);
    }

    public static void Step(TitanBody b, Vector3 at, float volume)
    {
        float size = Mathf.Max(0.3f, b.height / 18f);
        SoundFX.PlayFile(Pick("titan_step_", 6), at, volume, Mathf.Clamp(1.05f / Mathf.Pow(size, 0.25f), 0.75f, 1.2f), 8f + b.height * 0.5f);
    }

    public static void Breath(TitanBody b, bool inhale, float volume)
    {
        Vector3 at = b.Head != null ? b.Head.position : b.transform.position;
        SoundFX.PlayFile(Pick(inhale ? "titan_breath_in_" : "titan_breath_out_", 3), at, volume, Random.Range(0.92f, 1.05f), 6f + b.height * 0.3f);
    }
}
