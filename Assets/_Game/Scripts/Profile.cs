using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The player's progression and personalisation: experience and levels, coins (salvage) and gems,
/// difficulty, daily quests, feats (long-term achievements) and cosmetics. Everything is stored in
/// SaveSystem.Data so it survives between sessions. Rewards are paid out by MissionDirector at the
/// end of every mission via Profile.MissionFinished.
/// Cosmetics only change looks: nothing for sale makes the player stronger.
/// </summary>
public static class Profile
{
    static SaveSystem.SaveData D => SaveSystem.Data;

    // ------------------------------------------------------------------ levels

    public const int MaxLevel = 60;

    /// <summary>XP needed to go from level n to n + 1.</summary>
    public static int Need(int n) => 250 + 125 * (n - 1);

    public static int Level
    {
        get
        {
            int xp = D.xp, n = 1;
            while (n < MaxLevel && xp >= Need(n)) { xp -= Need(n); n++; }
            return n;
        }
    }

    /// <summary>Progress through the current level, 0..1.</summary>
    public static float LevelProgress
    {
        get
        {
            int xp = D.xp, n = 1;
            while (n < MaxLevel && xp >= Need(n)) { xp -= Need(n); n++; }
            return n >= MaxLevel ? 1f : xp / (float)Need(n);
        }
    }

    public static int XpIntoLevel
    {
        get
        {
            int xp = D.xp, n = 1;
            while (n < MaxLevel && xp >= Need(n)) { xp -= Need(n); n++; }
            return xp;
        }
    }

    public static string Rank(int level) =>
        level >= 50 ? "Commander" : level >= 40 ? "Captain" : level >= 30 ? "Squad Leader" : level >= 20 ? "Veteran" :
        level >= 10 ? "Hookwarden" : level >= 5 ? "Soldier" : "Recruit";

    /// <summary>What reaching this level pays out.</summary>
    public static void LevelReward(int level, out int coins, out int gems)
    {
        coins = 80 + 20 * level;
        gems = level % 5 == 0 ? 25 : 0;
    }

    // ------------------------------------------------------------------ difficulty

    public static readonly string[] DifficultyNames = { "Recruit", "Soldier", "Veteran", "Commander" };
    public static readonly string[] DifficultyBlurb =
    {
        "Titans hit softer, gas lasts longer. For learning the gear.",
        "The way the game is meant to be played.",
        "Titans hit harder and move faster. +30% coins.",
        "One mistake can end you. +60% coins.",
    };
    static readonly float[] damageTaken = { 0.55f, 1f, 1.3f, 1.65f };
    static readonly float[] gasUse = { 0.75f, 1f, 1.1f, 1.2f };
    static readonly float[] titanSpeed = { 0.88f, 1f, 1.08f, 1.15f };
    static readonly float[] coinBonus = { 0.8f, 1f, 1.3f, 1.6f };

    /// <summary>The test suite pins the difficulty to Soldier so results don't depend on the player's setting.</summary>
    public static int ForceDifficulty = -1;
    public static int Difficulty { get => ForceDifficulty >= 0 ? ForceDifficulty : Mathf.Clamp(D.difficulty, 0, 3); set { D.difficulty = Mathf.Clamp(value, 0, 3); SaveSystem.Save(); } }
    public static float DamageTaken => damageTaken[Difficulty];
    public static float GasUse => gasUse[Difficulty];
    public static float TitanSpeed => titanSpeed[Difficulty];
    public static float CoinBonus => coinBonus[Difficulty];

    // ------------------------------------------------------------------ cosmetics

    public enum Slot { Cloak, Blade, Trail, Horse }

    public class Cosmetic
    {
        public string id, name; public Slot slot; public Color colour, accent;
        public int coins, gems, level;   // price (one of them) and the level it unlocks at
        public string note;
    }

