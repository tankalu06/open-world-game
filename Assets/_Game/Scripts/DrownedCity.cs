using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Act 3, Mission 1: "The Drowned City". Kesh the Ferryman guides the squad over the pass to the Sunken City, where
/// Tobin's maps say the titans' tracks lead. Swing out over the water (never touch it), find the three things the
/// city has kept hidden, and get back to the rim. Rhea goes quiet halfway through.
///
/// Objectives: ride to the overlook; swing to a tower; find the ledger, the relief and the vault; return to the rim.
/// Titans wade through the flooded streets. Falling in the water kills you; you come back at the last tower you stood on.
/// </summary>
public class DrownedCity : MonoBehaviour
{
    public const string MissionName = "Act 3: The Drowned City";
    public static readonly string[] Steps = { "Ride to the overlook", "Swing out to a tower. Don't touch the water", "Find what the city is hiding", "Get back to the rim" };
    public int Step { get; private set; } = -1;
    public int Found { get; private set; }
    public static DrownedCity Current;
    readonly bool[] got = new bool[3];
    MissionDirector md; PlayerController player; PlayerHealth health; Horse horse;
    float elapsed, lineTimer; string line = "", who = ""; Color lineCol = Color.white;
    Vector3 checkpoint;
    readonly List<TitanBody> titans = new List<TitanBody>();
    public int Drownings { get; private set; }

