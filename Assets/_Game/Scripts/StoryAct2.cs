using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Act 2, "Smoke and Steel" (brief: Story mode and cast): expeditions beyond the wall. Original script, spoken by
/// the brief's original cast. Mission 1: "Beyond the Ringwall".
/// </summary>
public static class StoryAct2
{
    public static readonly Color Marrow = new Color(0.9f, 0.35f, 0.3f);
    public static readonly Color Tobin = new Color(0.45f, 0.75f, 0.95f);
    public static readonly Color Pell = new Color(0.95f, 0.8f, 0.4f);
    public static readonly Color Nyra = new Color(0.85f, 0.6f, 0.35f);
    public static readonly Color Brannoc = new Color(0.95f, 0.55f, 0.25f);
    public static readonly Color Kesh = new Color(0.75f, 0.7f, 0.5f);
    static readonly Color You = new Color(0.85f, 0.85f, 0.85f);

    public const string ChapterTitle = "ACT 2: SMOKE AND STEEL";

    public static List<Cutscene.Line> ExpeditionIntro() => new List<Cutscene.Line>
    {
        new Cutscene.Line("Narrator", "Three weeks after the breach. For the first time in four years, the Expedition Gate opens.", You),
        new Cutscene.Line("Commander Ilse Marrow", "The Senate wants to know how the wall was broken. So do I. The answer is out there, not behind it.", Marrow),
        new Cutscene.Line("Tobin", "The last patrol never came back from Hollowmere. Their supplies might still be there. And the outpost's been dark since spring.", Tobin),
        new Cutscene.Line("Pell", "Your horse is shod, your rig is greased, and I packed you biscuits. Hard ones. They'll outlive you.", Pell),
        new Cutscene.Line("Nyra Quell", "On the plains there's nothing to hook. If a titan sees you out there, you ride. You don't fight.", Nyra),
        new Cutscene.Line("Brannoc Hale", "And if one catches you anyway, you leap off that saddle and take its neck. Back by sundown, recruits.", Brannoc),
    };

    public static List<Cutscene.Line> ExpeditionOutro(bool beforeDark) => new List<Cutscene.Line>
    {
        new Cutscene.Line("Commander Ilse Marrow", beforeDark ? "All of you, back before the bells. Good." : "Late. The bells rang twice for you. Don't make me ring them a third time.", Marrow),
        new Cutscene.Line("Tobin", "The titans out there aren't wandering, Commander. Their tracks run east, all the same way. Towards the Sunken City.", Tobin),
        new Cutscene.Line("Commander Ilse Marrow", "Then something is calling them. Write it up, Tobin. Every word. The Warden won't like it.", Marrow),
        new Cutscene.Line("Narrator", "Act 2, Mission 1 complete: Beyond the Ringwall. Next: the Weaver's forest.", You),
    };

    public static List<Cutscene.Line> WeaverForestIntro() => new List<Cutscene.Line>
    {
        new Cutscene.Line("Narrator", "Two days later. The squad returns to the Greenwake camp for Tobin's survey charts.", You),
        new Cutscene.Line("Tobin", "My charts were right here. Someone's been through the camp. The ropes are... cut. Not torn. Cut.", Tobin),
        new Cutscene.Line("Nyra Quell", "Listen. Something's moving in the canopy. Something big, and it's not walking.", Nyra),
        new Cutscene.Line("Brannoc Hale", "Blades out. Whatever it is, it climbs like we do. So we fight it like one of us.", Brannoc),
    };

    public static List<Cutscene.Line> OutpostIntro() => new List<Cutscene.Line>
    {
        new Cutscene.Line("Narrator", "A week on. The Old Outpost is a forward camp again: new ropes on the tower, gas in the yard.", You),
        new Cutscene.Line("Pell", "Signal fire's stacked, the tower's sound, and I only fell off it twice. Today.", Pell),
        new Cutscene.Line("Tobin", "Commander, the ground. Feel that? It comes in waves. Like something's hitting the plain on purpose.", Tobin),
        new Cutscene.Line("Commander Ilse Marrow", "Everyone up. Walls, tower, the big trees. Whatever's coming, it wants us on the ground.", Marrow),
        new Cutscene.Line("Nyra Quell", "There. By the forest. It's... huge. And it's not running. It's waiting for us to come down.", Nyra),
    };
}
