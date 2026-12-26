using UnityEngine;

// Enums follow the brief's "Every titan is unique" trait table.
public enum TitanType { Wanderer, Erratic, Brute }
public enum Build { Lanky, Skeletal, PotBellied, Obese, Stocky, Muscular, Hunched, TopHeavy }
public enum HeadShape { Round, Long, SquareJawed, Narrow }
public enum HairStyle { Bald, Cropped, Shaggy, LongLank, Receding, Topknot, Patchy }
public enum EyeShape { Round, Narrow, Hooded, Bulging, Sunken }
public enum NoseShape { Flat, Hooked, Tiny, Broad }
public enum MouthShape { Thin, Wide, Lipless, Overfull }
public enum Teeth { Even, Gapped, TooMany }
public enum SkinMarks { None, Freckles, Moles, Wrinkles, Blotches }
public enum Archetype { Grinner, Mourner, Blank, ChildFace, Elder, Startled }
public enum Quirk { HeadTilt, Limp, KnuckleDrag, Crawl, SlowBlink, Twitch, HumsOrGiggles, Sways }
public enum FavouriteAttack { Swipe, Grab, Stomp, BodySlam }

/// <summary>
/// Everything that makes one titan different from every other: size, build, head, hair, eyes,
/// nose and mouth, skin, expression archetype, one quirk, and behaviour. Rolled from a seed,
/// so the same seed always gives the same titan (for story titans); TitanBody builds from it.
/// Proportions are multipliers where 1 = the default titan.
/// </summary>
[System.Serializable]
public class TitanTraits
{
    [Tooltip("Same seed = same titan every time")]
    public int seed;
    public TitanType type = TitanType.Wanderer;
    [Tooltip("Metres: Small 6-9, Standard 13-17, Large 23-27")]
    public float height = 15f;

    [Header("Build")]
    public Build build = Build.Stocky;
    [Range(0.65f, 1.7f)] public float width = 1f;
    [Range(0.8f, 1.9f)] public float belly = 1f;
    [Range(0.8f, 1.45f)] public float armLength = 1f;
    [Range(0.8f, 1.25f)] public float legLength = 1f;
    [Range(0.55f, 1.6f)] public float limbThickness = 1f;
    [Range(0.8f, 1.5f)] public float chestSize = 1f;
    [Tooltip("Forward stoop in degrees")]
    [Range(-5f, 45f)] public float hunch = 0f;

    [Header("Head")]
    public HeadShape headShape = HeadShape.Round;
    [Tooltip("1 = head is 1/6 of height. 1.2 = about 1/5, 0.85 = about 1/7")]
    [Range(0.8f, 1.6f)] public float headSize = 1f;
    [Range(0.6f, 1.6f)] public float earSize = 1f;
    public bool earsStickOut;

    [Header("Hair")]
    public HairStyle hair = HairStyle.Cropped;
    public Color hairColour = new Color(0.15f, 0.1f, 0.07f);

    [Header("Eyes")]
    public EyeShape eyeShape = EyeShape.Round;
    [Range(0.6f, 1.8f)] public float eyeSize = 1f;
    [Range(0.8f, 1.4f)] public float eyeSpacing = 1f;
    [Tooltip("Pinprick 0.3 .. oversized 1.8")]
    [Range(0.3f, 1.8f)] public float pupilSize = 1f;
    public Color irisColour = new Color(0.3f, 0.2f, 0.12f);
    public bool milkyEyes;
    [Tooltip("One eye a different colour")]
    public bool mismatchedEye;

    [Header("Nose and mouth")]
    public NoseShape nose = NoseShape.Flat;
    public MouthShape mouth = MouthShape.Wide;
    public Teeth teeth = Teeth.Even;

    [Header("Skin")]
    public Color skin = new Color(0.86f, 0.66f, 0.56f);
    public SkinMarks marks = SkinMarks.None;

    [Header("Expression and quirk")]
    public Archetype archetype = Archetype.Grinner;
    [Range(0.3f, 1f)] public float intensity = 0.8f;
    public Quirk quirk = Quirk.HeadTilt;
    [Tooltip("-1 = left, 1 = right (for limp and head tilt)")]
    public int quirkSide = 1;

    [Header("Behaviour")]
    [Range(0.6f, 1.5f)] public float walkSpeed = 1f;
    [Range(0.1f, 1.2f)] public float reactionTime = 0.5f;
    [Range(0f, 1f)] public float aggression = 0.6f;
    public FavouriteAttack favouriteAttack = FavouriteAttack.Swipe;

