using UnityEngine;

/// <summary>
/// Act 4, Mission 2: "Nine Hearts". Back in the Bonefields to wake the Sovereign on the Hookwardens' ground before it walks
/// on Halvard. The Sovereign's fight (break its voice by cutting the throat-sac right after the tone, clear the lost
/// swarm, cut its nape while it kneels), in the ribs of the First, with the Hollow to call on. One deep cut and it tears
/// free and runs north: Act 5 ends it.
/// </summary>
public class NineHearts : MonoBehaviour
{
    MissionDirector md; PlayerController player;
    SovereignBoss boss;
    float elapsed;
    CameraClearFlags savedClear; Color savedBg; Camera hazeCam;

    public void Begin(MissionDirector director, PlayerController p)
    {
        md = director; player = p;
        Bonefields.Build();
        TitanAI.GroundAt = Bonefields.Height;
        TitanAI.AreaCentre = Bonefields.Lair; TitanAI.AreaHalfSize = new Vector2(500f, 500f);
        Shifter.Unlocked = true;
        var dn = FindFirstObjectByType<DayNightCycle>();
        if (dn != null) { dn.cycle = false; dn.SetHour(17.1f); }   // late afternoon, the sun low behind the ash: it wakes tonight
        // It stands in the cage beside the spine (which runs 20 m up over the lair), between two ribs; you arrive south of it.
        float spineX = Bonefields.Lair.x;
        Vector3 lair = Bonefields.Lair + new Vector3(30f, 0f, 0f); { float zr = lair.z - Bonefields.Origin.z; lair.z = Bonefields.Origin.z + (-60f + Mathf.Floor((zr + 60f) / 26f) * 26f) + 13f - 2.8f; } lair.y = Bonefields.Height(lair);
        Vector3 start = lair + new Vector3(4f, 0f, -85f); start.y = Bonefields.Height(start) + 0.3f;
        p.Body.linearVelocity = Vector3.zero; p.Body.position = start; p.transform.position = start; Physics.SyncTransforms();
        p.SetSpawn(start);
        var cam = FindAnyObjectByType<PlayerCamera>(); if (cam != null) cam.SetYaw(0f, 6f);
        SovereignBoss.Lair = lair;
        // when it runs: sideways out between the same two ribs, then north for Halvard
        // the ribs (every 26 m from z -60, span 74 m here) sweep back 10 m as they come down, so the gap does too
        float zRel = lair.z - Bonefields.Origin.z, ribA = -60f + Mathf.Floor((zRel + 60f) / 26f) * 26f;
        SovereignBoss.FleeRoute = pos =>
        {
            float d = pos.x - spineX;
            if (d > 105f) return Vector3.forward;
            float u = Mathf.Asin(Mathf.Clamp01(d / 74f)) / (0.475f * Mathf.PI);
            float gap = Bonefields.Origin.z + ribA + 13f - Mathf.Clamp01(u) * 10f;
            return new Vector3(1f, 0f, Mathf.Clamp((gap - pos.z) * 0.15f, -0.6f, 0.6f));
        };
        SovereignBoss.IntroOverride = StoryAct4.SovereignWakes();
        SovereignBoss.BreaksAway = true;
        SovereignBoss.Finished = OnFled;
        Cutscene.Play(StoryAct4.HeartsIntro(), Bonefields.Lair + new Vector3(0f, 30f, -40f), () =>
        {
            boss = gameObject.AddComponent<SovereignBoss>();
            boss.Begin(md, player);
        });
        Debug.Log("[NineHearts] begun");
    }

    void OnFled()
    {
        md.TrackerText = "";
        md.ResultExtra = $"It ran for Halvard. Tones broken {(boss != null ? boss.SacCuts : 0)}, titans felled {md.Kills}";
        Cutscene.Play(StoryAct4.HeartsOutro(), boss != null && boss.Body != null ? boss.Body.transform.position + Vector3.up * 20f : Bonefields.Lair, () => md.CompleteScripted(true, ""));
    }

    void Update()
    {
        if (md == null || md.Won || md.Lost) return;
        elapsed += Time.deltaTime;
        if (boss == null) return;
        switch (boss.CurrentPhase)
        {
            case SovereignBoss.Phase.Shaken: md.TrackerText = $"Its voice is broken: cut down the lost swarm ({boss.Swarm.Count})"; break;
            case SovereignBoss.Phase.Kneel: md.TrackerText = "It kneels: CUT ITS NAPE"; break;
            case SovereignBoss.Phase.Flee: md.TrackerText = "It's running..."; break;
            case SovereignBoss.Phase.Ringing: md.TrackerText = "NOW: cut the swollen throat-sac"; break;
            default: md.TrackerText = Shifter.Active ? "Crush its swarm, then wait for the tone" : "Wait for the tone, then cut the throat-sac (T: the Hollow)"; break;
        }
    }

    void LateUpdate()
    {
        // the Bonefields' ash haze, deepening into dusk
        RenderSettings.fogDensity = 0.0024f;
        Color haze = Color.Lerp(new Color(0.55f, 0.46f, 0.38f), new Color(0.26f, 0.21f, 0.19f), DayNightCycle.Night);
        RenderSettings.fogColor = haze;
        var cam = Camera.main;
        if (cam != null)
        {
            if (hazeCam != cam) { hazeCam = cam; savedClear = cam.clearFlags; savedBg = cam.backgroundColor; }
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = haze;
        }
    }

    void OnDestroy()
    {
        if (hazeCam != null) { hazeCam.clearFlags = savedClear; hazeCam.backgroundColor = savedBg; }
        TitanAI.GroundAt = null; TitanAI.AreaHalfSize = Vector2.zero;
        Bonefields.Destroy();
    }
}