    public static readonly Cosmetic[] Catalog =
    {
        new Cosmetic { id = "cloak_crimson", name = "Hookwarden Crimson", slot = Slot.Cloak, colour = new Color(0.42f, 0.05f, 0.07f), note = "Standard issue" },
        new Cosmetic { id = "cloak_moss", name = "Frontier Moss", slot = Slot.Cloak, colour = new Color(0.16f, 0.24f, 0.12f), coins = 400 },
        new Cosmetic { id = "cloak_ash", name = "Ashmarch Grey", slot = Slot.Cloak, colour = new Color(0.27f, 0.27f, 0.28f), coins = 400 },
        new Cosmetic { id = "cloak_midnight", name = "Midnight", slot = Slot.Cloak, colour = new Color(0.05f, 0.06f, 0.12f), coins = 900, level = 6 },
        new Cosmetic { id = "cloak_royal", name = "Crownreach Blue", slot = Slot.Cloak, colour = new Color(0.08f, 0.14f, 0.42f), coins = 1500, level = 12 },
        new Cosmetic { id = "cloak_bone", name = "Bonefield White", slot = Slot.Cloak, colour = new Color(0.78f, 0.75f, 0.68f), gems = 120 },
        new Cosmetic { id = "cloak_ember", name = "Ember", slot = Slot.Cloak, colour = new Color(0.55f, 0.2f, 0.04f), gems = 150 },
        new Cosmetic { id = "cloak_founder", name = "Founder's Charcoal", slot = Slot.Cloak, colour = new Color(0.1f, 0.09f, 0.08f), accent = new Color(1f, 0.8f, 0.35f), note = "Founder's Pack" },
        new Cosmetic { id = "cloak_gold", name = "Queen's Guard", slot = Slot.Cloak, colour = new Color(0.5f, 0.36f, 0.08f), level = 30, note = "Reach level 30" },

        new Cosmetic { id = "blade_steel", name = "Forged Steel", slot = Slot.Blade, colour = new Color(0.82f, 0.85f, 0.9f), note = "Standard issue" },
        new Cosmetic { id = "blade_black", name = "Blackened", slot = Slot.Blade, colour = new Color(0.12f, 0.12f, 0.13f), coins = 600 },
        new Cosmetic { id = "blade_crimson", name = "Crimson Edge", slot = Slot.Blade, colour = new Color(0.7f, 0.1f, 0.1f), coins = 1200, level = 8 },
        new Cosmetic { id = "blade_frost", name = "Frost", slot = Slot.Blade, colour = new Color(0.6f, 0.85f, 1f), gems = 140 },
        new Cosmetic { id = "blade_gold", name = "Gilded", slot = Slot.Blade, colour = new Color(1f, 0.78f, 0.3f), gems = 200 },
        new Cosmetic { id = "blade_primal", name = "Primal Glass", slot = Slot.Blade, colour = new Color(0.75f, 1f, 0.95f), level = 0, note = "Fell all nine Primals" },

        new Cosmetic { id = "trail_white", name = "Steam", slot = Slot.Trail, colour = Color.white, note = "Standard issue" },
        new Cosmetic { id = "trail_smoke", name = "Coal Smoke", slot = Slot.Trail, colour = new Color(0.35f, 0.35f, 0.38f), coins = 500 },
        new Cosmetic { id = "trail_red", name = "Flare Red", slot = Slot.Trail, colour = new Color(1f, 0.35f, 0.3f), coins = 900, level = 5 },
        new Cosmetic { id = "trail_blue", name = "Signal Blue", slot = Slot.Trail, colour = new Color(0.4f, 0.65f, 1f), gems = 100 },
        new Cosmetic { id = "trail_gold", name = "Golden Wake", slot = Slot.Trail, colour = new Color(1f, 0.85f, 0.4f), gems = 160 },

        new Cosmetic { id = "horse_bay", name = "Bay", slot = Slot.Horse, colour = Color.white, note = "Your first horse" },
        new Cosmetic { id = "horse_black", name = "Black", slot = Slot.Horse, colour = new Color(0.22f, 0.2f, 0.2f), coins = 800 },
        new Cosmetic { id = "horse_grey", name = "Dapple Grey", slot = Slot.Horse, colour = new Color(1.45f, 1.45f, 1.5f), coins = 1200, level = 10 },
        new Cosmetic { id = "horse_palomino", name = "Palomino", slot = Slot.Horse, colour = new Color(1.6f, 1.3f, 0.8f), gems = 150 },
    };

    public static Cosmetic Find(string id) { foreach (var c in Catalog) if (c.id == id) return c; return null; }

    public static string Equipped(Slot s) => s == Slot.Cloak ? D.cloak : s == Slot.Blade ? D.blade : s == Slot.Trail ? D.trail : D.horse;

    public static Color EquippedColour(Slot s)
    {
        var c = Find(Equipped(s));
        if (c != null) return c.colour;
        foreach (var x in Catalog) if (x.slot == s) return x.colour;
        return Color.white;
    }

    static bool SpecialUnlocked(Cosmetic c)
    {
        if (c.id == "blade_primal") return D.featsClaimed.Contains("feat_primals");
        if (c.id == "cloak_founder") return D.owned.Contains("cloak_founder");
        return true;
    }

