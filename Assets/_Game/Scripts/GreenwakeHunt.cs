using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Act 2, Mission 2: "The Weaver's Forest". Back at the Greenwake camp to recover Tobin's survey, the squad is
/// hunted by the Weaver, a Primal Titan that swings between the giant trees on sinew cords. Same fight as the
/// city version (WeaverBoss, in forest mode): sever its cord mid-swing, cut the nape while it's down.
/// Starts on the canopy camp, 58 m up; your horse waits at the forest's edge.
/// </summary>
public class GreenwakeHunt : MonoBehaviour
{
    public const string MissionName = "Act 2: The Weaver's Forest";
    MissionDirector md; PlayerController player; Horse horse;

    public void Begin(MissionDirector director, PlayerController p)
    {
        md = director; player = p;
        Frontier.Build();
        TitanAI.GroundAt = Frontier.Height;
        TitanAI.AreaCentre = Frontier.Origin + new Vector3(0f, 0f, 800f);
        TitanAI.AreaHalfSize = new Vector2(600f, 800f);
        var dn = FindFirstObjectByType<DayNightCycle>();
        if (dn != null) { dn.cycle = false; dn.SetHour(16.6f); }
        Vector3 start = Frontier.Haven + new Vector3(0f, 1.5f, 7.6f);
        player.Body.linearVelocity = Vector3.zero;
        player.Body.position = start; player.transform.position = start; Physics.SyncTransforms();
        horse = Horse.Spawn(Frontier.Origin + new Vector3(20f, 0f, Frontier.ForestStart - 40f) + Vector3.up * Frontier.Height(Frontier.Origin + new Vector3(20f, 0f, Frontier.ForestStart - 40f)), Vector3.forward);
        WeaverBoss.Forest = true;
        Cutscene.Play(StoryAct2.WeaverForestIntro(), Frontier.Haven + new Vector3(0f, 2f, 0f), () =>
        {
            var wb = gameObject.AddComponent<WeaverBoss>();
            wb.Begin(md, player);
        });
        Debug.Log("[GreenwakeHunt] begun");
    }

    void LateUpdate()
    {
        if (RenderSettings.fogMode != FogMode.Linear) RenderSettings.fogDensity = Mathf.Lerp(0.0008f, 0.0016f, DayNightCycle.Night);
    }

    void OnDestroy()
    {
        WeaverBoss.Forest = false;
        TitanAI.GroundAt = null; TitanAI.AreaHalfSize = Vector2.zero;
        if (horse != null) Destroy(horse.gameObject);
        TouchInput.HorseButtons = false;
        Frontier.Destroy();
    }
}
