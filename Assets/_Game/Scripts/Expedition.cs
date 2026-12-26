using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Act 2, Mission 1: "Beyond the Ringwall", the corps' first expedition of the year (brief: "Expeditions (Acts 2-4):
/// leave through a gate, cross regions on horseback, complete objectives, and return before nightfall").
///
/// Objectives, in order:
///  1. Call your horse and mount up outside the Expedition Gate.
///  2. Ride across the Bare Plains to Hollowmere.
///  3. Recover the three lost supply crates in the ruins.
///  4. Reach the Old Outpost and light the signal fire on its tower.
///  5. Scout the Greenwake: reach the Hookwarden camp in the canopy, 58 m up a giant tree.
///  6. Return to the gate before nightfall.
/// Titans roam each region and come for you when they see you; on the plains there's nothing to hook, so you ride.
/// The day runs from 08:30 to 19:00 over about twenty minutes. Night still lets you finish, with a lower rank.
/// </summary>
public class Expedition : MonoBehaviour
{
    public const string MissionName = "Act 2: Beyond the Ringwall";
    public static readonly string[] Steps =
    {
        "Call your horse (G) and mount up (V)",
        "Ride to Hollowmere",
        "Recover the lost supply crates",
        "Light the signal fire at the Old Outpost",
        "Reach the camp in the Greenwake canopy",
        "Return to the gate before nightfall",
    };
    public int Step { get; private set; } = -1;
    public int CratesFound { get; private set; }
    public float Clock => hour;
    public static Expedition Current;

    MissionDirector md;
    PlayerController player;
    Horse horse;
    float hour = 8.5f, elapsed, hintTimer, lineTimer;
    string line = ""; Color lineColour = Color.white; string lineSpeaker = "";
    readonly bool[] got = new bool[3];
    readonly List<TitanBody> titans = new List<TitanBody>();
    bool fireLit, nightWarned;
    GameObject fireFx;
    const float HourPerSecond = 10.5f / (20f * 60f);   // 08:30 -> 19:00 in twenty minutes

    public void Begin(MissionDirector director, PlayerController p)
    {
        md = director; player = p; Current = this;
        Frontier.Build();
        // Titans walk the frontier's ground and stay inside it.
        TitanAI.GroundAt = Frontier.Height;
        TitanAI.AreaCentre = Frontier.Origin + new Vector3(0f, 0f, 800f);
        TitanAI.AreaHalfSize = new Vector2(600f, 800f);
        var dn = FindFirstObjectByType<DayNightCycle>();
        if (dn != null) { dn.cycle = false; dn.SetHour(hour); }
        // Start just outside the Expedition Gate, facing the plains.
        Vector3 start = Frontier.GateOutside + Vector3.up * 0.2f;
        player.Body.linearVelocity = Vector3.zero;
        player.transform.position = start;
        player.SetSpawn(start);
        horse = Horse.Spawn(Frontier.GateOutside + new Vector3(9f, 0f, 14f), Vector3.forward);
        var cam = FindAnyObjectByType<PlayerCamera>();
        if (cam != null) cam.SetYaw(0f, 8f);
        Step = -1;
        Cutscene.Play(StoryAct2.ExpeditionIntro(), Frontier.GateOutside + new Vector3(0f, 8f, 60f), () => { Step = 0; Say(StoryAct2.Marrow, "Commander Marrow", TouchInput.Active ? "Horses first. Whistle for yours with CALL, then HORSE to mount." : "Horses first. Whistle for yours: G. Mount with V."); });
        Debug.Log("[Expedition] begun");
    }

    void OnDestroy()
    {
        if (Current == this) Current = null;
        TitanAI.GroundAt = null; TitanAI.AreaHalfSize = Vector2.zero;
        if (horse != null) Destroy(horse.gameObject);
        TouchInput.HorseButtons = false;
        Frontier.Destroy();
    }

    void Say(Color c, string who, string text, float time = 6f) { line = text; lineSpeaker = who; lineColour = c; lineTimer = time; }

