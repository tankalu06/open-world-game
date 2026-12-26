using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Cutscene scripts for the Primal Titan boss fights (brief M5). Original lines spoken by the brief's
/// cast. The Tide's holder is still unknown here: in the story nobody yet knows the Primals are human.
/// </summary>
public static class StoryBosses
{
    static readonly Color Marrow = new Color(0.9f, 0.35f, 0.3f);
    static readonly Color Tobin = new Color(0.45f, 0.75f, 0.95f);
    static readonly Color Brannoc = new Color(0.95f, 0.55f, 0.25f);
    static readonly Color Nyra = new Color(0.85f, 0.6f, 0.35f);
    static readonly Color Narrator = new Color(0.85f, 0.85f, 0.85f);
    static readonly Color Rhea = new Color(0.62f, 0.66f, 0.72f);
    static readonly Color Pell = new Color(0.7f, 0.85f, 0.5f);
    static readonly Color Kesh = new Color(0.95f, 0.8f, 0.3f);

    public static List<Cutscene.Line> TideIntro() => new List<Cutscene.Line>
    {
        new Cutscene.Line("Narrator", "It came through the gate at dusk. Bigger than the others, hunched, its shoulders ridged like a cliff face.", Narrator),
        new Cutscene.Line("Nyra Quell", "That one isn't walking like the rest. It's... looking for something.", Nyra),
        new Cutscene.Line("Brannoc Hale", "Ha! Ugly brute. Watch its hands, kite. When those come down, the whole street goes with them.", Brannoc),
        new Cutscene.Line("Tobin Reyl", "It s-slams, then it waits. Every time. Four, five breaths with its legs locked. Stay high when it rears up, then go for the knees.", Tobin),
        new Cutscene.Line("Commander Ilse Marrow", "Its neck is armoured like stone. Bring it down first. Nobody fights it on the ground. Go.", Marrow),
    };

    public static List<Cutscene.Line> TideOutro() => new List<Cutscene.Line>
    {
        new Cutscene.Line("Brannoc Hale", "Down it goes! Ha! Tell the forge I want that shoulder plate for a blade.", Brannoc),
        new Cutscene.Line("Tobin Reyl", "Wait. Look at the nape. There's something in there. Someone.", Tobin),
        new Cutscene.Line("Narrator", "By the time the steam cleared, the nape was empty. Footprints led away towards the gate, small ones. Human.", Narrator),
        new Cutscene.Line("Commander Ilse Marrow", "Nobody speaks of this. Not to the Senate, not to your mothers. Not until I understand it.", Marrow),
    };

    public static List<Cutscene.Line> WeaverIntro() => new List<Cutscene.Line>
    {
        new Cutscene.Line("Narrator", "Two days after the Tide, the bells rang again. This one didn't walk in. It swung.", Narrator),
        new Cutscene.Line("Nyra Quell", "It's... it's using lines. Like us. Who taught a titan to fly?", Nyra),
        new Cutscene.Line("Tobin Reyl", "Look at its arms. Those cords come out of its own flesh. It throws one at a tower, then swings on it.", Tobin),
        new Cutscene.Line("Brannoc Hale", "Then we cut the rope! Fly through that cord with your blades out and it drops like a sack of iron.", Brannoc),
        new Cutscene.Line("Commander Ilse Marrow", "It guards its neck on the ground. Bring it down out of the sky first. Hookwardens, take the rooftops.", Marrow),
    };

    public static List<Cutscene.Line> WeaverOutro() => new List<Cutscene.Line>
    {
        new Cutscene.Line("Nyra Quell", "Three cords, three cuts. Write that down, Brannoc. In my notebook, not yours.", Nyra),
        new Cutscene.Line("Tobin Reyl", "Two of them now, and both fought like they'd trained. Titans don't train.", Tobin),
        new Cutscene.Line("Narrator", "Again the nape was empty when the steam cleared. Again the footprints led away. This time, Marrow followed them.", Narrator),
    };

    public static List<Cutscene.Line> LanternIntro() => new List<Cutscene.Line>
    {
        new Cutscene.Line("Narrator", "It came at dusk, walking up the avenue from the gate. It had no eyes. Something in its chest was burning.", Narrator),
        new Cutscene.Line("Tobin Reyl", "Don't look at the light! Last night it lit up once and the whole east patrol fell out of the sky. Blind, all of them.", Tobin),
        new Cutscene.Line("Nyra Quell", "So we don't look. We go round.", Nyra),
        new Cutscene.Line("Brannoc Hale", "When it burns, get behind it or behind a wall. After the flash it's dark and slow. That's when you take the neck. From behind, mind. It feels you coming from the front.", Brannoc),
        new Cutscene.Line("Commander Ilse Marrow", "Spread out, keep moving, never stand in front of it. Go.", Marrow),
    };

