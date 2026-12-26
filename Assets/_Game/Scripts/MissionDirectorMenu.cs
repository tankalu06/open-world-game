using UnityEngine;

/// <summary>
/// The front end: a top bar (level, XP, coins, gems), five tabs (Play, Quests, Locker, Shop, Settings),
/// a first-run welcome that picks a difficulty, and story missions that open one after another.
/// Laid out on a fixed 1280 x 800 page scaled to the screen, with big cards that work by mouse or touch.
/// </summary>
public partial class MissionDirector
{
    enum Tab { Play, Quests, Locker, Shop, Settings }
    Tab tab = Tab.Play;
    Profile.Slot lockerSlot = Profile.Slot.Cloak;
    string toast = ""; float toastUntil;
    bool confirmReset;
    Profile.Rewards lastRewards;

    /// <summary>Editor and test builds can open every mission (Settings → Unlock everything).</summary>
    public static bool UnlockAll;

    static readonly Color Gold = new Color(1f, 0.82f, 0.4f), Crimson = new Color(0.62f, 0.12f, 0.1f), Dim = new Color(0.62f, 0.62f, 0.62f);

    // The story in order: each opens when the one before it is won.
    static readonly (MissionType type, string mission)[] StoryOrder =
    {
        (MissionType.Training, TrainingYard.MissionName),
        (MissionType.ClearDistrict, "Ashmarch: Clear the District"),
        (MissionType.Expedition1, Expedition.MissionName),
        (MissionType.Expedition2, GreenwakeHunt.MissionName),
        (MissionType.Expedition3, OutpostStand.MissionName),
        (MissionType.Sunken1, DrownedCity.MissionName),
        (MissionType.Sunken2, HollowReveal.MissionName),
        (MissionType.Inheritance, "Act 3: Inheritance"),
        (MissionType.Bones1, AshMarch.MissionName),
        (MissionType.Hearts, StoryAct4.HeartsName),
        (MissionType.LastLight, StoryAct5.MissionName),
    };

    /// <summary>Can this mission be started from the menu yet?</summary>
    bool Open(MissionType t)
    {
        if (UnlockAll) return true;
        for (int i = 0; i < StoryOrder.Length; i++)
            if (StoryOrder[i].type == t) return i == 0 || Profile.StoryCleared(StoryOrder[i - 1].mission);
        // Challenges and the Primal titans open once the first breach (Act 1-2) is won.
        return Profile.StoryCleared(StoryOrder[1].mission);
    }

    string LockText(MissionType t, string best)
    {
        if (Open(t)) return best;
        for (int i = 1; i < StoryOrder.Length; i++) if (StoryOrder[i].type == t) return "LOCKED";
        return "After Act 1-2";
    }

    public void TestShowTab(int t) { tab = (Tab)t; primalPage = false; }

    void Toast(string m) { toast = m; toastUntil = Time.unscaledTime + 3f; }

    // ------------------------------------------------------------------ frame