    public void Begin(MissionDirector director, PlayerController p)
    {
        md = director; player = p; health = p.GetComponent<PlayerHealth>(); Current = this;
        SunkenCity.Build();
        TitanAI.GroundAt = SunkenCity.Height;
        TitanAI.AreaCentre = SunkenCity.Origin; TitanAI.AreaHalfSize = new Vector2(380f, 380f);
        Horse.NoGoBelow = SunkenCity.WaterLevel + 0.3f;
        var dn = FindFirstObjectByType<DayNightCycle>();
        if (dn != null) { dn.cycle = false; dn.SetHour(7.2f); }
        checkpoint = SunkenCity.RimStart + Vector3.up * 0.3f;
        player.Body.linearVelocity = Vector3.zero;
        player.Body.position = checkpoint; player.transform.position = checkpoint; Physics.SyncTransforms();
        player.SetSpawn(checkpoint);
        horse = Horse.Spawn(SunkenCity.RimStart + new Vector3(4f, 0f, 3f), Vector3.forward);
        var cam = FindAnyObjectByType<PlayerCamera>(); if (cam != null) cam.SetYaw(0f, 4f);
        // titans wading in the streets
        for (int i = 0; i < 4; i++)
        {
            float a = i * Mathf.PI * 0.5f + 0.4f, r = Random.Range(140f, 300f);
            Vector3 q = SunkenCity.Origin + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r); q.y = SunkenCity.Height(q);
            var b = md.SpawnTitanAt(q); if (b != null) titans.Add(b);
        }
        Cutscene.Play(StoryAct3.DrownedIntro(), SunkenCity.Origin + new Vector3(0f, 30f, -150f), () => { Step = 0; Say(StoryAct3.Kesh, "Kesh the Ferryman", "Lookout's at the edge of the plateau, north. Don't ride off it. Water down there doesn't give things back."); });
        Debug.Log("[DrownedCity] begun");
    }

    void OnDestroy()
    {
        if (Current == this) Current = null;
        if (mistCam != null) { mistCam.clearFlags = savedClear; mistCam.backgroundColor = savedBg; }
        if (savedReflection >= 0f) RenderSettings.reflectionIntensity = savedReflection;
        TitanAI.GroundAt = null; TitanAI.AreaHalfSize = Vector2.zero; Horse.NoGoBelow = -9999f;
        if (horse != null) Destroy(horse.gameObject);
        TouchInput.HorseButtons = false;
        SunkenCity.Destroy();
    }

    void Say(Color c, string speaker, string text, float t = 7f) { line = text; who = speaker; lineCol = c; lineTimer = t; }

    float savedReflection = -1f; CameraClearFlags savedClear; Color savedBg; Camera mistCam;
    void LateUpdate()
    {
        // Valley mist: thick, cold, faintly green, and it swallows the sky too (no clear blue hole overhead,
        // and the water reflects the mist, not a sunny sky it can't see).
        RenderSettings.fogDensity = Mathf.Lerp(0.0032f, 0.004f, DayNightCycle.Night);
        Color mist = Color.Lerp(new Color(0.56f, 0.62f, 0.60f), new Color(0.07f, 0.09f, 0.11f), DayNightCycle.Night);
        RenderSettings.fogColor = mist;
        if (savedReflection < 0f) savedReflection = RenderSettings.reflectionIntensity;
        RenderSettings.reflectionIntensity = 0.3f;
        var cam = Camera.main;
        if (cam != null)
        {
            if (mistCam != cam) { mistCam = cam; savedClear = cam.clearFlags; savedBg = cam.backgroundColor; }
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = mist;
        }
    }

    void Update()
    {
        if (md == null || Step < 0 || md.Won || md.Lost) return;
        float dt = Time.deltaTime; elapsed += dt; lineTimer -= dt;
        Vector3 pp = player.transform.position;
        // The water: anyone who touches it is pulled under. Come back at the last tower you stood on.
        if (health != null && !health.IsDead && !Horse.Ridden && pp.y < SunkenCity.WaterLevel + 0.15f && SunkenCity.Height(pp) < SunkenCity.WaterLevel - 0.5f)
        {
            Drownings++;
            SteamFX.Burst(new Vector3(pp.x, SunkenCity.WaterLevel, pp.z), 2.5f, 40, new Color(0.7f, 0.8f, 0.8f, 0.8f));
            SoundFX.Play(SoundFX.Clip.Thud, pp, 0.8f, 0.6f);
            // Pulled under, then dragged back up onto the last safe ground, hurt (a life is only lost if this finishes you).
            foreach (var hk in player.GetComponentsInChildren<GrappleHook>()) hk.Release();
            player.Body.linearVelocity = Vector3.zero;
            player.Body.position = checkpoint; player.transform.position = checkpoint; Physics.SyncTransforms();
            health.TakeHit(30f, Vector3.zero, "The water took you. Never touch it.");
            CameraShake.Add(0.4f);
            Debug.Log($"[DrownedCity] drowned at {pp - SunkenCity.Origin}");
        }
        // Checkpoints: any tower top you land on.
        if (player.Grounded && pp.y > SunkenCity.WaterLevel + 6f)
            foreach (var t in SunkenCity.TowerTops) if (Vector3.Distance(pp, t) < 9f) { checkpoint = pp + Vector3.up * 0.5f; break; }
        switch (Step)
        {
            case 0:
                if (Flat(pp - SunkenCity.Overlook) < 18f) { Advance(); Say(StoryAct3.Tobin, "Tobin", "There. Every titan track we've followed for a month ends in that water. Rhea, you're on the left flank. Rhea?"); }
                break;
            case 1:
                if (player.Grounded && pp.y > SunkenCity.WaterLevel + 8f && Flat(pp - SunkenCity.Origin) < 450f) { Advance(); Say(StoryAct3.Kesh, "Kesh the Ferryman", "Three places the old scholars kept their secrets. The high tower, the carvings by the dome, and the dome itself. Lamps still burn there. Ask yourself who lights them."); }
                break;
            case 2:
                for (int i = 0; i < SunkenCity.Clues.Count && i < 3; i++)
                    if (!got[i] && Vector3.Distance(pp, SunkenCity.Clues[i]) < 4.5f)
                    {
                        got[i] = true; Found++;
                        Say(i == 0 ? StoryAct3.Tobin : i == 1 ? StoryAct3.Nyra : StoryAct3.Marrow, i == 0 ? "Tobin" : i == 1 ? "Nyra Quell" : "Commander Ilse Marrow", StoryAct3.ClueLine(i), 9f);
                        Debug.Log($"[DrownedCity] found {SunkenCity.ClueNames[i]}");
                    }
                if (Found >= 3) { Advance(); Say(StoryAct3.Brannoc, "Brannoc Hale", "That's enough. Back to the rim, all of you. And somebody find Rhea. She was right behind me."); }
                break;
            case 3:
                if (Flat(pp - SunkenCity.Overlook) < 25f && pp.y > SunkenCity.WaterLevel + 15f)
                {
                    Advance();
                    md.RankOverride = Drownings == 0 ? (elapsed < 600f ? "S" : "A") : Drownings < 3 ? "B" : "C";
                    md.TimeOverride = elapsed;
                    md.ResultExtra = Drownings == 0 ? "Never touched the water." : $"The water took you {Drownings} time{(Drownings == 1 ? "" : "s")}.";
                    md.CompleteScripted(true, "Back on the rim");
                    Cutscene.Play(StoryAct3.DrownedOutro(), SunkenCity.Overlook + new Vector3(0f, 6f, -10f));
                }
                break;
        }
        md.TrackerText = Step < Steps.Length ? $"ACT 3  {Step + 1}/{Steps.Length}\n{Steps[Step]}{(Step == 2 ? $"  ({Found}/3)" : "")}" : "";
    }

    void Advance() { Step++; Debug.Log($"[DrownedCity] step {Step}: {(Step < Steps.Length ? Steps[Step] : "done")} at {elapsed:0}s"); }
    static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }

    public Vector3? Target
    {
        get
        {
            switch (Step)
            {
                case 0: return SunkenCity.Overlook + Vector3.up * 2f;
                case 1: { Vector3 best = SunkenCity.TowerTops[0]; float bd = float.MaxValue; foreach (var t in SunkenCity.TowerTops) { float d = Vector3.Distance(t, player.transform.position); if (d < bd) { bd = d; best = t; } } return best + Vector3.up; }
                case 2: { for (int i = 0; i < 3; i++) if (!got[i]) return SunkenCity.Clues[i] + Vector3.up * 1.5f; return null; }
                case 3: return SunkenCity.Overlook + Vector3.up * 2f;
            }
            return null;
        }
    }

    GUIStyle mk, say, whoS;
    void OnGUI()
    {
        if (Step < 0 || Step >= Steps.Length || InputReader.MenuOpen || Cutscene.Playing) return;
        float h = Screen.height, w = Screen.width;
        if (mk == null) { mk = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperCenter, fontStyle = FontStyle.Bold }; say = new GUIStyle(GUI.skin.label) { wordWrap = true }; whoS = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold }; }
        mk.fontSize = Mathf.RoundToInt(h * 0.022f); say.fontSize = Mathf.RoundToInt(h * 0.024f); whoS.fontSize = Mathf.RoundToInt(h * 0.022f);
        var cam = Camera.main; Vector3? tgt = Target;
        if (cam != null && tgt.HasValue)
        {
            Vector3 sp = cam.WorldToScreenPoint(tgt.Value);
            if (sp.z < 0f) { sp.x = w - sp.x; sp.y = 0f; }
            float m = h * 0.05f; sp.x = Mathf.Clamp(sp.x, m, w - m); float y = Mathf.Clamp(h - sp.y, m, h - m * 2f);
            float dist = Vector3.Distance(player.transform.position, tgt.Value);
            GUI.color = new Color(1f, 0.82f, 0.35f, 0.95f);
            GUI.Label(new Rect(sp.x - m * 2f, y - m * 0.5f, m * 4f, m), "◆", mk);
            GUI.Label(new Rect(sp.x - m * 2f, y + m * 0.2f, m * 4f, m), $"{dist:0} m", mk);
            GUI.color = Color.white;
        }
        if (lineTimer > 0f && line != "")
        {
            float bw = h * 1.15f, bh = h * 0.12f, bx = (w - bw) * 0.5f, by = h * 0.78f;
            GUI.color = new Color(0f, 0f, 0f, 0.55f * Mathf.Clamp01(lineTimer)); GUI.DrawTexture(new Rect(bx, by, bw, bh), Texture2D.whiteTexture);
            GUI.color = new Color(lineCol.r, lineCol.g, lineCol.b, Mathf.Clamp01(lineTimer));
            GUI.Label(new Rect(bx + h * 0.02f, by + h * 0.008f, bw, h * 0.035f), who.ToUpper(), whoS);
            GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp01(lineTimer));
            GUI.Label(new Rect(bx + h * 0.02f, by + h * 0.042f, bw - h * 0.04f, bh - h * 0.045f), line, say);
            GUI.color = Color.white;
        }
    }

    // auto-test
    public void TestTeleport(Vector3 p) { player.Body.linearVelocity = Vector3.zero; player.Body.position = p; player.transform.position = p; Physics.SyncTransforms(); }
}
