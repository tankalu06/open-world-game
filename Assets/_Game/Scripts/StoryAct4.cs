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

    public static readonly Color Brannoc = new Color(0.95f, 0.55f, 0.25f);
    public const string HeartsName = "Act 4: Nine Hearts";

    public static List<Cutscene.Line> HeartsIntro() => new List<Cutscene.Line>
    {
        new Cutscene.Line("Narrator", "Three days later, against every order, they rode back. Marrow could not stand, so she gave the orders from a cart.", You),
        new Cutscene.Line("Tobin", "I found the rest of the ledger in Kesh's coat. The First had nine hearts. Nine people ate them. Nine Primal Titans. The Hollow was one. You carry it now.", Tobin),
        new Cutscene.Line("Kesh the Ferryman", "And the wall wasn't built to keep titans out. It was built to keep the Sovereign's voice in. The Warden's family has paid it tribute for a hundred years.", Kesh),
        new Cutscene.Line("Commander Ilse Marrow", "It wakes tonight. If it walks, every titan walks with it, and the gates will be open when they arrive. So we wake it first, on our ground.", Marrow),
        new Cutscene.Line("Brannoc Hale", "Our ground. It's a graveyard, Ilse.", Brannoc),
        new Cutscene.Line("Commander Ilse Marrow", "Then nobody has to dig.", Marrow),
    };

    public static List<Cutscene.Line> SovereignWakes() => new List<Cutscene.Line>
    {
        new Cutscene.Line("Narrator", "In the ribs of the First, something stood up that had been kneeling for a hundred years. The ash slid off it like water.", You),
        new Cutscene.Line("Nyra Quell", "Its throat's moving. Here they come.", Nyra),
        new Cutscene.Line("Commander Ilse Marrow", "Break its voice. Make it kneel. Hurt it badly enough and it won't have the strength to reach the wall.", Marrow),
    };

    public static List<Cutscene.Line> HeartsOutro() => new List<Cutscene.Line>
    {
        new Cutscene.Line("Narrator", "It tore itself free of the ribs and ran, bleeding steam, north across the ash. Towards Halvard.", You),
        new Cutscene.Line("Tobin", "We hurt it. We didn't stop it. It's going home. To the gate. To him.", Tobin),
        new Cutscene.Line("Commander Ilse Marrow", "Then we ride harder than it walks. Sound the horn. Everyone goes home tonight.", Marrow),
        new Cutscene.Line("Narrator", "Act 4 complete: Nine Hearts. The last light is falling on the Ringwall.", You),
    };
}
