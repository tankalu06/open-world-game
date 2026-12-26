using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Act 1, Mission 1: "Training at the Drill Yard" (brief: Act 1 — training, then the first breach;
/// learn the gear). Brannoc Hale walks the recruit through the gear in five steps on the avenue
/// down to the gate: hook a wall, swing through a line of rings, boost with gas, cut a wooden
/// dummy's nape, then score a clean kill. Added and started by MissionDirector.
/// </summary>
public class TrainingYard : MonoBehaviour
{
    public const string MissionName = "Act 1: Training at the Drill Yard";

    MissionDirector md;
    PlayerController player;
    GrappleHook[] hooks;
    GasThrusters gas;

    readonly List<Vector3> rings = new List<Vector3>();
    readonly List<Transform> ringObjects = new List<Transform>();
    readonly List<TitanBody> dummies = new List<TitanBody>();
    Material ringNext, ringTodo, ringDone;
    int nextRing;
    int step = -1;          // -1 intro cutscene, 0..4 lessons, 5 done
    float boostTime;
    float hintTimer;
    bool killed, cleanKilled;
    Transform root;
    const float RingRadius = 4.2f;

    /// <summary>Step names, in order (also used by the auto-test).</summary>
    public static readonly string[] Steps =
    {
        "Fire your hooks into a wall",
        "Swing through the rings",
        "Boost with gas",
        "Cut a dummy's nape",
        "Score a CLEAN kill",
    };

    static readonly string[] Hints =
    {
        "Look at a wall and click. Both hooks bite and the gear pulls you in. Let go of the click and the swing carries you.",
        "Rings, all the way down the avenue. Swing through every one. Let go at the bottom of the arc and you'll fly.",
        "No wall in reach? Hold Space in the air to boost with gas. Short bursts. Gas is precious out there.",
        "Dummies by the gate. See the leather pad on the back of the neck? Right-click as you pass it. Speed makes the cut.",
        "Now a clean one. Come in fast, from behind, across the neck. Hold right-click to lock on if you need to.",
    };

    // The same lessons for thumbs (touch controls).
    static readonly string[] TouchHints =
    {
        "Look at a wall and hold L and R. Both hooks bite and the gear pulls you in. Let go and the swing carries you.",
        "Rings, all the way down the avenue. Swing through every one. Let go at the bottom of the arc and you'll fly.",
        "No wall in reach? Hold GAS in the air to boost. Short bursts. Gas is precious out there.",
        "Dummies by the gate. See the leather pad on the back of the neck? Tap SLASH as you pass it. Speed makes the cut.",
        "Now a clean one. Come in fast, from behind, across the neck. Tap LOCK to lock on if you need to.",
    };
    static string Hint(int i) => (TouchInput.Active ? TouchHints : Hints)[i];

    public int Step => step;
    public int RingsPassed => nextRing;
    public int RingCount => rings.Count;
    public IReadOnlyList<Vector3> Rings => rings;
    public IReadOnlyList<TitanBody> Dummies => dummies;

    public void Begin(MissionDirector director, PlayerController p)
    {
        md = director;
        player = p;
        hooks = p != null ? p.GetComponentsInChildren<GrappleHook>() : new GrappleHook[0];
        gas = p != null ? p.GetComponent<GasThrusters>() : null;
        root = new GameObject("DrillYard").transform;

        // Start at the market end of the avenue, looking down it towards the gate.
        if (p != null) p.SetSpawn(new Vector3(0f, 1f, -55f));
        var cam = FindAnyObjectByType<PlayerCamera>();
        if (cam != null) cam.SetYaw(180f, 8f);

        ringNext = MakeMat(new Color(1f, 0.78f, 0.25f), new Color(0.6f, 0.4f, 0.05f));
        ringTodo = MakeMat(new Color(0.75f, 0.72f, 0.68f), Color.black);
        ringDone = MakeMat(new Color(0.35f, 0.75f, 0.4f), Color.black);
        for (int i = 0; i < 6; i++)
        {
            float z = -82f - i * 21f;
            Vector3 c = new Vector3(i % 2 == 0 ? -3.5f : 3.5f, 9f + (i % 3) * 2.5f, z);
            rings.Add(c);
            ringObjects.Add(BuildRing(c, i));
        }
        float R = GreyboxCity.Radius > 0f ? GreyboxCity.Radius : 240f;
        float dz = -(R - 36f);
        Vector3[] spots = { new Vector3(-6f, 0f, dz), new Vector3(6f, 0f, dz - 6f), new Vector3(-6f, 0f, dz - 14f), new Vector3(6f, 0f, dz - 20f) };
        foreach (Vector3 s in spots) dummies.Add(SpawnDummy(s));
        RefreshRings();

        Blades.NapeKilled += OnNapeKilled;
        md.TrackerText = "TRAINING";
        Cutscene.Play(StoryAct1.TrainingIntro(), new Vector3(0f, 6f, -120f), () => SetStep(0));
    }

    void OnDestroy()
    {
        Blades.NapeKilled -= OnNapeKilled;
        if (root != null) Destroy(root.gameObject);
        foreach (var d in dummies) if (d != null) Destroy(d.gameObject);
    }

    void OnNapeKilled(int grade, float speed)
    {
        if (step < 0) return;
        killed = true;
        if (grade == 2) cleanKilled = true;
    }

    void SetStep(int s)
    {
        step = s;
        hintTimer = s < Steps.Length ? 12f : 0f;
        if (s < Steps.Length)
        {
            md.TrackerText = $"TRAINING  {s + 1}/{Steps.Length}\n{Steps[s]}" + (s == 1 ? $"  {nextRing}/{rings.Count}" : "");
            SoundFX.Play(SoundFX.Clip.Chime, player != null ? player.transform.position : Vector3.zero, 0.5f, 1.1f, false);
            Debug.Log($"[Training] step {s + 1}: {Steps[s]}");
        }
        else
        {
            md.TrackerText = "TRAINING COMPLETE";
            Debug.Log("[Training] complete");
            Cutscene.Play(StoryAct1.TrainingOutro(), player != null ? player.transform.position : Vector3.zero, () => md.CompleteScripted(true, ""));
        }
    }

    void Update()
    {
        if (step < 0 || step >= Steps.Length || Cutscene.Playing) return;
        hintTimer -= Time.unscaledDeltaTime;
        switch (step)
        {
            case 0:
                foreach (var h in hooks) if (h != null && h.IsAttached) { SetStep(1); return; }
                break;
            case 1:
                if (player != null && nextRing < rings.Count && Vector3.Distance(player.transform.position + Vector3.up * 0.9f, rings[nextRing]) < RingRadius + 0.6f)
                {
                    nextRing++;
                    SoundFX.Play(SoundFX.Clip.Chime, rings[nextRing - 1], 0.6f, 1f + nextRing * 0.08f, false);
                    RefreshRings();
                    md.TrackerText = $"TRAINING  2/{Steps.Length}\n{Steps[1]}  {nextRing}/{rings.Count}";
                    if (nextRing >= rings.Count) SetStep(2);
                }
                break;
            case 2:
                if (gas != null && gas.IsBoosting) boostTime += Time.deltaTime;
                if (boostTime >= 1.2f) SetStep(3);
                break;
            case 3:
                if (killed) SetStep(cleanKilled ? 5 : 4);
                break;
            case 4:
                if (cleanKilled) SetStep(5);
                break;
        }
    }

    /// <summary>Auto-test: pretend the lesson for the current step was done.</summary>
    public void TestCompleteStep()
    {
        switch (step)
        {
            case 0: SetStep(1); break;
            case 1: nextRing = rings.Count; RefreshRings(); SetStep(2); break;
            case 2: boostTime = 2f; SetStep(3); break;
            case 3: killed = true; SetStep(4); break;
            case 4: cleanKilled = true; SetStep(5); break;
        }
    }

    void RefreshRings()
    {
        for (int i = 0; i < ringObjects.Count; i++)
        {
            Material m = i < nextRing ? ringDone : i == nextRing ? ringNext : ringTodo;
            foreach (var r in ringObjects[i].GetComponentsInChildren<MeshRenderer>()) r.sharedMaterial = m;
        }
    }

    Transform BuildRing(Vector3 centre, int index)
    {
        var ring = new GameObject("Ring" + (index + 1)).transform;
        ring.SetParent(root, false);
        ring.position = centre;
        const int segments = 18;
        for (int i = 0; i < segments; i++)
        {
            float a = i / (float)segments * Mathf.PI * 2f;
            var seg = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(seg.GetComponent<Collider>());
            seg.transform.SetParent(ring, false);
            seg.transform.localPosition = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * RingRadius;
            seg.transform.localRotation = Quaternion.Euler(0f, 0f, a * Mathf.Rad2Deg);
            seg.transform.localScale = new Vector3(0.35f, 2f * Mathf.PI * RingRadius / segments * 1.1f, 0.35f);
        }
        // Rope up to a beam, so the ring doesn't just float.
        var rope = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(rope.GetComponent<Collider>());
        rope.transform.SetParent(ring, false);
        rope.transform.localPosition = new Vector3(0f, RingRadius + 4f, 0f);
        rope.transform.localScale = new Vector3(0.08f, 8f, 0.08f);
        return ring;
    }

    TitanBody SpawnDummy(Vector3 pos)
    {
        var go = new GameObject("TrainingDummy");
        go.SetActive(false);
        go.transform.SetParent(root, true);
        go.transform.position = pos;
        go.transform.rotation = Quaternion.LookRotation(Vector3.back);   // faces the gate: come in from the market side, from behind
        var traits = new TitanTraits
        {
            height = 7.5f,
            build = Build.Stocky,
            hair = HairStyle.Bald,
            skin = new Color(0.62f, 0.47f, 0.30f),
            marks = SkinMarks.None,
            archetype = Archetype.Blank,
            quirk = Quirk.SlowBlink,
        };
        var body = go.AddComponent<TitanBody>();
        body.isDummy = true;
        body.traits = traits;
        body.height = traits.height;
        body.randomiseLook = false;
        body.testWalkInCircle = false;
        body.respawnAfterDeath = true;
        body.respawnDelay = 4f;
        body.napeColour = new Color(0.42f, 0.25f, 0.14f);   // leather pad
        body.ExternalDrive = true;
        go.SetActive(true);
        return body;
    }

    static Material MakeMat(Color c, Color emission)
    {
        Shader shader = Shader.Find("TitanGame/Toon");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
        var m = new Material(shader);
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", emission);
        return m;
    }

    void OnGUI()
    {
        if (step < 0 || step >= Steps.Length || Cutscene.Playing || hintTimer <= 0f) return;
        float w = Screen.width, h = Screen.height;
        float a = Mathf.Clamp01(hintTimer) * Mathf.Clamp01((12f - hintTimer) * 2f);
        float bw = Mathf.Min(720f, w - 40f), bx = (w - bw) * 0.5f, by = h - 150f;
        GUI.color = new Color(0f, 0f, 0f, 0.65f * a);
        GUI.DrawTexture(new Rect(bx, by, bw, 90f), Texture2D.whiteTexture);
        GUI.color = new Color(0.95f, 0.55f, 0.25f, a);
        GUI.Label(new Rect(bx + 14f, by + 8f, bw, 22f), "BRANNOC HALE", new GUIStyle(GUI.skin.label) { fontSize = 14, fontStyle = FontStyle.Bold });
        GUI.color = new Color(1f, 1f, 1f, a);
        GUI.Label(new Rect(bx + 14f, by + 30f, bw - 28f, 60f), Hint(step), new GUIStyle(GUI.skin.label) { fontSize = 16, wordWrap = true });
        GUI.color = Color.white;
    }
}
