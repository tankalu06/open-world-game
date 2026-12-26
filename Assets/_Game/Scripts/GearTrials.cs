using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Challenge: "Gear Trials". A timed run round the city through a chain of hanging gates, flown in order.
/// The clock starts at the first gate and stops at the last. Pull a trick (flip, spin, cartwheel) as you
/// go through a gate and it takes half a second off: STYLE. Gold / silver / bronze against a par worked
/// out from the course length. T restarts the run instantly. Best time is saved.
/// The course is laid out at run time along a ring street, lifted wherever a gate would clip a building,
/// so it fits whatever city the seed built. Added and started by MissionDirector.
/// </summary>
public class GearTrials : MonoBehaviour
{
    public const string MissionName = "Gear Trials: The Ring Run";
    public const float GateRadius = 4.5f;
    public const float StyleBonus = 0.5f;

    MissionDirector md;
    PlayerController player;
    GearTricks tricks;
    GasTank gasTank;
    Camera cam;
    Transform root;
    readonly List<Vector3> gates = new List<Vector3>();
    readonly List<Vector3> facing = new List<Vector3>();
    readonly List<Transform> gateObjects = new List<Transform>();
    Material matNext, matTodo, matDone;
    Vector3 startPos; float startYaw;
    Vector3 lastPos;
    float flashTimer; string flash = "";

    public int Next { get; private set; }
    public bool Running { get; private set; }
    public bool Finished { get; private set; }
    public float Clock { get; private set; }
    public float StyleTotal { get; private set; }
    public int StyleGates { get; private set; }
    public float Par { get; private set; }
    public float CourseLength { get; private set; }
    public IReadOnlyList<Vector3> Gates => gates;
    public IReadOnlyList<Vector3> GateFacing => facing;
    public float FinalTime => Mathf.Max(0f, Clock - StyleTotal);
    public string Medal => Medal_(FinalTime);
    string Medal_(float t) => t <= Par ? "GOLD" : t <= Par * 1.35f ? "SILVER" : "BRONZE";

    public void Begin(MissionDirector director, PlayerController p)
    {
        md = director;
        player = p;
        tricks = p != null ? p.GetComponent<GearTricks>() : null;
        gasTank = p != null ? p.GetComponent<GasTank>() : null;
        cam = Camera.main;
        root = new GameObject("GearTrials").transform;
        matNext = MakeMat(new Color(1f, 0.78f, 0.25f), new Color(0.7f, 0.45f, 0.05f));
        matTodo = MakeMat(new Color(0.75f, 0.72f, 0.68f), Color.black);
        matDone = MakeMat(new Color(0.35f, 0.75f, 0.4f), new Color(0.05f, 0.2f, 0.05f));
        LayOut();
        Restart();
        md.TrackerText = TrackerLine();
    }

    void OnDestroy() { if (root != null) Destroy(root.gameObject); }

    // ------------------------------------------------------------------ course

    /// <summary>
    /// Lay a chain of gates round the city: each one a step further round, at whatever distance from the
    /// centre and height leaves it in open air AND in clear sight of the gate before it, so the run flows
    /// down streets and over roofs rather than through houses.
    /// </summary>
    void LayOut()
    {
        const int count = 16;
        const float arc = 300f, startAngle = 25f;   // clear of the north end, where the Sunder Bulwark stands
        int mask = ~(1 << 2);
        // Start on the most open circle at street height.
        float prevR = 150f; int bestClear = -1;
        for (float R = 70f; R <= 210f; R += 4f)
        {
            int clear = 0;
            for (int i = 0; i < count; i++)
            {
                float a = (startAngle + i / (float)(count - 1) * arc) * Mathf.Deg2Rad;
                if (!Physics.CheckSphere(new Vector3(Mathf.Sin(a) * R, 10f, Mathf.Cos(a) * R), GateRadius + 0.5f, mask, QueryTriggerInteraction.Ignore)) clear++;
            }
            if (clear > bestClear) { bestClear = clear; prevR = R; }
        }
        for (int i = 0; i < count; i++)
        {
            float a = (startAngle + i / (float)(count - 1) * arc) * Mathf.Deg2Rad;
            Vector3 dirOut = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
            float wantH = 9f + 5f * Mathf.Sin(i * 1.3f) + (i % 3 == 0 ? 4f : 0f);   // the run climbs and dives
            Vector3 best = Vector3.zero; float bestScore = float.MaxValue; bool found = false;
            for (float dr = -24f; dr <= 24f; dr += 4f)
            {
                float R = prevR + dr;
                if (R < 60f || R > 220f) continue;
                for (float h = 7f; h <= 40f; h += 3f)
                {
                    Vector3 c = dirOut * R + Vector3.up * h;
                    if (Physics.CheckSphere(c, GateRadius + 0.5f, mask, QueryTriggerInteraction.Ignore)) continue;
                    bool sees = i == 0 || !Physics.SphereCast(gates[i - 1], 1.2f, (c - gates[i - 1]).normalized, out _, (c - gates[i - 1]).magnitude, mask, QueryTriggerInteraction.Ignore);
                    float score = Mathf.Abs(h - wantH) + Mathf.Abs(dr) * 0.3f + (sees ? 0f : 1000f);
                    if (score < bestScore) { bestScore = score; best = c; found = true; }
                }
            }
            if (!found)
            {
                // Nothing open nearby: hang it high over the roofs, as high as it takes.
                best = dirOut * prevR + Vector3.up * 40f;
                for (int k = 0; k < 20 && Physics.CheckSphere(best, GateRadius + 0.5f, mask, QueryTriggerInteraction.Ignore); k++) best.y += 4f;
            }
            gates.Add(best);
            prevR = new Vector2(best.x, best.z).magnitude;
        }
        // Each gate faces along the line of flight (from the one before towards the one after).
        for (int i = 0; i < gates.Count; i++)
        {
            Vector3 from = gates[Mathf.Max(0, i - 1)], to = gates[Mathf.Min(gates.Count - 1, i + 1)];
            Vector3 f = to - from; f.y = 0f;
            facing.Add(f.sqrMagnitude > 0.01f ? f.normalized : Vector3.forward);
        }
        CourseLength = 0f;
        for (int i = 1; i < gates.Count; i++) CourseLength += Vector3.Distance(gates[i - 1], gates[i]);
        Par = CourseLength / 24f;   // a gold run averages 24 m/s gate to gate
        for (int i = 0; i < gates.Count; i++) gateObjects.Add(BuildGate(gates[i], facing[i], i));
        // Start: on the street a little before the first gate, facing it.
        Vector3 back = -facing[0] * 28f;
        startPos = new Vector3(gates[0].x + back.x, 0f, gates[0].z + back.z);
        if (Physics.Raycast(startPos + Vector3.up * 60f, Vector3.down, out RaycastHit g, 80f, ~(1 << 2), QueryTriggerInteraction.Ignore)) startPos = g.point + Vector3.up * 0.1f;
        startYaw = Mathf.Atan2(facing[0].x, facing[0].z) * Mathf.Rad2Deg;
    }

