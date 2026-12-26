using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// Saved progress (brief M4: "upgrades bought with salvage ... save/load"). Salvage is earned from
/// missions and will buy gear upgrades. Stored as JSON in the player's save folder, so it survives
/// between sessions. SaveSystem.Data is loaded automatically the first time it's used.
/// </summary>
public static class SaveSystem
{
    [System.Serializable]
    public class MissionRecord
    {
        public string mission;
        public float bestTime = -1f;
        public string bestRank = "";
        public int timesCompleted;
    }

    [System.Serializable]
    public class SaveData
    {
        public int version = 1;
        public int salvage;
        public int totalKills;
        public int cleanKills;
        public int deaths;
        // Upgrade levels for the M4 shop (0 = stock gear).
        public int gasTankLevel, bladeLevel, hookLevel, reelLevel, thrusterLevel;
        public List<MissionRecord> missions = new List<MissionRecord>();

        // Progression and personalisation (Profile.cs).
        public int xp;                 // lifetime experience; level is worked out from it
        public int levelClaimed = 1;   // highest level whose reward has been paid out
        public int gems;               // premium currency (bought, or earned from feats and level-ups)
        public int difficulty = 1;     // 0 Recruit, 1 Soldier, 2 Veteran, 3 Commander
        public string cloak = "cloak_crimson", blade = "blade_steel", trail = "trail_white", horse = "horse_bay";
        public List<string> owned = new List<string>();
        public string questDay = "";
        public List<QuestState> quests = new List<QuestState>();
        public List<string> featsClaimed = new List<string>();
        public int bossWins, sRanks, missionsWon, hardWins, horseMetres;
        public float musicVolume = 0.8f, sfxVolume = 1f, voiceVolume = 1f;
        public bool seenWelcome;

        public MissionRecord Record(string mission)
        {
            foreach (MissionRecord r in missions) if (r.mission == mission) return r;
            var rec = new MissionRecord { mission = mission };
            missions.Add(rec);
            return rec;
        }
    }

    [System.Serializable]
    public class QuestState
    {
        public string id;
        public int progress;
        public bool claimed;
    }

    static SaveData data;
    static string FilePath => Path.Combine(Application.persistentDataPath, "lastwall_save.json");

    public static SaveData Data
    {
        get
        {
            if (data == null) Load();
            return data;
        }
    }

    public static void Load()
    {
        try
        {
            data = File.Exists(FilePath) ? JsonUtility.FromJson<SaveData>(File.ReadAllText(FilePath)) : null;
        }
        catch (System.Exception e)
        {
            Debug.LogWarning($"[Save] Couldn't read save, starting fresh: {e.Message}");
            data = null;
        }
        if (data == null) data = new SaveData();
    }

    public static void Save()
    {
        try
        {
            File.WriteAllText(FilePath, JsonUtility.ToJson(Data, true));
        }
        catch (System.Exception e)
        {
            Debug.LogWarning($"[Save] Couldn't write save: {e.Message}");
        }
    }

    /// <summary>Wipe all progress (for testing).</summary>
    public static void ResetAll()
    {
        data = new SaveData();
        Save();
    }
}
