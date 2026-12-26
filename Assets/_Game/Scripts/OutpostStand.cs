using UnityEngine;

/// <summary>
/// Act 2, Mission 3: "Stand at the Old Outpost". The squad has made the outpost a forward camp. At dusk the Tide
/// comes out of the plains: a Primal Titan whose ground-slams send a shockwave across the land. Out here there's
/// no city to climb, only the fort's walls, its supply tower and the first giant trees of the Greenwake, so you
/// stay high, cut its knees, then the nape. Your horse is in the yard if you need to outrun a wave.
/// </summary>
public class OutpostStand : MonoBehaviour
{
    public const string MissionName = "Act 2: Stand at the Old Outpost";
    Horse horse;

    public void Begin(MissionDirector md, PlayerController player)
    {
        Frontier.Build();
        TitanAI.GroundAt = Frontier.Height;
        TitanAI.AreaCentre = Frontier.Origin + new Vector3(0f, 0f, 800f);
        TitanAI.AreaHalfSize = new Vector2(600f, 800f);
        var dn = FindFirstObjectByType<DayNightCycle>();
        if (dn != null) { dn.cycle = false; dn.SetHour(17.4f); }
        Vector3 start = Frontier.SignalFire + new Vector3(-2.5f, 0.2f, -2.5f);
        player.Body.linearVelocity = Vector3.zero;
        player.Body.position = start; player.transform.position = start; Physics.SyncTransforms();
        Vector3 yard = Frontier.Outpost + new Vector3(-8f, 0f, -12f); yard.y = Frontier.Height(yard);
        horse = Horse.Spawn(yard, Vector3.forward);
        TideBoss.Frontier = true;
        Cutscene.Play(StoryAct2.OutpostIntro(), Frontier.Outpost + new Vector3(0f, 12f, 60f), () =>
        {
            gameObject.AddComponent<TideBoss>().Begin(md, player);
        });
        Debug.Log("[OutpostStand] begun");
    }

    void LateUpdate()
    {
        if (RenderSettings.fogMode != FogMode.Linear) RenderSettings.fogDensity = Mathf.Lerp(0.0007f, 0.0016f, DayNightCycle.Night);
    }

    void OnDestroy()
    {
        TideBoss.Frontier = false;
        TitanAI.GroundAt = null; TitanAI.AreaHalfSize = Vector2.zero;
        if (horse != null) Destroy(horse.gameObject);
        TouchInput.HorseButtons = false;
        Frontier.Destroy();
    }
}