    // ---------------------------------------------------------------- palettes (from the brief)

    static readonly Color[] SkinTones =
    {
        new Color(0.95f, 0.80f, 0.76f), // pale pink
        new Color(0.80f, 0.68f, 0.50f), // olive
        new Color(0.84f, 0.64f, 0.48f), // tan
        new Color(0.62f, 0.44f, 0.32f), // brown
        new Color(0.40f, 0.27f, 0.20f), // deep brown
        new Color(0.74f, 0.72f, 0.66f), // waxy grey
        new Color(0.88f, 0.80f, 0.58f), // waxy yellow
        new Color(0.85f, 0.70f, 0.70f), // grey-pink
    };

    static readonly Color[] HairColours =
    {
        new Color(0.06f, 0.05f, 0.05f), // black
        new Color(0.22f, 0.14f, 0.09f), // brown
        new Color(0.45f, 0.18f, 0.08f), // auburn
        new Color(0.80f, 0.66f, 0.40f), // blond
        new Color(0.55f, 0.55f, 0.55f), // grey
        new Color(0.90f, 0.90f, 0.88f), // white
        new Color(0.85f, 0.88f, 0.92f), // unnatural pale blue-white
        new Color(0.92f, 0.85f, 0.88f), // unnatural pale pink-white
    };

    static readonly Color[] IrisColours =
    {
        new Color(0.30f, 0.18f, 0.10f), // brown
        new Color(0.45f, 0.48f, 0.50f), // grey
        new Color(0.55f, 0.70f, 0.85f), // pale blue
    };

    // ---------------------------------------------------------------- rolling

    /// <summary>Roll a brand-new titan. Pass a seed to get the same one again.</summary>
    public static TitanTraits Random(TitanType type, int seed = 0)
    {
        if (seed == 0) seed = UnityEngine.Random.Range(1, int.MaxValue);
        var r = new System.Random(seed);
        var t = new TitanTraits { seed = seed, type = type };

        // Height tier with a random spread inside it.
        switch (type)
        {
            case TitanType.Brute: t.height = Range(r, 23f, 27f); break;
            case TitanType.Erratic: t.height = Range(r, 13f, 17f); break;
            default: t.height = r.NextDouble() < 0.3 ? Range(r, 6f, 9f) : Range(r, 13f, 17f); break;
        }

        // Build: a main preset blended with a second one, so it's never just a preset.
        Build main = type == TitanType.Erratic ? Pick(r, new[] { Build.Lanky, Build.Skeletal, Build.Hunched })
                   : type == TitanType.Brute ? Pick(r, new[] { Build.Obese, Build.Stocky, Build.Muscular, Build.TopHeavy })
                   : Pick(r, (Build[])System.Enum.GetValues(typeof(Build)));
        Build second = Pick(r, (Build[])System.Enum.GetValues(typeof(Build)));
        t.build = main;
        ApplyBuild(t, main, 1f);
        ApplyBuild(t, second, Range(r, 0.1f, 0.4f));

        RandomLook(t, r);

        // Behaviour.
        t.walkSpeed = Range(r, 0.8f, 1.25f);
        t.reactionTime = type == TitanType.Erratic ? Range(r, 0.1f, 0.3f) : Range(r, 0.35f, 1.1f);
        t.aggression = type == TitanType.Erratic ? Range(r, 0.8f, 1f) : Range(r, 0.3f, 0.9f);
        t.favouriteAttack = type == TitanType.Brute ? Pick(r, new[] { FavouriteAttack.Stomp, FavouriteAttack.BodySlam, FavouriteAttack.Swipe })
                          : (FavouriteAttack)r.Next(4);
        if (t.archetype == Archetype.Elder) { t.walkSpeed *= 0.8f; t.reactionTime += 0.4f; }
        if (t.archetype == Archetype.Startled) t.reactionTime *= 0.5f;
        return t;
    }