    public static bool Owns(Cosmetic c)
    {
        if (c.coins == 0 && c.gems == 0) return Level >= c.level && SpecialUnlocked(c);   // free / earned items
        return D.owned.Contains(c.id);
    }

    public static bool Locked(Cosmetic c) => Level < c.level || !SpecialUnlocked(c);

    /// <summary>Buy with coins or gems. Returns a message for the player.</summary>
    public static string Buy(Cosmetic c)
    {
        if (Owns(c)) return "Already yours.";
        if (Locked(c)) return c.level > Level ? $"Unlocks at level {c.level}." : c.note;
        if (c.coins > 0)
        {
            if (D.salvage < c.coins) return $"You need {c.coins - D.salvage} more coins.";
            D.salvage -= c.coins;
        }
        else if (c.gems > 0)
        {
            if (D.gems < c.gems) return $"You need {c.gems - D.gems} more gems.";
            D.gems -= c.gems;
        }
        D.owned.Add(c.id);
        Equip(c);
        return $"{c.name} unlocked and equipped.";
    }

    public static void Equip(Cosmetic c)
    {
        if (!Owns(c)) return;
        switch (c.slot)
        {
            case Slot.Cloak: D.cloak = c.id; break;
            case Slot.Blade: D.blade = c.id; break;
            case Slot.Trail: D.trail = c.id; break;
            case Slot.Horse: D.horse = c.id; break;
        }
        SaveSystem.Save();
        Changed?.Invoke();
    }

    /// <summary>Raised when the look changes, so the player model can recolour itself.</summary>
    public static event Action Changed;

    // ------------------------------------------------------------------ daily quests

    public enum Stat { Kills, CleanKills, Wins, BossWins, SRank, HardWin, Horse }

    public class Quest { public string id, text; public Stat stat; public int target, coins, gems; }

    public static readonly Quest[] QuestPool =
    {
        new Quest { id = "q_kill15", text = "Kill 15 titans", stat = Stat.Kills, target = 15, coins = 150 },
        new Quest { id = "q_kill40", text = "Kill 40 titans", stat = Stat.Kills, target = 40, coins = 350, gems = 5 },
        new Quest { id = "q_clean8", text = "Land 8 clean nape cuts", stat = Stat.CleanKills, target = 8, coins = 200 },
        new Quest { id = "q_clean20", text = "Land 20 clean nape cuts", stat = Stat.CleanKills, target = 20, coins = 400, gems = 5 },
        new Quest { id = "q_win2", text = "Win 2 missions", stat = Stat.Wins, target = 2, coins = 180 },
        new Quest { id = "q_win4", text = "Win 4 missions", stat = Stat.Wins, target = 4, coins = 380 },
        new Quest { id = "q_boss1", text = "Fell a Primal titan", stat = Stat.BossWins, target = 1, coins = 300, gems = 10 },
        new Quest { id = "q_srank", text = "Earn an S rank", stat = Stat.SRank, target = 1, coins = 250, gems = 5 },
        new Quest { id = "q_hard", text = "Win a mission on Veteran or harder", stat = Stat.HardWin, target = 1, coins = 400, gems = 10 },
        new Quest { id = "q_ride", text = "Ride 1,500 m on horseback", stat = Stat.Horse, target = 1500, coins = 160 },
    };

    public static Quest QuestById(string id) { foreach (var q in QuestPool) if (q.id == id) return q; return null; }

    static string Today => DateTime.Now.ToString("yyyy-MM-dd");

    /// <summary>Today's three quests (picked fresh each day, the same all day).</summary>
    public static List<SaveSystem.QuestState> DailyQuests
    {
        get
        {
            if (D.questDay != Today || D.quests.Count != 3)
            {
                D.questDay = Today;
                D.quests.Clear();
                var rng = new System.Random(Today.GetHashCode());
                var picked = new List<int>();
                while (picked.Count < 3)
                {
                    int i = rng.Next(QuestPool.Length);
                    // no two quests on the same stat
                    bool clash = false; foreach (int p in picked) if (QuestPool[p].stat == QuestPool[i].stat) clash = true;
                    if (!clash) picked.Add(i);
                }
                foreach (int i in picked) D.quests.Add(new SaveSystem.QuestState { id = QuestPool[i].id });
                SaveSystem.Save();
            }
            return D.quests;
        }
    }

    static void Bump(Stat s, int amount, List<string> done)
    {
        if (amount <= 0) return;
        foreach (var st in DailyQuests)
        {
            var q = QuestById(st.id);
            if (q == null || q.stat != s || st.claimed) continue;
            bool was = st.progress >= q.target;
            st.progress = Mathf.Min(q.target, st.progress + amount);
            if (!was && st.progress >= q.target) done?.Add(q.text);
        }
    }