    public static List<Cutscene.Line> LanternOutro() => new List<Cutscene.Line>
    {
        new Cutscene.Line("Brannoc Hale", "Ha! Lights out!", Brannoc),
        new Cutscene.Line("Tobin Reyl", "Three now. The Tide, the Weaver, the Lantern. Each one fought differently, and each one had a way to beat it. Almost like... like they were made to be beaten.", Tobin),
        new Cutscene.Line("Narrator", "The core went dark and the steam rose. The nape was empty again. This time something was left inside: a brass button from a Hookwarden coat.", Narrator),
        new Cutscene.Line("Commander Ilse Marrow", "...Count the coats, Pell. All of them. Tonight.", Marrow),
    };

    public static List<Cutscene.Line> HollowIntro() => new List<Cutscene.Line>
    {
        new Cutscene.Line("Narrator", "Smoke rolled up the lanes of Ashmarch with no fire under it. In the middle of it something thin and grey stood up, and kept standing up, taller than the houses.", Narrator),
        new Cutscene.Line("Nyra Quell", "Rhea was meant to be scouting these lanes. Has anyone seen her?", Nyra),
        new Cutscene.Line("Tobin Reyl", "N-not since dawn. Look at it. It's... coming apart at the edges. Like it's only half there.", Tobin),
        new Cutscene.Line("Brannoc Hale", "Half there is still too much. Get close and it melts away. Watch where the smoke gathers, that's where it comes back. Hit it the second it's solid.", Brannoc),
        new Cutscene.Line("Commander Ilse Marrow", "You'll get one heartbeat each time. Don't waste it.", Marrow),
    };

    public static List<Cutscene.Line> HollowOutro() => new List<Cutscene.Line>
    {
        new Cutscene.Line("Brannoc Hale", "Got it! Caught the smoke by the neck!", Brannoc),
        new Cutscene.Line("Narrator", "The body came apart into ash before it hit the ground. The nape was empty. The smoke drifted east, against the wind, towards the wall.", Narrator),
        new Cutscene.Line("Rhea Thorne", "...Sorry. I lost the trail in the east lanes. Did I miss it?", Rhea),
        new Cutscene.Line("Nyra Quell", "You missed it. You've got ash in your hair, Rhea.", Nyra),
    };

    public static List<Cutscene.Line> GlassIntro() => new List<Cutscene.Line>
    {
        new Cutscene.Line("Narrator", "Something crossed the market faster than the eye could follow. Where it stopped, the morning light broke into colours on its skin.", Narrator),
        new Cutscene.Line("Tobin Reyl", "It c-cleared the whole square in under a second. We can't out-swing that.", Tobin),
        new Cutscene.Line("Nyra Quell", "Then we don't. Look how it stops. It can't turn at that speed. It slides.", Nyra),
        new Cutscene.Line("Brannoc Hale", "It's glass! Pretty and quick, and it breaks. When it glints, it's coming: get off its line. When it skids, one good cut to a leg and the whole thing shatters.", Brannoc),
        new Cutscene.Line("Commander Ilse Marrow", "Don't chase it. Let it come to you.", Marrow),
    };

    public static List<Cutscene.Line> GlassOutro() => new List<Cutscene.Line>
    {
        new Cutscene.Line("Nyra Quell", "Logged. That's mine, Brannoc. Page forty-one.", Nyra),
        new Cutscene.Line("Brannoc Hale", "Ha! I'll have it back by supper.", Brannoc),
        new Cutscene.Line("Narrator", "The crystal crumbled to sand as the steam rose. The nape was empty, like all the others. Pell swept a handful of the sand into a jar.", Narrator),
        new Cutscene.Line("Pell Ashdown", "Same stuff as the gas canisters' lining. Exactly the same. Now why would that be?", Pell),
    };

    public static List<Cutscene.Line> WardenIntro() => new List<Cutscene.Line>
    {
        new Cutscene.Line("Narrator", "It planted itself in the avenue like a gatepost and would not move. Its forearms had grown into great plates of bone, and it held them up before its face like a soldier at a wall.", Narrator),
        new Cutscene.Line("Nyra Quell", "I put two hooks into it and they just... bounced. It knew where I was coming from.", Nyra),
        new Cutscene.Line("Tobin Reyl", "It's not attacking. It's g-guarding. Guarding the road to the market. Why would a titan guard anything?", Tobin),
        new Cutscene.Line("Brannoc Hale", "Ha! A titan with a shield. Then we do what you do with any shieldman: make him swing it. Hit it, let it brace, and while it's planted, go round the back.", Brannoc),
        new Cutscene.Line("Commander Ilse Marrow", "And don't stand in front of it once it's set. It hits back.", Marrow),
    };

    public static List<Cutscene.Line> WardenOutro() => new List<Cutscene.Line>
    {
        new Cutscene.Line("Brannoc Hale", "Down it goes! Every shield has a back.", Brannoc),
        new Cutscene.Line("Narrator", "The bone plates cracked as the body steamed away. Under them, burned into the skin of its forearm, was a mark: the crossed keys of the Warden of the Gate.", Narrator),
        new Cutscene.Line("Tobin Reyl", "That's the city lord's seal. On a titan. How is that... possible?", Tobin),
        new Cutscene.Line("Commander Ilse Marrow", "Nobody speaks of this. Not yet. Burn your notes, Tobin.", Marrow),
    };

