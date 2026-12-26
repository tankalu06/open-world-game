using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Act 1, "The Ringwall" (brief: Story mode and cast). Original script for the first mission,
/// "First Breach": the Outer Ward wall gives way during your first patrol and the recruits are
/// sent in. Lines are spoken by the brief's original cast.
/// </summary>
public static class StoryAct1
{
    static readonly Color Marrow = new Color(0.9f, 0.35f, 0.3f);   // Commander Ilse Marrow
    static readonly Color Tobin = new Color(0.45f, 0.75f, 0.95f);  // Tobin, the sharp young strategist
    static readonly Color Pell = new Color(0.95f, 0.8f, 0.4f);     // Pell, a fellow recruit
    static readonly Color You = new Color(0.85f, 0.85f, 0.85f);

    static readonly Color Brannoc = new Color(0.95f, 0.55f, 0.25f); // Brannoc Hale, "the Iron Kite"
    static readonly Color Nyra = new Color(0.85f, 0.6f, 0.35f);     // Nyra Quell, the prodigy

    /// <summary>Act 1, Mission 1: training at the Drill Yard.</summary>
    public static List<Cutscene.Line> TrainingIntro() => new List<Cutscene.Line>
    {
        new Cutscene.Line("Narrator", "Halvard. Three tiers on a mountain, one wall at its foot. Every Hookwarden's first day starts at the Drill Yard by the gate.", You),
        new Cutscene.Line("Brannoc Hale", "So you're the new ones. I'm Brannoc. They call me the Iron Kite. By sundown you'll know why I laugh at titans.", Brannoc),
        new Cutscene.Line("Nyra Quell", "Forty-one kills. He's got two hundred and six. I write everyone's down, so don't embarrass me.", Nyra),
        new Cutscene.Line("Pell", "Rig's tuned, gas is full, blades are sharp. Please bring all three back. Especially the rig. I built the rig.", Pell),
        new Cutscene.Line("Tobin", "The rings run down the avenue to the gate. The dummies are past the last house. I timed the course. It's... it's tight.", Tobin),
        new Cutscene.Line("Brannoc Hale", "Enough talk. Hooks first. Let's see you fly.", Brannoc),
    };

    public static List<Cutscene.Line> TrainingOutro() => new List<Cutscene.Line>
    {
        new Cutscene.Line("Brannoc Hale", "Ha! Clean through the neck! That's a Hookwarden cut.", Brannoc),
        new Cutscene.Line("Nyra Quell", "Not bad. Still behind me.", Nyra),
        new Cutscene.Line("Tobin", "Brannoc... the bells. That's the Outer Ward alarm.", Tobin),
        new Cutscene.Line("Brannoc Hale", "Then lesson two is a real one. Stay close to Marrow and keep your hooks high. Go!", Brannoc),
        new Cutscene.Line("Narrator", "Act 1, Mission 1 complete. Next: First Breach.", You),
    };

    public const string ChapterTitle = "ACT 1: THE RINGWALL";
    public const string MissionTitle = "First Breach";

    public static List<Cutscene.Line> Intro() => new List<Cutscene.Line>
    {
        new Cutscene.Line("Narrator", "Halvard, the city on the mountain. For ninety years the Ringwall has kept the titans out of Ashmarch.", You),
        new Cutscene.Line("Pell", "Third patrol this week and nothing but crows. Do they even make titans anymore?", Pell),
        new Cutscene.Line("Tobin", "Don't. The east gate's been cracked since spring. The Senate keeps 'reviewing' the repair budget.", Tobin),
        new Cutscene.Line("Narrator", "Then the ground shook.", You),
        new Cutscene.Line("Pell", "That's... that's not thunder.", Pell),
        new Cutscene.Line("Commander Ilse Marrow", "Breach in the Outer Ward! Recruits, on me. Bells are ringing and Crownreach has already sealed its gates.", Marrow),
        new Cutscene.Line("Commander Ilse Marrow", "You trained for this. Hooks high, cuts deep, necks not knees. Buy the families time to reach the lifts.", Marrow),
        new Cutscene.Line("Tobin", "They walk through the low houses. Stay above the rooftops and use the towers.", Tobin),
    };

    public static List<Cutscene.Line> Outro(int kills, string rank) => new List<Cutscene.Line>
    {
        new Cutscene.Line("Pell", "Is that... all of them? Tell me that's all of them.", Pell),
        new Cutscene.Line("Tobin", $"Eight down. Rank {rank}. The lifts got most of the Outer Ward out.", Tobin),
        new Cutscene.Line("Commander Ilse Marrow", "Most. Write down the names of the rest, recruit. We carry every one of them.", Marrow),
        new Cutscene.Line("Commander Ilse Marrow", "The wall didn't crack on its own. Something knew where to push. Get some sleep. It's going to be a long year.", Marrow),
        new Cutscene.Line("Narrator", "End of Act 1, Mission 1. The Ringwall stands, for now.", You),
    };

    /// <summary>Where the camera looks during Act 1 cutscenes: the breach in the wall.</summary>
    public static Vector3 FocusPoint => new Vector3(0f, 0f, -150f);
}