    void DrawMenu(float w, float h)
    {
        // Backdrop: near-black with a deep red glow low down (drawn twice: IMGUI alpha comes out light in linear space).
        GUI.color = new Color(0.035f, 0.035f, 0.045f, 1f);
        GUI.DrawTexture(new Rect(0, 0, w, h), white); GUI.DrawTexture(new Rect(0, 0, w, h), white);
        for (int i = 0; i < 24; i++)
        {
            float k = i / 24f;
            GUI.color = new Color(0.35f, 0.04f, 0.04f, 0.008f * (1f - k));
            GUI.DrawTexture(new Rect(0, h * (0.55f + 0.45f * k), w, h * 0.45f * (1f - k) + 2f), white);
        }
        GUI.color = Color.white;

        float s = Mathf.Min(w / MenuW, h / MenuH);
        Matrix4x4 old = GUI.matrix;
        GUI.matrix = Matrix4x4.TRS(new Vector3((w - MenuW * s) * 0.5f, (h - MenuH * s) * 0.5f, 0f), Quaternion.identity, new Vector3(s, s, 1f));

        var rec = SaveSystem.Data;
        DrawTopBar(rec);
        DrawTabs();
        switch (tab)
        {
            case Tab.Play: if (primalPage) DrawPrimalPage(rec); else DrawMainPage(rec); break;
            case Tab.Quests: DrawQuests(); break;
            case Tab.Locker: DrawLocker(rec); break;
            case Tab.Shop: DrawShop(rec); break;
            case Tab.Settings: DrawSettings(rec); break;
        }
        if (!rec.seenWelcome) DrawWelcome(rec);

        if (Time.unscaledTime < toastUntil && toast.Length > 0)
        {
            var st = Style(18, true, TextAnchor.MiddleCenter);
            Rect r = new Rect((MenuW - 620f) * 0.5f, 740f, 620f, 44f);
            Fill(r, new Color(0.08f, 0.08f, 0.1f, 0.96f)); Fill(new Rect(r.x, r.y, r.width, 3f), Gold);
            GUI.color = Color.white; GUI.Label(r, toast, st);
        }
        GUI.matrix = old;
        GUI.color = Color.white;
    }

    static GUIStyle Style(int size, bool bold = false, TextAnchor a = TextAnchor.MiddleLeft, bool wrap = false) =>
        new GUIStyle(GUI.skin.label) { fontSize = size, fontStyle = bold ? FontStyle.Bold : FontStyle.Normal, alignment = a, wordWrap = wrap, clipping = TextClipping.Clip };

    void Fill(Rect r, Color c) { GUI.color = c; GUI.DrawTexture(r, white); GUI.color = Color.white; }

    bool Button(Rect r, string text, bool enabled = true, bool primary = false, int size = 18)
    {
        bool hover = enabled && r.Contains(Event.current.mousePosition);
        Fill(r, !enabled ? new Color(1f, 1f, 1f, 0.04f) : primary ? (hover ? new Color(0.78f, 0.18f, 0.14f) : Crimson) : (hover ? new Color(1f, 1f, 1f, 0.16f) : new Color(1f, 1f, 1f, 0.08f)));
        GUI.color = enabled ? Color.white : new Color(0.5f, 0.5f, 0.5f);
        GUI.Label(r, text, Style(size, true, TextAnchor.MiddleCenter));
        GUI.color = Color.white;
        return enabled && GUI.Button(r, GUIContent.none, GUIStyle.none);
    }

    void Coin(Rect r) { Fill(r, new Color(0.95f, 0.7f, 0.2f)); Fill(new Rect(r.x + r.width * 0.25f, r.y + r.height * 0.25f, r.width * 0.5f, r.height * 0.5f), new Color(1f, 0.86f, 0.45f)); }
    void Gem(Rect r)
    {
        // A cut gem from stacked bars (no rotation: the page is drawn through a scaling matrix).
        int rows = 10; float h = r.height / rows;
        for (int i = 0; i < rows; i++)
        {
            float t = (i + 0.5f) / rows, w = t < 0.35f ? Mathf.Lerp(0.55f, 1f, t / 0.35f) : Mathf.Lerp(1f, 0.08f, (t - 0.35f) / 0.65f);
            Color c = t < 0.35f ? new Color(0.62f, 0.95f, 1f) : new Color(0.3f, 0.78f, 0.92f);
            Fill(new Rect(r.center.x - r.width * w * 0.5f, r.y + i * h, r.width * w, h + 0.5f), c);
        }
    }

