using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Challenge: "The Salt Coast". The fishing village at the edge of the sea has seen titans walking out of the surf.
/// Ride to the lighthouse, light the beacon to call the boats in, then hold the beach: cut down the titans wading
/// ashore before they reach the cottages, and get back to the pier. The sea is deep past the shallows; fall into it
/// and the swell throws you back onto the last solid ground you stood on (hurt, not dead).
/// </summary>
public class CoastPatrol : MonoBehaviour
{
    public const string MissionName = "The Salt Coast";
    public static readonly string[] Steps = { "Ride to the lighthouse", "Light the beacon on the gallery", "Hold the beach: cut down the titans in the surf", "Meet the boats at the pier" };
    public const int TitansToKill = 6;
    public int Step { get; private set; } = -1;
    public static CoastPatrol Current;
    MissionDirector md; PlayerController player; PlayerHealth health; Horse horse;
    readonly List<TitanBody> titans = new List<TitanBody>();
    float elapsed, lineTimer, spawnTimer; string line = "", who = ""; Color lineCol = Color.white;
    Vector3 checkpoint; int spawned;
    public int Dunkings { get; private set; }
    public int Killed { get { int n = 0; foreach (var t in titans) if (t == null || t.IsDead) n++; return n; } }

    static readonly Color Old = new Color(0.8f, 0.75f, 0.6f), Marrow = new Color(0.9f, 0.35f, 0.3f);

    public void Begin(MissionDirector director, PlayerController p)
    {
        md = director; player = p; health = p.GetComponent<PlayerHealth>(); Current = this;
        SaltCoast.Build();
        TitanAI.GroundAt = SaltCoast.Height;
        TitanAI.AreaCentre = SaltCoast.Origin + new Vector3(-60f, 0f, 0f); TitanAI.AreaHalfSize = new Vector2(330f, 520f);
        Horse.NoGoBelow = SaltCoast.SeaLevel + 0.4f;
        var dn = FindFirstObjectByType<DayNightCycle>();
        if (dn != null) { dn.cycle = false; dn.SetHour(16.8f); }   // late afternoon: the sun low over the sea
        checkpoint = SaltCoast.Arrival;
        Place(checkpoint);
        player.SetSpawn(checkpoint);
        horse = Horse.Spawn(SaltCoast.Arrival + new Vector3(3f, 0f, 4f), Vector3.right);
        var cam = FindAnyObjectByType<PlayerCamera>(); if (cam != null) cam.SetYaw(90f, 4f);
        Step = 0;
        Say(Old, "Old Maren, the lighthouse keeper", "They came out of the sea at dawn. Walked right up the sand like they'd been born in it. Light my beacon, soldier. The boats are still out there.");
        Debug.Log("[CoastPatrol] begun");
    }

    void Place(Vector3 p) { player.Body.linearVelocity = Vector3.zero; player.Body.position = p; player.transform.position = p; Physics.SyncTransforms(); }

    void OnDestroy()
    {
        if (Current == this) Current = null;
        TitanAI.GroundAt = null; TitanAI.AreaHalfSize = Vector2.zero; Horse.NoGoBelow = -9999f;
        if (horse != null) Destroy(horse.gameObject);
        TouchInput.HorseButtons = false;
        SaltCoast.Destroy();
    }

    void Say(Color c, string speaker, string text, float t = 7f) { line = text; who = speaker; lineCol = c; lineTimer = t; }

    void LateUpdate()
    {
        // Clear sea air: light haze, a little warmer towards the sun.
        RenderSettings.fogDensity = 0.0006f;
        RenderSettings.fogColor = Color.Lerp(new Color(0.72f, 0.78f, 0.84f), new Color(0.08f, 0.1f, 0.14f), DayNightCycle.Night);
    }