    public static List<Cutscene.Line> BurrowerIntro() => new List<Cutscene.Line>
    {
        new Cutscene.Line("Narrator", "The cobbles of the west lanes were heaving like a sea. Then something long and grey came up out of the street on all fours, shook the dirt off and looked at the rooftops.", Narrator),
        new Cutscene.Line("Tobin Reyl", "It came up from underneath. The ground squad never s-saw it. It just... opened under them.", Tobin),
        new Cutscene.Line("Nyra Quell", "Then nobody touches the ground. Stay on the roofs, stay on your wires.", Nyra),
        new Cutscene.Line("Brannoc Hale", "Watch the street, kite. When the cracks spread under you, you've got a heartbeat to get high. If it comes up and misses, it's stuck like a cork in a bottle. That's your cut.", Brannoc),
        new Cutscene.Line("Commander Ilse Marrow", "Every street in the west lanes is its ground. Make it pay for every hole.", Marrow),
    };

    public static List<Cutscene.Line> BurrowerOutro() => new List<Cutscene.Line>
    {
        new Cutscene.Line("Brannoc Hale", "Pulled the cork! Ha!", Brannoc),
        new Cutscene.Line("Narrator", "It steamed away half in and half out of its last hole. Below it, the tunnel didn't end in earth. It ended in old stonework: a passage, running under the wall, towards the outside.", Narrator),
        new Cutscene.Line("Kesh Morrow", "Well, well. So that's how it got in. Funny, I thought that old run was mine alone.", Kesh),
        new Cutscene.Line("Commander Ilse Marrow", "Seal it. And somebody find out who else knows about these.", Marrow),
    };

    public static List<Cutscene.Line> MimicIntro() => new List<Cutscene.Line>
    {
        new Cutscene.Line("Narrator", "It had no face. Where a face should be there was only a smooth silver curve, and in it the Hookwardens saw themselves, stretched and bent.", Narrator),
        new Cutscene.Line("Nyra Quell", "It just slammed the ground like the Tide did. Then it lit up like the Lantern. It's doing all of them!", Nyra),
        new Cutscene.Line("Tobin Reyl", "Not all at once. One at a time, and w-weaker. And look: every time it swaps, it... wobbles. Like it has to remember what shape to be.", Tobin),
        new Cutscene.Line("Brannoc Hale", "Then we fight whatever it's pretending to be, the way we beat the real one. And when it wobbles, we take its neck.", Brannoc),
        new Cutscene.Line("Commander Ilse Marrow", "Every lesson you've paid for in blood. Use all of them.", Marrow),
    };

    public static List<Cutscene.Line> MimicOutro() => new List<Cutscene.Line>
    {
        new Cutscene.Line("Nyra Quell", "Got it! Page forty-two. Brannoc, you're falling behind.", Nyra),
        new Cutscene.Line("Narrator", "As it steamed away the mirror face cleared, and for a moment it showed not the Hookwardens but a hall none of them knew: nine chairs around a table, and one at the head of it, taller than the rest.", Narrator),
        new Cutscene.Line("Tobin Reyl", "Nine chairs. Nine of them. And one... in charge.", Tobin),
        new Cutscene.Line("Commander Ilse Marrow", "Then there's one left. And it's the one that's been giving the orders.", Marrow),
    };

    public static List<Cutscene.Line> SovereignIntro() => new List<Cutscene.Line>
    {
        new Cutscene.Line("Narrator", "At the last light of the day it walked into the market and stopped, as if it owned the place. It stood half again as tall as any titan the Hookwardens had ever seen, robed in great folds of hardened skin.", Narrator),
        new Cutscene.Line("Tobin Reyl", "The titans in the west ward just... stopped. All of them. They're turning. They're all looking at us at once.", Tobin),
        new Cutscene.Line("Nyra Quell", "Its throat. Look at its throat. It's swelling up like a bellows.", Nyra),
        new Cutscene.Line("Brannoc Hale", "That's the voice that's been calling them. Cut that and they're just a crowd again. Cut that, and it's ours.", Brannoc),
        new Cutscene.Line("Commander Ilse Marrow", "This is the one. Everything we've lost, we lost to this. Hookwardens: end it.", Marrow),
    };

    public static List<Cutscene.Line> SovereignOutro() => new List<Cutscene.Line>
    {
        new Cutscene.Line("Narrator", "The great body sank to the stones, and all across the ward the lesser titans fell with it, as if a string had been cut. Then the city was quiet for the first time in a hundred years.", Narrator),
        new Cutscene.Line("Brannoc Hale", "...Ha. Ha! Is that it? Is it over?", Brannoc),
        new Cutscene.Line("Tobin Reyl", "The nape's empty. Like all the others. Someone was in there. Someone who could call every titan in the world.", Tobin),
        new Cutscene.Line("Commander Ilse Marrow", "Then this isn't over. It's beginning. And the Warden of the Gate has questions to answer.", Marrow),
    };
}
