using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Act 5, "Last Light" (brief: a siege of Halvard itself, mixing gear and titan-form combat, with the Sovereign as the
/// final boss and an ending shaped by your choices; in the epilogue Tobin takes command of the Hookwardens). Original script.
/// </summary>
public static class StoryAct5
{
    static readonly Color Marrow = new Color(0.9f, 0.35f, 0.3f);
    static readonly Color Tobin = new Color(0.45f, 0.75f, 0.95f);
    static readonly Color Nyra = new Color(0.85f, 0.6f, 0.35f);
    static readonly Color Brannoc = new Color(0.95f, 0.55f, 0.25f);
    static readonly Color Warden = new Color(0.75f, 0.7f, 0.9f);
    static readonly Color Kesh = new Color(0.85f, 0.75f, 0.4f);
    static readonly Color You = new Color(0.85f, 0.85f, 0.85f);
    public const string MissionName = "Act 5: Last Light";

    public static List<Cutscene.Line> SiegeIntro() => new List<Cutscene.Line>
    {
        new Cutscene.Line("Narrator", "Act 5. They reached the Ringwall an hour before it did. The Outer Ward gate was already open.", You),
        new Cutscene.Line("The Warden of the Gate", "Hookwardens. You should not have come back. The tribute is due, and tonight it is paid in full.", Warden),
        new Cutscene.Line("Commander Ilse Marrow", "You opened the gate for it.", Marrow),
        new Cutscene.Line("The Warden of the Gate", "I opened it a hundred years ago. My grandfather did. We have only ever been holding it ajar.", Warden),
        new Cutscene.Line("Narrator", "Then the tone came over the wall, and every titan for a hundred miles answered it.", You),
        new Cutscene.Line("Brannoc Hale", "Market square. It's standing in the market like it owns it.", Brannoc),
        new Cutscene.Line("Commander Ilse Marrow", "Gear when you can, the Hollow when you must. Break its voice, then its neck. This is the last light we get.", Marrow),
    };

    public static List<Cutscene.Line> Fall() => new List<Cutscene.Line>
    {
        new Cutscene.Line("Narrator", "The Sovereign fell across the market, and every titan in the ward fell with it, all at once, like a field of wheat in the wind.", You),
        new Cutscene.Line("Narrator", "In its nape was an old man in a mask much like the Warden's. His brother. Gone a hundred years.", You),
        new Cutscene.Line("Commander Ilse Marrow", "...Tobin. Come here. Take this. The cloak suits you better.", Marrow),
        new Cutscene.Line("Tobin", "Commander? Ilse. No. No, no, the medics are coming, just...", Tobin),
        new Cutscene.Line("Commander Ilse Marrow", "Listen. The Warden's in chains in the gatehouse. What happens to the truth now is not my choice. It's theirs.", Marrow),
        new Cutscene.Line("Narrator", "Everyone looked at you. The last one to carry a Primal heart.", You),
    };

    public const string ChoiceTell = "Tell the city everything";
    public const string ChoiceSeal = "Seal the truth, keep the peace";

    public static List<Cutscene.Line> EndingTell() => new List<Cutscene.Line>
    {
        new Cutscene.Line("Narrator", "You read the ledger aloud from the wall, page by page, to all three tiers at once.", You),
        new Cutscene.Line("Nyra Quell", "Crownreach is furious. Ashmarch is in the streets. Nobody's sleeping. It's wonderful.", Nyra),
        new Cutscene.Line("Kesh the Ferryman", "The gates are open for the first time in a hundred years. I'm going to be out of business.", Kesh),
        new Cutscene.Line("Narrator", "The Senate fell by spring. The wall still stands, but now it has doors.", You),
        Epilogue(),
        new Cutscene.Line("Tobin", "Commander Ilse Marrow held the gate for eleven minutes, and then for a hundred years. Hookwardens. We go out at dawn.", Tobin),
        new Cutscene.Line("Narrator", "THE LAST WALL. The end. Thank you for playing.", You),
    };

    public static List<Cutscene.Line> EndingSeal() => new List<Cutscene.Line>
    {
        new Cutscene.Line("Narrator", "You burned the ledger in the gatehouse brazier. The Warden's mask was hung on the wall, and the story became that he died a hero.", You),
        new Cutscene.Line("Brannoc Hale", "Peace bought with a lie. It's still peace, kid. I've bought worse.", Brannoc),
        new Cutscene.Line("Kesh the Ferryman", "Somebody always remembers. I'll keep a copy. For a price.", Kesh),
        new Cutscene.Line("Narrator", "The three tiers stayed three tiers. But no titan has come to the wall since.", You),
        Epilogue(),
        new Cutscene.Line("Tobin", "There are eight more hearts out there, somewhere. One of them is ours. Hookwardens. We go out at dawn.", Tobin),
        new Cutscene.Line("Narrator", "THE LAST WALL. The end. Thank you for playing.", You),
    };

    static Cutscene.Line Epilogue() => new Cutscene.Line("Narrator", "Epilogue. A year later, Tobin Reyl took command of the Hookwardens, in a cloak a little too big for him.", You);
}