    public void Restart()
    {
        Next = 0; Running = false; Finished = false; Clock = 0f; StyleTotal = 0f; StyleGates = 0;
        if (player != null)
        {
            player.SetSpawn(startPos);
            player.transform.position = startPos;
            if (player.Body != null && !player.Body.isKinematic) player.Body.linearVelocity = Vector3.zero;
            foreach (var h in player.GetComponentsInChildren<GrappleHook>()) h.Release();
            lastPos = player.transform.position + Vector3.up;
        }
        if (gasTank != null) gasTank.Refill();
        var pc = FindAnyObjectByType<PlayerCamera>();
        if (pc != null) pc.SetYaw(startYaw, 5f);
        Refresh();
    }

    void Update()
    {
        if (md == null || player == null || Cutscene.Playing) return;
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (!Finished && kb != null && kb.tKey.wasPressedThisFrame && !InputReader.MenuOpen) { Restart(); Flash("RESTART", 1f); }
        if (Running && !Finished) Clock += Time.deltaTime;
        flashTimer -= Time.unscaledDeltaTime;

        Vector3 now = player.transform.position + Vector3.up;
        if (!Finished && Next < gates.Count && PassedThrough(lastPos, now, gates[Next], facing[Next])) PassGate();
        lastPos = now;
        md.TrackerText = TrackerLine();
    }

    /// <summary>Did the segment from a to b go through the gate's disc (either way)?</summary>
    public static bool PassedThrough(Vector3 a, Vector3 b, Vector3 centre, Vector3 normal)
    {
        float da = Vector3.Dot(a - centre, normal), db = Vector3.Dot(b - centre, normal);
        if (da * db > 0f && Mathf.Abs(db) > 0.5f) return false;   // same side (with a little give for slow passes)
        float t = Mathf.Abs(da - db) < 1e-4f ? 1f : Mathf.Clamp01(da / (da - db));
        Vector3 hit = Vector3.Lerp(a, b, t);
        return (hit - centre).magnitude <= GateRadius + 0.6f;
    }

    void PassGate()
    {
        int i = Next;
        if (i == 0) { Running = true; Clock = 0f; }
        bool style = tricks != null && tricks.IsFlipping;
        if (style && i > 0) { StyleTotal += StyleBonus; StyleGates++; Flash($"STYLE  -{StyleBonus:0.0}s", 1.2f); }
        else if (i > 0) Flash($"{FormatTime(Clock - StyleTotal)}", 0.8f);
        SoundFX.Play(SoundFX.Clip.Chime, gates[i], 0.7f, 1f + i * 0.06f, false);
        if (gasTank != null) gasTank.Refill();   // every gate tops your gas up: the trial is about flying, not rationing
        Next++;
        Refresh();
        if (Next >= gates.Count) Finish();
    }

    void Finish()
    {
        Finished = true; Running = false;
        float t = FinalTime;
        md.RankOverride = Medal == "GOLD" ? "S" : Medal == "SILVER" ? "A" : "B";
        md.TimeOverride = t;
        md.ResultExtra = $"Course time {FormatTime(t)}   ({FormatTime(Clock)} flown, -{StyleTotal:0.0}s style through {StyleGates} gates)   {Medal}  ·  par {FormatTime(Par)}";
        Debug.Log($"[Trials] finished in {t:0.00}s ({Clock:0.00} flown, {StyleGates} style gates), medal {Medal}, par {Par:0.0}");
        md.CompleteScripted(true, "");
    }