    static void ApplyBuild(TitanTraits t, Build b, float k)
    {
        void Mul(ref float v, float m) => v *= Mathf.Lerp(1f, m, k);
        switch (b)
        {
            case Build.Lanky: Mul(ref t.width, 0.85f); Mul(ref t.armLength, 1.15f); Mul(ref t.legLength, 1.12f); Mul(ref t.limbThickness, 0.8f); break;
            case Build.Skeletal: Mul(ref t.width, 0.75f); Mul(ref t.belly, 0.85f); Mul(ref t.limbThickness, 0.62f); Mul(ref t.chestSize, 0.9f); break;
            case Build.PotBellied: Mul(ref t.belly, 1.6f); Mul(ref t.limbThickness, 0.9f); break;
            case Build.Obese: Mul(ref t.width, 1.4f); Mul(ref t.belly, 1.8f); Mul(ref t.limbThickness, 1.4f); Mul(ref t.legLength, 0.9f); break;
            case Build.Stocky: Mul(ref t.width, 1.25f); Mul(ref t.legLength, 0.88f); Mul(ref t.limbThickness, 1.2f); break;
            case Build.Muscular: Mul(ref t.chestSize, 1.35f); Mul(ref t.limbThickness, 1.3f); Mul(ref t.width, 1.15f); break;
            case Build.Hunched: t.hunch += 14f * k; Mul(ref t.armLength, 1.08f); break;
            case Build.TopHeavy: Mul(ref t.chestSize, 1.45f); Mul(ref t.legLength, 0.85f); Mul(ref t.armLength, 1.1f); break;
        }
    }

    /// <summary>New head, hair, eyes, mouth, skin, expression and quirk, keeping size and build.</summary>
    public static void RandomLook(TitanTraits t, System.Random r = null)
    {
        r ??= new System.Random(t.seed != 0 ? t.seed * 7919 : UnityEngine.Random.Range(1, int.MaxValue));

        t.headShape = (HeadShape)r.Next(4);
        t.headSize = Range(r, 0.85f, 1.2f);
        t.earSize = Range(r, 0.7f, 1.4f);
        t.earsStickOut = r.NextDouble() < 0.35;

        t.hair = (HairStyle)r.Next(System.Enum.GetValues(typeof(HairStyle)).Length);
        t.hairColour = Pick(r, HairColours);

        t.eyeShape = (EyeShape)r.Next(5);
        t.eyeSize = Range(r, 0.75f, 1.5f);
        t.eyeSpacing = Range(r, 0.85f, 1.35f);
        t.pupilSize = r.NextDouble() < 0.5 ? Range(r, 0.3f, 0.6f) : Range(r, 0.8f, 1.8f);
        t.irisColour = Pick(r, IrisColours);
        t.milkyEyes = r.NextDouble() < 0.1;
        t.mismatchedEye = r.NextDouble() < 0.12;

        t.nose = (NoseShape)r.Next(4);
        t.mouth = (MouthShape)r.Next(4);
        t.teeth = (Teeth)r.Next(3);

        Color baseSkin = Pick(r, SkinTones);
        t.skin = Color.Lerp(baseSkin, new Color(0.8f, 0.78f, 0.78f), Range(r, 0f, 0.15f)); // doll-like, slightly wrong
        t.skin.a = 1f;
        t.marks = (SkinMarks)r.Next(5);

        t.archetype = t.type == TitanType.Erratic && r.NextDouble() < 0.6 ? Archetype.Startled : (Archetype)r.Next(6);
        t.intensity = Range(r, 0.4f, 1f);
        t.quirk = (Quirk)r.Next(8);
        t.quirkSide = r.NextDouble() < 0.5 ? -1 : 1;

        // Archetype shapes the face a little.
        switch (t.archetype)
        {
            case Archetype.ChildFace: t.headSize *= 1.2f; t.eyeSize *= 1.25f; t.nose = NoseShape.Tiny; break;
            case Archetype.Elder: t.marks = SkinMarks.Wrinkles; if (t.hair == HairStyle.Shaggy) t.hair = HairStyle.Receding; break;
            case Archetype.Startled: t.eyeSize *= 1.2f; t.pupilSize = Mathf.Min(t.pupilSize, 0.45f); break;
            case Archetype.Blank: if (t.eyeShape == EyeShape.Bulging) t.eyeShape = EyeShape.Hooded; break;
        }
        if (t.quirk == Quirk.KnuckleDrag) { t.armLength = Mathf.Max(t.armLength, 1.3f); t.hunch = Mathf.Max(t.hunch, 10f); }
        if (t.quirk == Quirk.Crawl) t.hunch = Mathf.Max(t.hunch, 16f);
        t.hunch = Mathf.Min(t.hunch, 18f);   // never permanently bent double
    }

    static float Range(System.Random r, float a, float b) => a + (float)r.NextDouble() * (b - a);
    static T Pick<T>(System.Random r, T[] options) => options[r.Next(options.Length)];
}
