using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// The first mission loop: "Clear the district". Spawns a set number of unique, randomised titans
/// (Wanderers, Erratics and the odd Brute) on the streets, keeps a few alive at once, counts kills,
/// tracks lives, and shows the mission HUD plus win/lose screens. Press R on the end screen to retry.
///
/// Put it on any GameObject (GameBootstrap creates one if the scene has none).
/// </summary>
public partial class MissionDirector : MonoBehaviour
{
    public enum MissionType { ClearDistrict, HoldTheLine, NightHunt, Training, BossTide, BossWeaver, BossLantern, BossHollow, BossGlass, BossWarden, BossBurrower, BossMimic, BossSovereign, GearTrials, Expedition1, Expedition2, Expedition3, Sunken1, Sunken2, Bones1, Inheritance, Hearts, LastLight, CoastPatrol }

    [Header("Mission select")]
    [Tooltip("Show the mission select screen when Play starts")]
    public bool showMissionSelect = true;
    public MissionType missionType = MissionType.ClearDistrict;
    [Tooltip("Hold the Line: survive this many seconds")]
    public float holdSeconds = 240f;
    [Tooltip("Play the story cutscenes (Act 1) around Clear the District")]
    public bool playStory = true;

    [Header("Mission")]
    public string missionName = "Ashmarch: Clear the District";
    [Tooltip("Total titans to kill to win")]
    public int titansToKill = 8;
    [Tooltip("How many can be on the streets at once")]
    public int maxAlive = 3;
    public int lives = 3;
    [Tooltip("Count titans already placed in the scene towards the mission")]
    public bool includeSceneTitans = true;

    [Header("Spawning")]
    [Range(0f, 1f)] public float erraticChance = 0.25f;
    [Range(0f, 1f)] public float bruteChance = 0.12f;
    public float minSpawnDistanceFromPlayer = 75f;
    public float spawnRadiusMin = 30f;
    public float spawnRadiusMax = 210f;
    public float spawnInterval = 4f;
    [Tooltip("Write mission events to the Console (for testing)")]
    public bool logEvents = true;

    // ---- State ----
    public int Kills { get; private set; }
    public int Spawned { get; private set; }
    public int LivesLeft { get; private set; }
    public bool Won { get; private set; }
    float resultShownFor;
    public bool Lost { get; private set; }
    /// <summary>Scripted missions (training, boss fights) run their own objectives: no titan spawning or kill count.</summary>
    public bool Scripted { get; private set; }
    /// <summary>Scripted missions write their objective here (top-right tracker).</summary>
    public string TrackerText { get; set; } = "";
    /// <summary>A scripted mission can set its own rank, timed result and result line (Gear Trials: the course time and medal).</summary>
    [System.NonSerialized] public string RankOverride = "";
    [System.NonSerialized] public float TimeOverride = -1f;
    [System.NonSerialized] public string ResultExtra = "";
    string resultTitle = "DISTRICT CLEARED";
    string bannerSubtitle = "";
    float parSeconds = -1f;

    readonly List<TitanBody> alive = new List<TitanBody>();
    PlayerController player;
    PlayerHealth health;
    InputReader input;
    float spawnTimer = 1f;
    float missionTime;
    float bannerTimer = 4f;
    bool selecting;
    float briefingTimer;
    string failReason = "";
    int clean, good, weak, deaths, salvageEarned;
    string rank = "";
    bool newBest;
    Texture2D white;

    void Start()
    {
        white = Texture2D.whiteTexture;
        Profile.AllPrimalsCheck = d => { foreach (var pt in Primals) if (pt.ready && BestText(d, pt.mission) == "") return false; return true; };
        player = FindFirstObjectByType<PlayerController>();
        input = FindFirstObjectByType<InputReader>();
        if (player != null)
        {
            health = player.GetComponent<PlayerHealth>();
            if (health != null)
            {
                health.Died += OnPlayerDied;
                health.WasDevoured += OnDevoured;
            }
        }
        LivesLeft = lives;
        if (showMissionSelect) { selecting = true; Time.timeScale = 0f; }
        else ConfigureMission(missionType);
        Blades.NapeKilled += OnNapeKilled;

        if (includeSceneTitans)
        {
            foreach (TitanBody t in FindObjectsByType<TitanBody>(FindObjectsSortMode.None))
            {
                t.respawnAfterDeath = false;
                Track(t);
                Spawned++;
            }
        }
    }

    void Update()
    {
        InputReader.MenuOpen = selecting;
        if (selecting)
        {
            if (Cursor.lockState != CursorLockMode.None) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null && tab == Tab.Play && SaveSystem.Data.seenWelcome)
            {
                if (primalPage)
                {
                    // The Primal Titans page: 1-9 picks a boss, Esc / Backspace goes back.
                    if (kb.escapeKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame) primalPage = false;
                    var digits = new[] { kb.digit1Key, kb.digit2Key, kb.digit3Key, kb.digit4Key, kb.digit5Key, kb.digit6Key, kb.digit7Key, kb.digit8Key, kb.digit9Key };
                    for (int i = 0; i < Primals.Length && i < digits.Length; i++)
                        if (digits[i].wasPressedThisFrame && Primals[i].ready && Open(Primals[i].type)) { ConfigureMission(Primals[i].type); break; }
                }
                else if (kb.digit1Key.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame && Open(MissionType.Training)) ConfigureMission(MissionType.Training);
                else if (kb.digit2Key.wasPressedThisFrame && Open(MissionType.ClearDistrict)) ConfigureMission(MissionType.ClearDistrict);
                else if (kb.digit3Key.wasPressedThisFrame && Open(MissionType.Expedition1)) ConfigureMission(MissionType.Expedition1);
                else if (kb.digit4Key.wasPressedThisFrame && Open(MissionType.Expedition2)) ConfigureMission(MissionType.Expedition2);
                else if (kb.digit5Key.wasPressedThisFrame && Open(MissionType.Expedition3)) ConfigureMission(MissionType.Expedition3);
                else if (kb.digit6Key.wasPressedThisFrame && Open(MissionType.Sunken1)) ConfigureMission(MissionType.Sunken1);
                else if (kb.digit7Key.wasPressedThisFrame && Open(MissionType.Sunken2)) ConfigureMission(MissionType.Sunken2);
                else if (kb.digit8Key.wasPressedThisFrame && Open(MissionType.HoldTheLine)) ConfigureMission(MissionType.HoldTheLine);
                else if (kb.digit9Key.wasPressedThisFrame && Open(MissionType.NightHunt)) ConfigureMission(MissionType.NightHunt);
                else if (kb.digit0Key.wasPressedThisFrame && Open(MissionType.GearTrials)) ConfigureMission(MissionType.GearTrials);
                else if (kb.pKey.wasPressedThisFrame && Open(MissionType.BossGlass)) primalPage = true;
                else if (kb.cKey.wasPressedThisFrame && Open(MissionType.CoastPatrol)) ConfigureMission(MissionType.CoastPatrol);
                else if (kb.bKey.wasPressedThisFrame && Open(MissionType.Bones1)) ConfigureMission(MissionType.Bones1);
                else if (kb.iKey.wasPressedThisFrame && Open(MissionType.Inheritance)) ConfigureMission(MissionType.Inheritance);
                else if (kb.hKey.wasPressedThisFrame && Open(MissionType.Hearts)) ConfigureMission(MissionType.Hearts);
                else if (kb.lKey.wasPressedThisFrame && Open(MissionType.LastLight)) ConfigureMission(MissionType.LastLight);
            }
            return;
        }
        briefingTimer -= Time.unscaledDeltaTime;
        if (Won || Lost)
        {
            resultShownFor += Time.unscaledDeltaTime;
            var ts = UnityEngine.InputSystem.Touchscreen.current;
            bool tap = ts != null && ts.primaryTouch.press.wasPressedThisFrame && resultShownFor > 1.2f;   // phones: tap to play again
            if ((UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.rKey.wasPressedThisFrame) || tap)
            {
                Time.timeScale = 1f;
                SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
            }
            return;
        }