    void DrawTopBar(SaveSystem.SaveData rec)
    {
        Fill(new Rect(0, 0, MenuW, 66f), new Color(0f, 0f, 0f, 0.55f));
        Fill(new Rect(0, 66f, MenuW, 2f), Crimson);
        GUI.color = Gold; GUI.Label(new Rect(28f, 6f, 420f, 34f), "THE LAST WALL", Style(28, true));
        GUI.color = Dim; GUI.Label(new Rect(30f, 36f, 420f, 22f), "Against the Titans", Style(14));

        // Level badge and XP bar.
        int lv = Profile.Level;
        float bx = 470f;
        Fill(new Rect(bx, 12f, 42f, 42f), Gold);
        GUI.color = Color.black; GUI.Label(new Rect(bx, 12f, 42f, 42f), lv.ToString(), Style(20, true, TextAnchor.MiddleCenter));
        GUI.color = Color.white; GUI.Label(new Rect(bx + 52f, 8f, 240f, 22f), Profile.Rank(lv).ToUpper(), Style(14, true));
        Fill(new Rect(bx + 52f, 34f, 220f, 10f), new Color(1f, 1f, 1f, 0.12f));
        Fill(new Rect(bx + 52f, 34f, 220f * Profile.LevelProgress, 10f), Gold);
        GUI.color = Dim; GUI.Label(new Rect(bx + 52f, 44f, 240f, 18f), lv >= Profile.MaxLevel ? "MAX LEVEL" : $"{Profile.XpIntoLevel} / {Profile.Need(lv)} XP", Style(12));

        // Currencies.
        Coin(new Rect(860f, 22f, 22f, 22f));
        GUI.color = Color.white; GUI.Label(new Rect(890f, 14f, 130f, 38f), rec.salvage.ToString("N0"), Style(22, true));
        Gem(new Rect(1030f, 22f, 22f, 22f));
        GUI.color = Color.white; GUI.Label(new Rect(1060f, 14f, 110f, 38f), rec.gems.ToString("N0"), Style(22, true));
        if (Button(new Rect(1176f, 18f, 80f, 30f), "+ GET", true, true, 14)) { tab = Tab.Shop; primalPage = false; }
    }

    void DrawTabs()
    {
        string[] names = { "PLAY", "QUESTS", "LOCKER", "SHOP", "SETTINGS" };
        float tw = 170f, x0 = (MenuW - tw * names.Length) * 0.5f, y = 80f;
        int unclaimed = Profile.UnclaimedCount;
        for (int i = 0; i < names.Length; i++)
        {
            Rect r = new Rect(x0 + i * tw, y, tw - 6f, 42f);
            bool on = (int)tab == i, hover = r.Contains(Event.current.mousePosition);
            Fill(r, on ? new Color(1f, 1f, 1f, 0.12f) : hover ? new Color(1f, 1f, 1f, 0.07f) : new Color(1f, 1f, 1f, 0.03f));
            if (on) Fill(new Rect(r.x, r.yMax - 3f, r.width, 3f), Gold);
            GUI.color = on ? Color.white : Dim;
            GUI.Label(r, names[i], Style(17, true, TextAnchor.MiddleCenter));
            if (i == (int)Tab.Quests && unclaimed > 0)
            {
                Rect b = new Rect(r.xMax - 30f, r.y + 6f, 22f, 22f);
                Fill(b, new Color(0.85f, 0.2f, 0.15f));
                GUI.color = Color.white; GUI.Label(b, unclaimed.ToString(), Style(13, true, TextAnchor.MiddleCenter));
            }
            GUI.color = Color.white;
            if (GUI.Button(r, GUIContent.none, GUIStyle.none)) { tab = (Tab)i; primalPage = false; confirmReset = false; }
        }
    }

    // ------------------------------------------------------------------ quests

