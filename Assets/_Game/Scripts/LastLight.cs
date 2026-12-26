using UnityEngine;

/// <summary>
/// Act 5: "Last Light". The siege of Halvard: the Warden has opened the Outer Ward gate and the Sovereign stands in the
/// market. The full fight (three nape cuts), with gear and the Hollow, and then the choice that shapes the ending:
/// tell the city the truth about the wall, or seal it. The epilogue follows (Tobin takes command).
/// </summary>
public class LastLight : MonoBehaviour
{
    public const string MissionName = StoryAct5.MissionName;
    MissionDirector md; PlayerController player; SovereignBoss boss;
    bool choosing; public static int TestChoice;   // 1 tell, 2 seal (tests)
    public string Ending { get; private set; } = "";

    public void Begin(MissionDirector director, PlayerController p)
    {
        md = director; player = p;
        Shifter.Unlocked = true;
        SovereignBoss.IntroOverride = StoryAct5.SiegeIntro();
        SovereignBoss.Finished = OnFallen;
        boss = gameObject.AddComponent<SovereignBoss>();
        boss.Begin(md, player);
        Debug.Log("[LastLight] begun");
    }

    void OnFallen()
    {
        md.TrackerText = "";
        Cutscene.Play(StoryAct5.Fall(), boss != null && boss.Body != null ? boss.Body.transform.position + Vector3.up * 10f : Vector3.zero, () => { choosing = true; Time.timeScale = 0f; InputReader.MenuOpen = true; });
    }

    void Choose(bool tell)
    {
        choosing = false; Time.timeScale = 1f; InputReader.MenuOpen = false;
        Ending = tell ? StoryAct5.ChoiceTell : StoryAct5.ChoiceSeal;
        md.ResultExtra = "Your ending: " + Ending;
        Debug.Log("[LastLight] ending: " + Ending);
        Cutscene.Play(tell ? StoryAct5.EndingTell() : StoryAct5.EndingSeal(), new Vector3(0f, 40f, -120f), () => md.CompleteScripted(true, ""));
    }

    void Update()
    {
        if (choosing)
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (TestChoice != 0) { int c = TestChoice; TestChoice = 0; Choose(c == 1); return; }
            if (kb != null && kb.digit1Key.wasPressedThisFrame) Choose(true);
            else if (kb != null && kb.digit2Key.wasPressedThisFrame) Choose(false);
            return;
        }
        if (md == null || md.Won || md.Lost || boss == null) return;
        switch (boss.CurrentPhase)
        {
            case SovereignBoss.Phase.Shaken: md.TrackerText = $"Its voice is broken: cut down the lost swarm ({boss.Swarm.Count})"; break;
            case SovereignBoss.Phase.Kneel: md.TrackerText = $"It kneels: CUT ITS NAPE ({boss.NapeCuts}/{boss.napeCutsNeeded})"; break;
            case SovereignBoss.Phase.Ringing: md.TrackerText = "NOW: cut the swollen throat-sac"; break;
            case SovereignBoss.Phase.Dead: md.TrackerText = ""; break;
            default: md.TrackerText = $"Wait for the tone, then cut the throat-sac   (nape {boss.NapeCuts}/{boss.napeCutsNeeded})"; break;
        }
    }

    GUIStyle big, opt;
    void OnGUI()
    {
        if (!choosing) return;
        float w = Screen.width, h = Screen.height;
        GUI.color = new Color(0f, 0f, 0f, 0.75f); GUI.DrawTexture(new Rect(0, 0, w, h), Texture2D.whiteTexture); GUI.color = Color.white;
        if (big == null) { big = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, wordWrap = true }; opt = new GUIStyle(GUI.skin.button) { fontStyle = FontStyle.Bold, wordWrap = true }; }
        big.fontSize = Mathf.RoundToInt(h * 0.04f); opt.fontSize = Mathf.RoundToInt(h * 0.026f);
        GUI.color = new Color(1f, 0.85f, 0.5f);
        GUI.Label(new Rect(w * 0.1f, h * 0.22f, w * 0.8f, h * 0.12f), "The ledger is in your hands. What does Halvard learn?", big);
        GUI.color = Color.white;
        float bw = w * 0.32f, bh = h * 0.16f, gap = w * 0.04f, bx = (w - bw * 2f - gap) * 0.5f, by = h * 0.45f;
        if (GUI.Button(new Rect(bx, by, bw, bh), "1   " + StoryAct5.ChoiceTell + "\n\nThe wall, the tribute, the Warden. All of it.", opt)) Choose(true);
        if (GUI.Button(new Rect(bx + bw + gap, by, bw, bh), "2   " + StoryAct5.ChoiceSeal + "\n\nBurn the ledger. Let the Warden die a hero.", opt)) Choose(false);
    }

    void OnDestroy() { if (choosing) { Time.timeScale = 1f; InputReader.MenuOpen = false; } }
}