        float before = missionTime;
        missionTime += Time.deltaTime;
        if (logEvents && (int)(missionTime / 10f) != (int)(before / 10f))
            Debug.Log($"[Mission] {missionTime:0}s  kills {Kills}/{titansToKill}  spawned {Spawned}  alive {alive.Count}  lives {LivesLeft}  fps {1f / Mathf.Max(0.0001f, Time.smoothDeltaTime):0}");
        bannerTimer -= Time.unscaledDeltaTime;
        alive.RemoveAll(t => t == null);
        if (Scripted) return;   // the mission script decides when it's won

        spawnTimer -= Time.deltaTime;
        int aliveCount = 0;
        foreach (TitanBody t in alive) if (!t.IsDead) aliveCount++;
        bool endless = missionType == MissionType.HoldTheLine;
        if (spawnTimer <= 0f && aliveCount < maxAlive && (endless || Spawned < titansToKill))
        {
            spawnTimer = spawnInterval;
            SpawnTitan();
        }

        if (missionType == MissionType.HoldTheLine && missionTime >= holdSeconds && !Won)
        {
            Won = true;
            FinishMission(true);
        }
        if (missionType != MissionType.HoldTheLine && Kills >= titansToKill && !Won)
        {
            Won = true;
            FinishMission(true);
            if (missionType == MissionType.ClearDistrict && playStory)
                Cutscene.Play(StoryAct1.Outro(Kills, rank), player != null ? player.transform.position : Vector3.zero);
            if (logEvents) Debug.Log($"[Mission] WON in {missionTime:0}s");
        }
    }

    /// <summary>Starts a mission from code (the auto-test uses this instead of the menu keys).</summary>
    public void StartMission(MissionType type) => ConfigureMission(type);

    bool primalPage;
    /// <summary>Auto-test: show or hide the Primal Titans page of the start menu.</summary>
    public void TestShowPrimalPage(bool on) => primalPage = on;
    /// <summary>The nine Primal Titans in the order the menu lists them (the brief's table order is kept where built).</summary>
    static readonly (MissionType type, string name, string power, string mission, bool ready)[] Primals =
    {
        (MissionType.BossTide, "The Tide", "ground-slam shockwaves", TideBoss.MissionName, true),
        (MissionType.BossWeaver, "The Weaver", "swings on sinew cords", WeaverBoss.MissionName, true),
        (MissionType.BossLantern, "The Lantern", "blinding flares", LanternBoss.MissionName, true),
        (MissionType.BossHollow, "The Hollow", "dissolves into smoke", HollowBoss.MissionName, true),
        (MissionType.BossGlass, "The Glass", "blinding speed, brittle crystal", GlassBoss.MissionName, true),
        (MissionType.BossWarden, "The Warden", "shield-arms block hooks and blades", WardenBoss.MissionName, true),
        (MissionType.BossBurrower, "The Burrower", "tunnels under the streets", BurrowerBoss.MissionName, true),
        (MissionType.BossMimic, "The Mimic", "copies Primal powers at half strength", MimicBoss.MissionName, true),
        (MissionType.BossSovereign, "The Sovereign", "its tone commands the swarm (final)", SovereignBoss.MissionName, true),
    };

    /// <summary>Sets up the chosen mission and starts it.</summary>
    void ConfigureMission(MissionType type)
    {
        if (!Shifter.Unlocked && BestText(SaveSystem.Data, HollowReveal.MissionName) != "") Shifter.Unlocked = true;
        missionType = type;
        selecting = false;
        InputReader.MenuOpen = false;
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false;
        switch (type)
        {
            case MissionType.ClearDistrict:
                missionName = "Ashmarch: Clear the District";
                break;
            case MissionType.HoldTheLine:
                missionName = "Ashmarch: Hold the Line";
                maxAlive = 4; spawnInterval = 3f; erraticChance = 0.35f; bruteChance = 0.15f;
                break;
            case MissionType.NightHunt:
                missionName = "Ashmarch: Night Hunt";
                titansToKill = 6; erraticChance = 0.15f;
                var dn = FindFirstObjectByType<DayNightCycle>();
                if (dn != null) dn.SetHour(22f);
                break;
            case MissionType.GearTrials:
                missionName = GearTrials.MissionName;
                StartScripted("TRIAL COMPLETE", "Fly the gates in order. The clock starts at the first one.", 120f);
                gameObject.AddComponent<GearTrials>().Begin(this, player);
                break;
            case MissionType.Expedition1:
                missionName = Expedition.MissionName;
                StartScripted("EXPEDITION COMPLETE", "Beyond the Ringwall. Back before nightfall.", 1200f);
                gameObject.AddComponent<Expedition>().Begin(this, player);
                break;
            case MissionType.Inheritance:
                missionName = "Act 3: Inheritance";
                titansToKill = 6; maxAlive = 3; erraticChance = 0.25f; bruteChance = 0.3f;
                Shifter.Unlocked = true;
                break;
            case MissionType.Hearts:
                missionName = StoryAct4.HeartsName;
                StartScripted("THE SOVEREIGN RUNS", "Act 4-2. Break its voice, clear the swarm, cut its nape while it kneels. The Hollow is yours to call (T).", 540f);
                gameObject.AddComponent<NineHearts>().Begin(this, player);
                break;
            case MissionType.LastLight:
                missionName = StoryAct5.MissionName;
                StartScripted("LAST LIGHT", "Act 5. The Sovereign in the market: break its voice, clear the swarm, three nape cuts. Gear or the Hollow (T).", 720f);
                gameObject.AddComponent<LastLight>().Begin(this, player);
                break;
            case MissionType.Bones1:
                missionName = AshMarch.MissionName;
                StartScripted("OUT OF THE BONEFIELDS", "Act 4-1. Look, learn, leave. Ride the vents, climb the skull.", 720f);
                gameObject.AddComponent<AshMarch>().Begin(this, player);
                break;
            case MissionType.Sunken2:
                missionName = HollowReveal.MissionName;
                StartScripted("THE HOLLOW IS CAUGHT", "Act 3-2. Make it dissolve, read the smoke, strike as it reforms. Never touch the water.", 420f);
                gameObject.AddComponent<HollowReveal>().Begin(this, player);
                break;
            case MissionType.CoastPatrol:
                missionName = CoastPatrol.MissionName;
                StartScripted("THE SALT COAST", "Light the beacon. Hold the beach. The sea past the shallows is deep.", 420f);
                gameObject.AddComponent<CoastPatrol>().Begin(this, player);
                break;
            case MissionType.Sunken1:
                missionName = DrownedCity.MissionName;
                StartScripted("THE CITY GIVES UP ITS SECRET", "Act 3-1. Swing between the towers. Never touch the water.", 600f);
                gameObject.AddComponent<DrownedCity>().Begin(this, player);
                break;
            case MissionType.Expedition3:
                missionName = OutpostStand.MissionName;
                StartScripted("THE TIDE FALLS", "Act 2-3. Stay off the ground when it slams. Cut its knees, then the nape.", 360f);
                gameObject.AddComponent<OutpostStand>().Begin(this, player);
                break;
            case MissionType.Expedition2:
                missionName = GreenwakeHunt.MissionName;
                StartScripted("THE WEAVER FALLS", "Act 2-2. Sever its cord mid-swing. Cut the nape while it's down.", 360f);
                gameObject.AddComponent<GreenwakeHunt>().Begin(this, player);
                break;
            case MissionType.Training:
                missionName = TrainingYard.MissionName;
                StartScripted("TRAINING COMPLETE", "Brannoc Hale shows you the gear.", 240f);
                gameObject.AddComponent<TrainingYard>().Begin(this, player);
                break;
            case MissionType.BossTide:
                missionName = TideBoss.MissionName;
                StartScripted("THE TIDE FALLS", "Primal Titan. Stay high. Cut its knees. Then the nape.", 300f);
                var dn2 = FindFirstObjectByType<DayNightCycle>();
                if (dn2 != null) dn2.SetHour(17.2f);   // golden hour, before the titans grow sluggish
                gameObject.AddComponent<TideBoss>().Begin(this, player);
                break;
            case MissionType.BossWeaver:
                missionName = WeaverBoss.MissionName;
                StartScripted("THE WEAVER FALLS", "Primal Titan. Sever its cord mid-swing. Cut the nape while it's down.", 300f);
                var dn3 = FindFirstObjectByType<DayNightCycle>();
                if (dn3 != null) dn3.SetHour(10.5f);
                gameObject.AddComponent<WeaverBoss>().Begin(this, player);
                break;
            case MissionType.BossLantern:
                missionName = LanternBoss.MissionName;
                StartScripted("THE LANTERN GOES DARK", "Primal Titan. Never be in front when it flares. Strike from behind while it's dark.", 300f);
                var dn4 = FindFirstObjectByType<DayNightCycle>();
                if (dn4 != null) dn4.SetHour(19.6f);
                gameObject.AddComponent<LanternBoss>().Begin(this, player);
                break;
            case MissionType.BossHollow:
                missionName = HollowBoss.MissionName;
                StartScripted("THE HOLLOW IS CAUGHT", "Primal Titan. Make it dissolve, read where the smoke gathers, strike the moment it reforms.", 300f);
                gameObject.AddComponent<HollowBoss>().Begin(this, player);
                break;
            case MissionType.BossGlass:
                missionName = GlassBoss.MissionName;
                StartScripted("THE GLASS IS SHATTERED", "Primal Titan. Dodge its dash, cut a leg while it skids, then the nape.", 300f);
                gameObject.AddComponent<GlassBoss>().Begin(this, player);
                break;
            case MissionType.BossWarden:
                missionName = WardenBoss.MissionName;
                StartScripted("THE WARDEN FALLS", "Primal Titan. Bait a block with a strike or a hook, then hit its nape from behind.", 300f);
                gameObject.AddComponent<WardenBoss>().Begin(this, player);
                break;
            case MissionType.BossBurrower:
                missionName = BurrowerBoss.MissionName;
                StartScripted("THE BURROWER IS DUG OUT", "Primal Titan. Stay off the streets; when the cracks spread, hook high. Cut it while it's stuck.", 300f);
                gameObject.AddComponent<BurrowerBoss>().Begin(this, player);
                break;
            case MissionType.BossMimic:
                missionName = MimicBoss.MissionName;
                StartScripted("THE MIMIC IS BROKEN", "Primal Titan. Survive each copied power; strike the nape while it changes over.", 360f);
                gameObject.AddComponent<MimicBoss>().Begin(this, player);
                break;
            case MissionType.BossSovereign:
                missionName = SovereignBoss.MissionName;
                StartScripted("THE SOVEREIGN FALLS", "Final Primal Titan. Cut its throat-sac while it swells to break its hold on the swarm, then the nape.", 480f);
                gameObject.AddComponent<SovereignBoss>().Begin(this, player);
                break;
        }
        bannerTimer = 4f;
        briefingTimer = Scripted ? 0f : 9f;
        if (logEvents) Debug.Log($"[Mission] started {missionName}");
        if (type == MissionType.Inheritance)
        {
            briefingTimer = 0f;
            Cutscene.Play(StoryAct3.InheritanceIntro(), StoryAct1.FocusPoint, () => { bannerTimer = 4f; bannerSubtitle = "Press T to become the Hollow. Crush 6 titans."; });
        }
        // Story mode: Clear the District is Act 1, "First Breach", with an opening cutscene.
        if (type == MissionType.ClearDistrict && playStory)
        {
            briefingTimer = 0f;
            Cutscene.Play(StoryAct1.Intro(), StoryAct1.FocusPoint, () => bannerTimer = 4f);
        }
    }

    /// <summary>Scripted mission set-up: no spawns, no kill target, the scene's practice titan removed.</summary>
    void StartScripted(string title, string subtitle, float par)
    {
        Scripted = true;
        resultTitle = title;
        bannerSubtitle = subtitle;
        parSeconds = par;
        titansToKill = 0;
        foreach (TitanBody t in alive) if (t != null) Destroy(t.gameObject);
        alive.Clear();
        Spawned = 0;
        Kills = 0;
    }

    /// <summary>Called by a mission script when its objectives are done (or failed).</summary>
    public void CompleteScripted(bool won, string reason)
    {
        if (Won || Lost) return;
        if (won)
        {
            Won = true;
            FinishMission(true);
            if (logEvents) Debug.Log($"[Mission] WON {missionName} in {missionTime:0}s");
        }
        else EndInFailure(reason);
    }

    /// <summary>Commander Ilse Marrow's briefing (story framework: speaker + line, shown at mission start).</summary>
    string Briefing()
    {
        switch (missionType)
        {
            case MissionType.HoldTheLine:
                return "The breach is wide open and the gate crews need four minutes. Give them four minutes. Keep the titans on you, not on them.";
            case MissionType.NightHunt:
                return "They slow down after dark, so we hunt now. Six of them are still loose in the Outer Ward. Watch your gas. You can't see the rooftops at night.";
            default:
                return "Ashmarch is burning and Crownreach has shut its gates. That leaves us. Clear the Outer Ward, recruit. Necks, not knees.";
        }
    }

    // ------------------------------------------------------------------ spawning

    void SpawnTitan()
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        SpawnTitanNow();
        if (watch.ElapsedMilliseconds > 8) Debug.Log($"[Perf] titan spawn took {watch.ElapsedMilliseconds} ms");
    }

    /// <summary>A boss calls a lesser titan into the district (the Sovereign's tone). Returns it, or null if there's no room.</summary>
    public TitanBody SpawnTitanForBoss() => SpawnTitanForBoss(null, 0f, 0f);

    /// <summary>A lesser titan for a boss fight; with a centre, it comes out of the streets between minR and maxR of it.</summary>
    public TitanBody SpawnTitanForBoss(Vector3? centre, float minR, float maxR)
    {
        Vector3 pos;
        if (!(centre.HasValue && FindSpawnPointNear(centre.Value, minR, maxR, out pos)) && !FindSpawnPoint(out pos)) return null;
        TitanType type = Random.value < 0.3f ? TitanType.Erratic : TitanType.Wanderer;
        TitanTraits traits = TitanTraits.Random(type);
        traits.height = Mathf.Min(traits.height, Random.Range(9f, 13f)) * TitanBody.SizeScale;
        var go = new GameObject($"Swarm_{type}_{Spawned + 1}");
        go.SetActive(false);
        go.transform.position = pos;
        var b = go.AddComponent<TitanBody>();
        b.traits = traits;
        b.height = traits.height;
        b.randomiseLook = false;
        b.testWalkInCircle = false;
        b.respawnAfterDeath = false;
        go.AddComponent<TitanAI>();
        go.SetActive(true);
        Track(b);
        Spawned++;
        SteamFX.Burst(pos + Vector3.up * traits.height * 0.5f, traits.height * 0.3f, 50);
        return b;
    }

    /// <summary>An ordinary titan exactly here (expeditions place their own).</summary>
    public TitanBody SpawnTitanAt(Vector3 pos)
    {
        TitanType type = Random.value < 0.3f ? TitanType.Erratic : TitanType.Wanderer;
        TitanTraits traits = TitanTraits.Random(type);
        traits.height = Mathf.Min(traits.height, Random.Range(9f, 14f)) * TitanBody.SizeScale;
        var go = new GameObject($"Frontier_{type}_{Spawned + 1}");
        go.SetActive(false);
        go.transform.position = pos;
        var b = go.AddComponent<TitanBody>();
        b.traits = traits; b.height = traits.height; b.randomiseLook = false; b.testWalkInCircle = false; b.respawnAfterDeath = false;
        go.AddComponent<TitanAI>();
        go.SetActive(true);
        Track(b);
        Spawned++;
        SteamFX.Burst(pos + Vector3.up * traits.height * 0.5f, traits.height * 0.3f, 40);
        return b;
    }

    void SpawnTitanNow()
    {
        if (!FindSpawnPoint(out Vector3 pos)) return;

        float r = Random.value;
        TitanType type = r < bruteChance ? TitanType.Brute : r < bruteChance + erraticChance ? TitanType.Erratic : TitanType.Wanderer;
        TitanTraits traits = TitanTraits.Random(type);

        var go = new GameObject($"Titan_{type}_{Spawned + 1}");
        go.SetActive(false);
        go.transform.position = pos;
        Vector3 toCentre = -new Vector3(pos.x, 0f, pos.z);
        if (toCentre.sqrMagnitude > 1f) go.transform.rotation = Quaternion.LookRotation(toCentre.normalized);

        traits.height = Mathf.Min(traits.height * TitanBody.SizeScale, TitanBody.MaxHeight);
        var body = go.AddComponent<TitanBody>();
        body.traits = traits;
        body.height = traits.height;
        body.randomiseLook = false;          // already rolled
        body.testWalkInCircle = false;
        body.respawnAfterDeath = false;
        go.AddComponent<TitanAI>();
        go.SetActive(true);

        Track(body);
        Spawned++;
        if (logEvents) Debug.Log($"[Mission] spawned {go.name}: {traits.height:0.0} m, {traits.archetype}, {traits.build}, {traits.hair} hair, quirk {traits.quirk} at {pos}");
        SteamFX.Burst(pos + Vector3.up * traits.height * 0.5f, traits.height * 0.3f, 50);
    }

    bool FindSpawnPointNear(Vector3 centre, float minR, float maxR, out Vector3 result)
    {
        Vector3 pp = player != null ? player.transform.position : Vector3.zero;
        for (int attempt = 0; attempt < 60; attempt++)
        {
            Vector2 dir = Random.insideUnitCircle.normalized;
            float dist = Random.Range(minR, maxR);
            Vector3 p = new Vector3(centre.x + dir.x * dist, 200f, centre.z + dir.y * dist);
            bool region = TitanAI.GroundAt != null;   // out beyond the wall: the ground has hills, the city's radius doesn't apply
            if (!region && GreyboxCity.Radius > 0f && new Vector2(p.x, p.z).magnitude > GreyboxCity.Radius - 25f) continue;
            if (Vector3.Distance(new Vector3(p.x, pp.y, p.z), pp) < 25f) continue;
            if (!Physics.Raycast(p, Vector3.down, out RaycastHit hit, 400f, ~0, QueryTriggerInteraction.Ignore)) continue;
            if (region ? Mathf.Abs(hit.point.y - TitanAI.GroundAt(hit.point)) > 1f : hit.point.y > 0.6f) continue;
            Vector3 c = hit.point + Vector3.up * (region ? 6f : 5f);
            if (Physics.CheckBox(c, new Vector3(3f, 4.5f, 3f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore)) continue;
            result = hit.point;
            return true;
        }
        result = Vector3.zero;
        return false;
    }

    bool FindSpawnPoint(out Vector3 result)
    {
        Vector3 pp = player != null ? player.transform.position : Vector3.zero;
        for (int attempt = 0; attempt < 40; attempt++)
        {
            Vector2 dir = Random.insideUnitCircle.normalized;
            float maxR = GreyboxCity.Radius > 0f ? Mathf.Min(spawnRadiusMax, GreyboxCity.Radius - 25f) : spawnRadiusMax;
            float dist = Random.Range(spawnRadiusMin, maxR);
            Vector3 p = new Vector3(dir.x * dist, 200f, dir.y * dist);
            if (Vector3.Distance(new Vector3(p.x, pp.y, p.z), pp) < minSpawnDistanceFromPlayer) continue;

            // Must land on open ground (a street or plaza), not a rooftop.
            if (!Physics.Raycast(p, Vector3.down, out RaycastHit hit, 400f, ~0, QueryTriggerInteraction.Ignore)) continue;
            if (hit.point.y > 0.6f) continue;

            // Room for a titan's body: nothing solid in a column around it.
            Vector3 c = hit.point + Vector3.up * 5f;
            if (Physics.CheckBox(c, new Vector3(3f, 4.5f, 3f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore)) continue;

            result = hit.point;
            return true;
        }
        result = Vector3.zero;
        return false;
    }

    void Track(TitanBody t)
    {
        alive.Add(t);
        t.Died += OnTitanDied;
    }

    void OnTitanDied(TitanBody t)
    {
        Kills++;
    }

    void OnDestroy() => Blades.NapeKilled -= OnNapeKilled;

    void OnNapeKilled(int grade, float speed)
    {
        if (grade == 2) clean++; else if (grade == 1) good++; else weak++;
    }

    void OnPlayerDied()
    {
        deaths++;
        LivesLeft--;
        if (LivesLeft <= 0) EndInFailure("Out of lives.");
    }

    /// <summary>Being eaten ends the mission outright (brief: "mission over with a cutaway").</summary>
    void OnDevoured() => EndInFailure("You were devoured.");

    void EndInFailure(string reason)
    {
        if (Won || Lost) return;
        Lost = true;
        failReason = reason;
        FinishMission(false);
        if (health != null) health.autoRespawn = false;
        if (logEvents) Debug.Log($"[Mission] FAILED: {reason}");
    }

    /// <summary>Rank, salvage and saved records (brief M4: ratings, results screen, save/load).</summary>
    void FinishMission(bool won)
    {
        var save = SaveSystem.Data;
        int kills = Kills;
        float quality = kills > 0 ? (clean * 1f + good * 0.6f + weak * 0.25f) / Mathf.Max(1, clean + good + weak) : 0f;
        float par = parSeconds > 0f ? parSeconds : titansToKill * 45f;   // seconds
        float timeScore = Mathf.Clamp01(par / Mathf.Max(1f, missionTime));
        float score = quality * 0.5f + timeScore * 0.3f + (deaths == 0 ? 0.2f : deaths == 1 ? 0.1f : 0f);
        rank = !won ? "-" : score > 0.85f ? "S" : score > 0.7f ? "A" : score > 0.5f ? "B" : "C";
        if (won && !string.IsNullOrEmpty(RankOverride)) rank = RankOverride;
        float recordTime = TimeOverride > 0f ? TimeOverride : missionTime;

        salvageEarned = kills * 10 + clean * 15 + good * 8 + (won ? 50 + Mathf.RoundToInt(timeScore * 50f) : 0);
        if (!won) salvageEarned /= 2;

        save.salvage += salvageEarned;
        lastRewards = Profile.MissionFinished(won, kills, clean, rank, missionType.ToString().StartsWith("Boss") || missionType == MissionType.Hearts || missionType == MissionType.LastLight, salvageEarned);
        save.totalKills += kills;
        save.cleanKills += clean;
        save.deaths += deaths;
        if (won)
        {
            var rec = save.Record(missionName);
            rec.timesCompleted++;
            newBest = rec.bestTime < 0f || recordTime < rec.bestTime;
            if (newBest) rec.bestTime = recordTime;
            if (string.IsNullOrEmpty(rec.bestRank) || string.CompareOrdinal(RankOrder(rank), RankOrder(rec.bestRank)) < 0) rec.bestRank = rank;
        }
        SaveSystem.Save();
        if (logEvents) Debug.Log($"[Mission] finished won={won} rank={rank} salvage+{salvageEarned} (total {save.salvage}) clean {clean} good {good} weak {weak} deaths {deaths}");
    }

    static string BestText(SaveSystem.SaveData d, string mission)
    {
        foreach (var r in d.missions)
            if (r.mission == mission && r.bestTime > 0f) return $"   (best {r.bestRank}, {(int)r.bestTime / 60}:{(int)r.bestTime % 60:00})";
        return "";
    }

    // ------------------------------------------------------------------ start menu

    const float MenuW = 1280f, MenuH = 800f;

    /// <summary>
    /// The start menu, laid out on a fixed 1280 x 800 page scaled to fit the screen, so its text never
    /// wraps into or overlaps other text at any resolution. Every option is a card you can click or pick by number.
    /// </summary>
    void DrawMainPage(SaveSystem.SaveData rec)
    {
        int done = 0; foreach (var pt in Primals) if (pt.ready && BestText(rec, pt.mission) != "") done++;
        // Two columns: the story on the left, challenges and boss fights on the right.
        float cw = 590f, ch = 50f, gap = 4f, colGap = 24f, x = (MenuW - cw * 2f - colGap) * 0.5f, x2 = x + cw + colGap, y0 = 206f, y = y0;
        var head = new GUIStyle(GUI.skin.label) { fontSize = 14, fontStyle = FontStyle.Bold, wordWrap = false, clipping = TextClipping.Clip };
        GUI.color = new Color(0.62f, 0.62f, 0.62f);
        GUI.Label(new Rect(x, y0 - 22f, cw, 20f), "STORY", head);
        GUI.Label(new Rect(x2, y0 - 22f, cw, 20f), "STORY: THE FINAL ACTS", head);
        GUI.color = Color.white;
        if (MenuCard(new Rect(x, y, cw, ch), "1", "Act 1-1", "Training at the Drill Yard", "Hooks, gas, swinging and the lock-on strike.", LockText(MissionType.Training, Best(rec, TrainingYard.MissionName)), Open(MissionType.Training)))
            ConfigureMission(MissionType.Training);
        y += ch + gap;
        if (MenuCard(new Rect(x, y, cw, ch), "2", "Act 1-2", "First Breach", "Titans are through the wall. Kill 8 of them.", LockText(MissionType.ClearDistrict, Best(rec, "Ashmarch: Clear the District")), Open(MissionType.ClearDistrict)))
            ConfigureMission(MissionType.ClearDistrict);
        y += ch + gap;
        if (MenuCard(new Rect(x, y, cw, ch), "3", "Act 2-1", "Beyond the Ringwall", "Ride out, find the lost supplies, back by sundown.", LockText(MissionType.Expedition1, Best(rec, Expedition.MissionName)), Open(MissionType.Expedition1)))
            ConfigureMission(MissionType.Expedition1);
        y += ch + gap;
        if (MenuCard(new Rect(x, y, cw, ch), "4", "Act 2-2", "The Weaver's Forest", "Something swings between the giant trees.", LockText(MissionType.Expedition2, Best(rec, GreenwakeHunt.MissionName)), Open(MissionType.Expedition2)))
            ConfigureMission(MissionType.Expedition2);
        y += ch + gap;
        if (MenuCard(new Rect(x, y, cw, ch), "5", "Act 2-3", "Stand at the Old Outpost", "The Tide comes out of the plains at dusk.", LockText(MissionType.Expedition3, Best(rec, OutpostStand.MissionName)), Open(MissionType.Expedition3)))
            ConfigureMission(MissionType.Expedition3);
        y += ch + gap;
        if (MenuCard(new Rect(x, y, cw, ch), "6", "Act 3-1", "The Drowned City", "Towers in a flooded valley. Never touch the water.", LockText(MissionType.Sunken1, Best(rec, DrownedCity.MissionName)), Open(MissionType.Sunken1)))
            ConfigureMission(MissionType.Sunken1);
        y += ch + gap;
        if (MenuCard(new Rect(x, y, cw, ch), "7", "Act 3-2", "The Traitor's Nape", "Find Rhea in the mist. Find out what she is.", LockText(MissionType.Sunken2, Best(rec, HollowReveal.MissionName)), Open(MissionType.Sunken2)))
            ConfigureMission(MissionType.Sunken2);
        y += ch + gap;
        if (MenuCard(new Rect(x, y, cw, ch), "I", "Act 3-3", "Inheritance", "Rhea's heart is yours. Become the Hollow.", LockText(MissionType.Inheritance, Best(rec, "Act 3: Inheritance")), Open(MissionType.Inheritance)))
            ConfigureMission(MissionType.Inheritance);
        y += ch + gap;
        y = y0;
        if (MenuCard(new Rect(x2, y, cw, ch), "B", "Act 4-1", "The Bonefields", "The last expedition. The Sovereign's lair.", LockText(MissionType.Bones1, Best(rec, AshMarch.MissionName)), Open(MissionType.Bones1)))
            ConfigureMission(MissionType.Bones1);
        y += ch + gap;
        if (MenuCard(new Rect(x2, y, cw, ch), "H", "Act 4-2", "Nine Hearts", "Wake the Sovereign on your ground, not theirs.", LockText(MissionType.Hearts, Best(rec, StoryAct4.HeartsName)), Open(MissionType.Hearts)))
            ConfigureMission(MissionType.Hearts);
        y += ch + gap;
        if (MenuCard(new Rect(x2, y, cw, ch), "L", "Act 5", "Last Light", "The siege of Halvard. The final battle.", LockText(MissionType.LastLight, Best(rec, StoryAct5.MissionName)), Open(MissionType.LastLight)))
            ConfigureMission(MissionType.LastLight);
        y += ch + gap + 26f;
        GUI.color = new Color(0.62f, 0.62f, 0.62f);
        GUI.Label(new Rect(x2, y - 22f, cw, 20f), "CHALLENGES AND BOSSES", head);
        GUI.color = Color.white;
        if (MenuCard(new Rect(x2, y, cw, ch), "8", "CHALLENGE", "Hold the Line", "Survive 4 minutes of endless titans.", LockText(MissionType.HoldTheLine, Best(rec, "Ashmarch: Hold the Line")), Open(MissionType.HoldTheLine)))
            ConfigureMission(MissionType.HoldTheLine);
        y += ch + gap;
        if (MenuCard(new Rect(x2, y, cw, ch), "9", "CHALLENGE", "Night Hunt", "Hunt 6 titans in the dark.", LockText(MissionType.NightHunt, Best(rec, "Ashmarch: Night Hunt")), Open(MissionType.NightHunt)))
            ConfigureMission(MissionType.NightHunt);
        y += ch + gap;
        if (MenuCard(new Rect(x2, y, cw, ch), "0", "CHALLENGE", "Gear Trials", "A timed run through the city's gates.", LockText(MissionType.GearTrials, Best(rec, GearTrials.MissionName)), Open(MissionType.GearTrials)))
            ConfigureMission(MissionType.GearTrials);
        y += ch + gap;
        if (MenuCard(new Rect(x2, y, cw, ch), "C", "CHALLENGE", "The Salt Coast", "Titans walk out of the sea. Light the beacon, hold the beach.", LockText(MissionType.CoastPatrol, Best(rec, CoastPatrol.MissionName)), Open(MissionType.CoastPatrol)))
            ConfigureMission(MissionType.CoastPatrol);
        y += ch + gap;
        if (MenuCard(new Rect(x2, y, cw, ch), "P", "BOSS FIGHTS", "Primal Titans", "Nine titans, each with a power to read.", Open(MissionType.BossGlass) ? $"{done} of 9 felled" : "After Act 1-2", Open(MissionType.BossGlass)))
            primalPage = true;

        var foot = new GUIStyle(GUI.skin.label) { fontSize = 16, alignment = TextAnchor.MiddleCenter, wordWrap = false, clipping = TextClipping.Clip };
        GUI.color = new Color(0.8f, 0.8f, 0.8f);
        GUI.Label(new Rect(0, 690, MenuW, 26), $"Titans killed  {rec.totalKills}        Difficulty  {Profile.DifficultyNames[Profile.Difficulty]}", foot);
        GUI.color = new Color(0.55f, 0.55f, 0.55f);
        GUI.Label(new Rect(0, 716, MenuW, 22), "Click: hooks    Right-click: slash    Hold right-click: lock-on strike    H in game: all controls", new GUIStyle(foot) { fontSize = 14 });
        GUI.Label(new Rect(0, 738, MenuW, 22), "Pick with the number keys or click a card", new GUIStyle(foot) { fontSize = 14 });
        GUI.color = Color.white;
    }

    void DrawPrimalPage(SaveSystem.SaveData rec)
    {
        var head = new GUIStyle(GUI.skin.label) { fontSize = 24, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false, clipping = TextClipping.Clip };
        GUI.color = new Color(1f, 0.75f, 0.6f);
        GUI.Label(new Rect(0, 196, MenuW, 34), "PRIMAL TITANS", head);
        GUI.color = Color.white;
        float cw = 380f, ch = 118f, gx = 16f, gy = 14f, x0 = (MenuW - (cw * 3f + gx * 2f)) * 0.5f, y0 = 244f;
        for (int i = 0; i < Primals.Length; i++)
        {
            var pt = Primals[i];
            Rect r = new Rect(x0 + (i % 3) * (cw + gx), y0 + (i / 3) * (ch + gy), cw, ch);
            bool picked = MenuCard(r, (i + 1).ToString(), i == Primals.Length - 1 ? "FINAL BOSS" : "PRIMAL TITAN", pt.name, pt.ready ? Capitalise(pt.power) : "Not yet sighted.", pt.ready ? LockText(pt.type, Best(rec, pt.mission)) : "", pt.ready && Open(pt.type), true);
            if (picked && pt.ready && Open(pt.type)) ConfigureMission(pt.type);
        }
        var back = new Rect((MenuW - 220f) * 0.5f, 660f, 220f, 44f);
        if (MenuCard(back, "Esc", "", "Back", "", "", true, false, true)) primalPage = false;
    }

    static string Capitalise(string t) => string.IsNullOrEmpty(t) ? t : char.ToUpper(t[0]) + t.Substring(1) + (t.EndsWith(")") || t.EndsWith(".") ? "" : ".");

    static string Best(SaveSystem.SaveData d, string mission)
    {
        foreach (var r in d.missions)
            if (r.mission == mission && r.bestTime > 0f) return $"Best  {r.bestRank}  ·  {(int)r.bestTime / 60}:{(int)r.bestTime % 60:00}";
        return "";
    }

    /// <summary>One menu option: number badge, small tag, name, a line of description and a best result. Returns true when clicked.</summary>
    bool MenuCard(Rect r, string key, string tag, string name, string desc, string right, bool enabled, bool tall = false, bool compact = false)
    {
        bool hover = enabled && r.Contains(Event.current.mousePosition);
        GUI.color = hover ? new Color(0.62f, 0.12f, 0.1f, 0.55f) : new Color(1f, 1f, 1f, enabled ? 0.07f : 0.03f);
        GUI.DrawTexture(r, white);
        GUI.color = enabled ? new Color(0.62f, 0.12f, 0.1f) : new Color(0.3f, 0.3f, 0.3f);
        GUI.DrawTexture(new Rect(r.x, r.y, 4f, r.height), white);   // crimson edge

        float badge = compact ? 30f : 44f;
        float by = compact ? r.y + (r.height - badge) * 0.5f : r.y + Mathf.Min(14f, (r.height - badge) * 0.5f);
        GUI.color = enabled ? new Color(1f, 0.82f, 0.4f) : new Color(0.4f, 0.4f, 0.4f);
        var keyStyle = new GUIStyle(GUI.skin.label) { fontSize = key.Length > 1 ? 13 : 22, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false, clipping = TextClipping.Clip };
        GUI.DrawTexture(new Rect(r.x + 16f, by, badge, badge), white);
        GUI.color = Color.black;
        GUI.Label(new Rect(r.x + 16f, by, badge, badge), key, keyStyle);

        float tx = r.x + 16f + badge + 16f, tw = r.xMax - tx - 14f;
        var single = new GUIStyle(GUI.skin.label) { wordWrap = false, clipping = TextClipping.Clip, alignment = TextAnchor.MiddleLeft };
        if (compact)
        {
            GUI.color = Color.white;
            GUI.Label(new Rect(tx, r.y, tw, r.height), name, new GUIStyle(single) { fontSize = 20, fontStyle = FontStyle.Bold });
            GUI.color = Color.white;
            return enabled && GUI.Button(r, GUIContent.none, GUIStyle.none);
        }
        float rightW = string.IsNullOrEmpty(right) ? 0f : (tall ? 0f : 170f);
        GUI.color = new Color(0.62f, 0.62f, 0.62f);
        bool slim = r.height < 64f && !tall;   // story cards are packed tight: three lines that must not overlap
        GUI.Label(new Rect(tx, r.y + (slim ? 1f : 6f), tw - rightW, slim ? 13f : 18f), tag, new GUIStyle(single) { fontSize = slim ? 10 : 12, fontStyle = FontStyle.Bold });
        GUI.color = enabled ? Color.white : new Color(0.5f, 0.5f, 0.5f);
        GUI.Label(new Rect(tx, r.y + (slim ? 11f : 22f), tw - rightW, slim ? 22f : 28f), name, new GUIStyle(single) { fontSize = slim ? 18 : 22, fontStyle = FontStyle.Bold });
        GUI.color = enabled ? new Color(0.78f, 0.78f, 0.78f) : new Color(0.45f, 0.45f, 0.45f);
        if (tall)
        {
            GUI.Label(new Rect(r.x + 16f, r.y + 62f, r.width - 30f, 34f), desc, new GUIStyle(GUI.skin.label) { fontSize = 14, wordWrap = true, clipping = TextClipping.Clip, alignment = TextAnchor.UpperLeft });
            if (!string.IsNullOrEmpty(right))
            {
                GUI.color = new Color(1f, 0.82f, 0.4f);
                GUI.Label(new Rect(r.x + 16f, r.yMax - 24f, r.width - 30f, 20f), right, new GUIStyle(single) { fontSize = 13, fontStyle = FontStyle.Bold });
            }
        }
        else
        {
            GUI.Label(new Rect(tx, r.y + (slim ? r.height - 18f : Mathf.Min(48f, r.height - 21f)), tw - rightW, slim ? 17f : 22f), desc, new GUIStyle(single) { fontSize = slim ? 13 : 15 });
            if (rightW > 0f)
            {
                GUI.color = new Color(1f, 0.82f, 0.4f);
                GUI.Label(new Rect(r.xMax - rightW - 14f, r.y, rightW, r.height), right, new GUIStyle(single) { fontSize = 15, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleRight });
            }
        }
        GUI.color = Color.white;
        return enabled && GUI.Button(r, GUIContent.none, GUIStyle.none);
    }

    static string RankOrder(string r) => r == "S" ? "0" : r == "A" ? "1" : r == "B" ? "2" : r == "C" ? "3" : "9";

    // ------------------------------------------------------------------ HUD

    void OnGUI()
    {
        float w = Screen.width, h = Screen.height;
        var label = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperRight };
        var big = new GUIStyle(GUI.skin.label) { fontSize = 44, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        var mid = new GUIStyle(big) { fontSize = 20, fontStyle = FontStyle.Normal };

        // The start menu is drawn above every other piece of HUD, on its own: nothing else shows through.
        GUI.depth = selecting ? -1000 : 0;
        if (selecting) { DrawMenu(w, h); return; }

        // Top-right tracker.
        GUI.color = new Color(0f, 0f, 0f, 0.5f);
        GUI.DrawTexture(new Rect(w - 290f, 12f, 278f, 70f), white);
        GUI.color = Color.white;
        if (Scripted)
        {
            GUI.Label(new Rect(w - 300f, 16f, 280f, 44f), TrackerText, new GUIStyle(label) { fontSize = 15, wordWrap = true });
        }
        else
        {
            GUI.Label(new Rect(w - 300f, 16f, 280f, 24f), missionType == MissionType.HoldTheLine ? $"HOLD  {Mathf.Max(0f, holdSeconds - missionTime):0}s   KILLS {Kills}" : $"TITANS  {Kills} / {titansToKill}", label);
            GUI.Label(new Rect(w - 300f, 38f, 280f, 24f), $"LIVES  {new string('|', Mathf.Max(0, LivesLeft))}", label);
        }
        GUI.Label(new Rect(w - 300f, 58f, 280f, 24f), $"{(int)missionTime / 60:0}:{(int)missionTime % 60:00}", new GUIStyle(label) { fontStyle = FontStyle.Normal, fontSize = 15 });

        if (briefingTimer > 0f && !Won && !Lost)
        {
            float a = Mathf.Clamp01(briefingTimer) * Mathf.Clamp01((9f - briefingTimer) * 2f);
            float bw = Mathf.Min(720f, w - 40f), bx = (w - bw) * 0.5f, by = h - 150f;
            GUI.color = new Color(0f, 0f, 0f, 0.65f * a);
            GUI.DrawTexture(new Rect(bx, by, bw, 90f), white);
            GUI.color = new Color(0.9f, 0.3f, 0.25f, a);
            GUI.Label(new Rect(bx + 14f, by + 8f, bw, 22f), "COMMANDER ILSE MARROW", new GUIStyle(GUI.skin.label) { fontSize = 14, fontStyle = FontStyle.Bold });
            GUI.color = new Color(1f, 1f, 1f, a);
            GUI.Label(new Rect(bx + 14f, by + 30f, bw - 28f, 60f), Briefing(), new GUIStyle(GUI.skin.label) { fontSize = 16, wordWrap = true });
            GUI.color = Color.white;
        }

        if (bannerTimer > 0f && !Won && !Lost)
        {
            float a = Mathf.Clamp01(bannerTimer);
            GUI.color = new Color(1f, 1f, 1f, a);
            float bannerY = Scripted ? h * 0.3f : h * 0.2f;   // below the boss bar on boss fights
            GUI.Label(new Rect(0, bannerY, w, 60f), missionName.ToUpper(), new GUIStyle(big) { fontSize = 34 });
            GUI.Label(new Rect(0, bannerY + 50f, w, 30f), Scripted ? bannerSubtitle : missionType == MissionType.HoldTheLine ? $"Survive {holdSeconds / 60f:0} minutes." : $"Kill {titansToKill} titans. Aim for the nape.", mid);
            GUI.color = Color.white;
        }

        if (Won || Lost)
        {
            GUI.color = new Color(0f, 0f, 0f, 0.75f);
            GUI.DrawTexture(new Rect(0, 0, w, h), white);
            GUI.color = Won ? new Color(1f, 0.85f, 0.35f) : new Color(0.9f, 0.2f, 0.15f);
            GUI.Label(new Rect(0, h * 0.32f, w, 60f), Won ? resultTitle : "MISSION FAILED", big);
            GUI.color = Color.white;
            if (Lost && failReason.Length > 0) GUI.Label(new Rect(0, h * 0.32f + 40f, w, 30f), failReason, mid);
            GUI.Label(new Rect(0, h * 0.32f + 75f, w, 30f), $"Titans killed: {Kills}    Time: {(int)missionTime / 60}:{(int)missionTime % 60:00}    Lives left: {Mathf.Max(0, LivesLeft)}", mid);
            if (Won) GUI.Label(new Rect(0, h * 0.32f + 105f, w, 30f), ResultExtra.Length > 0 ? ResultExtra : $"Cuts: {clean} clean, {good} good, {weak} weak", mid);
            if (Won)
            {
                GUI.color = new Color(1f, 0.85f, 0.35f);
                GUI.Label(new Rect(0, h * 0.32f + 140f, w, 50f), $"RANK {rank}" + (newBest ? "   NEW BEST TIME!" : ""), new GUIStyle(big) { fontSize = 32 });
                GUI.color = Color.white;
            }
            DrawRewards(w, h * 0.32f + 188f, mid);
            GUI.color = new Color(0.8f, 0.8f, 0.8f);
            GUI.Label(new Rect(0, h * 0.32f + 300f, w, 30f), Application.isMobilePlatform || TouchInput.Active ? "Tap to continue" : "Press R to continue", mid);
            GUI.color = Color.white;
        }
    }
}