    void DrawQuests()
    {
        float x = 70f, w = 560f, y = 150f;
        GUI.color = Dim; GUI.Label(new Rect(x, y, w, 22f), "DAILY QUESTS  ·  new ones every day", Style(14, true)); y += 30f;
        foreach (var st in Profile.DailyQuests)
        {
            var q = Profile.QuestById(st.id); if (q == null) continue;
            Rect r = new Rect(x, y, w, 96f);
            Fill(r, new Color(1f, 1f, 1f, 0.06f)); Fill(new Rect(r.x, r.y, 4f, r.height), st.claimed ? new Color(0.3f, 0.3f, 0.3f) : Crimson);
            GUI.color = st.claimed ? Dim : Color.white; GUI.Label(new Rect(x + 20f, y + 10f, w - 200f, 28f), q.text, Style(20, true));
            float k = st.progress / (float)q.target;
            Fill(new Rect(x + 20f, y + 48f, w - 220f, 10f), new Color(1f, 1f, 1f, 0.12f));
            Fill(new Rect(x + 20f, y + 48f, (w - 220f) * k, 10f), k >= 1f ? new Color(0.45f, 0.85f, 0.4f) : Gold);
            GUI.color = Dim; GUI.Label(new Rect(x + 20f, y + 62f, 200f, 22f), $"{st.progress:N0} / {q.target:N0}", Style(13));
            GUI.color = Gold; GUI.Label(new Rect(x + 150f, y + 62f, 220f, 22f), $"{q.coins} coins" + (q.gems > 0 ? $"  ·  {q.gems} gems" : ""), Style(13, true));
            Rect b = new Rect(r.xMax - 170f, y + 26f, 150f, 44f);
            if (st.claimed) Button(b, "CLAIMED", false);
            else if (Button(b, Profile.CanClaim(st) ? "CLAIM" : "IN PROGRESS", Profile.CanClaim(st), true)) { Toast(Profile.Claim(st)); SoundFX.Play(SoundFX.Clip.Clank, Vector3.zero, 0.5f, 1.4f, false); }
            y += 106f;
        }
        GUI.color = Dim;
        GUI.Label(new Rect(x, y + 6f, w, 60f), "Every mission earns XP. Each new level pays coins, and every fifth level pays gems too. Harder difficulties pay more.", Style(14, false, TextAnchor.UpperLeft, true));

        float fx = 680f, fw = 530f, fy = 150f;
        GUI.color = Dim; GUI.Label(new Rect(fx, fy, fw, 22f), "FEATS", Style(14, true)); fy += 30f;
        foreach (var f in Profile.Feats)
        {
            bool done = Profile.FeatDone(f), claimed = Profile.FeatClaimed(f);
            Rect r = new Rect(fx, fy, fw, 46f);
            Fill(r, new Color(1f, 1f, 1f, claimed ? 0.03f : 0.06f));
            Fill(new Rect(fx + 16f, fy + 15f, 16f, 16f), done ? Gold : new Color(0.3f, 0.3f, 0.3f));
            GUI.color = claimed ? Dim : Color.white; GUI.Label(new Rect(fx + 44f, fy + 3f, 300f, 22f), f.name, Style(16, true));
            GUI.color = Dim; GUI.Label(new Rect(fx + 44f, fy + 23f, 300f, 20f), f.text, Style(13));
            Rect b = new Rect(r.xMax - 128f, fy + 7f, 118f, 32f);
            if (claimed) { GUI.color = Dim; GUI.Label(b, "Done", Style(14, true, TextAnchor.MiddleCenter)); }
            else if (Button(b, done ? $"CLAIM {f.gems}" : $"{f.gems} gems", done, done, 14)) Toast(Profile.ClaimFeat(f));
            GUI.color = Color.white;
            fy += 50f;
        }
    }

    // ------------------------------------------------------------------ locker