    void Update()
    {
        if (md == null || player == null || Step < 0) return;
        if (md.Won || md.Lost) return;
        float dt = Time.deltaTime;
        elapsed += dt;
        hour += dt * HourPerSecond * (hour > 19f ? 0.6f : 1f);
        var dn = FindFirstObjectByType<DayNightCycle>();
        if (dn != null) dn.SetHour(hour);
        lineTimer -= dt;
        Vector3 pp = player.transform.position;
        switch (Step)
        {
            case 0:
                if (Horse.Ridden) { Advance(); Say(StoryAct2.Tobin, "Tobin", "Hollowmere's due north along the old road. Nothing on the plains to hook, so stay in the saddle."); SpawnAround(Frontier.Origin + new Vector3(-60f, 0f, 300f), 2, 60f); }
                break;
            case 1:
                if (Flat(pp - Frontier.Village) < 70f) { Advance(); Say(StoryAct2.Nyra, "Nyra Quell", "Three crates went down with the last patrol. Red cloth on each. Find them, quick."); SpawnAround(Frontier.Village, 2, 90f); }
                break;
            case 2:
                for (int i = 0; i < Frontier.CratePoints.Count && i < 3; i++)
                    if (!got[i] && Flat(pp - Frontier.CratePoints[i]) < 3.5f && Mathf.Abs(pp.y - Frontier.CratePoints[i].y) < 3f)
                    {
                        got[i] = true; CratesFound++;
                        SoundFX.PlayFile("crate_pick", pp, 0.8f, 1f, 4f);
                        if (i < Frontier.Crates.Count && Frontier.Crates[i] != null) Frontier.Crates[i].gameObject.SetActive(false);
                        Say(StoryAct2.Pell, "Pell", CratesFound < 3 ? $"Gas canisters, blades... {CratesFound} of 3." : "That's all three. Rig spares and a field map. Bless whoever packed these.");
                    }
                if (CratesFound >= 3) { Advance(); Say(StoryAct2.Marrow, "Commander Marrow", "The Old Outpost is north-east. Climb the supply tower and light the signal fire so the wall knows we're alive."); SpawnAround(Frontier.Outpost, 2, 80f); }
                break;
            case 3:
                if (!fireLit && Vector3.Distance(pp, Frontier.SignalFire) < 5f) LightFire();
                if (fireLit) { Advance(); Say(StoryAct2.Brannoc, "Brannoc Hale", "Ha! They'll see that from the Ringwall. Now the Greenwake. Up into the canopy: the old camp's on the big one by the road."); SpawnAround(Frontier.Haven - Vector3.up * 58f, 3, 120f); }
                break;
            case 4:
                if (Vector3.Distance(pp, Frontier.Haven) < 11.5f && pp.y > Frontier.Haven.y - 2f && player.Grounded) { Advance(); Say(StoryAct2.Tobin, "Tobin", "From up here... the tracks all lead east, towards the Sunken City. That's not wandering. That's a march. We need to get this back to Marrow, before dark."); }
                break;
            case 5:
                if (Flat(pp - Frontier.GateInside) < 14f || (Flat(pp - Frontier.GateOutside) < 16f && pp.z - Frontier.Origin.z < 30f))
                {
                    Advance();
                    bool beforeDark = hour < 19f;
                    md.RankOverride = beforeDark ? (elapsed < 900f ? "S" : "A") : "B"; md.TimeOverride = elapsed; md.ResultExtra = beforeDark ? "Back before nightfall." : "Back after dark. Marrow says nothing, which is worse.";
                    md.CompleteScripted(true, "Expedition complete");
                    Cutscene.Play(StoryAct2.ExpeditionOutro(beforeDark), Frontier.GateOutside + new Vector3(0f, 10f, 30f));
                }
                break;
        }
        if (!nightWarned && hour > 18.2f && Step < 6) { nightWarned = true; Say(StoryAct2.Marrow, "Commander Marrow", "Sun's going. Titans slow down in the dark, but so do we. Head for the gate."); }
        // keep a few titans around the current objective
        titans.RemoveAll(t => t == null || t.IsDead);
        hintTimer -= dt;
    }

    void LateUpdate()
    {
        if (Step < 0) return;
        // Out here the air is clearer than over the smoky city: thin the haze so the mountains read as mountains.
        if (RenderSettings.fogMode != FogMode.Linear) RenderSettings.fogDensity = Mathf.Lerp(0.00062f, 0.0016f, DayNightCycle.Night);
        else RenderSettings.fogEndDistance = Mathf.Max(RenderSettings.fogEndDistance, 1400f);
    }

    void Advance() { Step++; Debug.Log($"[Expedition] step {Step}: {(Step < Steps.Length ? Steps[Step] : "done")} at {elapsed:0}s, {hour:0.0}h"); }