    /// <summary>Auto-test: pass the next gate as if flown through it (optionally mid-trick).</summary>
    public void TestPassNext(bool withStyle)
    {
        if (Next >= gates.Count) return;
        if (withStyle) { int i = Next; if (i > 0) { StyleTotal += StyleBonus; StyleGates++; } Next++; if (i == 0) { Running = true; Clock = 0f; } Refresh(); if (Next >= gates.Count) Finish(); }
        else PassGate();
    }
    public void TestAddTime(float s) { Clock += s; }

    void Refresh()
    {
        for (int i = 0; i < gateObjects.Count; i++)
        {
            Material m = i < Next ? matDone : i == Next ? matNext : matTodo;
            foreach (var r in gateObjects[i].GetComponentsInChildren<MeshRenderer>()) r.sharedMaterial = m;
        }
    }

    string TrackerLine()
    {
        if (Finished) return $"GEAR TRIALS\n{FormatTime(FinalTime)}  {Medal}";
        string best = "";
        foreach (var r in SaveSystem.Data.missions) if (r.mission == MissionName && r.bestTime > 0f) best = $"   best {FormatTime(r.bestTime)}";
        return $"GEAR TRIALS  gate {Mathf.Min(Next + 1, gates.Count)}/{gates.Count}\n{(Running ? FormatTime(Clock - StyleTotal) : "fly through gate 1 to start")}{best}\nT: restart";
    }

    public static string FormatTime(float t) => $"{(int)(t / 60f)}:{t % 60f:00.00}";

    void Flash(string text, float time) { flash = text; flashTimer = time; }

    Transform BuildGate(Vector3 centre, Vector3 normal, int index)
    {
        var g = new GameObject("Gate" + (index + 1)).transform;
        g.SetParent(root, false);
        g.position = centre;
        g.rotation = Quaternion.LookRotation(normal);
        const int segments = 20;
        for (int i = 0; i < segments; i++)
        {
            float a = i / (float)segments * Mathf.PI * 2f;
            var seg = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(seg.GetComponent<Collider>());
            seg.transform.SetParent(g, false);
            seg.transform.localPosition = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * GateRadius;
            seg.transform.localRotation = Quaternion.Euler(0f, 0f, a * Mathf.Rad2Deg);
            seg.transform.localScale = new Vector3(0.4f, 2f * Mathf.PI * GateRadius / segments * 1.1f, 0.4f);
            seg.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        // Hung on a chain from above so it doesn't just float.
        var chain = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(chain.GetComponent<Collider>());
        chain.transform.SetParent(g, false);
        chain.transform.localPosition = new Vector3(0f, GateRadius + 6f, 0f);
        chain.transform.localScale = new Vector3(0.1f, 12f, 0.1f);
        return g;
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
        if (md == null || Finished || cam == null || Cutscene.Playing) return;
        float w = Screen.width, h = Screen.height;
        // Marker on the next gate (pinned to the screen edge when it's behind or off screen).
        if (Next < gates.Count)
        {
            Vector3 sp = cam.WorldToScreenPoint(gates[Next]);
            bool behind = sp.z < 0f;
            Vector2 p = new Vector2(sp.x, h - sp.y);
            if (behind) p = new Vector2(w - p.x, h - p.y);
            bool off = behind || p.x < 30f || p.x > w - 30f || p.y < 30f || p.y > h - 30f;
            if (off)
            {
                Vector2 c = new Vector2(w * 0.5f, h * 0.5f), d = (p - c);
                if (d.sqrMagnitude < 1f) d = Vector2.up;
                float k = Mathf.Min((w * 0.5f - 40f) / Mathf.Max(1f, Mathf.Abs(d.x)), (h * 0.5f - 40f) / Mathf.Max(1f, Mathf.Abs(d.y)));
                p = c + d * k;
            }
            float dist = player != null ? Vector3.Distance(player.transform.position, gates[Next]) : 0f;
            GUI.color = new Color(1f, 0.78f, 0.25f, 0.95f);
            var st = new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            GUI.Label(new Rect(p.x - 60f, p.y - 14f, 120f, 28f), off ? $"◆ {Next + 1}" : $"{Next + 1}", st);
            GUI.Label(new Rect(p.x - 60f, p.y + 10f, 120f, 22f), $"{dist:0} m", new GUIStyle(st) { fontSize = 13, fontStyle = FontStyle.Normal });
            GUI.color = Color.white;
        }
        if (flashTimer > 0f)
        {
            GUI.color = new Color(1f, 0.9f, 0.5f, Mathf.Clamp01(flashTimer * 2f));
            GUI.Label(new Rect(0f, h * 0.22f, w, 40f), flash, new GUIStyle(GUI.skin.label) { fontSize = 30, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter });
            GUI.color = Color.white;
        }
    }
}