    void Update()
    {
        if (md == null || Step < 0 || md.Won || md.Lost) return;
        float dt = Time.deltaTime; elapsed += dt; lineTimer -= dt;
        Vector3 pp = player.transform.position;

        // Into the deep water: the swell throws you back to the last solid ground.
        float bed = SaltCoast.Height(pp);
        if (health != null && !health.IsDead && pp.y < SaltCoast.SeaLevel - 0.4f && bed < SaltCoast.SeaLevel - 1.6f)
        {
            Dunkings++;
            SteamFX.Burst(new Vector3(pp.x, SaltCoast.SeaLevel, pp.z), 2.2f, 40, new Color(0.9f, 0.95f, 0.97f, 0.9f));
            SoundFX.Play(SoundFX.Clip.Thud, pp, 0.8f, 0.6f);
            foreach (var hk in player.GetComponentsInChildren<GrappleHook>()) hk.Release();
            Place(checkpoint);
            health.TakeHit(15f, Vector3.zero, "The sea took you.");
            Debug.Log($"[CoastPatrol] fell in the sea at {pp - SaltCoast.Origin}");
        }
        else if (player.Grounded && bed > SaltCoast.SeaLevel + 0.3f && pp.y > SaltCoast.SeaLevel + 0.3f) checkpoint = pp + Vector3.up * 0.4f;

        switch (Step)
        {
            case 0:
                if (Flat(pp - SaltCoast.Lighthouse) < 28f) { Advance(); Say(Old, "Old Maren", "Up the tower, then. The brazier's on the gallery, sea side. Hook the rail if your legs won't do the stairs."); }
                break;
            case 1:
                if (Vector3.Distance(pp, SaltCoast.Beacon) < 4.5f)
                {
                    Advance();
                    SteamFX.Burst(SaltCoast.Beacon + Vector3.up, 1.5f, 50, new Color(1f, 0.7f, 0.3f, 0.9f));
                    var lgo = new GameObject("BeaconFire"); lgo.transform.position = SaltCoast.Beacon + Vector3.up * 1.4f;
                    var lt = lgo.AddComponent<Light>(); lt.type = LightType.Point; lt.range = 40f; lt.intensity = 4f; lt.color = new Color(1f, 0.6f, 0.25f);
                    lgo.transform.SetParent(SaltCoast.Root, true);
                    Say(Marrow, "Commander Ilse Marrow", "Beacon's lit, the boats are turning. And there they are: six of them coming out of the surf. Don't let one of them reach a cottage.");
                    spawnTimer = 0f;
                }
                break;
            case 2:
                spawnTimer -= dt;
                if (spawned < TitansToKill && spawnTimer <= 0f)
                {
                    // they walk up out of the shallows in front of the village, two at a time
                    float z = Random.Range(-120f, 140f);
                    Vector3 q = SaltCoast.Origin + new Vector3(SaltCoast.ShoreX(z) + Random.Range(25f, 55f), 0f, z); q.y = SaltCoast.Height(q);
                    var b = md.SpawnTitanAt(q);
                    if (b != null) { titans.Add(b); SteamFX.Burst(new Vector3(q.x, SaltCoast.SeaLevel, q.z), 4f, 60, new Color(0.9f, 0.95f, 0.97f, 0.9f)); }
                    spawned++;
                    spawnTimer = spawned % 2 == 1 ? 3f : 18f;
                }
                if (spawned >= TitansToKill && Killed >= TitansToKill)
                {
                    Advance();
                    Say(Old, "Old Maren", "Six giants on my beach and not a roof lost. The boats are in. Come down to the pier, there's a drink in it.");
                }
                break;
            case 3:
                if (Vector3.Distance(pp, SaltCoast.Dock) < 14f)
                {
                    Advance();
                    md.RankOverride = Dunkings == 0 ? (elapsed < 420f ? "S" : "A") : Dunkings < 3 ? "B" : "C";
                    md.TimeOverride = elapsed;
                    md.ResultExtra = Dunkings == 0 ? "Never touched the sea." : $"The sea threw you back {Dunkings} time{(Dunkings == 1 ? "" : "s")}.";
                    md.CompleteScripted(true, "The coast is safe");
                }
                break;
        }
        md.TrackerText = Step < Steps.Length ? $"SALT COAST  {Step + 1}/{Steps.Length}\n{Steps[Step]}{(Step == 2 ? $"  ({Killed}/{TitansToKill})" : "")}" : "";
    }

    void Advance() { Step++; Debug.Log($"[CoastPatrol] step {Step}: {(Step < Steps.Length ? Steps[Step] : "done")} at {elapsed:0}s"); }
    static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }

    public Vector3? Target
    {
        get
        {
            switch (Step)
            {
                case 0: return SaltCoast.Lighthouse + Vector3.up * 4f;
                case 1: return SaltCoast.Beacon + Vector3.up;
                case 2: { TitanBody best = null; float bd = float.MaxValue; foreach (var t in titans) if (t != null && !t.IsDead) { float d = Vector3.Distance(t.transform.position, player.transform.position); if (d < bd) { bd = d; best = t; } } return best != null ? best.transform.position + Vector3.up * best.height : (Vector3?)null; }
                case 3: return SaltCoast.Dock + Vector3.up * 2f;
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
    public void TestTeleport(Vector3 p) => Place(p);
}