    void DrawLocker(SaveSystem.SaveData rec)
    {
        string[] slots = { "CLOAK", "BLADES", "GAS TRAIL", "HORSE" };
        float x = 70f;
        for (int i = 0; i < slots.Length; i++)
        {
            Rect r = new Rect(x, 150f + i * 58f, 200f, 50f);
            if (Button(r, slots[i], true, (int)lockerSlot == i, 17)) lockerSlot = (Profile.Slot)i;
        }
        GUI.color = Dim;
        GUI.Label(new Rect(x, 390f, 200f, 120f), "Looks only: nothing here makes you stronger. Coins come from playing; gems from feats, levels or the shop.", Style(13, false, TextAnchor.UpperLeft, true));

        float gx = 300f, cw = 296f, ch = 118f, gap = 12f;
        int n = 0;
        foreach (var c in Profile.Catalog)
        {
            if (c.slot != lockerSlot) continue;
            Rect r = new Rect(gx + (n % 3) * (cw + gap), 150f + (n / 3) * (ch + gap), cw, ch);
            n++;
            bool own = Profile.Owns(c), equipped = Profile.Equipped(c.slot) == c.id, locked = Profile.Locked(c) && !own;
            bool hover = r.Contains(Event.current.mousePosition);
            Fill(r, hover ? new Color(1f, 1f, 1f, 0.12f) : new Color(1f, 1f, 1f, 0.06f));
            if (equipped) { Fill(new Rect(r.x, r.y, r.width, 3f), Gold); Fill(new Rect(r.x, r.yMax - 3f, r.width, 3f), Gold); }
            // Swatch: the colour itself, shaped like the item.
            Color sw = c.slot == Profile.Slot.Horse ? HorseSwatch(c.colour) : c.colour;
            Rect s = new Rect(r.x + 14f, r.y + 14f, 70f, 90f);
            if (c.slot == Profile.Slot.Blade) { Fill(new Rect(s.x + 30f, s.y, 10f, 70f), sw); Fill(new Rect(s.x + 20f, s.y + 70f, 30f, 6f), new Color(0.3f, 0.25f, 0.2f)); Fill(new Rect(s.x + 31f, s.y + 76f, 8f, 14f), new Color(0.2f, 0.15f, 0.1f)); }
            else if (c.slot == Profile.Slot.Trail) { for (int k = 0; k < 6; k++) Fill(new Rect(s.x + k * 9f, s.y + 30f + Mathf.Sin(k) * 6f, 26f - k * 3f, 26f - k * 3f), new Color(sw.r, sw.g, sw.b, 0.85f - k * 0.12f)); }
            else Fill(s, sw);
            if (c.accent.a > 0f) Fill(new Rect(s.x, s.y, s.width, 6f), c.accent);
            if (locked) { Fill(s, new Color(0f, 0f, 0f, 0.6f)); GUI.color = Color.white; GUI.Label(s, "LOCKED", Style(13, true, TextAnchor.MiddleCenter)); }

            float tx = r.x + 100f, tw = r.width - 112f;
            GUI.color = locked ? Dim : Color.white; GUI.Label(new Rect(tx, r.y + 14f, tw, 26f), c.name, Style(17, true));
            GUI.color = Dim; GUI.Label(new Rect(tx, r.y + 40f, tw, 20f), equipped ? "Equipped" : own ? "Owned" : !string.IsNullOrEmpty(c.note) ? c.note : c.level > 0 ? $"Level {c.level}+" : "", Style(13));
            Rect b = new Rect(tx, r.yMax - 46f, tw, 34f);
            string label = equipped ? "EQUIPPED" : own ? "EQUIP" : locked ? (c.level > Profile.Level ? $"LEVEL {c.level}" : "LOCKED") : c.coins > 0 ? $"{c.coins:N0} coins" : $"{c.gems} gems";
            if (Button(b, label, !equipped && !locked, !own && !locked, 15))
            {
                if (own) { Profile.Equip(c); Toast($"{c.name} equipped."); }
                else Toast(Profile.Buy(c));
            }
        }
    }

    static Color HorseSwatch(Color tint) => new Color(0.36f * tint.r, 0.22f * tint.g, 0.13f * tint.b);

    // ------------------------------------------------------------------ shop