    public static bool CanClaim(SaveSystem.QuestState st) { var q = QuestById(st.id); return q != null && !st.claimed && st.progress >= q.target; }

    public static string Claim(SaveSystem.QuestState st)
    {
        var q = QuestById(st.id);
        if (!CanClaim(st)) return "Not finished yet.";
        st.claimed = true;
        D.salvage += q.coins; D.gems += q.gems;
        SaveSystem.Save();
        return $"+{q.coins} coins" + (q.gems > 0 ? $"  +{q.gems} gems" : "");
    }

    /// <summary>Called by the horse as it travels.</summary>
    public static void AddHorseMetres(float m)
    {
        horseCarry += m;
        if (horseCarry < 10f) return;
        int whole = Mathf.FloorToInt(horseCarry); horseCarry -= whole;
        D.horseMetres += whole;
        Bump(Stat.Horse, whole, null);
    }
    static float horseCarry;

    // ------------------------------------------------------------------ feats

    public class Feat { public string id, name, text; public Func<SaveSystem.SaveData, bool> done; public int gems; }

    public static readonly Feat[] Feats =
    {
        new Feat { id = "feat_first", name = "First Blood", text = "Kill your first titan", done = d => d.totalKills >= 1, gems = 10 },
        new Feat { id = "feat_100", name = "Centurion", text = "Kill 100 titans", done = d => d.totalKills >= 100, gems = 30 },
        new Feat { id = "feat_500", name = "Wallbreaker's Bane", text = "Kill 500 titans", done = d => d.totalKills >= 500, gems = 80 },
        new Feat { id = "feat_clean50", name = "Surgeon", text = "50 clean nape cuts", done = d => d.cleanKills >= 50, gems = 30 },
        new Feat { id = "feat_act2", name = "Beyond the Wall", text = "Finish Act 2", done = d => Won(d, OutpostStand.MissionName), gems = 30 },
        new Feat { id = "feat_act3", name = "Inheritor", text = "Finish Act 3", done = d => Won(d, "Act 3: Inheritance"), gems = 40 },
        new Feat { id = "feat_story", name = "The Last Wall", text = "Finish the story", done = d => Won(d, StoryAct5.MissionName), gems = 100 },
        new Feat { id = "feat_primals", name = "Primal Hunter", text = "Fell all nine Primal titans", done = d => d.bossWins >= 9 && AllPrimals(d), gems = 100 },
        new Feat { id = "feat_s5", name = "Flawless", text = "Earn 5 S ranks", done = d => d.sRanks >= 5, gems = 40 },
        new Feat { id = "feat_commander", name = "Commander's Nerve", text = "Win a mission on Commander", done = d => d.hardWins >= 1 && d.difficulty >= 3, gems = 50 },
        new Feat { id = "feat_level20", name = "Seasoned", text = "Reach level 20", done = d => Level >= 20, gems = 50 },
    };

    static bool Won(SaveSystem.SaveData d, string mission) { foreach (var r in d.missions) if (r.mission == mission && r.timesCompleted > 0) return true; return false; }

    public static Func<SaveSystem.SaveData, bool> AllPrimalsCheck;   // MissionDirector supplies the list of Primal missions
    static bool AllPrimals(SaveSystem.SaveData d) => AllPrimalsCheck == null || AllPrimalsCheck(d);

    public static bool FeatDone(Feat f) => f.done(D);
    public static bool FeatClaimed(Feat f) => D.featsClaimed.Contains(f.id);

    public static string ClaimFeat(Feat f)
    {
        if (FeatClaimed(f) || !FeatDone(f)) return "";
        D.featsClaimed.Add(f.id);
        D.gems += f.gems;
        SaveSystem.Save();
        return $"+{f.gems} gems";
    }

    public static int UnclaimedCount
    {
        get
        {
            int n = 0;
            foreach (var st in DailyQuests) if (CanClaim(st)) n++;
            foreach (var f in Feats) if (FeatDone(f) && !FeatClaimed(f)) n++;
            return n;
        }
    }

    // ------------------------------------------------------------------ mission rewards

    public class Rewards
    {
        public int xp, bonusCoins, levelsGained, levelCoins, levelGems, newLevel;
        public List<string> questsDone = new List<string>();
        public List<string> unlocks = new List<string>();
    }

