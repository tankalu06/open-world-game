using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Act 4, "Nine Hearts" (brief: Story mode and cast): the truth about where titans come from. Original script.
/// Mission 1: the Bonefields, the Sovereign's lair.
/// </summary>
public static class StoryAct4
{
    public static readonly Color Marrow = new Color(0.9f, 0.35f, 0.3f);
    public static readonly Color Tobin = new Color(0.45f, 0.75f, 0.95f);
    public static readonly Color Nyra = new Color(0.85f, 0.6f, 0.35f);
    public static readonly Color Pell = new Color(0.95f, 0.8f, 0.4f);
    public static readonly Color Kesh = new Color(0.85f, 0.75f, 0.4f);
    static readonly Color You = new Color(0.85f, 0.85f, 0.85f);

    public const string ChapterTitle = "ACT 4: NINE HEARTS";

    public static List<Cutscene.Line> AshIntro() => new List<Cutscene.Line>
    {
        new Cutscene.Line("Narrator", "Act 4. Past the last map Tobin ever drew: the Bonefields.", You),
        new Cutscene.Line("Kesh the Ferryman", "This is where my maps stop, too. My father brought one expedition here. He came back alone and never spoke again.", Kesh),
        new Cutscene.Line("Tobin", "The ledger called it the First. The thing the draught was made from. Every titan has a little of it in them.", Tobin),
        new Cutscene.Line("Commander Ilse Marrow", "And the Sovereign sleeps in its ribs. We look. We learn. We leave. Nobody fights anything today.", Marrow),
        new Cutscene.Line("Nyra Quell", "Nobody fights anything. Right. I'll write that down too.", Nyra),
    };

    public static List<Cutscene.Line> AshOutro() => new List<Cutscene.Line>
    {
        new Cutscene.Line("Commander Ilse Marrow", "Everyone out? Everyone. Good. Don't look back.", Marrow),
        new Cutscene.Line("Tobin", "It wasn't sleeping. It was waiting. For the wall to fall, the Warden to open the gates, and every titan to walk home to it.", Tobin),
        new Cutscene.Line("Kesh the Ferryman", "Then you'd better get home first, Hookwardens.", Kesh),
        new Cutscene.Line("Narrator", "Act 4, Mission 1 complete: the Bonefields. The last war is coming to the Ringwall.", You),
    };
}