    void DrawShop(SaveSystem.SaveData rec)
    {
        GUI.color = Dim; GUI.Label(new Rect(70f, 150f, 1140f, 22f), "GEMS  ·  spend them in the Locker on cloaks, blades, trails and horses", Style(14, true));
        float cw = 266f, gap = 16f, x0 = (MenuW - (cw * 4f + gap * 3f)) * 0.5f;
        for (int i = 0; i < Store.Products.Length; i++)
        {
            var p = Store.Products[i];
            Rect r = new Rect(x0 + i * (cw + gap), 190f, cw, 330f);
            Fill(r, new Color(1f, 1f, 1f, 0.06f));
            if (p.oneOff) { Fill(new Rect(r.x, r.y, r.width, 30f), Crimson); GUI.color = Color.white; GUI.Label(new Rect(r.x, r.y, r.width, 30f), "BEST VALUE  ·  ONE TIME", Style(13, true, TextAnchor.MiddleCenter)); }
            int gems = Mathf.Min(6, 2 + i * 2);
            for (int g = 0; g < gems; g++) Gem(new Rect(r.center.x - 70f + (g % 3) * 48f, r.y + 60f + (g / 3) * 42f, 40f, 40f));
            GUI.color = Color.white; GUI.Label(new Rect(r.x, r.y + 160f, r.width, 30f), p.name, Style(20, true, TextAnchor.MiddleCenter));
            GUI.color = Dim; GUI.Label(new Rect(r.x + 14f, r.y + 192f, r.width - 28f, 54f), p.blurb, Style(14, false, TextAnchor.UpperCenter, true));
            bool owned = Store.Owned(p);
            if (Button(new Rect(r.x + 24f, r.yMax - 66f, r.width - 48f, 48f), owned ? "OWNED" : p.price, !owned, true, 20))
                Store.Buy(p, Toast);
        }
        GUI.color = Dim;
        GUI.Label(new Rect(120f, 548f, 1040f, 60f), "Everything that affects how you play (gear upgrades, missions, the story) is earned in the game. Purchases are cosmetic and go towards supporting development.", Style(14, false, TextAnchor.UpperCenter, true));
        if (Store.Backend != null && (Application.isEditor || Debug.isDebugBuild))
        { GUI.color = new Color(0.9f, 0.6f, 0.3f); GUI.Label(new Rect(0, 610f, MenuW, 22f), "Test store: purchases here are free and only for testing.", Style(13, true, TextAnchor.MiddleCenter)); }
        GUI.color = Color.white;
    }

    // ------------------------------------------------------------------ settings

