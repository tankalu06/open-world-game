using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Act 4, Mission 1: "Nine Hearts: the Bonefields". The final expedition. Ride across the ash to the skeleton, ride a
/// steam vent up, climb to the top of the skull to see the whole field, then go down into the rib cage where the
/// Sovereign sleeps, and get out before the swarm it calls closes in.
/// </summary>
public class AshMarch : MonoBehaviour
{
    public const string MissionName = "Act 4: The Bonefields";
    public static readonly string[] Steps = { "Ride across the ash to the skeleton", "Ride a steam vent up when it blows", "Climb to the top of the skull", "Go down into the rib cage", "Get back to your horse before the swarm" };
    public int Step { get; private set; } = -1;
    MissionDirector md; PlayerController player; Horse horse;
    float elapsed, lineTimer, stepStart; string line = "", who = ""; Color lineCol = Color.white;
    readonly List<TitanBody> titans = new List<TitanBody>();

    public void Begin(MissionDirector director, PlayerController p)
    {
        md = director; player = p;
        Bonefields.Build();
        TitanAI.GroundAt = Bonefields.Height;
        TitanAI.AreaCentre = Bonefields.Origin + new Vector3(0f, 0f, 100f); TitanAI.AreaHalfSize = new Vector2(600f, 700f);
        var dn = FindFirstObjectByType<DayNightCycle>();
        if (dn != null) { dn.cycle = false; dn.SetHour(15.8f); }
        Vector3 start = Bonefields.Arrival + Vector3.up * 0.3f;
        p.Body.linearVelocity = Vector3.zero; p.Body.position = start; p.transform.position = start; Physics.SyncTransforms();
        p.SetSpawn(start);
        horse = Horse.Spawn(Bonefields.Arrival + new Vector3(5f, 0f, 4f), Vector3.forward);
        var cam = FindAnyObjectByType<PlayerCamera>(); if (cam != null) cam.SetYaw(0f, 4f);
        for (int i = 0; i < 3; i++) Spawn(Bonefields.Origin + new Vector3(Random.Range(-300f, 300f), 0f, Random.Range(-250f, 150f)));
        Cutscene.Play(StoryAct4.AshIntro(), Bonefields.Origin + new Vector3(0f, 40f, -200f), () => { Step = 0; stepStart = 0f; Say(StoryAct4.Kesh, "Kesh the Ferryman", "Ride. Don't stop on the ash, and don't look at the skull too long. It looks back."); });
        Debug.Log("[AshMarch] begun");
    }

    void Spawn(Vector3 q) { q.y = Bonefields.Height(q); var b = md.SpawnTitanAt(q); if (b != null) titans.Add(b); }

    void OnDestroy()
    {
        if (hazeCam != null) { hazeCam.clearFlags = savedClear; hazeCam.backgroundColor = savedBg; }
        TitanAI.GroundAt = null; TitanAI.AreaHalfSize = Vector2.zero;
        if (horse != null) Destroy(horse.gameObject);
        TouchInput.HorseButtons = false;
        Bonefields.Destroy();
    }

    void Say(Color c, string speaker, string text, float t = 7f) { line = text; who = speaker; lineCol = c; lineTimer = t; }

    CameraClearFlags savedClear; Color savedBg; Camera hazeCam;
    void LateUpdate()
    {
        // a low ash-grey sky with a sick orange cast, and heavy haze that hides the sun
        RenderSettings.fogDensity = 0.0026f;
        Color haze = new Color(0.50f, 0.45f, 0.40f);
        RenderSettings.fogColor = haze;
        var cam = Camera.main;
        if (cam != null)
        {
            if (hazeCam != cam) { hazeCam = cam; savedClear = cam.clearFlags; savedBg = cam.backgroundColor; }
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = haze;
        }
    }