    /// <summary>Pay out XP, the difficulty coin bonus, level rewards and quest progress for a finished mission.</summary>
    public static Rewards MissionFinished(bool won, int kills, int clean, string rank, bool boss, int baseCoins)
    {
        var r = new Rewards();
        int before = Level;
        r.xp = kills * 18 + clean * 10 + (won ? 150 : 40) + (won && rank == "S" ? 120 : won && rank == "A" ? 60 : 0) + (won && boss ? 200 : 0);
        r.xp = Mathf.RoundToInt(r.xp * (won ? Mathf.Lerp(0.85f, 1.3f, Difficulty / 3f) : 1f));
        D.xp += r.xp;
        r.bonusCoins = Mathf.RoundToInt(baseCoins * (CoinBonus - 1f));
        D.salvage = Mathf.Max(0, D.salvage + r.bonusCoins);

        if (won) { D.missionsWon++; if (boss) D.bossWins++; if (rank == "S") D.sRanks++; if (Difficulty >= 2) D.hardWins++; }

        Bump(Stat.Kills, kills, r.questsDone);
        Bump(Stat.CleanKills, clean, r.questsDone);
        if (won) Bump(Stat.Wins, 1, r.questsDone);
        if (won && boss) Bump(Stat.BossWins, 1, r.questsDone);
        if (won && rank == "S") Bump(Stat.SRank, 1, r.questsDone);
        if (won && Difficulty >= 2) Bump(Stat.HardWin, 1, r.questsDone);

        r.newLevel = Level;
        for (int lv = Mathf.Max(D.levelClaimed, before) + 1; lv <= r.newLevel; lv++)
        {
            LevelReward(lv, out int c, out int g);
            r.levelCoins += c; r.levelGems += g; r.levelsGained++;
            foreach (var cos in Catalog) if (cos.level == lv) r.unlocks.Add(cos.name);
        }
        D.levelClaimed = Mathf.Max(D.levelClaimed, r.newLevel);
        D.salvage += r.levelCoins; D.gems += r.levelGems;
        SaveSystem.Save();
        return r;
    }

    /// <summary>Story missions open one after another; challenges open as the story goes on.</summary>
    public static bool StoryCleared(string mission) => Won(D, mission);
}

/// <summary>
/// In-app purchases. Products are gem packs and a one-off Founder's Pack; gems only buy cosmetics.
/// The backend is swappable: in the editor and development builds purchases are granted straight
/// away (marked as test purchases) so the whole flow can be tested; for the App Store / Google Play
/// build a Unity IAP backend is plugged in here once the store accounts and product IDs exist.
/// </summary>
public static class Store
{
    public class Product { public string id, name, price, blurb; public int gems; public bool oneOff; }

    public static readonly Product[] Products =
    {
        new Product { id = "lastwall.gems.small", name = "Pouch of Gems", gems = 120, price = "£0.99", blurb = "120 gems" },
        new Product { id = "lastwall.gems.medium", name = "Satchel of Gems", gems = 650, price = "£4.99", blurb = "650 gems  (+8% extra)" },
        new Product { id = "lastwall.gems.large", name = "Chest of Gems", gems = 1400, price = "£9.99", blurb = "1,400 gems  (+17% extra)" },
        new Product { id = "lastwall.founder", name = "Founder's Pack", gems = 500, price = "£2.99", blurb = "500 gems + Founder cloak. One per player.", oneOff = true },
    };

    public interface IBackend { bool Ready { get; } void Purchase(Product p, Action<bool, string> done); }

    class TestBackend : IBackend
    {
        public bool Ready => Debug.isDebugBuild || Application.isEditor;
        public void Purchase(Product p, Action<bool, string> done) => done(true, "Test purchase (no money taken)");
    }

    public static IBackend Backend = new TestBackend();

    public static bool Owned(Product p) => p.oneOff && SaveSystem.Data.owned.Contains(p.id);

    public static void Buy(Product p, Action<string> report)
    {
        if (Owned(p)) { report("You already have this."); return; }
        if (!Backend.Ready) { report("The store isn't available right now."); return; }
        Backend.Purchase(p, (ok, note) =>
        {
            if (!ok) { report(string.IsNullOrEmpty(note) ? "Purchase cancelled." : note); return; }
            var d = SaveSystem.Data;
            d.gems += p.gems;
            if (p.oneOff) { d.owned.Add(p.id); if (!d.owned.Contains("cloak_founder")) d.owned.Add("cloak_founder"); }
            SaveSystem.Save();
            report($"+{p.gems} gems. Thank you!  ({note})");
        });
    }
}
