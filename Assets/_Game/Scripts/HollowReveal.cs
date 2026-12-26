using UnityEngine;

/// <summary>
/// Act 3, Mission 2: "The Traitor's Nape". Back in the Sunken City to look for Rhea, the squad finds her, and finds
/// out what she is. Rhea Thorne is the Hollow: a Primal Titan that dissolves into smoke and reforms somewhere else.
/// Same fight as the city version (HollowBoss, in Sunken City mode), among the towers over deadly water.
/// </summary>
public class HollowReveal : MonoBehaviour
{
    public const string MissionName = "Act 3: The Traitor's Nape";
    PlayerController player; PlayerHealth health;
    Vector3 checkpoint;
    float savedReflection = -1f; CameraClearFlags savedClear; Color savedBg; Camera mistCam;
    public int Drownings { get; private set; }
    HollowBoss boss;

    public void Begin(MissionDirector md, PlayerController p)
    {
        player = p; health = p.GetComponent<PlayerHealth>();
        SunkenCity.Build();
        TitanAI.GroundAt = SunkenCity.Height;
        TitanAI.AreaCentre = SunkenCity.Origin; TitanAI.AreaHalfSize = new Vector2(380f, 380f);
        var dn = FindFirstObjectByType<DayNightCycle>();
        if (dn != null) { dn.cycle = false; dn.SetHour(16.4f); }
        // start on the tower nearest the dome's south side
        Vector3 best = SunkenCity.TowerTops[0]; float bd = float.MaxValue;
        foreach (var t in SunkenCity.TowerTops) { float d = Vector3.Distance(t, SunkenCity.Origin + new Vector3(0f, 25f, -160f)); if (d < bd && t.y > 12f && t.y < 30f) { bd = d; best = t; } }
        checkpoint = best + Vector3.up * 1.2f;
        p.Body.linearVelocity = Vector3.zero; p.Body.position = checkpoint; p.transform.position = checkpoint; Physics.SyncTransforms();
        p.SetSpawn(checkpoint);
        HollowBoss.Sunken = true;
        Cutscene.Play(StoryAct3.HollowIntro(), SunkenCity.Origin + new Vector3(60f, 20f, -150f), () => gameObject.AddComponent<HollowBoss>().Begin(md, p));
        Debug.Log("[HollowReveal] begun");
    }

    void Update()
    {
        if (player == null || health == null || health.IsDead) return;
        if (boss == null) boss = GetComponent<HollowBoss>();
        if (boss != null && boss.CurrentPhase == HollowBoss.Phase.Dead) return;   // it's over: the water can't take the win away
        Vector3 pp = player.transform.position;
        if (pp.y < SunkenCity.WaterLevel + 0.15f && SunkenCity.Height(pp) < SunkenCity.WaterLevel - 0.5f)
        {
            Drownings++;
            SteamFX.Burst(new Vector3(pp.x, SunkenCity.WaterLevel, pp.z), 2.5f, 40, new Color(0.7f, 0.8f, 0.8f, 0.8f));
            // Pulled under, then dragged back up onto the last safe ground, hurt (a life is only lost if this finishes you).
            foreach (var hk in player.GetComponentsInChildren<GrappleHook>()) hk.Release();
            player.Body.linearVelocity = Vector3.zero;
            player.Body.position = checkpoint; player.transform.position = checkpoint; Physics.SyncTransforms();
            health.TakeHit(30f, Vector3.zero, "The water took you. Never touch it.");
            CameraShake.Add(0.4f);
        }
        if (player.Grounded && pp.y > SunkenCity.WaterLevel + 6f)
            foreach (var t in SunkenCity.TowerTops) if (Vector3.Distance(pp, t) < 9f) { checkpoint = pp + Vector3.up * 0.5f; break; }
    }

    void LateUpdate()
    {
        RenderSettings.fogDensity = Mathf.Lerp(0.0028f, 0.0036f, DayNightCycle.Night);
        Color mist = Color.Lerp(new Color(0.55f, 0.52f, 0.50f), new Color(0.07f, 0.09f, 0.11f), DayNightCycle.Night);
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

    void OnDestroy()
    {
        HollowBoss.Sunken = false;
        if (mistCam != null) { mistCam.clearFlags = savedClear; mistCam.backgroundColor = savedBg; }
        if (savedReflection >= 0f) RenderSettings.reflectionIntensity = savedReflection;
        TitanAI.GroundAt = null; TitanAI.AreaHalfSize = Vector2.zero;
        SunkenCity.Destroy();
    }
}