    void DrawSettings(SaveSystem.SaveData rec)
    {
        float x = 90f, y = 150f;
        GUI.color = Dim; GUI.Label(new Rect(x, y, 600f, 22f), "DIFFICULTY", Style(14, true)); y += 28f;
        for (int i = 0; i < 4; i++)
        {
            Rect r = new Rect(x + i * 152f, y, 144f, 48f);
            if (Button(r, Profile.DifficultyNames[i], true, Profile.Difficulty == i, 17)) Profile.Difficulty = i;
        }
        y += 56f;
        GUI.color = Color.white; GUI.Label(new Rect(x, y, 600f, 24f), Profile.DifficultyBlurb[Profile.Difficulty], Style(15));
        y += 30f;
        GUI.color = Dim; GUI.Label(new Rect(x, y, 600f, 40f), "Story boss fights stay tough on every setting; difficulty changes how hard titans hit, their speed and your gas.", Style(13, false, TextAnchor.UpperLeft, true));
        y += 60f;

        GUI.color = Dim; GUI.Label(new Rect(x, y, 600f, 22f), "SOUND", Style(14, true)); y += 30f;
        rec.musicVolume = Slider(new Rect(x, y, 600f, 36f), "Music", rec.musicVolume); y += 44f;
        rec.sfxVolume = Slider(new Rect(x, y, 600f, 36f), "Effects", rec.sfxVolume); y += 44f;
        rec.voiceVolume = Slider(new Rect(x, y, 600f, 36f), "Voices", rec.voiceVolume); y += 56f;
        AudioListener.volume = Mathf.Clamp01(rec.sfxVolume);

        float rx = 760f, ry = 150f;
        GUI.color = Dim; GUI.Label(new Rect(rx, ry, 420f, 22f), "CONTROLS (LAPTOP)", Style(14, true)); ry += 28f;
        string[] lines =
        {
            "Left click / Q E   fire hooks",  "Space                    gas boost", "Right click             slash",
            "Hold right click      lock-on nape strike", "WASD                     move / steer",
            "G / V                    call / mount horse", "H                          all controls in game", "Esc                        pause",
        };
        foreach (var l in lines) { GUI.color = new Color(0.85f, 0.85f, 0.85f); GUI.Label(new Rect(rx, ry, 440f, 24f), l, Style(15)); ry += 26f; }
        ry += 16f;
        GUI.color = Dim; GUI.Label(new Rect(rx, ry, 440f, 40f), "On phones and tablets the on-screen buttons appear automatically.", Style(13, false, TextAnchor.UpperLeft, true));
        ry += 60f;

        if (!confirmReset) { if (Button(new Rect(rx, ry, 220f, 44f), "Reset progress", true, false, 15)) confirmReset = true; }
        else
        {
            GUI.color = new Color(1f, 0.5f, 0.4f); GUI.Label(new Rect(rx, ry - 26f, 440f, 22f), "This wipes levels, coins and unlocks. Purchases stay.", Style(13, true));
            if (Button(new Rect(rx, ry, 200f, 44f), "Yes, wipe it", true, true, 15))
            {
                var keepGems = rec.gems; var keep = rec.owned.FindAll(id => id.StartsWith("lastwall.") || id == "cloak_founder" || Profile.Find(id) != null && Profile.Find(id).gems > 0);
                SaveSystem.ResetAll(); SaveSystem.Data.gems = keepGems; SaveSystem.Data.owned.AddRange(keep); SaveSystem.Data.seenWelcome = true; SaveSystem.Save();
                confirmReset = false; Toast("Progress reset.");
            }
            if (Button(new Rect(rx + 210f, ry, 160f, 44f), "Cancel", true, false, 15)) confirmReset = false;
        }
        if (Application.isEditor || Debug.isDebugBuild)
        {
            ry += 60f;
            if (Button(new Rect(rx, ry, 300f, 40f), UnlockAll ? "Dev: missions unlocked" : "Dev: unlock every mission", true, UnlockAll, 14)) UnlockAll = !UnlockAll;
        }
        if (GUI.changed) SaveSystem.Save();
    }

    float Slider(Rect r, string name, float v)
    {
        GUI.color = Color.white; GUI.Label(new Rect(r.x, r.y, 120f, r.height), name, Style(16));
        Rect bar = new Rect(r.x + 130f, r.y + r.height * 0.5f - 4f, r.width - 200f, 8f);
        Fill(bar, new Color(1f, 1f, 1f, 0.12f)); Fill(new Rect(bar.x, bar.y, bar.width * v, bar.height), Gold);
        Fill(new Rect(bar.x + bar.width * v - 9f, bar.y - 9f, 18f, 26f), Color.white);
        GUI.color = Dim; GUI.Label(new Rect(bar.xMax + 14f, r.y, 60f, r.height), $"{Mathf.RoundToInt(v * 100)}%", Style(14));
        Rect hit = new Rect(bar.x - 10f, r.y, bar.width + 20f, r.height);
        var e = Event.current;
        if ((e.type == EventType.MouseDown || e.type == EventType.MouseDrag) && hit.Contains(e.mousePosition))
        { v = Mathf.Clamp01((e.mousePosition.x - bar.x) / bar.width); GUI.changed = true; e.Use(); }
        GUI.color = Color.white;
        return v;
    }