    void Update()
    {
        if (md == null || Step < 0 || md.Won || md.Lost) return;
        float dt = Time.deltaTime; elapsed += dt; lineTimer -= dt;
        Vector3 pp = player.transform.position;
        switch (Step)
        {
            case 0:
                if (Flat(pp - (Bonefields.Origin + new Vector3(0f, 0f, -80f))) < 110f) { Advance(); Say(StoryAct4.Pell, "Pell", "Those vents! When one blows, stand right over it. It'll throw you higher than the gas will. I measured. Mostly."); }
                break;
            case 1:
                if (Bonefields.VentLift.LastLiftTime > stepStart) { Advance(); Say(StoryAct4.Nyra, "Nyra Quell", "Ha! Now hook the ribs and climb. The skull's at the north end. Race you."); }
                break;
            case 2:
                if (Vector3.Distance(pp, Bonefields.SkullTop) < 14f && player.Grounded) { Advance(); Say(StoryAct4.Tobin, "Tobin", "From up here you can see it. The tracks from every region end in the rib cage. Something down there is calling all of them."); }
                break;
            case 3:
                if (Flat(pp - Bonefields.Lair) < 22f && pp.y < Bonefields.Lair.y + 6f)
                {
                    Advance();
                    Say(StoryAct4.Marrow, "Commander Ilse Marrow", "It's waking. Every titan on the field just turned this way. Back to the horses! Now!");
                    SoundFX.Play(SoundFX.Clip.Drone, pp, 1f, 0.5f);
                    CameraShake.Add(0.6f);
                    for (int i = 0; i < 3; i++) Spawn(Bonefields.Lair + Quaternion.Euler(0f, i * 120f, 0f) * Vector3.forward * 140f);
                }
                break;
            case 4:
                if (horse != null && (Horse.Ridden || Vector3.Distance(pp, horse.transform.position) < 5f) && Flat(pp - Bonefields.Arrival) < 120f)
                {
                    Advance();
                    md.RankOverride = elapsed < 480f ? "S" : elapsed < 720f ? "A" : "B"; md.TimeOverride = elapsed; md.ResultExtra = "Out of the Bonefields alive.";
                    md.CompleteScripted(true, "Escaped");
                    Cutscene.Play(StoryAct4.AshOutro(), Bonefields.Arrival + new Vector3(0f, 8f, 20f));
                }
                break;
        }
        if (Step != 1) stepStart = Time.time;
        md.TrackerText = Step < Steps.Length ? $"ACT 4  {Step + 1}/{Steps.Length}\n{Steps[Step]}" : "";
    }

    void Advance() { Step++; stepStart = Time.time; Debug.Log($"[AshMarch] step {Step}: {(Step < Steps.Length ? Steps[Step] : "done")} at {elapsed:0}s"); }
    static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }

    public Vector3? Target
    {
        get
        {
            switch (Step)
            {
                case 0: return Bonefields.Origin + new Vector3(0f, 10f, -80f);
                case 1: { Vector3 best = Bonefields.Vents[0]; float bd = float.MaxValue; foreach (var v in Bonefields.Vents) { float d = Vector3.Distance(v, player.transform.position); if (d < bd) { bd = d; best = v; } } return best + Vector3.up * 2f; }
                case 2: return Bonefields.SkullTop + Vector3.up * 2f;
                case 3: return Bonefields.Lair + Vector3.up * 2f;
                case 4: return horse != null ? horse.transform.position + Vector3.up * 2.4f : Bonefields.Arrival;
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
            GUI.color = new Color(1f, 0.82f, 0.35f, 0.95f);
            GUI.Label(new Rect(sp.x - m * 2f, y - m * 0.5f, m * 4f, m), "◆", mk);
            GUI.Label(new Rect(sp.x - m * 2f, y + m * 0.2f, m * 4f, m), $"{Vector3.Distance(player.transform.position, tgt.Value):0} m", mk);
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

    public void TestTeleport(Vector3 p) { player.Body.linearVelocity = Vector3.zero; player.Body.position = p; player.transform.position = p; Physics.SyncTransforms(); }
    public Horse TestHorse => horse;
}