    static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }

    void SpawnAround(Vector3 centre, int count, float radius)
    {
        int alive = 0; foreach (var t in titans) if (t != null && !t.IsDead) alive++;
        for (int i = 0; i < count && alive < 5; i++)
        {
            Vector2 r = Random.insideUnitCircle.normalized * Random.Range(radius * 0.5f, radius);
            Vector3 p = centre + new Vector3(r.x, 0f, r.y); p.y = Frontier.Height(p);
            if (Vector3.Distance(p, player.transform.position) < 45f) p += (p - player.transform.position).normalized * 40f;
            p.y = Frontier.Height(p);
            var b = md.SpawnTitanAt(p);
            if (b != null) { titans.Add(b); alive++; }
        }
    }

    void LightFire()
    {
        fireLit = true;
        SoundFX.PlayFile("fire_whoosh", Frontier.SignalFire, 1f, 1f, 12f);
        fireFx = new GameObject("SignalFire");
        fireFx.transform.position = Frontier.SignalFire;
        var ps = fireFx.AddComponent<ParticleSystem>();
        var main = ps.main; main.startLifetime = 1.2f; main.startSpeed = 3f; main.startSize = new ParticleSystem.MinMaxCurve(0.8f, 1.8f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.65f, 0.2f), new Color(1f, 0.35f, 0.08f)); main.maxParticles = 400;
        var em = ps.emission; em.rateOverTime = 120f;
        var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 12f; sh.radius = 0.7f;
        sh.rotation = new Vector3(-90f, 0f, 0f);
        var col = ps.colorOverLifetime; col.enabled = true;
        var grad = new Gradient(); grad.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.8f, 0.4f), 0f), new GradientColorKey(new Color(0.5f, 0.15f, 0.05f), 1f) }, new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) });
        col.color = grad;
        var rend = fireFx.GetComponent<ParticleSystemRenderer>();
        rend.sharedMaterial = SteamFX.SoftMaterial(false);
        var light = fireFx.AddComponent<Light>(); light.type = LightType.Point; light.color = new Color(1f, 0.6f, 0.3f); light.range = 40f; light.intensity = 3f;
        // a smoke column that the city can see
        var smoke = new GameObject("SignalSmoke"); smoke.transform.SetParent(fireFx.transform, false); smoke.transform.localPosition = Vector3.up * 2f;
        var sp = smoke.AddComponent<ParticleSystem>();
        var sm = sp.main; sm.startLifetime = 9f; sm.startSpeed = 6f; sm.startSize = new ParticleSystem.MinMaxCurve(3f, 6f); sm.startColor = new Color(0.25f, 0.24f, 0.23f, 0.5f); sm.maxParticles = 600;
        var se = sp.emission; se.rateOverTime = 25f;
        var ss = sp.shape; ss.shapeType = ParticleSystemShapeType.Cone; ss.angle = 8f; ss.rotation = new Vector3(-90f, 0f, 0f);
        var sz = sp.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 2.5f));
        var sr = smoke.GetComponent<ParticleSystemRenderer>();
        sr.sharedMaterial = SteamFX.SoftMaterial(true);
        Debug.Log("[Expedition] signal fire lit");
    }

    /// <summary>Where the current objective is (for the HUD marker and the auto-test).</summary>
    public Vector3? Target
    {
        get
        {
            switch (Step)
            {
                case 0: return horse != null ? horse.transform.position + Vector3.up * 2.4f : (Vector3?)null;
                case 1: return Frontier.Village + Vector3.up * 3f;
                case 2: for (int i = 0; i < 3 && i < Frontier.CratePoints.Count; i++) if (!got[i]) return Frontier.CratePoints[i] + Vector3.up * 2f; return null;
                case 3: return Frontier.SignalFire + Vector3.up;
                case 4: return Frontier.Haven + new Vector3(0f, 1.5f, 7.6f);   // on the planks, not in the trunk
                case 5: return Frontier.GateOutside + Vector3.up * 3f;
            }
            return null;
        }
    }

    GUIStyle box, small, marker, sayStyle, whoStyle;
    void OnGUI()
    {
        if (Step < 0 || Step >= Steps.Length || InputReader.MenuOpen || Cutscene.Playing) return;
        float h = Screen.height, w = Screen.width;
        if (box == null)
        {
            box = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperRight, fontStyle = FontStyle.Bold, wordWrap = true };
            small = new GUIStyle(box) { fontStyle = FontStyle.Normal };
            marker = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperCenter, fontStyle = FontStyle.Bold };
            sayStyle = new GUIStyle(GUI.skin.label) { wordWrap = true };
            whoStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold };
        }
        box.fontSize = Mathf.RoundToInt(h * 0.026f); small.fontSize = Mathf.RoundToInt(h * 0.021f); marker.fontSize = Mathf.RoundToInt(h * 0.022f);
        sayStyle.fontSize = Mathf.RoundToInt(h * 0.024f); whoStyle.fontSize = Mathf.RoundToInt(h * 0.022f);
        // objective: the mission HUD's tracker (top right), plus the clock under it
        string text = Steps[Step];
        if (Step == 0 && TouchInput.Active) text = "Tap CALL for your horse, then HORSE to mount";
        if (Step == 2) text += $"  ({CratesFound}/3)";
        md.TrackerText = $"EXPEDITION {Step + 1}/{Steps.Length}\n{text}";
        int hh = Mathf.FloorToInt(hour), mm = Mathf.FloorToInt((hour - hh) * 60f);
        float pw = h * 0.5f;
        GUI.color = hour > 18f ? new Color(1f, 0.6f, 0.4f) : new Color(1f, 1f, 1f, 0.9f);
        Rect clock = TouchInput.Active ? new Rect((w - pw) * 0.5f, h * 0.115f, pw, h * 0.04f) : new Rect(w - pw - h * 0.02f, h * 0.20f, pw, h * 0.04f);
        small.alignment = TouchInput.Active ? TextAnchor.UpperCenter : TextAnchor.UpperRight;
        GUI.Label(clock, $"{hh:00}:{mm:00}   sunset 19:00", small);
        GUI.color = Color.white;
        // the objective marker in the world, with distance
        var cam = Camera.main; Vector3? tgt = Target;
        if (cam != null && tgt.HasValue)
        {
            Vector3 sp = cam.WorldToScreenPoint(tgt.Value);
            bool behind = sp.z < 0f;
            if (behind) { sp.x = w - sp.x; sp.y = 0f; }
            float m = h * 0.05f;
            sp.x = Mathf.Clamp(sp.x, m, w - m); float y = Mathf.Clamp(h - sp.y, m, h - m * 2f);
            float dist = Vector3.Distance(player.transform.position, tgt.Value);
            GUI.color = new Color(1f, 0.82f, 0.35f, 0.95f);
            GUI.Label(new Rect(sp.x - m * 2f, y - m * 0.5f, m * 4f, m), "◆", marker);
            GUI.Label(new Rect(sp.x - m * 2f, y + m * 0.2f, m * 4f, m), dist > 1000f ? $"{dist / 1000f:0.0} km" : $"{dist:0} m", marker);
            GUI.color = Color.white;
        }
        // squad radio lines, bottom centre
        if (lineTimer > 0f && line != "")
        {
            float bw = h * 1.15f, bh = h * 0.12f, bx = (w - bw) * 0.5f, by = h * 0.78f;
            GUI.color = new Color(0f, 0f, 0f, 0.55f * Mathf.Clamp01(lineTimer)); GUI.DrawTexture(new Rect(bx, by, bw, bh), Texture2D.whiteTexture);
            GUI.color = new Color(lineColour.r, lineColour.g, lineColour.b, Mathf.Clamp01(lineTimer));
            GUI.Label(new Rect(bx + h * 0.02f, by + h * 0.008f, bw, h * 0.035f), lineSpeaker.ToUpper(), whoStyle);
            GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp01(lineTimer));
            GUI.Label(new Rect(bx + h * 0.02f, by + h * 0.042f, bw - h * 0.04f, bh - h * 0.045f), line, sayStyle);
            GUI.color = Color.white;
        }
    }

    // ---- auto-test helpers
    public void TestTeleportToTarget(float above = 1f)
    {
        var t = Target; if (!t.HasValue) return;
        if (Horse.Ridden && horse != null) { horse.Dismount(Vector3.zero); }
        player.Body.linearVelocity = Vector3.zero;
        player.Body.position = t.Value + Vector3.up * above; player.transform.position = t.Value + Vector3.up * above; Physics.SyncTransforms();
    }
    public Horse TestHorse => horse;
}