    // ------------------------------------------------------------------ first run

    void DrawWelcome(SaveSystem.SaveData rec)
    {
        Fill(new Rect(0, 0, MenuW, MenuH), new Color(0f, 0f, 0f, 0.82f));
        Rect p = new Rect((MenuW - 760f) * 0.5f, 170f, 760f, 440f);
        Fill(p, new Color(0.08f, 0.08f, 0.1f, 1f)); Fill(new Rect(p.x, p.y, p.width, 4f), Crimson);
        GUI.color = Gold; GUI.Label(new Rect(p.x, p.y + 24f, p.width, 40f), "WELCOME, RECRUIT", Style(30, true, TextAnchor.MiddleCenter));
        GUI.color = new Color(0.85f, 0.85f, 0.85f);
        GUI.Label(new Rect(p.x + 50f, p.y + 76f, p.width - 100f, 70f), "Halvard is the last city behind the walls. Learn the gear, cut the napes, and find out what the titans really are. How hard do you want it?", Style(16, false, TextAnchor.UpperCenter, true));
        for (int i = 0; i < 4; i++)
        {
            Rect r = new Rect(p.x + 40f + i * 172f, p.y + 170f, 164f, 120f);
            bool on = Profile.Difficulty == i;
            if (Button(r, "", true, on)) Profile.Difficulty = i;
            GUI.color = Color.white; GUI.Label(new Rect(r.x, r.y + 12f, r.width, 28f), Profile.DifficultyNames[i], Style(19, true, TextAnchor.MiddleCenter));
            GUI.color = on ? Color.white : Dim; GUI.Label(new Rect(r.x + 10f, r.y + 44f, r.width - 20f, 70f), Profile.DifficultyBlurb[i], Style(12, false, TextAnchor.UpperCenter, true));
        }
        GUI.color = Dim; GUI.Label(new Rect(p.x, p.y + 300f, p.width, 24f), "You can change this any time in Settings.", Style(14, false, TextAnchor.MiddleCenter));
        if (Button(new Rect(p.center.x - 130f, p.yMax - 84f, 260f, 56f), "BEGIN", true, true, 22)) { rec.seenWelcome = true; SaveSystem.Save(); }
        GUI.color = Color.white;
    }

    // ------------------------------------------------------------------ results

    void DrawRewards(float w, float y, GUIStyle mid)
    {
        var r = lastRewards;
        int coins = salvageEarned + (r != null ? r.bonusCoins : 0);
        string line = $"+{coins} coins      +{(r != null ? r.xp : 0)} XP";
        GUI.color = Gold; GUI.Label(new Rect(0, y, w, 30f), line, new GUIStyle(mid) { fontStyle = FontStyle.Bold, fontSize = 24 });
        y += 34f;
        if (r != null && r.levelsGained > 0)
        {
            GUI.color = new Color(0.5f, 0.95f, 0.5f);
            GUI.Label(new Rect(0, y, w, 30f), $"LEVEL UP!  Level {r.newLevel} · {Profile.Rank(r.newLevel)}   +{r.levelCoins} coins" + (r.levelGems > 0 ? $"  +{r.levelGems} gems" : ""), new GUIStyle(mid) { fontStyle = FontStyle.Bold });
            y += 30f;
            if (r.unlocks.Count > 0) { GUI.color = Color.white; GUI.Label(new Rect(0, y, w, 28f), "Unlocked in the Locker: " + string.Join(", ", r.unlocks), mid); y += 28f; }
        }
        if (r != null && r.questsDone.Count > 0)
        {
            GUI.color = new Color(0.6f, 0.85f, 1f);
            GUI.Label(new Rect(0, y, w, 28f), "Quest complete: " + string.Join(", ", r.questsDone) + "  (claim it in Quests)", mid);
            y += 28f;
        }
        GUI.color = Color.white;
    }
}
