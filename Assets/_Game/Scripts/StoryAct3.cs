using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Act 3, "The Traitor's Nape" (brief: Story mode and cast). Original script. Mission 1: "The Drowned City", where
/// the squad finds the first proof of where titans come from, and Rhea Thorne slips away.
/// </summary>
public static class StoryAct3
{
    public static readonly Color Marrow = new Color(0.9f, 0.35f, 0.3f);
    public static readonly Color Tobin = new Color(0.45f, 0.75f, 0.95f);
    public static readonly Color Nyra = new Color(0.85f, 0.6f, 0.35f);
    public static readonly Color Brannoc = new Color(0.95f, 0.55f, 0.25f);
    public static readonly Color Rhea = new Color(0.7f, 0.72f, 0.75f);
    public static readonly Color Kesh = new Color(0.85f, 0.75f, 0.4f);
    static readonly Color You = new Color(0.85f, 0.85f, 0.85f);

    public const string ChapterTitle = "ACT 3: THE TRAITOR'S NAPE";

    public static List<Cutscene.Line> DrownedIntro() => new List<Cutscene.Line>
    {
        new Cutscene.Line("Narrator", "Act 3. Over the eastern pass, three days' ride from the Ringwall, a valley full of mist.", You),
        new Cutscene.Line("Kesh the Ferryman", "Welcome to the Sunken City. Gas, blades and a guide, all for one Senate seal you'll pretend you never signed.", Kesh),
        new Cutscene.Line("Commander Ilse Marrow", "The Warden says this place never existed. That's why we came.", Marrow),
        new Cutscene.Line("Rhea Thorne", "...The water's too still. Something's under it.", Rhea),
        new Cutscene.Line("Nyra Quell", "Rhea speaks! Write that down, Tobin. First words this month.", Nyra),
        new Cutscene.Line("Tobin", "I-I'm writing everything down. That's the point. Every titan track for a month leads here.", Tobin),
    };

    public static string ClueLine(int i)
    {
        switch (i)
        {
            case 0: return "A scholar's ledger. 'Subject nine took the draught at dawn. By noon it stood forty metres tall and knew no one.' Subjects. They were people.";
            case 1: return "Carvings. A line of people walking into... a giant. Look at the last one. It's wearing the same coat as the first.";
            default: return "A vault, and a crest on the door. A gate and a key. That's the Warden's seal. Whatever they did here, the city was paying for it.";
        }
    }

    public static List<Cutscene.Line> DrownedOutro() => new List<Cutscene.Line>
    {
        new Cutscene.Line("Commander Ilse Marrow", "Titans were people. Made, not born. And our own Warden's seal is on the door.", Marrow),
        new Cutscene.Line("Brannoc Hale", "Then who's been lighting the lamps down there for a hundred years?", Brannoc),
        new Cutscene.Line("Tobin", "Commander... Rhea's horse is still tied up. Her gear isn't. Nobody's seen her since the overlook.", Tobin),
        new Cutscene.Line("Kesh the Ferryman", "Funny thing about scouts. They always know the way back. Even when nobody showed them.", Kesh),
        new Cutscene.Line("Narrator", "Act 3, Mission 1 complete: The Drowned City. Next: the Hollow.", You),
    };

    public static List<Cutscene.Line> HollowIntro() => new List<Cutscene.Line>
    {
        new Cutscene.Line("Narrator", "Two days later. The squad goes back into the mist to find Rhea Thorne.", You),
        new Cutscene.Line("Nyra Quell", "Rhea! It's us! Your horse is fine, you idiot, come home!", Nyra),
        new Cutscene.Line("Rhea Thorne", "You read the ledger. Then you know. My village drank that draught a hundred years ago. We never stopped being people. Only you stopped seeing us.", Rhea),
        new Cutscene.Line("Commander Ilse Marrow", "Rhea. Step away from the edge.", Marrow),
        new Cutscene.Line("Rhea Thorne", "I'm sorry, Commander. Your Warden built the wall to keep this a secret. I'm going to bring it down.", Rhea),
        new Cutscene.Line("Tobin", "Smoke. She's... she's turning to smoke. Rhea's the Hollow!", Tobin),
    };

    public static List<Cutscene.Line> InheritanceIntro() => new List<Cutscene.Line>
    {
        new Cutscene.Line("Narrator", "Rhea fell into the water and did not come up. Something of hers came out of it, and into you: a heart that burns like a coal.", You),
        new Cutscene.Line("Tobin", "Commander, the Outer Ward. The wall's gone again. Six of them, maybe more, and the lifts are jammed.", Tobin),
        new Cutscene.Line("Commander Ilse Marrow", "Then we hold. Hookwardens, with me.", Marrow),
        new Cutscene.Line("Narrator", "Ilse Marrow held the lift gate for eleven minutes. Then a hand closed over the gate, and over her.", You),
        new Cutscene.Line("Brannoc Hale", "I've got her. She's breathing. Barely. And they're still coming. Whatever Rhea gave you, kid... if you can use it, use it now.", Brannoc),
    };
}
