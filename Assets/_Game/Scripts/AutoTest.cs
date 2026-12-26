using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

/// <summary>
/// Automatic play-test, started from Titan Game > Run Auto-Test. Runs three checks and writes a report
/// (and screenshots) to the AutoTest folder next to Assets, then stops Play:
///  1. Flythrough: the camera visits fixed viewpoints over and through the ward, logging frame rate and
///     draw statistics at each one, with a screenshot.
///  2. Physics probes: the player is dropped onto hundreds of random spots and flung at walls, roofs and
///     towers at full swing speed; anything you can fall through, sink into or pass through is reported.
///  3. Titans: titans roam and chase for a while; any that get stuck are reported.
/// Feel (swinging, fighting) still needs a human. This catches the bugs before they do.
/// </summary>
public class AutoTest : MonoBehaviour
{
    public const string PrefKey = "TitanGame.AutoTest";

    /// <summary>1 = world test (flythrough, physics, titans), 2 = mission tests (training, boss).</summary>
    int mode = 1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void MaybeStart()
    {
        int m = PlayerPrefs.GetInt(PrefKey, 0);
        if (m == 0) return;
        PlayerPrefs.SetInt(PrefKey, 0);
        PlayerPrefs.Save();
        var t = new GameObject("AutoTest").AddComponent<AutoTest>();
        t.mode = m;
        DontDestroyOnLoad(t.gameObject);
    }

    readonly StringBuilder report = new StringBuilder();
    string folder;
    PlayerController player;
    Rigidbody body;
    PlayerCamera playerCam;
    Camera cam;
    MissionDirector mission;
    int problems;

    void Log(string line)
    {
        Debug.Log("[AutoTest] " + line);
        report.AppendLine(line);
    }

    IEnumerator Start()
    {
        Profile.ForceDifficulty = 1;   // tests always run on Soldier
        if (SaveSystem.Data != null) SaveSystem.Data.seenWelcome = true;
        Application.runInBackground = true;   // keep simulating even when Unity isn't the active window
        folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "AutoTest"));
        Directory.CreateDirectory(folder);
        if (mode == 2) { yield return MissionTests(); yield break; }
        if (mode == 8)
        {
            // Screenshots of the start menu (main page, then the Primal Titans page), HUD and all.
            yield return new WaitForSecondsRealtime(2f);
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, "menu_main.png"));
            yield return new WaitForSecondsRealtime(1f);
            FindRefs();
            if (mission != null) mission.TestShowPrimalPage(true);
            yield return new WaitForSecondsRealtime(1f);
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, "menu_primals.png"));
            yield return new WaitForSecondsRealtime(1f);
            string[] tabs = { "play", "quests", "locker", "shop", "settings" };
            for (int t = 1; t < tabs.Length; t++)
            {
                if (mission != null) mission.TestShowTab(t);
                yield return new WaitForSecondsRealtime(0.8f);
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"menu_{tabs[t]}.png"));
                yield return new WaitForSecondsRealtime(0.8f);
            }
            if (mission != null) mission.TestShowTab(0);
            SaveSystem.Data.seenWelcome = false;
            yield return new WaitForSecondsRealtime(0.8f);
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, "menu_welcome.png"));
            yield return new WaitForSecondsRealtime(0.8f);
            SaveSystem.Data.seenWelcome = true;
            Log("menu screenshots taken");
            Finish(); yield break;
        }
        if (mode == 9) { yield return null; yield return null; FindRefs(); yield return CharacterShots(); Finish(); yield break; }
        if (mode == 10) { yield return null; yield return null; FindRefs(); yield return TricksTest(); Finish(); yield break; }
        if (mode == 11) { yield return null; yield return null; FindRefs(); yield return TrialsTest(); Finish(); yield break; }
        if (mode == 12) { yield return null; yield return null; FindRefs(); yield return CrushTest(); Finish(); yield break; }
        if (mode == 14) { yield return null; yield return null; FindRefs(); yield return TouchTest(); Finish(); yield break; }
        if (mode == 17) { yield return null; yield return null; FindRefs(); yield return BonesTest(); Finish(); yield break; }
        if (mode == 20) { yield return null; yield return null; FindRefs(); yield return TiersTest(); Finish(); yield break; }
        if (mode == 19) { yield return null; yield return null; FindRefs(); yield return RideTest(); Finish(); yield break; }
        if (mode == 18) { yield return null; yield return null; FindRefs(); yield return ShifterTest(); Finish(); yield break; }
        if (mode == 16) { yield return null; yield return null; FindRefs(); yield return DrownedTest(); Finish(); yield break; }
        if (mode == 21) { yield return null; yield return null; FindRefs(); yield return CoastTest(); Finish(); yield break; }
        if (mode == 15) { yield return null; yield return null; FindRefs(); yield return ExpeditionTest(); Finish(); yield break; }
        if (mode == 13) { yield return null; yield return null; FindRefs(); yield return KillCamTest(); Finish(); yield break; }
        if (mode == 7) { yield return null; yield return null; FindRefs(); yield return WallAndRubbleTest(); Finish(); yield break; }
        if (mode == 4) { yield return GameplaySim(); yield break; }
        if (mode == 5)
        {
            yield return null; yield return null; FindRefs();
            Log($"Boss simulation {System.DateTime.Now:yyyy-MM-dd HH:mm}");
            bot = InputReader.Bot = new InputReader.BotControls();
            yield return SimTide();
            yield return SimWeaver();
            yield return SimLantern();
            yield return SimHollow();
            yield return SimGlass();
            yield return SimWarden();
            yield return SimBurrower();
            yield return SimMimic();
            yield return SimSovereign();
            InputReader.Bot = null; Finish(); yield break;
        }
        if (mode == 6)
        {
            // Just the newest Primal Titan, for quick iteration.
            yield return null; yield return null; FindRefs();
            // AutoTest/only.txt can name one boss to run instead (tide, weaver, lantern, hollow, glass, warden, burrower, mimic, sovereign).
            string only = "sovereign";
            string onlyFile = Path.Combine(folder, "only.txt");
            if (File.Exists(onlyFile)) { only = File.ReadAllText(onlyFile).Trim().ToLowerInvariant(); File.Delete(onlyFile); }
            Log($"Newest boss simulation {System.DateTime.Now:yyyy-MM-dd HH:mm} ({only})");
            bot = InputReader.Bot = new InputReader.BotControls();
            switch (only)
            {
                case "tide": yield return SimTide(); break;
                case "tidefrontier": yield return SimTide(true); break;
                case "weaver": yield return SimWeaver(); break;
                case "weaverforest": yield return SimWeaver(true); break;
                case "lantern": yield return SimLantern(); break;
                case "hollow": yield return SimHollow(); break;
                case "hollowsunken": yield return SimHollow(true); break;
                case "hearts": yield return SimSovereign(MissionDirector.MissionType.Hearts); break;
                case "lastlight": yield return SimSovereign(MissionDirector.MissionType.LastLight); break;
                case "glass": yield return SimGlass(); break;
                case "warden": yield return SimWarden(); break;
                case "burrower": yield return SimBurrower(); break;
                case "mimic": yield return SimMimic(); break;
                default: yield return SimSovereign(); break;
            }
            InputReader.Bot = null; Finish(); yield break;
        }
        if (mode == 3) { yield return null; yield return null; FindRefs(); yield return GapScan(); Finish(); yield break; }
        foreach (string f in Directory.GetFiles(folder, "*.png")) File.Delete(f);
        yield return null;
        yield return null;

        player = FindAnyObjectByType<PlayerController>();
        body = player != null ? player.Body : null;
        playerCam = FindAnyObjectByType<PlayerCamera>();
        cam = Camera.main;
        mission = FindAnyObjectByType<MissionDirector>();
        if (player == null || body == null || cam == null) { Log("ERROR: player or camera missing"); Finish(); yield break; }

        Log($"Auto-test {System.DateTime.Now:yyyy-MM-dd HH:mm}  city radius {GreyboxCity.Radius:0} m  editor focused: {Application.isFocused}");
        CountScene();

        // Start a mission (it unpauses the game) but hold back the titans until the titan phase.
        if (mission != null) mission.StartMission(MissionDirector.MissionType.HoldTheLine);
        SetTitans(false);
        yield return Flythrough();
        yield return PhysicsProbes();
        yield return GapScan();
        yield return EdgeTest();
        yield return RoofTest();
        yield return TitanRun();
        Finish();
    }

    void CountScene()
    {
        int renderers = 0, trim = 0, colliders = 0, houses = 0;
        foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)) { renderers++; if (r.gameObject.layer == WardDetail.TrimLayer) trim++; }
        foreach (var c in FindObjectsByType<Collider>(FindObjectsSortMode.None)) colliders++;
        foreach (var h in FindObjectsByType<Crushable>(FindObjectsSortMode.None)) houses++;
        Log($"Scene: {renderers} mesh renderers ({trim} trim), {colliders} colliders, {houses} crushable buildings");
    }

    void SetTitans(bool on)
    {
        if (mission != null) mission.enabled = on;
        foreach (var ai in FindObjectsByType<TitanAI>(FindObjectsSortMode.None)) ai.enabled = on;
    }

    // ------------------------------------------------------------------ 1. flythrough

    IEnumerator Flythrough()
    {
        Log("--- 1. Flythrough (frame rate is only meaningful if Unity is visible on screen)");
        if (playerCam != null) playerCam.enabled = false;
        body.isKinematic = true;
        float R = GreyboxCity.Radius > 0f ? GreyboxCity.Radius : 240f;
        var views = new List<(string name, Vector3 pos, Vector3 look)>
        {
            ("high over market, looking at gate", new Vector3(0f, 90f, 60f), new Vector3(0f, 0f, -R)),
            ("high, looking north at the cliff", new Vector3(0f, 90f, -R * 0.6f), new Vector3(0f, 20f, R * 0.5f)),
            ("high east", new Vector3(R * 0.7f, 80f, 0f), Vector3.zero),
            ("high west", new Vector3(-R * 0.7f, 80f, 0f), Vector3.zero),
            ("on the wall top by the gate", new Vector3(0f, 64f, -R + 6f), new Vector3(0f, 10f, 0f)),
            ("rooftop level, inner ring", new Vector3(55f, 18f, 30f), new Vector3(-40f, 10f, -20f)),
            ("street level, ring street", new Vector3(0f, 2.5f, 82f), new Vector3(40f, 4f, 70f)),
            ("avenue, street level, facing gate", new Vector3(0f, 3f, -60f), new Vector3(0f, 8f, -R)),
            ("avenue near gate, facing market", new Vector3(0f, 6f, -R + 25f), new Vector3(0f, 8f, 0f)),
            ("green belt, low", new Vector3(R * 0.62f, 4f, -R * 0.62f), new Vector3(0f, 10f, 0f)),
        };
        float worst = float.MaxValue;
        for (int i = 0; i < views.Count; i++)
        {
            var v = views[i];
            cam.transform.SetPositionAndRotation(v.pos, Quaternion.LookRotation(v.look - v.pos));
            yield return new WaitForSecondsRealtime(0.6f);
            float t = 0f; int frames = 0; float slowest = 0f;
            while (t < 1.2f)
            {
                yield return null;
                t += Time.unscaledDeltaTime; frames++;
                slowest = Mathf.Max(slowest, Time.unscaledDeltaTime);
            }
            float fps = frames / Mathf.Max(0.001f, t);
            worst = Mathf.Min(worst, fps);
            string stats = "";
#if UNITY_EDITOR
            stats = $"  batches {UnityEditor.UnityStats.batches}  setpass {UnityEditor.UnityStats.setPassCalls}  tris {UnityEditor.UnityStats.triangles / 1000}k  shadow casters {UnityEditor.UnityStats.shadowCasters}";
#endif
            string shot = $"view{i + 1:00}.png";
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, shot));
            yield return null;
            Log($"view {i + 1:00} {v.name}: {fps:0} fps (slowest frame {slowest * 1000f:0} ms){stats}  -> {shot}");
        }
        Log($"Worst view: {worst:0} fps");
        if (playerCam != null) playerCam.enabled = true;
        body.isKinematic = false;
    }

    // ------------------------------------------------------------------ 2. physics probes

    readonly Collider[] overlap = new Collider[16];

    IEnumerator PhysicsProbes()
    {
        Log("--- 2. Physics probes");
        float R = GreyboxCity.Radius > 0f ? GreyboxCity.Radius : 240f;
        var capsule = player.GetComponent<CapsuleCollider>();
        Time.timeScale = 3f;
        var rng = new System.Random(7);
        float Rand(float a, float b) => a + (float)rng.NextDouble() * (b - a);

        // a) Drops onto random spots (streets, roofs, towers, the wall).
        int drops = 0, fellThrough = 0, embedded = 0;
        var landedOn = new Dictionary<string, int>();
        for (int i = 0; i < 160; i++)
        {
            float a = Rand(0f, Mathf.PI * 2f), r = Mathf.Sqrt(Rand(0f, 1f)) * (R + 6f);
            Vector3 top = new Vector3(Mathf.Sin(a) * r, 150f, Mathf.Cos(a) * r);
            if (!Physics.Raycast(top, Vector3.down, out RaycastHit hit, 200f, ~0, QueryTriggerInteraction.Ignore)) continue;
            if (hit.rigidbody != null) continue;
            Teleport(hit.point + Vector3.up * 2.5f, Vector3.zero);
            yield return new WaitForSeconds(0.7f);
            drops++;
            Vector3 p = body.position;
            // Fell in: we ended up underneath the thing we landed on (sliding off a roof is fine).
            if (p.y < hit.point.y - 1.2f && Physics.Raycast(p + Vector3.up * 0.9f, Vector3.up, out RaycastHit above, 60f, ~0, QueryTriggerInteraction.Ignore)
                && above.collider.transform.root == hit.collider.transform.root && above.collider.transform.parent == hit.collider.transform.parent)
            {
                fellThrough++; problems++;
                Log($"FELL THROUGH {Describe(hit.collider)} at {hit.point}: ended at y={p.y:0.0}");
            }
            string emb = EmbeddedIn(capsule);
            if (emb != null) { embedded++; problems++; Log($"EMBEDDED after drop at {hit.point}: inside {emb}"); }
            string key = hit.collider.name;
            landedOn[key] = landedOn.TryGetValue(key, out int n) ? n + 1 : 1;
        }
        var top5 = new List<KeyValuePair<string, int>>(landedOn);
        top5.Sort((x, y) => y.Value.CompareTo(x.Value));
        var sb = new StringBuilder();
        for (int i = 0; i < Mathf.Min(8, top5.Count); i++) sb.Append($"{top5[i].Key} {top5[i].Value}, ");
        Log($"Drops: {drops}, fell through {fellThrough}, embedded {embedded}. Landed on: {sb}");

        // b) Flings at solid things at full swing speed.
        var targets = new List<Collider>();
        foreach (var c in FindObjectsByType<Collider>(FindObjectsSortMode.None))
        {
            if (c.attachedRigidbody != null || c.isTrigger || c is TerrainCollider) continue;
            if (c.name == "Ground") continue;
            if (c.bounds.size.y < 0.4f && c.bounds.size.x > 40f) continue;
            targets.Add(c);
        }
        int flings = 0, tunnelled = 0, stuckInside = 0;
        for (int i = 0; i < 900 && flings < 150 && targets.Count > 0; i++)
        {
            Collider c = targets[rng.Next(targets.Count)];
            if (c == null || !c.enabled) continue;
            Bounds b = c.bounds;
            Vector3 aim = new Vector3(Rand(b.min.x, b.max.x), Rand(Mathf.Max(b.min.y, 1.5f), Mathf.Max(b.min.y + 0.5f, b.max.y)), Rand(b.min.z, b.max.z));
            Vector3 surface = c.ClosestPoint(aim + Random.onUnitSphere * 20f);
            // Come in from outside, roughly along the surface normal.
            Vector3 outward = (surface - b.center); outward.y *= 0.3f;
            if (outward.sqrMagnitude < 0.01f) outward = Vector3.forward;
            outward.Normalize();
            Vector3 start = surface + outward * 14f + Vector3.up * Rand(-1f, 3f);
            if (Physics.CheckCapsule(start + Vector3.up * 0.5f, start - Vector3.up * 0.5f, 0.6f, ~0, QueryTriggerInteraction.Ignore)) continue;
            if (Physics.Linecast(start, surface - outward * 0.05f, out RaycastHit first, ~0, QueryTriggerInteraction.Ignore) && first.collider != c) continue;
            Vector3 dir = (surface - start).normalized;
            float speed = Rand(35f, 55f);
            Teleport(start, dir * speed);
            yield return new WaitForSeconds(0.45f);
            flings++;
            Vector3 end = body.position;
            // Passed through: the target lies between where we started and where we ended up, and we are now
            // on the far side of the surface we aimed at.
            bool beyond = Vector3.Dot(end - surface, outward) < -0.6f;
            if (beyond && !IsInside(c, end))
            {
                bool lineCrosses = Physics.Linecast(start, end, out RaycastHit h2, ~0, QueryTriggerInteraction.Ignore) && h2.collider == c;
                if (lineCrosses) { tunnelled++; problems++; Log($"PASSED THROUGH {Describe(c)} at {speed:0} m/s (from {start} to {end})"); }
            }
            string emb = EmbeddedIn(capsule);
            if (emb != null) { stuckInside++; problems++; Log($"EMBEDDED after fling at {Describe(c)}: inside {emb}"); }
        }
        Log($"Flings: {flings} at 35-55 m/s, passed through {tunnelled}, ended inside something {stuckInside}");
        Time.timeScale = 1f;
        Teleport(new Vector3(0f, 2f, 40f), Vector3.zero);
        yield return new WaitForSeconds(0.3f);
    }

    void Teleport(Vector3 pos, Vector3 velocity)
    {
        body.isKinematic = false;
        body.position = pos;
        player.transform.position = pos;
        body.linearVelocity = velocity;
        body.angularVelocity = Vector3.zero;
        Physics.SyncTransforms();
    }

    static bool IsInside(Collider c, Vector3 p) => (c.ClosestPoint(p) - p).sqrMagnitude < 0.0001f;

    string EmbeddedIn(CapsuleCollider capsule)
    {
        if (capsule == null) return null;
        Transform t = player.transform;
        Vector3 centre = t.TransformPoint(capsule.center);
        float half = Mathf.Max(0f, capsule.height * 0.5f - capsule.radius);
        int n = Physics.OverlapCapsuleNonAlloc(centre + Vector3.up * half, centre - Vector3.up * half, capsule.radius, overlap, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            Collider c = overlap[i];
            if (c == capsule || c.attachedRigidbody != null) continue;
            if (Physics.ComputePenetration(capsule, t.position, t.rotation, c, c.transform.position, c.transform.rotation, out _, out float d) && d > 0.15f)
                return $"{Describe(c)} by {d:0.00} m";
        }
        return null;
    }

    static string Describe(Collider c)
    {
        if (c == null) return "(gone)";
        Transform p = c.transform.parent;
        return p != null ? $"{c.name} ({p.name})" : c.name;
    }

    // ------------------------------------------------------------------ 3. titans

    // ------------------------------------------------------------------ 2b. gaps and the world edge

    /// <summary>
    /// Looks for narrow pits between buildings: places you could drop into and get the camera or
    /// yourself stuck. Samples the whole district on a 2.5 m grid from above.
    /// </summary>
    IEnumerator GapScan()
    {
        Log("--- 2b. Gap scan (narrow pits between buildings)");
        float R = GreyboxCity.Radius > 0f ? GreyboxCity.Radius : 240f;
        float inner = 48f * R / 240f, outer = 198f * R / 240f;
        int samples = 0, pits = 0, reportedPits = 0;
        var dirs = new Vector3[8];
        for (int k = 0; k < 8; k++) { float a = k * Mathf.PI / 4f; dirs[k] = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)); }
        int perFrame = 0;
        for (float x = -outer; x <= outer; x += 2.5f)
            for (float z = -outer; z <= outer; z += 2.5f)
            {
                float d = Mathf.Sqrt(x * x + z * z);
                if (d < inner || d > outer) continue;
                if (!Physics.Raycast(new Vector3(x, 90f, z), Vector3.down, out RaycastHit hit, 100f, ~0, QueryTriggerInteraction.Ignore)) continue;
                if (hit.point.y > 1f) continue;          // landed on a roof: fine
                samples++;
                Vector3 p = hit.point + Vector3.up * 2f;
                var dist = new float[8];
                var what = new string[8];
                int blocked = 0;
                for (int k = 0; k < 8; k++)
                {
                    dist[k] = 99f;
                    if (Physics.Raycast(p, dirs[k], out RaycastHit wall, 8f, ~0, QueryTriggerInteraction.Ignore) && wall.collider.attachedRigidbody == null)
                    { blocked++; dist[k] = wall.distance; what[k] = Describe(wall.collider) + "@" + wall.collider.transform.position.ToString("F0"); }
                }
                // Narrowest width across (opposite directions added together).
                float width = 99f;
                for (int k = 0; k < 4; k++) width = Mathf.Min(width, dist[k] + dist[k + 4]);
                // A trap: walled in on every side (no way out at street level), or a slot that is both
                // narrow and deep (corners and shallow alcoves are fine: you just step back out).
                bool enclosed = blocked == 8;
                float nearestWall = 99f;
                for (int k = 0; k < 8; k++) nearestWall = Mathf.Min(nearestWall, dist[k]);
                bool slot = width < 2.4f && nearestWall >= 0.45f && SlotDepth(p, dist, dirs) > 2f;
                if (enclosed || slot)
                {
                    pits++;
                    if (reportedPits++ < 12)
                    {
                        Log($"  {(enclosed ? "ENCLOSED PIT" : "NARROW SLOT")} at ({x:0}, {z:0}): {blocked}/8 sides walled, narrowest {width:0.0} m");
                        if (reportedPits <= 3) for (int k = 0; k < 8; k++) Log($"      dir {k * 45}: {(dist[k] < 50f ? dist[k].ToString("0.0") + " m " + what[k] : "open")}");
                    }
                }
                if (++perFrame > 400) { perFrame = 0; yield return null; }
            }
        if (pits > 0) problems++;
        Log($"Gap scan: {samples} street-level spots checked, {pits} narrow pits");
    }

    /// <summary>How far you'd have to walk out of a narrow spot (towards its open side) before it's 3 m wide.</summary>
    static float SlotDepth(Vector3 p, float[] dist, Vector3[] dirs)
    {
        Vector3 open = Vector3.zero;
        for (int k = 0; k < 8; k++) if (dist[k] > 50f) open += dirs[k];
        if (open.sqrMagnitude < 0.01f) return 99f;     // no open side at all
        open.Normalize();
        Vector3 side = Vector3.Cross(Vector3.up, open);
        for (float d = 0f; d <= 4f; d += 0.5f)
        {
            Vector3 q = p + open * d;
            if (Physics.CheckSphere(q, 0.2f, ~0, QueryTriggerInteraction.Ignore)) return d;   // the way out is blocked: corner
            float l = Physics.Raycast(q, side, out RaycastHit hl, 8f, ~0, QueryTriggerInteraction.Ignore) ? hl.distance : 8f;
            float r = Physics.Raycast(q, -side, out RaycastHit hr, 8f, ~0, QueryTriggerInteraction.Ignore) ? hr.distance : 8f;
            if (l + r >= 3f) return d;
        }
        return 4f;
    }

    /// <summary>Over the wall and away: the invisible boundary must stop you before the world ends.</summary>
    IEnumerator RoofTest()
    {
        Log("--- 2d. Rooftops (stand still and walk along pitched roofs)");
        var roofs = new List<RaycastHit>();
        foreach (var c in FindObjectsByType<Collider>(FindObjectsSortMode.None))
        {
            if ((c.name != "RoofSlab" && c.name != "Gable") || c.attachedRigidbody != null || !c.enabled) continue;
            Vector3 top = new Vector3(c.bounds.center.x, c.bounds.max.y + 15f, c.bounds.center.z);
            if (!Physics.Raycast(top, Vector3.down, out RaycastHit hit, 40f, ~(1 << 2), QueryTriggerInteraction.Ignore) || hit.collider != c) continue;
            float slope = Vector3.Angle(hit.normal, Vector3.up);
            if (slope < 25f) continue;
            roofs.Add(hit);
        }
        roofs.Sort((a, b) => Vector3.Angle(b.normal, Vector3.up).CompareTo(Vector3.Angle(a.normal, Vector3.up)));   // steepest first
        int tried = 0, held = 0, walked = 0; float worstDrift = 0f, steepest = 0f;
        var sb = new StringBuilder();
        for (int i = 0; i < roofs.Count && tried < 14; i += Mathf.Max(1, roofs.Count / 14))
        {
            RaycastHit r = roofs[i];
            float slope = Vector3.Angle(r.normal, Vector3.up);
            steepest = Mathf.Max(steepest, slope);
            tried++;
            Teleport(r.point + Vector3.up * 0.15f, Vector3.zero);
            yield return new WaitForSeconds(0.35f);
            Vector3 start = player.transform.position;
            yield return new WaitForSeconds(1.5f);
            float drift = Vector3.Distance(start, player.transform.position);
            worstDrift = Mathf.Max(worstDrift, drift);
            bool ok = drift < 0.4f && player.Grounded;
            if (ok) held++; else sb.Append($"slid {drift:0.0} m on a {slope:0} degree roof at {r.point:F0}; ");
            // Walk along the roof (across the slope) for half a second: must stay on it.
            Vector3 along = Vector3.Cross(r.normal, Vector3.up).normalized;
            playerCam.SetYaw(Mathf.Atan2(along.x, along.z) * Mathf.Rad2Deg, 10f);
            float y0 = player.transform.position.y;
            InputReader.Bot = new InputReader.BotControls { move = new Vector2(0f, 1f) };
            yield return new WaitForSeconds(0.5f);   // about 3.5 m: stays on the slab
            InputReader.Bot = null;
            // Give a step down onto the next roof time to land.
            for (float w = 0f; w < 1f && !player.Grounded; w += Time.deltaTime) yield return null;
            yield return new WaitForSeconds(0.2f);
            bool stayed = player.Grounded && y0 - player.transform.position.y < 2.5f;
            if (stayed) walked++; else sb.Append($"walking along a {slope:0} degree roof fell {y0 - player.transform.position.y:0.0} m; ");
        }
        Log($"Roofs: {roofs.Count} pitched roof slabs, tested {tried} (steepest {steepest:0} degrees): stood still on {held}, walked along {walked}, worst drift {worstDrift:0.00} m");
        if (sb.Length > 0) Log("  " + sb);
        if (tried == 0 || held < tried) { problems++; Log("PROBLEM: the player slides off some roofs"); }
        if (walked < tried - 1) { problems++; Log("PROBLEM: walking along roofs drops the player off"); }
        Teleport(new Vector3(0f, 2f, 40f), Vector3.zero);
        yield return new WaitForSeconds(0.3f);
    }

    IEnumerator EdgeTest()
    {
        Log("--- 2c. World edge");
        float R = GreyboxCity.Radius > 0f ? GreyboxCity.Radius : 240f;
        int escaped = 0;
        for (int i = 0; i < 6; i++)
        {
            float a = i / 6f * Mathf.PI * 2f + 0.3f;
            Vector3 dir = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
            Teleport(dir * (R + 24f) + Vector3.up * 3f, dir * 45f + Vector3.up * 4f);
            yield return new WaitForSeconds(2f);
            float r = new Vector2(body.position.x, body.position.z).magnitude;
            if (r > R + 52f || body.position.y < -5f) { escaped++; Log($"  ESCAPED at {body.position} (r {r:0})"); }
        }
        if (escaped > 0) problems++;
        Log($"World edge: {6 - escaped}/6 runs stopped by the boundary");
        Teleport(new Vector3(0f, 2f, 40f), Vector3.zero);
        yield return new WaitForSeconds(0.3f);
    }

    IEnumerator TitanRun()
    {
        Log("--- 3. Titans (45 s at double speed, player held safely above the market)");
        body.isKinematic = true;
        Vector3 perch = new Vector3(0f, 62f, 0f);
        body.position = perch; player.transform.position = perch;
        SetTitans(true);
        Time.timeScale = 2f;
        var last = new Dictionary<TitanAI, (Vector3 pos, float since)>();
        var reported = new HashSet<TitanAI>();
        int crushedBefore = CountCrushed();
        float t = 0f;
        int frames = 0, slowFrames = 0; float realTime = 0f, worstFrame = 0f;
        while (t < 45f)
        {
            float tick = 0f;
            while (tick < 1f)
            {
                yield return null;
                float u = Time.unscaledDeltaTime;
                frames++; realTime += u; worstFrame = Mathf.Max(worstFrame, u);
                if (u > 1f / 30f) slowFrames++;
                tick += Time.deltaTime;
            }
            t += 1f;
            body.position = perch; player.transform.position = perch;
            foreach (var ai in FindObjectsByType<TitanAI>(FindObjectsSortMode.None))
            {
                var tb = ai.GetComponent<TitanBody>();
                if (tb == null || tb.IsDead) continue;
                Vector3 p = ai.transform.position;
                if (!last.TryGetValue(ai, out var rec)) { last[ai] = (p, 0f); continue; }
                bool moving = ai.CurrentState == TitanAI.State.Chase || ai.CurrentState == TitanAI.State.Investigate || ai.CurrentState == TitanAI.State.Wander;
                float flat = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(perch.x, perch.z));
                if (moving && flat > tb.height * 1.2f && (p - rec.pos).magnitude < 3f)
                {
                    rec.since += 1f;
                    if (rec.since >= 12f && reported.Add(ai))
                    {
                        problems++;
                        Log($"STUCK: {ai.name} ({tb.height:0} m, {ai.CurrentState}) at {p}, {flat:0} m from target; nearby: {Nearby(p, tb.height)}");
                    }
                }
                else { rec.since = 0f; rec.pos = p; }
                last[ai] = rec;
            }
        }
        Time.timeScale = 1f;
        int titans = 0;
        foreach (var ai in FindObjectsByType<TitanAI>(FindObjectsSortMode.None)) titans++;
        Log($"Titans: {titans} in play, {reported.Count} got stuck, {CountCrushed() - crushedBefore} buildings crushed");
        Log($"Frame rate with titans moving and crushing: avg {frames / Mathf.Max(0.01f, realTime):0} fps, worst frame {worstFrame * 1000f:0} ms, {slowFrames} frames slower than 30 fps");

        // Titans inside solid (non-crushable) buildings?
        int embedded = 0;
        foreach (var tb in FindObjectsByType<TitanBody>(FindObjectsSortMode.None))
        {
            if (tb.IsDead) continue;
            foreach (var c in Physics.OverlapCapsule(tb.transform.position + Vector3.up * tb.height * 0.2f, tb.transform.position + Vector3.up * tb.height * 0.5f, tb.height * 0.1f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (c.attachedRigidbody != null || c.name == "Ground" || c.GetComponentInParent<Crushable>() != null) continue;
                embedded++; problems++;
                Log($"  TITAN INSIDE {Describe(c)}: {tb.name} at {tb.transform.position}");
                break;
            }
        }
        Log($"Titans inside solid buildings: {embedded}");

        // Kill them all at once: the heaviest moment for effects (blood, steam, slow-motion, falling bodies).
        var blades = FindAnyObjectByType<Blades>();
        int killed = 0;
        foreach (var tb in FindObjectsByType<TitanBody>(FindObjectsSortMode.None))
        {
            if (tb.IsDead || blades == null) continue;
            TitanPart nape = null;
            foreach (var p in tb.GetComponentsInChildren<TitanPart>()) if (p.type == TitanPart.PartType.Nape) nape = p;
            if (nape == null) continue;
            blades.ResetBlades();
            blades.ForceNapeCut(nape, tb.transform.forward, 50f);
            killed++;
        }
        frames = 0; slowFrames = 0; realTime = 0f; worstFrame = 0f;
        while (realTime < 6f)
        {
            yield return null;
            float u = Time.unscaledDeltaTime;
            frames++; realTime += u; worstFrame = Mathf.Max(worstFrame, u);
            if (u > 1f / 30f) slowFrames++;
        }
        Log($"Killed {killed} titans at once: avg {frames / realTime:0} fps over 6 s, worst frame {worstFrame * 1000f:0} ms, {slowFrames} frames slower than 30 fps");
        if (worstFrame > 0.25f) { problems++; Log("  HITCH: a frame took longer than 250 ms"); }
    }

    static int CountCrushed()
    {
        int n = 0;
        foreach (var c in FindObjectsByType<Crushable>(FindObjectsSortMode.None)) if (c.Crushed) n++;
        return n;
    }

    static string Nearby(Vector3 p, float h)
    {
        var hits = Physics.OverlapSphere(p + Vector3.up * h * 0.4f, h * 0.45f, ~0, QueryTriggerInteraction.Ignore);
        var names = new HashSet<string>();
        foreach (var c in hits) if (c.attachedRigidbody == null) names.Add(Describe(c));
        return string.Join(", ", new List<string>(names).GetRange(0, Mathf.Min(5, names.Count)));
    }

    // ------------------------------------------------------------------ mission tests

    void Check(bool ok, string what)
    {
        if (ok) Log("  ok: " + what);
        else { problems++; Log("  FAIL: " + what); }
    }

    void FindRefs()
    {
        player = FindAnyObjectByType<PlayerController>();
        body = player != null ? player.Body : null;
        cam = Camera.main;
        mission = FindAnyObjectByType<MissionDirector>();
    }

    /// <summary>The part the lock-on ring would pick for this body part (the shin for a leg).</summary>
    static TitanPart LockPart(TitanBody b, TitanPart.PartType type)
    {
        var list = new List<TitanPart>();
        b.GetLockTargets(list);
        foreach (var p in list) if (p != null && p.type == type) return p;
        return null;
    }

    /// <summary>A titan part whether or not its collider is switched on right now.</summary>
    static TitanPart PartAny(TitanBody b, TitanPart.PartType type)
    {
        foreach (var p in b.GetComponentsInChildren<TitanPart>(true)) if (p.type == type) return p;
        return null;
    }

    static TitanPart Part(TitanBody b, TitanPart.PartType type)
    {
        foreach (var p in b.GetComponentsInChildren<TitanPart>()) if (p.type == type && p.GetComponent<Collider>() != null && p.GetComponent<Collider>().enabled) return p;
        return null;
    }

    IEnumerator Shot(string file, Vector3 from, Vector3 lookAt, bool exact = false)
    {
        var pc = FindAnyObjectByType<PlayerCamera>();
        if (pc != null) pc.enabled = false;
        cam = Camera.main;
        if (!exact) from = ClearViewpoint(from, lookAt);
        float savedFov = cam.fieldOfView; if (exact) cam.fieldOfView = 40f;
        cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(lookAt - from));
        yield return null; yield return null;
        yield return new WaitForEndOfFrame();
        // Render the camera on its own (no HUD on top) at 1280x720.
        var rt = RenderTexture.GetTemporary(1280, 720, 24);
        var oldTarget = cam.targetTexture;
        cam.targetTexture = rt;
        cam.Render();
        cam.targetTexture = oldTarget;
        cam.fieldOfView = savedFov;
        var prev = RenderTexture.active;
        RenderTexture.active = rt;
        var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
        tex.Apply();
        RenderTexture.active = prev;
        RenderTexture.ReleaseTemporary(rt);
        File.WriteAllBytes(Path.Combine(folder, file), tex.EncodeToPNG());
        Destroy(tex);
        yield return null;
        if (pc != null) pc.enabled = true;
        Log($"  screenshot {file}");
    }

    /// <summary>If a building blocks the view of the subject, circle round it until the view is clear.</summary>
    static Vector3 ClearViewpoint(Vector3 from, Vector3 lookAt)
    {
        if (!Blocked(from, lookAt)) return from;
        Vector3 off = from - lookAt;
        float dist = off.magnitude;
        float yaw0 = Mathf.Atan2(off.x, off.z) * Mathf.Rad2Deg;
        foreach (float lift in new[] { 0f, 8f, 16f, 26f })
            for (int step = 0; step < 12; step++)
            {
                float yaw = yaw0 + (step % 2 == 0 ? 1 : -1) * ((step + 1) / 2) * 30f;
                Vector3 dir = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                Vector3 p = lookAt + dir * new Vector2(off.x, off.z).magnitude + Vector3.up * (off.y + lift);
                if (!Blocked(p, lookAt) && !Physics.CheckSphere(p, 0.5f, ~(1 << 2), QueryTriggerInteraction.Ignore)) return p;
            }
        return from + Vector3.up * 30f;
    }

    static bool Blocked(Vector3 a, Vector3 b)
    {
        Vector3 d = b - a;
        foreach (var h in Physics.RaycastAll(a, d.normalized, d.magnitude * 0.9f, ~(1 << 2), QueryTriggerInteraction.Ignore))
            if (h.collider.attachedRigidbody == null) return true;
        return false;
    }

    IEnumerator MissionTests()
    {
        yield return null; yield return null;
        FindRefs();
        Log($"Mission tests {System.DateTime.Now:yyyy-MM-dd HH:mm}");

        // ---- Training
        Log("--- Training at the Drill Yard");
        mission.StartMission(MissionDirector.MissionType.Training);
        yield return null;
        Check(Cutscene.Playing, "intro cutscene plays");
        Cutscene.SkipNow();
        yield return null;
        var ty = FindAnyObjectByType<TrainingYard>();
        Check(ty != null, "training script running");
        if (ty != null)
        {
            Check(ty.Step == 0, $"first lesson active (step {ty.Step + 1})");
            Check(ty.RingCount == 6, $"{ty.RingCount} rings placed");
            int blocked = 0;
            foreach (var r in ty.Rings) if (Physics.CheckSphere(r, 3.4f, ~0, QueryTriggerInteraction.Ignore)) { blocked++; Log($"    ring at {r} overlaps something"); }
            Check(blocked == 0, "rings are in open air (nothing to crash into inside them)");
            int dummies = 0;
            foreach (var d in ty.Dummies) if (d != null && d.isDummy && !d.IsDead) dummies++;
            Check(dummies == 4, $"{dummies} training dummies standing");
            Check(player != null && Vector3.Distance(player.transform.position, new Vector3(0f, 1f, -55f)) < 3f, "player starts at the head of the avenue");
            yield return Shot("training_rings.png", new Vector3(0f, 9f, -60f), ty.Rings[2]);
            yield return Shot("training_dummies.png", ty.Dummies[0].transform.position + new Vector3(10f, 6f, 16f), ty.Dummies[0].transform.position + Vector3.up * 4f);
            ty.TestCompleteStep(); yield return null;
            ty.TestCompleteStep(); yield return null;
            ty.TestCompleteStep(); yield return null;
            Check(ty.Step == 3, $"lessons 1-3 advance (now step {ty.Step + 1})");
            var blades = FindAnyObjectByType<Blades>();
            var dummy = ty.Dummies[0];
            var nape = Part(dummy, TitanPart.PartType.Nape);
            Check(nape != null, "dummy has a nape to cut");
            if (blades != null && nape != null)
            {
                blades.ResetBlades();
                blades.ForceNapeCut(nape, dummy.transform.forward, 50f);
                yield return null;
                Check(dummy.IsDead, "a fast cut from behind fells the dummy");
                Check(ty.Step == 5, $"a clean kill completes training (step {ty.Step + 1})");
                Check(Cutscene.Playing, "outro cutscene plays");
                Cutscene.SkipNow();
                yield return null;
                Check(mission.Won, "mission marked complete");
                yield return new WaitForSeconds(4.5f);
                Check(!dummy.IsDead, "dummy stands back up");
            }
        }

        // ---- Boss: The Tide (fresh scene)
        Log("--- Primal Titan: The Tide");
        UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex);
        yield return null; yield return null; yield return null;
        FindRefs();
        mission.StartMission(MissionDirector.MissionType.BossTide);
        yield return null;
        Check(Cutscene.Playing, "boss intro cutscene plays");
        Cutscene.SkipNow();
        yield return null;
        var tide = FindAnyObjectByType<TideBoss>();
        Check(tide != null && tide.Body != null, "The Tide spawned");
        if (tide != null && tide.Body != null)
        {
            var boss = tide.Body;
            Check(boss.height > 15f, $"it's huge ({boss.height:0} m)");
            int inside = 0;
            foreach (var c in Physics.OverlapSphere(boss.transform.position + Vector3.up * boss.height * 0.4f, boss.height * 0.2f, ~0, QueryTriggerInteraction.Ignore))
                if (c.attachedRigidbody == null && c.name != "Ground") { inside++; Log($"    overlaps {Describe(c)}"); }
            Check(inside == 0, "it stands in the open (not inside a building)");
            yield return Shot("tide.png", boss.transform.position + boss.transform.forward * 34f * TitanBody.SizeScale + Vector3.up * 12f * TitanBody.SizeScale + boss.transform.right * 10f * TitanBody.SizeScale, boss.transform.position + Vector3.up * boss.height * 0.55f);
            var health = player.GetComponent<PlayerHealth>();

            // Shockwave: on the ground you get hit...
            Vector3 bp = boss.transform.position;
            Teleport(bp + Vector3.forward * 30f + Vector3.up * 0.2f, Vector3.zero);
            yield return new WaitForSeconds(0.3f);
            float hpBefore = health.Health;
            tide.TestForceSlamNow();
            yield return new WaitForSeconds(2.5f);
            Check(health.Health < hpBefore, $"shockwave hurts a player on the ground ({hpBefore:0} -> {health.Health:0})");
            // ...and above rooftop height it passes underneath.
            yield return new WaitForSeconds(1f);
            bp = boss.transform.position;
            body.isKinematic = true;
            body.position = bp + Vector3.forward * 30f + Vector3.up * 16f; player.transform.position = body.position;
            yield return new WaitForSeconds(0.7f);
            hpBefore = health.Health;
            tide.TestForceSlamNow();
            yield return new WaitForSeconds(2.5f);
            Check(health.Health >= hpBefore, "shockwave passes under a player who stays high");
            body.isKinematic = false;
            Teleport(bp + Vector3.forward * 40f + Vector3.up * 0.2f, Vector3.zero);

            var blades = FindAnyObjectByType<Blades>();
            for (int round = 1; round <= tide.napeCutsNeeded && blades != null; round++)
            {
                blades.ResetBlades();
                var nape = Part(boss, TitanPart.PartType.Nape);
                if (round == 1)
                {
                    blades.ForceNapeCut(nape, boss.transform.forward, 50f);
                    yield return null;
                    Check(!boss.IsDead && tide.NapeCuts == 0, "standing, its nape is hardened (cut blocked)");
                }
                var l = Part(boss, TitanPart.PartType.LegLeft);
                var r = Part(boss, TitanPart.PartType.LegRight);
                if (l != null) blades.ForcePartCut(l, boss.transform.right, 40f);
                blades.ResetBlades();
                if (r != null) blades.ForcePartCut(r, -boss.transform.right, 40f);
                yield return new WaitForSeconds(0.3f);
                Check(tide.CurrentPhase == TideBoss.Phase.Kneeling, $"round {round}: both knees cut -> it drops to its knees");
                yield return new WaitForSeconds(1.2f);
                if (round == 1) yield return Shot("tide_kneeling.png", boss.transform.position - boss.transform.forward * 22f * TitanBody.SizeScale + Vector3.up * 10f * TitanBody.SizeScale + boss.transform.right * 8f * TitanBody.SizeScale, boss.transform.position + Vector3.up * boss.height * 0.35f);
                blades.ResetBlades();
                nape = Part(boss, TitanPart.PartType.Nape);
                if (nape != null) blades.ForceNapeCut(nape, boss.transform.forward, 50f);
                yield return null;
                Check(tide.NapeCuts == round, $"round {round}: nape cut lands ({tide.NapeCuts}/{tide.napeCutsNeeded})");
                yield return new WaitForSeconds(0.5f);
            }
            Check(boss.IsDead, "three nape cuts kill The Tide");
            // The victory cutscene pauses the game, so wait in real time.
            float waited = 0f;
            while (!Cutscene.Playing && waited < 16f) { yield return null; waited += Time.unscaledDeltaTime; }
            Check(Cutscene.Playing, "victory cutscene plays");
            Cutscene.SkipNow();
            yield return null;
            Check(mission.Won, "boss mission marked won");
        }

        // ---- Boss: The Weaver (fresh scene)
        yield return WeaverTest();
        // ---- Boss: The Lantern (fresh scene)
        yield return LanternTest();
        // ---- Boss: The Hollow (fresh scene)
        yield return HollowTest();
        // ---- Boss: The Glass (fresh scene)
        yield return GlassTest();
        // ---- Boss: The Warden (fresh scene)
        yield return WardenTest();
        // ---- Boss: The Burrower (fresh scene)
        yield return BurrowerTest();
        // ---- Boss: The Mimic (fresh scene)
        yield return MimicTest();
        // ---- Boss: The Sovereign (fresh scene)
        yield return SovereignTest();

        // ---- First Breach (story), Hold the Line, Night Hunt
        yield return KillMissionTest(MissionDirector.MissionType.ClearDistrict, "First Breach", true);
        yield return KillMissionTest(MissionDirector.MissionType.HoldTheLine, "Hold the Line", false);
        yield return KillMissionTest(MissionDirector.MissionType.NightHunt, "Night Hunt", false);
        yield return TrialsTest();
        Finish();
    }

    /// <summary>Knock every house down and look for anything left hanging in the air where it stood.</summary>
    IEnumerator CrushTest()
    {
        Log("--- House collapse");
        GrabRefs();
        bot = InputReader.Bot = new InputReader.BotControls();
        mission.StartMission(MissionDirector.MissionType.Training);   // out of the menu (it pauses time)
        yield return null;
        Cutscene.SkipNow();
        yield return null;
        Time.timeScale = 1f;
        foreach (var t in FindObjectsByType<TitanBody>(FindObjectsSortMode.None)) t.gameObject.SetActive(false);
        yield return new WaitForSecondsRealtime(0.5f);
        var houses = new List<Crushable>();
        foreach (var c in FindObjectsByType<Crushable>(FindObjectsSortMode.None)) if (!c.Crushed) houses.Add(c);
        var boxes = new List<Bounds>();
        foreach (var h in houses) boxes.Add(h.WorldBounds);
        // Everything else that draws: lamps, signs, stalls, props, trees...
        var others = new List<Renderer>();
        foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            if (!r.enabled || r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
            if (r.GetComponentInParent<Crushable>() != null || r.GetComponentInParent<TitanBody>() != null || r.GetComponentInParent<PlayerController>() != null) continue;
            if (r.bounds.size.magnitude > 60f) continue;
            if (r.transform.parent != null && r.transform.parent.name.StartsWith("Ring")) continue;   // training hoops hang in the air on purpose
            others.Add(r);
        }
        bool Near(Bounds b) { foreach (var hb in boxes) { var e = hb; e.Expand(new Vector3(2f, 4f, 2f)); if (e.Intersects(b)) return true; } return false; }
        var nearHouses = new List<Renderer>();
        foreach (var r in others) if (Near(r.bounds)) nearHouses.Add(r);
        Log($"  {houses.Count} houses, {others.Count} other things drawn, {nearHouses.Count} of them touching a house");
        var sw = System.Diagnostics.Stopwatch.StartNew(); long worst = 0;
        foreach (var h in houses)
        {
            long t0 = sw.ElapsedMilliseconds;
            h.Crush(h.WorldBounds.center + Vector3.forward * 10f);
            worst = System.Math.Max(worst, sw.ElapsedMilliseconds - t0);
        }
        Log($"  collapsed them all in {sw.ElapsedMilliseconds} ms (worst {worst} ms)");
        yield return new WaitForSeconds(9f);   // let falling pieces settle and freeze
        yield return new WaitForFixedUpdate();
        int floating = 0; var names = new Dictionary<string, int>(); Renderer example = null;
        foreach (var r in nearHouses)
        {
            if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
            if (r.GetComponentInParent<Npc>() != null) continue;   // townsfolk: their heads are meant to be up there
            Bounds b = r.bounds;
            if (b.min.y < 0.4f) continue;   // standing on the street
            // Anything solid just below it, or holding it up from the side (a wall, a post)?
            Vector3 c = new Vector3(b.center.x, b.min.y, b.center.z);
            bool held = false;
            var hits = Physics.OverlapBox(b.center, b.extents + new Vector3(0.3f, 0.35f, 0.3f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
            foreach (var hc in hits) if (hc.enabled && !hc.transform.IsChildOf(r.transform) && hc.attachedRigidbody == null) { held = true; break; }
            if (!held && Physics.Raycast(c + Vector3.up * 0.1f, Vector3.down, out RaycastHit g, 1.2f, ~0, QueryTriggerInteraction.Ignore)) held = true;
            if (held) continue;
            floating++;
            string key = r.name + " (" + (r.transform.parent != null ? r.transform.parent.name : "-") + ")";
            names.TryGetValue(key, out int k); names[key] = k + 1;
            if (example == null) example = r;
        }
        foreach (var kv in names) Log($"    floating: {kv.Key} x{kv.Value}");
        Check(floating == 0, $"after every house collapses nothing is left floating where they stood ({floating})");
        // Colliders that stay behind invisibly would be walls in thin air.
        int ghostColliders = 0;
        foreach (var h in houses)
            foreach (var col in h.GetComponentsInChildren<Collider>())
                if (col.enabled && col.GetComponent<Renderer>() == null && !col.name.StartsWith("Rubble")) ghostColliders++;
        Check(ghostColliders == 0, $"no invisible walls left behind in the rubble ({ghostColliders})");
        if (example != null)
        {
            Bounds eb = example.bounds;
            yield return Shot("crush_floating.png", eb.center + new Vector3(8f, 5f, 8f), eb.center);
        }
        var hb0 = boxes[houses.Count / 2];
        yield return Shot("crush_rubble.png", hb0.center + new Vector3(14f, 10f, 14f), new Vector3(hb0.center.x, hb0.min.y, hb0.center.z));
    }

    /// <summary>Capture exactly what the main camera shows right now (for cinematics that drive the camera themselves).</summary>
    IEnumerator ShotAsIs(string file)
    {
        yield return new WaitForEndOfFrame();
        cam = Camera.main;
        var rt = RenderTexture.GetTemporary(1280, 720, 24);
        var oldTarget = cam.targetTexture;
        cam.targetTexture = rt; cam.Render(); cam.targetTexture = oldTarget;
        var prev = RenderTexture.active; RenderTexture.active = rt;
        var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); tex.Apply();
        RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
        File.WriteAllBytes(Path.Combine(folder, file), tex.EncodeToPNG());
        Destroy(tex);
        Log($"  screenshot {file}");
    }

    /// <summary>The kill shot (face, nape, fall) and trees breaking apart.</summary>
    IEnumerator KillCamTest()
    {
        Log($"Kill shot and trees {System.DateTime.Now:yyyy-MM-dd HH:mm}");
        GrabRefs();
        bot = InputReader.Bot = new InputReader.BotControls();
        mission.StartMission(MissionDirector.MissionType.BossTide);
        yield return null; Cutscene.SkipNow(); yield return null;
        Time.timeScale = 1f;
        yield return new WaitForSecondsRealtime(1.5f);
        // Trees: break one and look at what's left.
        BreakableTree tree = null; float best = 1e9f;
        foreach (var bt in FindObjectsByType<BreakableTree>(FindObjectsSortMode.None))
        { float d = bt.transform.position.magnitude; if (!bt.Broken && d < best && bt.GetComponentInChildren<Renderer>() != null) { best = d; tree = bt; } }
        Check(tree != null, "there are breakable trees in the ward");
        if (tree != null)
        {
            var tb = new Bounds(tree.transform.position, Vector3.zero);
            foreach (var r in tree.GetComponentsInChildren<Renderer>()) tb.Encapsulate(r.bounds);
            Vector3 eye = tb.center + new Vector3(tb.size.y * 1.1f, tb.size.y * 0.1f, tb.size.y * 0.6f);
            var cr = tree.GetComponent<Crushable>();
            cr.Crush(tb.center + Vector3.forward * 10f);
            yield return new WaitForSeconds(0.7f);
            yield return Shot("tree_breaking.png", eye, tb.center);
            yield return new WaitForSeconds(8f);
            yield return Shot("tree_broken.png", eye, new Vector3(tb.center.x, tb.min.y, tb.center.z));
            var stump = tree.transform.Find("Stump");
            var fallen = GameObject.Find("FallingTree");
            int moving = 0, floating = 0, pieces = 0;
            string movers = "";
            foreach (var rb in FindObjectsByType<Rigidbody>(FindObjectsSortMode.None)) if (rb.gameObject.layer == 2 && !rb.isKinematic && rb.GetComponentInParent<PlayerController>() == null) { moving++; if (moving < 6) movers += $"{rb.name}@{rb.position} v{rb.linearVelocity.magnitude:0.0} "; }
            Log($"  tree at {tree.transform.position}; movers: {movers}");
            foreach (var n in new[] { "FallingTree", "Branch", "Splinter", "Needles", "Crown" })
                foreach (var go in FindObjectsByType<Transform>(FindObjectsSortMode.None))
                {
                    if (go.name != n || go.gameObject.layer != 2) continue;
                    pieces++;
                    var r = go.GetComponentInChildren<Renderer>(); if (r == null) continue;
                    if (r.bounds.min.y > tb.min.y + 1.5f && !Physics.Raycast(r.bounds.center, Vector3.down, r.bounds.extents.y + 1.2f, ~(1 << 2), QueryTriggerInteraction.Ignore)) floating++;
                }
            Log($"  tree {tb.size.y:0} m tall broke into {pieces} pieces; stump {(stump != null)}, still moving {moving}, floating {floating}");
            Check(tree.Broken && stump != null && pieces >= 4, "a tree hit by a titan snaps: a stump stays and the rest breaks into pieces");
            Check(moving == 0, "the pieces settle and freeze");
            Check(floating == 0, $"nothing from the tree is left floating ({floating})");
        }
    
        TitanBody boss = null;
        foreach (var t in FindObjectsByType<TitanBody>(FindObjectsSortMode.None)) if (t.modelName == "PrimalTide") boss = t;
        Check(boss != null, "the Tide is there to kill");
        if (boss != null)
        {
            foreach (var ai in boss.GetComponents<MonoBehaviour>()) if (ai is TideBoss || ai is TitanAI) ai.enabled = false;   // hold still for the camera
            Vector3 nape = boss.NapeTransform.position;
            Vector3 back = -boss.transform.forward; back.y = 0f; back.Normalize();
            Teleport(nape + back * 2.5f + Vector3.up * 0.5f, -back * 10f);
            var visual = player.transform.Find("Visual"); if (visual != null) visual.rotation = Quaternion.LookRotation(-back);
            yield return new WaitForFixedUpdate();
            // A cut forearm falls as a piece of the real body (not the rig's placeholder shape).
            boss.CutPart(TitanPart.PartType.ArmLeft);
            yield return new WaitForSeconds(0.3f);
            GameObject limb = null;
            foreach (var go in FindObjectsByType<Transform>(FindObjectsSortMode.None)) if (go.name == "SeveredLimb") limb = go.gameObject;
            int fleshParts = 0; if (limb != null) foreach (var mf in limb.GetComponentsInChildren<MeshFilter>()) if (mf.name == "Flesh" && mf.sharedMesh != null && mf.sharedMesh.vertexCount > 50) fleshParts++;
            Log($"  severed forearm: {(limb != null ? "dropped" : "none")}, {fleshParts} flesh pieces");
            Check(limb != null && fleshParts > 0, "a severed forearm falls as a piece of the lifelike body");
            if (limb != null) { var lb = limb.GetComponentInChildren<Renderer>().bounds; yield return Shot("limb_severed.png", lb.center + new Vector3(4f, 2f, 4f) * Mathf.Max(1f, lb.size.magnitude * 0.4f), lb.center); }
            KillCam.TestForce = true;
            int before = KillCam.Played;
            boss.Kill(-back);
            var avatar = FindAnyObjectByType<PlayerAvatar>();
            bool saw0 = false, saw1 = false, saw2 = false, shot0 = false, shot1 = false, shot2 = false; float maxShout = 0f;
            float t0 = Time.unscaledTime;
            while (Time.unscaledTime - t0 < 6f)
            {
                yield return null;
                int ph = KillCam.Phase;
                if (avatar != null) maxShout = Mathf.Max(maxShout, avatar.FaceShout);
                if (ph == 0) { saw0 = true; if (!shot0 && KillCamElapsed() > 0.4f) { shot0 = true; yield return ShotAsIs("kill_1_face.png"); } }
                if (ph == 1) { saw1 = true; if (!shot1 && KillCamElapsed() > 1.15f) { shot1 = true; yield return ShotAsIs("kill_2_nape.png"); } }
                if (ph == 2) { saw2 = true; if (!shot2 && KillCamElapsed() > 2.4f) { shot2 = true; yield return ShotAsIs("kill_3_fall.png"); } }
                if (ph < 0 && saw2) break;
            }
            KillCam.TestForce = false;
            Log($"  kill shot: played {KillCam.Played - before}, face {saw0}, nape {saw1}, fall {saw2}, battle cry reached {maxShout:0.00}, time scale after {Time.timeScale:0.00}");
            Check(KillCam.Played > before && saw0 && saw1 && saw2, "killing a Primal plays the kill shot: your face, then the nape, then the fall");
            Check(maxShout > 0.8f, $"your face twists into a battle cry for the kill ({maxShout:0.00})");
            Check(Mathf.Approximately(Time.timeScale, 1f) && KillCam.Phase < 0, "time and the camera are back to normal afterwards");
        }
    }
    /// <summary>The phone controls, driven by made-up fingers: stick, look, gas, hooks, slash, pause.</summary>
    // ---------------------------------------------------------------- the Bonefields (Act 4-1)
    IEnumerator ShifterTest()
    {
        Log($"Shifter {System.DateTime.Now:yyyy-MM-dd HH:mm}");
        GrabRefs();
        InputReader.Bot = null;
        mission.StartMission(MissionDirector.MissionType.Inheritance);
        yield return null; Cutscene.SkipNow(); yield return null;
        Time.timeScale = 1f;
        var sh = player.GetComponent<Shifter>();
        Check(sh != null && Shifter.Unlocked, "the shifter is on the player and unlocked");
        if (sh == null) yield break;
        yield return new WaitForSeconds(3f);
        var health = player.GetComponent<PlayerHealth>();
        Vector3 before = player.transform.position;
        Shifter.TestTransform = true;
        yield return new WaitForSeconds(1.5f);
        Check(Shifter.Active && sh.Body != null, "pressing T turns you into the Hollow");
        if (!Shifter.Active) yield break;
        var body = sh.Body;
        float gy = body.transform.position.y;
        Log($"  titan at {body.transform.position}, height {body.height}, nape {(body.NapeTransform != null ? body.NapeTransform.position.y.ToString("0.0") : "none")}");
        Check(body.height > 25f && Mathf.Abs(gy) < 3f, $"a 30 m titan standing on the street (y {gy:0.0})");
        Check(player.Body.isKinematic && !player.GetComponentInChildren<Renderer>().enabled, "you're hidden inside it");
        Check(body.NapeTransform != null && Vector3.Distance(player.transform.position, body.NapeTransform.position) < 4f, "you ride in its nape");
        var pc = FindAnyObjectByType<PlayerCamera>(); if (pc != null) pc.enabled = true;
        yield return new WaitForSeconds(0.5f);
        yield return ShotAsIs("shifter_view.png");
        yield return Shot("shifter_side.png", body.transform.position + body.transform.right * 45f + Vector3.up * 18f - body.transform.forward * 10f, body.transform.position + Vector3.up * 15f);
        if (pc != null) pc.enabled = true;
        Shifter.TestPunchRight = true; yield return new WaitForSeconds(0.37f); Time.timeScale = 0f;
        yield return Shot("shifter_swing.png", body.transform.position + body.transform.right * 50f + body.transform.forward * 25f + Vector3.up * 16f, body.transform.position + body.transform.forward * 8f + Vector3.up * 17f);
        Time.timeScale = 1f; if (pc != null) pc.enabled = true;
        yield return new WaitForSeconds(0.6f);
        // walk
        Vector3 s0 = body.transform.position;
        Shifter.UseTestMove = true; Shifter.TestWorldDir = body.transform.forward; Shifter.TestMove = new Vector2(0f, 1f);
        yield return new WaitForSeconds(2f);
        float walked = Vector3.Distance(Flat(s0), Flat(body.transform.position));
        Check(walked > 5f && Mathf.Abs(body.transform.position.y) < 3f, $"it walks ({walked:0.0} m in 2 s), feet on the ground");
        // run
        Shifter.TestRun = true; Vector3 r0 = body.transform.position; float topRun = 0f; float tr = Time.time;
        while (Time.time - tr < 3f) { topRun = Mathf.Max(topRun, sh.CurrentSpeed); yield return null; }
        Shifter.TestRun = false; Shifter.TestMove = Vector2.zero;
        Log($"  run: top {topRun:0.0} m/s, covered {Vector3.Distance(Flat(r0), Flat(body.transform.position)):0} m in 3 s");
        Check(topRun > 20f, $"Shift runs fast ({topRun:0.0} m/s)");
        // grab and throw, grab and crush
        for (int round = 0; round < 2; round++)
        {
            float tg = Time.time; bool grabbed = false;
            while (Time.time - tg < 30f && !grabbed && Shifter.Active)
            {
                TitanBody tgt = null; float bd2 = 1e9f;
                foreach (var b in FindObjectsByType<TitanBody>(FindObjectsSortMode.None)) { if (b == body || b.IsDead || b.height > body.height * 1.1f) continue; float d2 = Vector3.Distance(Flat(b.transform.position), Flat(body.transform.position)); if (d2 < bd2) { bd2 = d2; tgt = b; } }
                if (tgt == null) { yield return null; continue; }
                Vector3 dd = Flat(tgt.transform.position - body.transform.position); Shifter.TestWorldDir = dd;
                bool face = Vector3.Angle(body.transform.forward, dd) < 20f;
                Shifter.TestMove = bd2 > body.height * 0.45f ? new Vector2(0f, 1f) : face ? Vector2.zero : new Vector2(0f, 0.15f);
                if (bd2 < body.height * 0.6f && face && sh.Held == null)
                {
                    Shifter.TestGrab = true; yield return new WaitForSeconds(0.6f);
                    grabbed = sh.Held != null;
                    if (!grabbed) yield return new WaitForSeconds(0.4f);
                }
                yield return null;
            }
            Shifter.TestMove = Vector2.zero;
            Check(grabbed, $"R grabs a titan (round {round + 1})");
            if (!grabbed) break;
            var victim = sh.Held;
            yield return new WaitForSeconds(0.8f);
            var hand = body.HandRightT;
            float gap = hand != null ? Vector3.Distance(victim.transform.position + Vector3.up * victim.height * 0.62f, hand.position) : 99f;
            Log($"  holding {victim.name} (h {victim.height:0}), its chest {gap:0.0} m from the fist, feet {victim.transform.position.y - body.transform.position.y:0.0} m off the ground");
            Check(gap < victim.height * 0.2f && victim.transform.position.y > body.transform.position.y + 2f && victim.transform.position.y < hand.position.y - victim.height * 0.4f, "it dangles from the fist, feet below the hand");
            if (round == 0)
            {
                Time.timeScale = 0f;
                Bounds vb = new Bounds(victim.transform.position, Vector3.zero); foreach (var rr in victim.GetComponentsInChildren<Renderer>()) vb.Encapsulate(rr.bounds);
                Log($"  hold shot: hollow at {body.transform.position}, fist {hand.position}, victim root {victim.transform.position}, chest {(victim.Chest != null ? victim.Chest.position.y : -1):0.0}, head {(victim.Head != null ? victim.Head.position.y : -1):0.0}, hips {(victim.Hips != null ? victim.Hips.position.y : -1):0.0}, mesh y {vb.min.y:0.0}..{vb.max.y:0.0}");
                yield return Shot("shifter_hold.png", hand.position + body.transform.forward * 38f + body.transform.right * 22f - Vector3.up * 4f, hand.position - Vector3.up * 6f, true);
                Time.timeScale = 1f; if (pc != null) pc.enabled = true;
                Shifter.TestPunchRight = true; float tt = Time.time;
                while (Time.time - tt < 6f && !victim.IsDead) yield return null;
                Log($"  thrown: landed {Vector3.Distance(Flat(victim.transform.position), Flat(body.transform.position)):0} m away, dead {victim.IsDead}, ground gap {victim.transform.position.y - body.transform.position.y:0.0}");
                Check(victim.IsDead && sh.Thrown == 1, "a punch while holding throws it, and the fall kills it");
            }
            else
            {
                Shifter.TestGrab = true; yield return new WaitForSeconds(0.3f);
                Check(victim.IsDead && sh.Crushed == 1 && sh.Held == null, "R again crushes it in the fist");
            }
        }
        // fight: go for the nearest titan, punch when close
        float t0 = Time.time, nextPunch = 0f; int side = 0; float minDistAll = 999f; bool punchShot = false;
        while (Time.time - t0 < 75f && Shifter.Active && sh.Kills < 4)
        {
            TitanBody target = null; float bd = 1e9f;
            foreach (var b in FindObjectsByType<TitanBody>(FindObjectsSortMode.None))
            { if (b == body || b.IsDead) continue; float d = Vector3.Distance(Flat(b.transform.position), Flat(body.transform.position)); if (d < bd) { bd = d; target = b; } }
            if (target == null) { Shifter.TestMove = Vector2.zero; yield return null; continue; }
            minDistAll = Mathf.Min(minDistAll, bd);
            Vector3 dir = Flat(target.transform.position - body.transform.position);
            Shifter.TestWorldDir = dir;
            bool facing = Vector3.Angle(body.transform.forward, dir) < 25f;
            if (Time.frameCount % 150 == 0) Log($"    t {Time.time - t0:0}: target {target.name} h {target.height:0} at {bd:0.0} m, angle {Vector3.Angle(body.transform.forward, dir):0}, strength {sh.Strength:0}");
            Shifter.TestMove = bd > body.height * 0.42f ? new Vector2(0f, 1f) : facing ? Vector2.zero : new Vector2(0f, 0.15f);
            if (bd < body.height * 0.6f && facing && Time.time > nextPunch)
            {
                if (side == 0) Shifter.TestPunchLeft = true; else Shifter.TestPunchRight = true;
                side = 1 - side; nextPunch = Time.time + 0.85f;
                if (!punchShot)
                {
                    punchShot = true;
                    yield return new WaitForSeconds(0.36f);
                    yield return ShotAsIs("shifter_punch_view.png");
                    Time.timeScale = 0f;
                    Vector3 mid = (body.transform.position + target.transform.position) * 0.5f;
                    Vector3 sideDir = Vector3.Cross(Vector3.up, dir.normalized);
                    yield return Shot("shifter_punch.png", mid + sideDir * 55f + Vector3.up * 14f, mid + Vector3.up * 12f);
                    Time.timeScale = 1f;
                    if (pc != null) pc.enabled = true;
                }
            }
            if (health.IsDead) break;
            yield return null;
        }
        Shifter.TestMove = Vector2.zero;
        int crushed = 0; foreach (var c in FindObjectsByType<Crushable>(FindObjectsSortMode.None)) if (c.Crushed) crushed++;
        Log($"  houses crushed on the way: {crushed}");
        Log($"  fought {Time.time - t0:0} s: {sh.Kills} crushed, mission kills {mission.Kills}, strength {sh.Strength:0}, closest {minDistAll:0} m, you dead {health.IsDead}");
        Check(sh.Kills >= 2, $"punches kill titans ({sh.Kills})");
        yield return null;
        bool anyShown = false; foreach (var r in player.GetComponentsInChildren<Renderer>()) if (r.enabled) anyShown = true;
        Check(!anyShown || !Shifter.Active, "you stay hidden in the nape the whole fight");
        Check(!health.IsDead, "titans hit the Hollow, not you");
        if (body != null) yield return Shot("shifter_fight.png", body.transform.position + body.transform.right * 40f + Vector3.up * 20f + body.transform.forward * 20f, body.transform.position + body.transform.forward * 12f + Vector3.up * 12f);
        if (pc != null) pc.enabled = true;
        // out of the nape
        if (Shifter.Active) Shifter.TestTransform = true;
        yield return new WaitForSeconds(0.3f);
        Check(!Shifter.Active && !player.Body.isKinematic && player.GetComponentInChildren<Renderer>().enabled, "T again lets you out, visible and free");
        float t1 = Time.time; while (Time.time - t1 < 6f && !player.Grounded) yield return null;
        Check(player.Grounded && !health.IsDead, $"you land safely (grounded {player.Grounded}, y {player.transform.position.y:0.0})");
        Shifter.TestTransform = true; yield return new WaitForSeconds(0.5f);
        Check(!Shifter.Active && sh.CooldownLeft > 0f, $"the heart needs time before the next shift ({sh.CooldownLeft:0} s)");
        Shifter.UseTestMove = false; Shifter.TestWorldDir = Vector3.zero;
        yield return ShotAsIs("shifter_after.png");
    }
    static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

    IEnumerator BonesTest()
    {
        Log($"Bonefields {System.DateTime.Now:yyyy-MM-dd HH:mm}");
        GrabRefs();
        InputReader.Bot = null;
        mission.StartMission(MissionDirector.MissionType.Bones1);
        yield return null; Cutscene.SkipNow(); yield return null;
        Time.timeScale = 1f;
        var am = FindAnyObjectByType<AshMarch>();
        Check(am != null && Bonefields.Built, "the Bonefields are built and the mission is running");
        if (am == null) yield break;
        yield return new WaitForSeconds(1.5f);
        Vector3 pp = player.transform.position;
        Log($"  start {pp - Bonefields.Origin}, grounded {player.Grounded}, {Bonefields.RibTops.Count} ribs, {Bonefields.Vents.Count} vents");
        Check(player.Grounded && Mathf.Abs(pp.y - Bonefields.Height(pp)) < 1.5f, "you arrive on the ash");
        Check(am.TestHorse != null, "your horse is with you");
        yield return Shot("bones_arrival.png", Bonefields.Arrival + new Vector3(-20f, 10f, -10f), Bonefields.Origin + new Vector3(0f, 30f, 100f));
        yield return Shot("bones_ribs.png", Bonefields.Origin + new Vector3(-150f, 25f, -40f), Bonefields.Origin + new Vector3(0f, 40f, 80f));
        yield return Shot("bones_skull.png", Bonefields.SkullTop + new Vector3(-90f, 10f, 60f), Bonefields.SkullTop - Vector3.up * 20f);
        var pc = FindAnyObjectByType<PlayerCamera>(); if (pc != null) pc.enabled = true;
        am.TestTeleport(Bonefields.Origin + new Vector3(60f, Bonefields.Height(Bonefields.Origin + new Vector3(60f, 0f, -80f)) + 1f, -80f)); yield return new WaitForSeconds(1f);
        Check(am.Step == 1, $"reaching the skeleton moves on (step {am.Step})");
        // a vent: stand on it until it blows
        Vector3 vent = Bonefields.Vents[0]; float vd = float.MaxValue;
        foreach (var v in Bonefields.Vents) { float d = Vector3.Distance(v, player.transform.position); if (d < vd) { vd = d; vent = v; } }
        yield return Shot("bones_vent.png", vent + new Vector3(-14f, 6f, -14f), vent + Vector3.up * 12f);
        if (pc != null) pc.enabled = true;
        float t0 = Time.time, maxY = 0f;
        while (Time.time - t0 < 14f && am.Step == 1)
        {
            if (player.Grounded) am.TestTeleport(vent + Vector3.up * 0.5f);
            maxY = Mathf.Max(maxY, player.transform.position.y - vent.y);
            yield return null;
        }
        t0 = Time.time; while (Time.time - t0 < 2f) { maxY = Mathf.Max(maxY, player.transform.position.y - vent.y); yield return null; }
        Log($"  vent threw you {maxY:0.0} m up");
        Check(am.Step == 2 && maxY > 12f, $"a blowing vent throws you up ({maxY:0} m)");
        am.TestTeleport(Bonefields.SkullTop + Vector3.up * 3f); t0 = Time.time;
        while (Time.time - t0 < 4f && am.Step == 2) yield return null;
        Check(am.Step == 3, $"standing on the skull moves on (step {am.Step}, grounded {player.Grounded})");
        am.TestTeleport(Bonefields.Lair + Vector3.up * 1f); yield return new WaitForSeconds(1.5f);
        Check(am.Step == 4, $"going into the rib cage wakes the swarm (step {am.Step})");
        int titans = 0, onGround = 0;
        foreach (var tb in FindObjectsByType<TitanBody>(FindObjectsSortMode.None)) { if (tb.IsDead) continue; titans++; if (Mathf.Abs(tb.transform.position.y - Bonefields.Height(tb.transform.position)) < 1.5f) onGround++; }
        Check(titans >= 5 && onGround == titans, $"titans on the ash ({onGround}/{titans})");
        var horse = am.TestHorse;
        if (horse != null) am.TestTeleport(horse.transform.position + horse.transform.right * -2f + Vector3.up * 0.5f);
        yield return new WaitForSecondsRealtime(2f);
        Check(mission.Won, "getting back to your horse completes the mission");
        yield return new WaitForSecondsRealtime(1f);
        Cutscene.SkipNow();
    }

    // ---------------------------------------------------------------- the Sunken City (Act 3-1)
    IEnumerator CoastTest()
    {
        Log($"Salt Coast {System.DateTime.Now:yyyy-MM-dd HH:mm}");
        GrabRefs();
        InputReader.Bot = null;
        mission.StartMission(MissionDirector.MissionType.CoastPatrol);
        yield return null; Cutscene.SkipNow(); yield return null;
        Time.timeScale = 1f;
        var cp = FindAnyObjectByType<CoastPatrol>();
        Check(cp != null && SaltCoast.Built, "the Salt Coast is built and the mission is running");
        if (cp == null) yield break;
        Check(Shader.Find("TitanGame/Ocean") != null, "the ocean shader compiled");
        yield return new WaitForSeconds(1.5f);
        Vector3 pp = player.transform.position;
        Log($"  start {pp - SaltCoast.Origin}, ground {SaltCoast.Height(pp):0.0}, grounded {player.Grounded}; lighthouse {SaltCoast.Lighthouse - SaltCoast.Origin}, dock {SaltCoast.Dock - SaltCoast.Origin}");
        Check(player.Grounded && pp.y > SaltCoast.SeaLevel + 1f, "you arrive on dry land above the beach");
        Check(SaltCoast.Lighthouse.y > 20f, $"the lighthouse stands on the headland cliff ({SaltCoast.Lighthouse.y:0} m up)");
        var pc = FindAnyObjectByType<PlayerCamera>();
        float z0 = 0f; Vector3 shore = SaltCoast.Origin + new Vector3(SaltCoast.ShoreX(z0), 0f, z0);
        yield return Shot("coast_beach.png", shore + new Vector3(-30f, 4f, -60f), shore + new Vector3(120f, 0f, 40f), true);
        yield return Shot("coast_village.png", shore + new Vector3(60f, 16f, -70f), shore + new Vector3(-60f, 2f, 10f), true);
        yield return Shot("coast_lighthouse.png", SaltCoast.Lighthouse + new Vector3(70f, 8f, -90f), SaltCoast.Lighthouse + Vector3.up * 18f, true);
        yield return Shot("coast_sea.png", SaltCoast.Lighthouse + new Vector3(4f, 34f, -2f), SaltCoast.Lighthouse + new Vector3(300f, -10f, -250f), true);
        yield return new WaitForSeconds(4f);
        Log($"  sea life: {SeaLife.Leaps} dolphin leaps, {SeaLife.Breaches} whale breaches so far");
        Check(SeaLife.Leaps > 0, "dolphins leap out in the bay");
        GameObject leaper = null; float wl = 0f;
        while (leaper == null && wl < 10f)
        {
            foreach (var mf in FindObjectsByType<MeshFilter>(FindObjectsSortMode.None))
                if (mf.name == "Dolphin" && mf.transform.position.y > SaltCoast.SeaLevel + 1.2f) { leaper = mf.gameObject; break; }
            wl += Time.unscaledDeltaTime; yield return null;
        }
        if (leaper != null) { Time.timeScale = 0f; yield return Shot("coast_dolphins.png", leaper.transform.position + new Vector3(-14f, 3f, -12f), leaper.transform.position, true); Time.timeScale = 1f; }
        if (pc != null) pc.enabled = true;
        // the sea: deep water throws you back onto the last solid ground, hurt
        var health = player.GetComponent<PlayerHealth>();
        float hp0 = health.Health;
        Vector3 deep = SaltCoast.Origin + new Vector3(SaltCoast.ShoreX(-200f) + 200f, -1.2f, -200f);
        cp.TestTeleport(deep); float t0 = Time.time;
        while (Time.time - t0 < 3f && cp.Dunkings == 0) yield return null;
        yield return new WaitForSeconds(0.5f);
        pp = player.transform.position;
        Check(cp.Dunkings == 1 && health.Health < hp0 && !health.IsDead, $"falling in the deep sea hurts but doesn't kill ({hp0:0} -> {health.Health:0})");
        Check(SaltCoast.Height(pp) > SaltCoast.SeaLevel, $"and throws you back onto land ({pp - SaltCoast.Origin})");
        // the objectives
        cp.TestTeleport(SaltCoast.Lighthouse + new Vector3(-20f, 1f, -6f)); yield return new WaitForSeconds(1f);
        Check(cp.Step == 1, $"reaching the lighthouse moves on (step {cp.Step})");
        cp.TestTeleport(SaltCoast.Beacon + Vector3.up * 1.2f); yield return new WaitForSeconds(1f);
        Check(cp.Step == 2, $"standing at the beacon lights it (step {cp.Step})");
        // titans walk out of the surf; cut them down
        float tw = 0f; var blades = player.GetComponent<Blades>();
        while (cp.Step == 2 && tw < 70f)
        {
            foreach (var tb in FindObjectsByType<TitanBody>(FindObjectsSortMode.None))
            {
                if (tb.IsDead || tb.transform.position.x < SaltCoast.Origin.x - 1200f) continue;
                if (Random.value < 0.02f)
                {
                    Vector3 tp = tb.transform.position;
                    float bed = SaltCoast.Height(tp);
                    if (Mathf.Abs(tp.y - bed) > 3f) Log($"  titan {tb.name} not on the sea bed / ground: y {tp.y:0.0} vs ground {bed:0.0}");
                    var nape = LockPart(tb, TitanPart.PartType.Nape);
                    if (nape != null && tw > 4f) blades.ForceNapeCut(nape, tb.transform.forward, 50f);
                }
            }
            tw += Time.deltaTime; yield return null;
        }
        Check(cp.Step == 3, $"all {CoastPatrol.TitansToKill} titans from the sea are cut down (killed {cp.Killed}, {tw:0} s)");
        yield return Shot("coast_fight.png", SaltCoast.Dock + new Vector3(-40f, 18f, -40f), SaltCoast.Dock + new Vector3(60f, 0f, 20f), true);
        cp.TestTeleport(SaltCoast.Dock + Vector3.up * 0.5f); yield return new WaitForSeconds(1.5f);
        Check(mission.Won, "meeting the boats at the pier wins the mission");
        Log($"  fps ~{1f / Mathf.Max(0.001f, Time.smoothDeltaTime):0}");
    }

    IEnumerator DrownedTest()
    {
        Log($"Drowned City {System.DateTime.Now:yyyy-MM-dd HH:mm}");
        GrabRefs();
        InputReader.Bot = null;
        mission.StartMission(MissionDirector.MissionType.Sunken1);
        yield return null; Cutscene.SkipNow(); yield return null;
        Time.timeScale = 1f;
        var dc = FindAnyObjectByType<DrownedCity>();
        Check(dc != null && SunkenCity.Built, "the Sunken City is built and the mission is running");
        if (dc == null) yield break;
        yield return new WaitForSeconds(1.5f);
        Vector3 pp = player.transform.position;
        Log($"  start {pp - SunkenCity.Origin}, ground {SunkenCity.Height(pp):0.0}, grounded {player.Grounded}, {SunkenCity.TowerTops.Count} towers, overlook {SunkenCity.Overlook - SunkenCity.Origin}");
        Check(player.Grounded && pp.y > SunkenCity.WaterLevel + 15f, "you arrive on the rim, high above the water");
        yield return Shot("sunken_overlook.png", SunkenCity.Overlook + new Vector3(-12f, 6f, -14f), SunkenCity.Origin + Vector3.up * 20f);
        yield return Shot("sunken_inside.png", SunkenCity.Origin + new Vector3(-120f, 22f, -160f), SunkenCity.Origin + new Vector3(0f, 18f, 0f));
        yield return Shot("sunken_low.png", SunkenCity.Origin + new Vector3(90f, 3f, -200f), SunkenCity.Origin + new Vector3(40f, 12f, 0f));
        var pc = FindAnyObjectByType<PlayerCamera>(); if (pc != null) pc.enabled = true;
        // to the overlook
        dc.TestTeleport(SunkenCity.Overlook + Vector3.up * 1f); yield return new WaitForSeconds(1f);
        Check(dc.Step == 1, $"reaching the overlook moves on (step {dc.Step})");
        // the water: it takes you under, hurts you, and drags you back to the last safe ground
        var health = player.GetComponent<PlayerHealth>();
        float hp0 = health.Health;
        Vector3 open = SunkenCity.Origin + new Vector3(0f, 2f, -330f);
        dc.TestTeleport(open); float t0 = Time.time;
        while (Time.time - t0 < 3f && dc.Drownings == 0) yield return null;
        yield return new WaitForSeconds(0.5f);
        pp = player.transform.position;
        Check(dc.Drownings == 1 && health.Health < hp0, $"falling in the water hurts ({hp0:0} -> {health.Health:0}, drownings {dc.Drownings})");
        Check(!health.IsDead && pp.y > SunkenCity.WaterLevel + 5f, $"you're dragged back to the last safe ground ({pp.y:0.0} m)");
        // a tower
        Vector3 top = SunkenCity.TowerTops[0];
        foreach (var t in SunkenCity.TowerTops) if (t.y > 20f && t.y < 50f) { top = t; break; }
        dc.TestTeleport(top + Vector3.up * 1.2f); t0 = Time.time;
        while (Time.time - t0 < 3f && dc.Step == 1) yield return null;
        Log($"  on a tower at {top.y:0} m: grounded {player.Grounded}");
        Check(dc.Step == 2, $"landing on a tower moves on (step {dc.Step})");
        // the clues
        for (int k = 0; k < 3; k++)
        {
            Vector3 c = SunkenCity.Clues[k];
            yield return Shot($"sunken_clue{k}.png", c + new Vector3(-5f, 3f, -6f), c + Vector3.up * 0.8f);
            if (pc != null) pc.enabled = true;
            dc.TestTeleport(c + Vector3.up * 1.3f + new Vector3(0.8f, 0f, 0.8f)); yield return new WaitForSeconds(1f);
        }
        Check(dc.Found == 3 && dc.Step == 3, $"all three clues found ({dc.Found}), back to the rim");
        // titans wade
        int wading = 0, n = 0;
        foreach (var tb in FindObjectsByType<TitanBody>(FindObjectsSortMode.None))
        {
            if (tb.IsDead) continue; n++;
            float off = tb.transform.position.y - SunkenCity.Height(tb.transform.position);
            if (Mathf.Abs(off) < 1.5f) wading++; else Log($"  titan {tb.name} {off:0.0} m off the valley floor");
        }
        Check(n >= 3 && wading == n, $"titans wade through the flooded streets ({wading}/{n})");
        foreach (var tb in FindObjectsByType<TitanBody>(FindObjectsSortMode.None))
            if (!tb.IsDead) { yield return Shot("sunken_titan.png", tb.transform.position + new Vector3(-30f, 10f, -30f), tb.transform.position + Vector3.up * 8f); break; }
        if (pc != null) pc.enabled = true;
        dc.TestTeleport(SunkenCity.Overlook + Vector3.up * 1f); yield return new WaitForSecondsRealtime(2f);
        Check(mission.Won, "getting back to the rim completes the mission");
        yield return new WaitForSecondsRealtime(1f);
        Cutscene.SkipNow();
    }

    // ---------------------------------------------------------------- Halvard's three tiers
    IEnumerator TiersTest()
    {
        Log($"Tiers {System.DateTime.Now:yyyy-MM-dd HH:mm}");
        GrabRefs();
        yield return new WaitForSecondsRealtime(1f);   // the main menu holds time still
        Vector3 gc = OuterWard.GildmereCentre;
        float Ground(Vector3 p) => Physics.Raycast(new Vector3(p.x, 400f, p.z), Vector3.down, out RaycastHit h, 600f, ~(1 << 2), QueryTriggerInteraction.Ignore) ? h.point.y : -999f;
        Log($"  Gildmere centre {gc}, radius {OuterWard.GildmereRadius:0}, Crownreach radius {OuterWard.CrownRadius:0}; walk points: Ashmarch {OuterWard.AshmarchWalk.Count}, Gildmere {OuterWard.GildmereWalk.Count}, Crownreach {OuterWard.CrownWalk.Count}");
        int okG = 0, okC = 0;
        foreach (var p in OuterWard.GildmereWalk) if (Mathf.Abs(Ground(p) - OuterWard.GildmereY) < 1.2f) okG++;
        foreach (var p in OuterWard.CrownWalk) if (Mathf.Abs(Ground(p) - OuterWard.CrownreachY) < 1.2f) okC++;
        Check(okG > OuterWard.GildmereWalk.Count * 0.8f, $"Gildmere's walkways are open ground at {OuterWard.GildmereY} m ({okG}/{OuterWard.GildmereWalk.Count})");
        Check(okC > OuterWard.CrownWalk.Count * 0.5f, $"Crownreach's walkways are open ground at {OuterWard.CrownreachY} m ({okC}/{OuterWard.CrownWalk.Count})");
        var dn = FindFirstObjectByType<DayNightCycle>(); if (dn != null) { dn.cycle = false; dn.SetHour(16.5f); }
        yield return null;
        Vector3 south = Quaternion.Euler(0f, 180f, 0f) * Vector3.forward;
        yield return Shot("tiers_overview.png", gc + south * 260f + Vector3.up * 120f, gc + Vector3.up * 70f, true);
        yield return Shot("tiers_side.png", gc + Quaternion.Euler(0f, 120f, 0f) * Vector3.forward * 190f + Vector3.up * 60f, gc + Vector3.up * 75f, true);
        yield return Shot("gildmere_street.png", gc + Quaternion.Euler(0f, 130f, 0f) * new Vector3(0f, OuterWard.GildmereY + 2.2f, 45f), gc + Quaternion.Euler(0f, 100f, 0f) * new Vector3(0f, OuterWard.GildmereY + 4f, 45f), true);
        yield return Shot("gildmere_market.png", gc + south * 40f + Vector3.up * (OuterWard.GildmereY + 9f), gc + south * 58f + Vector3.up * (OuterWard.GildmereY + 3f) + Vector3.right * 0.1f, true);
        yield return Shot("crown_palace.png", gc + south * 26f + Vector3.up * (OuterWard.CrownreachY + 6f), OuterWard.PalaceDoor + Vector3.up * 8f, true);
        yield return Shot("crown_overview.png", gc + Quaternion.Euler(0f, 210f, 0f) * Vector3.forward * 75f + Vector3.up * (OuterWard.CrownreachY + 30f), gc + Vector3.up * (OuterWard.CrownreachY + 8f), true);
        if (OuterWard.AshmarchWalk.Count > 0)
        {
            Vector3 sl = OuterWard.AshmarchWalk[0];
            yield return Shot("ashmarch_slum.png", sl + new Vector3(14f, 6f, 10f), sl + Vector3.up * 1.5f, true);
        }
        yield return Shot("ashmarch_up.png", new Vector3(0f, 3f, 40f), gc + Vector3.up * 80f, true);
        // the townsfolk
        Time.timeScale = 1f;
        var tf = Townsfolk.Instance;
        Check(tf != null && tf.people.Count > 40, $"townsfolk spawned ({(tf != null ? tf.people.Count : 0)})");
        if (tf == null) yield break;
        var start = new System.Collections.Generic.Dictionary<Npc, Vector3>();
        int posed = 0, grounded = 0;
        foreach (var n in tf.people) { start[n] = n.transform.position; if (n.Bone(HumanBodyBones.LeftUpperLeg) != null) posed++; if (Npc.GroundAt(n.transform.position, out float gy) && Mathf.Abs(gy - n.transform.position.y) < 0.3f) grounded++; }
        Check(posed == tf.people.Count, $"every body has a humanoid rig ({posed}/{tf.people.Count})");
        Check(grounded > tf.people.Count * 0.9f, $"they stand on the ground ({grounded}/{tf.people.Count})");
        yield return new WaitForSecondsRealtime(12f);
        int moved = 0, stillGround = 0, fell = 0;
        foreach (var n in tf.people)
        {
            if (Vector3.Distance(Flat(n.transform.position), Flat(start[n])) > 1.5f) moved++;
            if (Npc.GroundAt(n.transform.position, out float gy) && Mathf.Abs(gy - n.transform.position.y) < 0.4f) stillGround++;
            if (n.transform.position.y < start[n].y - 3f) fell++;
        }
        Log($"  after 12 s: {moved} walked somewhere, {stillGround} on the ground, {fell} dropped a tier");
        Check(moved >= 8 && fell == 0 && stillGround > tf.people.Count * 0.9f, "they walk their streets and stay on their tier");
        Npc Pick(Townsfolk.Tier t, Npc.Role r) { foreach (var n in tf.people) if (n.tier == t && n.role == r) return n; return null; }
        var a = Pick(Townsfolk.Tier.Ashmarch, Npc.Role.Folk); var g = Pick(Townsfolk.Tier.Gildmere, Npc.Role.Folk); var q = Pick(Townsfolk.Tier.Crownreach, Npc.Role.Queen);
        if (a != null) yield return Shot("npc_ashmarch.png", a.transform.position + a.transform.forward * 3.5f + a.transform.right * 1.2f + Vector3.up * 1.7f, a.transform.position + Vector3.up * 1.1f, true);
        if (g != null) yield return Shot("npc_gildmere.png", g.transform.position + g.transform.forward * 3.5f + g.transform.right * 1.2f + Vector3.up * 1.7f, g.transform.position + Vector3.up * 1.1f, true);
        if (q != null) yield return Shot("npc_queen.png", q.transform.position + q.transform.forward * 6f + Vector3.up * 2.2f, q.transform.position + Vector3.up * 1.3f, true);
        // walking pose, side on
        Npc walker = null; foreach (var n in tf.people) if (n.role == Npc.Role.Folk && Vector3.Distance(Flat(n.transform.position), Flat(start[n])) > 1.5f) { walker = n; break; }
        if (walker != null) { Time.timeScale = 0f; yield return Shot("npc_walk.png", walker.transform.position + walker.transform.right * 3.2f + Vector3.up * 1.3f, walker.transform.position + Vector3.up * 1f, true); Time.timeScale = 1f; }
    }

    // ---------------------------------------------------------------- the rider in the saddle, close up (quick pose check)
    IEnumerator RideTest()
    {
        Log($"Ride {System.DateTime.Now:yyyy-MM-dd HH:mm}");
        string pf = Path.Combine(folder, "ridepose.txt");
        if (File.Exists(pf))
        {
            var v = File.ReadAllText(pf).Trim().Split(' ');
            PlayerAvatar.RideHipX = float.Parse(v[0], System.Globalization.CultureInfo.InvariantCulture); PlayerAvatar.RideHipZ = float.Parse(v[1], System.Globalization.CultureInfo.InvariantCulture);
            PlayerAvatar.RideKnee = float.Parse(v[2], System.Globalization.CultureInfo.InvariantCulture); Horse.SeatBack = float.Parse(v[3], System.Globalization.CultureInfo.InvariantCulture);
            if (v.Length > 4) Horse.SeatUp = float.Parse(v[4], System.Globalization.CultureInfo.InvariantCulture);
            Log($"  pose override: hip {PlayerAvatar.RideHipX}/{PlayerAvatar.RideHipZ}, knee {PlayerAvatar.RideKnee}, seat back {Horse.SeatBack}, up {Horse.SeatUp}");
        }
        GrabRefs();
        InputReader.Bot = null;
        mission.StartMission(MissionDirector.MissionType.Expedition1);
        yield return null; Cutscene.SkipNow(); yield return null;
        Time.timeScale = 1f;
        var ex = FindAnyObjectByType<Expedition>();
        if (ex == null || ex.TestHorse == null) { Check(false, "expedition and horse"); yield break; }
        var horse = ex.TestHorse;
        yield return new WaitForSeconds(1f);
        Teleport(horse.transform.position - horse.transform.right * 1.6f + Vector3.up * 0.3f, Vector3.zero);
        yield return new WaitForSeconds(0.4f);
        Horse.TestMount = true; yield return null; yield return null;
        Check(Horse.Ridden && PlayerAvatar.Riding, "mounted");
        var pc = FindAnyObjectByType<PlayerCamera>();
        Horse.UseTestMove = true;
        string[] gaits = { "stand", "walk", "trot", "gallop", "sprint" }; float[] ys = { 0f, 1f, 0.35f, 1f, 1f }; bool[] sp = { false, false, false, false, true };
        for (int gi = 0; gi < gaits.Length; gi++)
        {
            Horse.TestMove = new Vector2(0f, ys[gi]); Horse.TestGallop = sp[gi]; Horse.TestWalk = gi == 1;
            float t1 = Time.time, top = 0f; while (Time.time - t1 < (gi == 4 ? 5f : 3.5f)) { top = Mathf.Max(top, horse.Speed); yield return null; }
            Log($"  {gaits[gi]}: gait {horse.Gait}, speed {horse.Speed:0.0} (top {top:0.0}) m/s, rider-seat gap {Vector3.Distance(player.transform.position, horse.transform.position):0.00}");
            if (gi > 0 && gi < 4) Check(horse.Gait == gaits[gi], $"{gaits[gi]} gives a {gaits[gi]} (got {horse.Gait} at {horse.Speed:0.0} m/s)");
            if (gi == 4) Check(top > 17f, $"Shift sprints flat out ({top:0.0} m/s)");
            if (pc != null) pc.enabled = true;
            yield return ShotAsIs($"ride_{gaits[gi]}_follow.png");
            Time.timeScale = 0f;
            Vector3 hs = horse.transform.position, hf = horse.transform.forward, hr = horse.transform.right;
            yield return Shot($"ride_{gaits[gi]}_side.png", hs + hr * 4.2f + hf * 0.3f + Vector3.up * 1.7f, hs + Vector3.up * 1.5f, true);
            if (gi == 0)
            {
                yield return Shot("ride_mane_r.png", hs + hr * 2.2f + hf * 0.9f + Vector3.up * 2.0f, hs + hf * 0.6f + Vector3.up * 1.55f, true);
                var mrs = new System.Collections.Generic.List<Renderer>(); foreach (var r in horse.GetComponentsInChildren<Renderer>()) if (r.name == "ManeCards") { r.enabled = false; mrs.Add(r); }
                string on = ""; foreach (var r in horse.GetComponentsInChildren<Renderer>()) if (r.enabled) on += r.name + ","; Log("  renderers on without cards: " + on);
                yield return Shot("ride_mane_nocards.png", hs + hr * 2.2f + hf * 0.9f + Vector3.up * 2.0f, hs + hf * 0.6f + Vector3.up * 1.55f, true);
                foreach (var r in mrs) r.enabled = true;
                yield return Shot("ride_mane_l.png", hs - hr * 2.2f + hf * 0.9f + Vector3.up * 2.0f, hs + hf * 0.6f + Vector3.up * 1.55f, true);
                yield return Shot("ride_tail.png", hs - hf * 2.6f + hr * 1.6f + Vector3.up * 1.6f, hs - hf * 1.0f + Vector3.up * 1.1f, true);
            }
            if (gi == 0 || gi == 3)
            {
                yield return Shot($"ride_{gaits[gi]}_front.png", hs + hf * 4f + hr * 1.8f + Vector3.up * 2.1f, hs + Vector3.up * 1.6f, true);
                yield return Shot($"ride_{gaits[gi]}_back.png", hs - hf * 4f - hr * 1.5f + Vector3.up * 2.3f, hs + Vector3.up * 1.6f, true);
            }
            Time.timeScale = 1f;
            if (pc != null) pc.enabled = true;
        }
        Horse.UseTestMove = false; Horse.TestWalk = false;
    }

    // ---------------------------------------------------------------- expedition (Act 2-1), the frontier and the horse
    IEnumerator ExpeditionTest()
    {
        Log($"Expedition {System.DateTime.Now:yyyy-MM-dd HH:mm}");
        GrabRefs();
        InputReader.Bot = null;
        mission.StartMission(MissionDirector.MissionType.Expedition1);
        yield return null; Cutscene.SkipNow(); yield return null;
        Time.timeScale = 1f;
        var ex = FindAnyObjectByType<Expedition>();
        Check(ex != null && Frontier.Built, "the frontier is built and the expedition is running");
        if (ex == null) yield break;
        yield return new WaitForSeconds(1.5f);
        float gh = Frontier.Height(player.transform.position);
        Log($"  start {player.transform.position - Frontier.Origin}, ground {gh:0.00}, grounded {player.Grounded}, step {ex.Step}");
        Check(player.Grounded && Mathf.Abs(player.transform.position.y - gh) < 1.5f, "you start on the ground outside the gate");
        var horse = ex.TestHorse;
        Check(horse != null, "your horse is there");
        if (horse == null) yield break;
        Vector3 side = horse.transform.right;
        yield return Shot("exp_horse_idle.png", horse.transform.position + side * 5.5f + horse.transform.forward * 1.5f + Vector3.up * 1.6f, horse.transform.position + Vector3.up * 1.1f);
        yield return Shot("exp_gate.png", Frontier.GateOutside + new Vector3(25f, 8f, 70f), Frontier.GateOutside + Vector3.up * 25f);
        var pc = FindAnyObjectByType<PlayerCamera>(); if (pc != null) pc.enabled = true;
        // Call: it comes to you.
        Teleport(horse.transform.position + new Vector3(-30f, 0.3f, 25f), Vector3.zero);
        yield return new WaitForSeconds(0.5f);
        Horse.TestCall = true;
        float t0 = Time.time, maxSpeed = 0f;
        while (Time.time - t0 < 14f && Vector3.Distance(horse.transform.position, player.transform.position) > 3.4f) { maxSpeed = Mathf.Max(maxSpeed, horse.Speed); yield return null; }
        float d = Vector3.Distance(horse.transform.position, player.transform.position);
        Log($"  called: came {d:0.0} m from you in {Time.time - t0:0.0} s, top speed {maxSpeed:0.0} m/s");
        Check(d < 4f, $"whistling brings the horse to you ({d:0.0} m)");
        yield return new WaitForSeconds(1f);
        // Mount.
        Horse.TestMount = true; yield return null; yield return null;
        Check(Horse.Ridden && PlayerAvatar.Riding, "V mounts the horse");
        yield return new WaitForSeconds(0.5f);
        Check(ex.Step >= 1, "mounting completes the first objective");
        // Walk, trot, gallop.
        Horse.UseTestMove = true;
        string[] gaits = { "walk", "trot", "gallop" }; float[] ys = { 0f, 0.3f, 1f }; bool[] sprint = { false, false, true };
        for (int gi = 0; gi < 3; gi++)
        {
            Horse.TestMove = gi == 0 ? new Vector2(0.3f, 0f) : new Vector2(0f, ys[gi]); Horse.TestGallop = sprint[gi];
            Vector3 hp0 = horse.transform.position; float t1 = Time.time; float sp = 0f;
            while (Time.time - t1 < (gi == 2 ? 6f : 4f)) { sp = Mathf.Max(sp, horse.Speed); yield return null; }
            float seat = Vector3.Distance(player.transform.position, horse.transform.position);
            Log($"  {gaits[gi]}: gait {horse.Gait}, top {sp:0.0} m/s, moved {Vector3.Distance(hp0, horse.transform.position):0} m, rider {seat:0.0} m from the horse, horse y-ground {horse.transform.position.y - Frontier.Height(horse.transform.position):0.00}");
            Check(horse.Gait == gaits[gi] || (gi == 2 && (horse.Gait == "canter" || horse.Gait == "sprint")), $"the horse {gaits[gi]}s (it says {horse.Gait})");
            Check(seat < 2.5f, "you stay in the saddle");
            Check(Mathf.Abs(horse.transform.position.y - Frontier.Height(horse.transform.position)) < 0.6f, "the horse keeps to the ground");
            Vector3 hs = horse.transform.position, hf = horse.transform.forward, hr = horse.transform.right;
            yield return ShotAsIs($"exp_ride_{gaits[gi]}_follow.png");
            yield return Shot($"exp_ride_{gaits[gi]}.png", hs + hr * 7f + hf * 2f + Vector3.up * 2f, hs + Vector3.up * 1.2f);
            if (pc != null) pc.enabled = true;
        }
        Check(horse.Speed > 12f, $"a flat-out gallop is fast ({horse.Speed:0.0} m/s)");
        // Ride at the Ringwall: it stops instead of going through.
        horse.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
        horse.transform.position = new Vector3(Frontier.Origin.x + 60f, Frontier.Height(Frontier.Origin + new Vector3(60f, 0f, 40f)), Frontier.Origin.z + 40f);
        Horse.TestMove = new Vector2(0f, 1f); Horse.TestGallop = true;
        float minZ = 999f; float t2 = Time.time;
        while (Time.time - t2 < 7f) { minZ = Mathf.Min(minZ, horse.transform.position.z - Frontier.Origin.z); yield return null; }
        Log($"  galloping at the wall: closest {minZ:0.0} m from its face, speed now {horse.Speed:0.0}");
        Check(minZ > 0.5f, "the horse never runs into the Ringwall");
        // Leap from the saddle.
        horse.transform.rotation = Quaternion.Euler(0f, 0f, 0f);
        Horse.TestMove = new Vector2(0f, 1f); Horse.TestGallop = true;
        yield return new WaitForSeconds(4f);
        Horse.TestLeap = true; yield return null; yield return null;
        Vector3 lv = body.linearVelocity;
        Log($"  leap: ridden {Horse.Ridden}, velocity {lv} ({lv.magnitude:0.0} m/s)");
        Check(!Horse.Ridden && lv.y > 3f && new Vector3(lv.x, 0f, lv.z).magnitude > 8f, "leaping from the saddle carries the gallop into the air");
        Horse.UseTestMove = false;
        yield return new WaitForSeconds(2f);
        // Objectives, by teleporting along them.
        ex.TestTeleportToTarget(1f); yield return new WaitForSeconds(1.5f);
        Check(ex.Step == 2, $"reaching Hollowmere starts the crate search (step {ex.Step})");
        yield return Shot("exp_hollowmere.png", Frontier.Village + new Vector3(-70f, 14f, -80f), Frontier.Village + Vector3.up * 3f);
        yield return Shot("exp_hollowmere_close.png", Frontier.Village + new Vector3(-12f, 4f, -18f), Frontier.Village + new Vector3(-40f, 3f, -40f));
        yield return Shot("exp_hollowmere_close2.png", Frontier.Village + new Vector3(15f, 3.5f, 10f), Frontier.Village + new Vector3(45f, 3f, 30f));
        for (int k = 0; k < 3; k++) { ex.TestTeleportToTarget(0.2f); yield return new WaitForSeconds(1f); }
        Check(ex.CratesFound == 3 && ex.Step == 3, $"all three crates found ({ex.CratesFound}), on to the outpost");
        yield return Shot("exp_outpost.png", Frontier.Outpost + new Vector3(-60f, 20f, -70f), Frontier.Outpost + Vector3.up * 10f);
        ex.TestTeleportToTarget(0.5f); yield return new WaitForSeconds(1.5f);
        Check(ex.Step == 4, $"standing by the brazier lights the signal fire (step {ex.Step})");
        yield return Shot("exp_signal.png", Frontier.SignalFire + new Vector3(-30f, 8f, -40f), Frontier.SignalFire);
        yield return Shot("exp_greenwake.png", Frontier.Origin + new Vector3(40f, 6f, Frontier.ForestStart - 60f), Frontier.Origin + new Vector3(0f, 40f, Frontier.ForestStart + 120f));
        yield return Shot("exp_greenwake_in.png", Frontier.Haven - Vector3.up * 56f + new Vector3(-50f, 0f, -40f), Frontier.Haven - Vector3.up * 20f);
        // The forest floor at eye height: ferns, bushes, flowers, litter, saplings.
        for (int k = 0; k < 3; k++)
        {
            Vector3 eye = Frontier.Origin + new Vector3(-120f + k * 110f, 0f, Frontier.ForestStart + 140f + k * 70f);
            eye.y = Frontier.Height(eye) + 1.8f;
            Vector3 look = eye + Quaternion.Euler(0f, 20f + k * 50f, 0f) * Vector3.forward * 30f; look.y = eye.y - 1.2f;
            Teleport(eye + Vector3.back * 3f, Vector3.zero); for (int f = 0; f < 40; f++) yield return null;   // let the ground detail scatter round the new spot
            yield return Shot($"forest_floor{k}.png", eye, look, true);
        }
        if (pc != null) pc.enabled = true;
        ex.TestTeleportToTarget(1f);
        float t3 = Time.time; while (Time.time - t3 < 4f && ex.Step == 4) yield return null;
        Check(ex.Step == 5, $"landing on the canopy camp completes the scouting (step {ex.Step})");
        yield return Shot("exp_haven.png", Frontier.Haven + new Vector3(-22f, 9f, -18f), Frontier.Haven + Vector3.up * 1f);
        // Titans walk the frontier ground.
        int titans = 0, onGround = 0;
        foreach (var tb in FindObjectsByType<TitanBody>(FindObjectsSortMode.None))
        {
            if (tb.IsDead) continue; titans++;
            float off = tb.transform.position.y - Frontier.Height(tb.transform.position);
            if (Mathf.Abs(off) < 1.5f) onGround++; else Log($"  titan {tb.name} is {off:0.0} m off the ground at {tb.transform.position - Frontier.Origin}");
        }
        Log($"  titans out: {titans}, on the ground {onGround}");
        Check(titans >= 3 && onGround == titans, "titans roam the frontier, feet on the ground");
        if (pc != null) pc.enabled = true;
        ex.TestTeleportToTarget(0.5f); yield return new WaitForSecondsRealtime(2f);
        Check(mission.Won, "returning to the gate completes the expedition");
        yield return new WaitForSecondsRealtime(1f);
        Cutscene.SkipNow();
    }

    IEnumerator TouchTest()
    {
        Log($"Touch controls {System.DateTime.Now:yyyy-MM-dd HH:mm}");
        GrabRefs();
        InputReader.Bot = null;
        mission.StartMission(MissionDirector.MissionType.Training);
        yield return null; Cutscene.SkipNow(); yield return null;
        Time.timeScale = 1f;
        foreach (var t in FindObjectsByType<TitanBody>(FindObjectsSortMode.None)) t.gameObject.SetActive(false);
        var tc = FindAnyObjectByType<TouchControls>();
        Check(tc != null, "the touch controls are in the game");
        if (tc == null) yield break;
        TouchControls.ForceOn = true;
        var fs = new List<TouchControls.Finger>(); TouchControls.TestFingers = fs;
        float W = Screen.width, H = Screen.height;
        var input = FindAnyObjectByType<InputReader>();
        System.Func<int, UnityEngine.InputSystem.TouchPhase, Vector2, Vector2, TouchControls.Finger> F = (id, ph, p, d) => new TouchControls.Finger { id = id, phase = ph, pos = p, delta = d };
        var Began = UnityEngine.InputSystem.TouchPhase.Began; var Moved = UnityEngine.InputSystem.TouchPhase.Moved; var Ended = UnityEngine.InputSystem.TouchPhase.Ended;
        Teleport(new Vector3(0f, 0.2f, 40f), Vector3.zero);
        yield return new WaitForSeconds(0.5f);
        Check(TouchInput.Active, "on a phone the touch controls show");
        // 1) Left thumb: push the stick right and forward; you run.
        Vector2 o = new Vector2(W * 0.15f, H * 0.3f);
        fs.Clear(); fs.Add(F(1, Began, o, Vector2.zero)); yield return null;
        float maxMove = 0f; Vector3 p0 = player.transform.position;
        for (int i = 0; i < 60; i++) { fs.Clear(); fs.Add(F(1, Moved, o + new Vector2(H * 0.09f, H * 0.09f), Vector2.zero)); yield return null; maxMove = Mathf.Max(maxMove, input.Move.magnitude); }
        float ran = Vector3.Distance(FlatV(player.transform.position), FlatV(p0));
        Log($"  stick: input {maxMove:0.00}, ran {ran:0.0} m");
        Check(maxMove > 0.8f && ran > 2f, $"the left thumb stick moves you ({ran:0.0} m)");
        // Screenshot with the stick held and the buttons showing.
        yield return new WaitForEndOfFrame();
        var shot = ScreenCapture.CaptureScreenshotAsTexture();
        File.WriteAllBytes(Path.Combine(folder, "touch_controls.png"), shot.EncodeToPNG()); Destroy(shot);
        Log("  screenshot touch_controls.png");
        fs.Clear(); fs.Add(F(1, Ended, o, Vector2.zero)); yield return null; fs.Clear(); yield return null;
        Check(input.Move.magnitude < 0.01f, "letting go of the stick stops you");
        // 2) Right thumb drag: the camera turns.
        float yaw0 = Camera.main.transform.eulerAngles.y;
        Vector2 lp = new Vector2(W * 0.6f, H * 0.6f);
        fs.Clear(); fs.Add(F(2, Began, lp, Vector2.zero)); yield return null;
        for (int i = 0; i < 20; i++) { fs.Clear(); fs.Add(F(2, Moved, lp, new Vector2(H * 0.01f, 0f))); yield return null; }
        fs.Clear(); fs.Add(F(2, Ended, lp, Vector2.zero)); yield return null;
        float turned = Mathf.Abs(Mathf.DeltaAngle(yaw0, Camera.main.transform.eulerAngles.y));
        Check(turned > 10f, $"dragging on the right turns the camera ({turned:0} degrees)");
        // 3) Buttons: gas (hold), both hooks (hold), slash (tap), while the stick is held (two thumbs).
        System.Func<TouchControls.Ctrl, Vector2> At = c => tc.ButtonCentre(c);
        fs.Clear(); fs.Add(F(3, Began, At(TouchControls.Ctrl.Gas), Vector2.zero)); yield return null;
        bool gasHeld = input.JumpHeld;
        fs.Clear(); fs.Add(F(3, Moved, At(TouchControls.Ctrl.Gas), Vector2.zero)); fs.Add(F(4, Began, At(TouchControls.Ctrl.HookR), Vector2.zero)); yield return null;
        bool both = input.JumpHeld && input.HookRightHeld;
        fs.Clear(); fs.Add(F(3, Ended, At(TouchControls.Ctrl.Gas), Vector2.zero)); fs.Add(F(4, Ended, At(TouchControls.Ctrl.HookR), Vector2.zero)); yield return null;
        bool released = !input.JumpHeld && !input.HookRightHeld;
        fs.Clear(); fs.Add(F(5, Began, At(TouchControls.Ctrl.HookL), Vector2.zero)); yield return null;
        bool hookL = input.HookLeftHeld;
        fs.Clear(); fs.Add(F(5, Ended, At(TouchControls.Ctrl.HookL), Vector2.zero)); yield return null;
        fs.Clear(); fs.Add(F(6, Began, At(TouchControls.Ctrl.Slash), Vector2.zero)); yield return null;
        bool slashed = input.SlashPressed; fs.Clear(); fs.Add(F(6, Moved, At(TouchControls.Ctrl.Slash), Vector2.zero)); yield return null; bool slashOnce = !input.SlashPressed;
        fs.Clear(); fs.Add(F(6, Ended, At(TouchControls.Ctrl.Slash), Vector2.zero)); yield return null;
        Check(gasHeld, "holding GAS boosts (like Space)");
        Check(both, "two buttons at once work (gas and a hook together)");
        Check(hookL && released, "L and R fire the hooks while held, and let go when you lift your thumb");
        Check(slashed && slashOnce, "SLASH slashes once per tap");
        // 4) Pause, then resume.
        fs.Clear(); fs.Add(F(7, Began, At(TouchControls.Ctrl.Pause), Vector2.zero)); yield return null; yield return null;
        bool paused = TouchControls.Paused && Time.timeScale == 0f;
        fs.Clear(); fs.Add(F(7, Ended, At(TouchControls.Ctrl.Pause), Vector2.zero)); yield return null;
        Check(paused, "the pause button pauses the game");
        TouchControls.Resume();
        TouchControls.TestFingers = null; TouchControls.ForceOn = false;
    }

    float KillCamElapsed() => KillCam.Instance != null ? KillCam.Instance.Elapsed : 0f;

    IEnumerator TrialsTest()
    {
        Log("--- Gear Trials");
        UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex);
        yield return null; yield return null; yield return null;
        FindRefs();
        float bestBefore = -1f;
        foreach (var r in SaveSystem.Data.missions) if (r.mission == GearTrials.MissionName) bestBefore = r.bestTime;
        mission.StartMission(MissionDirector.MissionType.GearTrials);
        yield return null; yield return null;
        var gt = FindAnyObjectByType<GearTrials>();
        Check(gt != null, "trials script running");
        if (gt == null) yield break;
        Check(gt.Gates.Count == 16, $"{gt.Gates.Count} gates hung round the city");
        int clipped = 0;
        foreach (var g in gt.Gates) if (Physics.CheckSphere(g, GearTrials.GateRadius, ~(1 << 2), QueryTriggerInteraction.Ignore)) { clipped++; Log($"    gate at {g} clips something"); }
        Check(clipped == 0, "every gate hangs in open air");
        int blockedLegs = 0;
        for (int i = 1; i < gt.Gates.Count; i++)
        {
            Vector3 a0 = gt.Gates[i - 1], b0 = gt.Gates[i];
            if (Physics.SphereCast(a0, 1f, (b0 - a0).normalized, out RaycastHit hh, (b0 - a0).magnitude, ~(1 << 2), QueryTriggerInteraction.Ignore))
            { blockedLegs++; Log($"    gate {i} -> {i + 1}: straight line blocked by {Describe(hh.collider)} (you fly round it)"); }
        }
        { var sb = new System.Text.StringBuilder("  gate heights:"); foreach (var g in gt.Gates) sb.Append($" {g.y:0}"); Log(sb.ToString()); }
        Log($"  course {gt.CourseLength:0} m, par {gt.Par:0.0} s, {blockedLegs} of {gt.Gates.Count - 1} legs need flying round something");
        Check(blockedLegs <= 2, $"the gates mostly see one another ({blockedLegs} legs blocked)");
        Check(player != null && player.Grounded == false || Vector3.Distance(player.transform.position, gt.Gates[0]) < 60f, "you start near the first gate");
        Check(!gt.Running, "the clock waits for the first gate");
        yield return Shot("trials_course.png", gt.Gates[1] - gt.GateFacing[1] * 22f + Vector3.up * 6f, gt.Gates[1]);

        // Fly through gate 1 for real: the clock starts.
        body.isKinematic = true;
        Vector3 f0 = gt.GateFacing[0];
        body.position = gt.Gates[0] - f0 * 3f - Vector3.up; player.transform.position = body.position;
        yield return null; yield return null;
        body.position = gt.Gates[0] + f0 * 3f - Vector3.up; player.transform.position = body.position;
        yield return null; yield return null;
        Check(gt.Running && gt.Next == 1, $"flying through gate 1 starts the clock (next gate {gt.Next + 1})");
        // Missing a gate (going round it) doesn't count.
        Vector3 f1 = gt.GateFacing[1];
        body.position = gt.Gates[1] - f1 * 3f + Vector3.up * 9f; player.transform.position = body.position;
        yield return null; yield return null;
        body.position = gt.Gates[1] + f1 * 3f + Vector3.up * 9f; player.transform.position = body.position;
        yield return null; yield return null;
        Check(gt.Next == 1, "flying past a gate (over it) doesn't count");
        // Restart.
        gt.Restart();
        yield return null;
        Check(gt.Next == 0 && !gt.Running && gt.Clock == 0f, "T restarts the run");
        body.isKinematic = false;
        // Run the course: 3 gates mid-flip for style.
        for (int i = 0; i < gt.Gates.Count; i++) { if (i > 0) gt.TestAddTime(gt.Par / (gt.Gates.Count - 1) * 0.95f); gt.TestPassNext(i == 3 || i == 6 || i == 9); yield return null; }
        yield return null;
        Log($"  trial: {gt.Clock:0.00} s flown, {gt.StyleGates} style gates, final {gt.FinalTime:0.00} s, medal {gt.Medal}");
        Check(gt.Finished && mission.Won, "flying the last gate finishes the trial");
        Check(gt.StyleGates == 3 && Mathf.Abs(gt.FinalTime - (gt.Clock - 3 * GearTrials.StyleBonus)) < 0.01f, "tricks through gates take time off");
        Check(gt.Medal == "GOLD", $"inside par earns gold ({gt.Medal})");
        float bestNow = -1f;
        foreach (var r in SaveSystem.Data.missions) if (r.mission == GearTrials.MissionName) bestNow = r.bestTime;
        Check(bestNow > 0f && (bestBefore < 0f || bestNow <= bestBefore) && (bestBefore > 0f && bestBefore < gt.FinalTime || Mathf.Abs(bestNow - gt.FinalTime) < 0.01f), $"best time saved ({bestNow:0.00} s)");
        yield return new WaitForSeconds(0.5f);
        yield return Shot("trials_result.png", player.transform.position + Vector3.up * 3f + Vector3.back * 5f, player.transform.position);

        // Is it flyable? Every gate needs walls to hook above it (that's how you climb and swing through),
        // with the gear's reach. (A swinging bot threading gates is bot skill, not a game check.)
        int noHook = 0;
        for (int n = 0; n < gt.Gates.Count; n++)
        {
            Vector3 gate = gt.Gates[n], face = gt.GateFacing[n];
            int points = 0;
            for (int k = -5; k <= 5; k++)
                for (int e = 0; e < 4; e++)
                {
                    Vector3 dir = Quaternion.AngleAxis(k * 20f, Vector3.up) * Quaternion.AngleAxis(-(10f + e * 12f), Vector3.Cross(Vector3.up, face)) * face;
                    if (Physics.Raycast(gate, dir, out RaycastHit hh, 60f, ~(1 << 2), QueryTriggerInteraction.Ignore) && hh.collider.attachedRigidbody == null && hh.point.y > gate.y + 2f) points++;
                }
            if (points == 0) { noHook++; Log($"    gate {n + 1} at {gate}: nothing to hook above it"); }
        }
        Check(noHook == 0, $"every gate has walls above it to hook and swing from ({gt.Gates.Count - noHook}/{gt.Gates.Count})");
        InputReader.Bot = null;
    }

    /// <summary>Put the (kinematic) player somewhere and let physics catch up before checking anything.</summary>
    IEnumerator Place(Vector3 p)
    {
        body.position = p; player.transform.position = p; Physics.SyncTransforms();
        yield return new WaitForFixedUpdate(); yield return new WaitForFixedUpdate(); yield return null;
    }

    IEnumerator SovereignTest()
    {
        Log("--- Primal Titan: The Sovereign");
        UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex);
        yield return null; yield return null; yield return null;
        FindRefs();
        mission.StartMission(MissionDirector.MissionType.BossSovereign);
        yield return null;
        Check(Cutscene.Playing, "boss intro cutscene plays");
        Cutscene.SkipNow();
        yield return null;
        var sv = FindAnyObjectByType<SovereignBoss>();
        Check(sv != null && sv.Body != null && sv.Sac != null, "The Sovereign spawned, throat-sac and all");
        if (sv == null || sv.Body == null || sv.Sac == null) yield break;
        var boss = sv.Body;
        var blades = FindAnyObjectByType<Blades>();
        var hp = player.GetComponent<PlayerHealth>();
        body.isKinematic = true;
        Check(boss.height >= 23f, $"it towers over the others ({boss.height:0} m)");
        Check(sv.CurrentPhase == SovereignBoss.Phase.Command && boss.NapeHardened && !sv.SacExposed, "it starts in command, nape and sac folded away");
        var lockables = new List<TitanPart>(); boss.GetLockTargets(lockables);
        Check(lockables.Contains(sv.Sac) && sv.Sac.maxLockRange > 0f && sv.Sac.maxLockRange <= 40f * TitanBody.SizeScale, $"the lock-on can target its throat-sac, but only from close in ({sv.Sac.maxLockRange:0} m)");
        yield return Place(boss.transform.position + boss.transform.forward * 45f * TitanBody.SizeScale + Vector3.up * 22f * TitanBody.SizeScale);
        yield return Shot("sovereign.png", boss.transform.position + boss.transform.forward * 34f * TitanBody.SizeScale + Vector3.up * 18f * TitanBody.SizeScale + boss.transform.right * 14f * TitanBody.SizeScale, boss.transform.position + Vector3.up * boss.height * 0.6f);
        blades.ResetBlades();
        blades.ForcePartCut(sv.Sac, boss.transform.right, 40f);
        yield return null;
        Check(sv.SacCuts == 0, "while the sac's folded away it can't be cut");
        blades.ResetBlades();
        blades.ForceNapeCut(Part(boss, TitanPart.PartType.Nape), boss.transform.forward, 50f);
        yield return null;
        Check(sv.NapeCuts == 0, "its nape is hidden in hardened folds");

        // Close in front of it: it swats you aside.
        hp.ResetForTest();
        float before = hp.Health;
        yield return Place(boss.transform.position + boss.transform.forward * boss.height * 0.55f + Vector3.up * 6f);
        float waited = 0f;
        while (sv.SwatHits == 0 && waited < 4f) { yield return null; waited += Time.deltaTime; }
        Check(sv.SwatHits > 0 && hp.Health < before, $"close in front of it, it swats you aside ({before:0} -> {hp.Health:0})");
        hp.ResetForTest();
        yield return Place(boss.transform.position + boss.transform.forward * 45f * TitanBody.SizeScale + Vector3.up * 22f * TitanBody.SizeScale);

        // The tone: the sac swells, then booms; titans pour in and come for you as one.
        waited = 0f;
        while (sv.CurrentPhase != SovereignBoss.Phase.Command && waited < 3f) { yield return null; waited += Time.deltaTime; }
        yield return Place(boss.transform.position + boss.transform.forward * 15f + Vector3.up * boss.height * 0.8f);   // too close when it booms
        hp.ResetForTest();
        sv.TestToneNow();
        yield return null;
        blades.ResetBlades();
        blades.ForcePartCut(sv.Sac, boss.transform.right, 40f);
        yield return null;
        Check(sv.CurrentPhase == SovereignBoss.Phase.Tone && sv.SacCuts == 0, "while the tone is still building, the sac can't be cut: the tone always sounds");
        waited = 0f;
        while (sv.CurrentPhase != SovereignBoss.Phase.Ringing && waited < 4f) { yield return null; waited += Time.deltaTime; }
        yield return new WaitForSeconds(0.5f);
        int commanded = 0, chasing = 0;
        foreach (var t in sv.Swarm) { var ai = t.GetComponent<TitanAI>(); if (ai != null && ai.commanded) commanded++; if (ai != null && ai.IsAware) chasing++; }
        Check(sv.Tones == 1 && sv.Swarm.Count >= 2, $"the tone calls titans into the district ({sv.Swarm.Count} in the swarm)");
        Check(sv.SacExposed, "after the tone booms the sac hangs swollen, ready to be cut");
        Check(sv.ToneHits == 1, "too close when it booms, the tone's blast throws you back");
        hp.ResetForTest();
        Check(commanded == sv.Swarm.Count && chasing == sv.Swarm.Count, $"every titan in the swarm is turned on you ({commanded} commanded, {chasing} hunting)");
        // Cut the swollen sac: the hold breaks.
        blades.ResetBlades();
        blades.ForcePartCut(sv.Sac, boss.transform.right, 40f);
        yield return null;
        int confused = 0; foreach (var t in sv.Swarm) { var ai = t.GetComponent<TitanAI>(); if (ai != null && ai.confused && !ai.commanded) confused++; }
        Check(sv.SacCuts == 1 && sv.HoldBroken && confused == sv.Swarm.Count, $"cutting the swollen sac breaks its hold: the swarm is lost ({confused}/{sv.Swarm.Count})");
        Check(sv.CurrentPhase == SovereignBoss.Phase.Shaken && boss.NapeHardened, "with its hold broken it reels, but its nape stays folded while its swarm stands");
        yield return new WaitForSeconds(1f);
        chasing = 0; foreach (var t in sv.Swarm) { var ai = t.GetComponent<TitanAI>(); if (ai != null && ai.IsAware) chasing++; }
        Check(chasing == 0, $"the lost titans stop hunting you ({chasing} still hunting)");
        blades.ResetBlades();
        blades.ForceNapeCut(Part(boss, TitanPart.PartType.Nape), boss.transform.forward, 50f);
        yield return null;
        Check(sv.NapeCuts == 0, "while it's shaken but its swarm still stands, the nape can't be cut");
        // Too slow clearing them: it recovers and calls them back.
        sv.TestShakenTimeout();
        yield return null;
        Check(sv.CurrentPhase == SovereignBoss.Phase.Tone, "too slow clearing the lost swarm: it recovers and starts another tone");
        waited = 0f;
        while (sv.CurrentPhase != SovereignBoss.Phase.Ringing && waited < 4f) { yield return null; waited += Time.deltaTime; }
        hp.ResetForTest();
        int beforeSwarm = sv.Swarm.Count;
        Check(sv.Tones == 2 && sv.SacExposed, $"the second tone sounds and the sac hangs swollen again ({beforeSwarm} in the swarm)");
        blades.ResetBlades();
        blades.ForcePartCut(sv.Sac, boss.transform.right, 40f);
        yield return null;
        Check(sv.SacCuts == 2 && sv.CurrentPhase == SovereignBoss.Phase.Shaken, "cut again: shaken again");
        // Cut down the lost swarm: when the last falls it kneels.
        var lost = new List<TitanBody>(sv.Swarm);
        for (int i = 0; i < lost.Count; i++)
        {
            Check(sv.CurrentPhase == SovereignBoss.Phase.Shaken, $"still shaken with {lost.Count - i} of its swarm standing");
            if (lost[i] != null && !lost[i].IsDead) lost[i].Kill(Vector3.down);
            yield return null; yield return null;
        }
        Check(sv.Swarm.Count == 0 && sv.CurrentPhase == SovereignBoss.Phase.Kneel && !boss.NapeHardened, "its last servant falls: it kneels, nape open");

        for (int round = 1; round <= sv.napeCutsNeeded; round++)
        {
            if (round > 1) { sv.TestKneelNow(); yield return null; }
            blades.ResetBlades();
            blades.ForceNapeCut(Part(boss, TitanPart.PartType.Nape), boss.transform.forward, 50f);
            yield return null;
            Check(sv.NapeCuts == round, $"round {round}: a cut while it kneels lands ({sv.NapeCuts}/{sv.napeCutsNeeded})");
        }
        Check(boss.IsDead, "three cuts bring down The Sovereign");
        yield return new WaitForSeconds(0.3f);
        int alive = 0; foreach (var t in FindObjectsByType<TitanBody>(FindObjectsSortMode.None)) if (!t.IsDead) alive++;
        Check(alive == 0, $"with it dies its hold: every titan it called collapses ({alive} left standing)");
        waited = 0f;
        while (!Cutscene.Playing && waited < 16f) { yield return null; waited += Time.unscaledDeltaTime; }
        Check(Cutscene.Playing, "victory cutscene plays");
        Cutscene.SkipNow();
        yield return null;
        Check(mission.Won, "boss mission marked won");
        body.isKinematic = false;
    }

    IEnumerator MimicTest()
    {
        Log("--- Primal Titan: The Mimic");
        UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex);
        yield return null; yield return null; yield return null;
        FindRefs();
        mission.StartMission(MissionDirector.MissionType.BossMimic);
        yield return null;
        Check(Cutscene.Playing, "boss intro cutscene plays");
        Cutscene.SkipNow();
        yield return null;
        var mm = FindAnyObjectByType<MimicBoss>();
        Check(mm != null && mm.Body != null, "The Mimic spawned");
        if (mm == null || mm.Body == null) yield break;
        var boss = mm.Body;
        var blades = FindAnyObjectByType<Blades>();
        var hp = player.GetComponent<PlayerHealth>();
        body.isKinematic = true;
        Check(mm.CurrentPhase == MimicBoss.Phase.Copying && mm.CurrentCopy == MimicBoss.Copy.Tide && mm.CopyTimeLeft > 15f, $"it opens holding a copy of the Tide's power ({mm.CopyTimeLeft:0} s left)");
        bool mirror = false; foreach (var t in boss.GetComponentsInChildren<Transform>(true)) if (t.name == "MirrorFace") mirror = true;
        Check(mirror, "it has no face, only a mirror");
        yield return Place(boss.transform.position + boss.transform.forward * 26f * TitanBody.SizeScale + Vector3.up * 14f * TitanBody.SizeScale);
        yield return Shot("mimic.png", boss.transform.position + boss.transform.forward * 20f * TitanBody.SizeScale + Vector3.up * 11f * TitanBody.SizeScale + boss.transform.right * 8f * TitanBody.SizeScale, boss.transform.position + Vector3.up * boss.height * 0.6f);
        blades.ResetBlades();
        blades.ForceNapeCut(Part(boss, TitanPart.PartType.Nape), boss.transform.forward, 50f);
        yield return null;
        Check(mm.NapeCuts == 0, "while it holds a copy its nape can't be cut");

        // Each copied power, at half strength, through the same tell as the original.
        foreach (var copy in new[] { MimicBoss.Copy.Tide, MimicBoss.Copy.Lantern, MimicBoss.Copy.Glass, MimicBoss.Copy.Hollow })
        {
            hp.ResetForTest();
            InputReader.StunnedUntil = 0f;
            Vector3 spot = copy == MimicBoss.Copy.Lantern ? boss.transform.position + boss.transform.forward * 25f * TitanBody.SizeScale + Vector3.up * 22f * TitanBody.SizeScale
                         : boss.transform.position + boss.transform.forward * 16f * TitanBody.SizeScale;
            if (copy != MimicBoss.Copy.Lantern) spot.y = boss.transform.position.y + 1f;
            yield return Place(spot);
            if (copy == MimicBoss.Copy.Lantern && !mm.PlayerExposed())
            {
                // A roof's in the way: find a spot in plain sight of its chest, as a player would have to be.
                bool found = false;
                foreach (float up in new[] { 26f, 32f, 16f, 40f })
                    foreach (float side in new[] { 0f, 10f, -10f, 20f, -20f })
                    {
                        if (found) break;
                        spot = boss.transform.position + boss.transform.forward * 25f * TitanBody.SizeScale + boss.transform.right * side + Vector3.up * up;
                        yield return Place(spot);
                        found = mm.PlayerExposed();
                    }
                Check(found, $"a spot in plain sight of its chest exists ({spot - boss.transform.position:F0})");
            }
            int hitsBefore = mm.PlayerHits;
            float hpBefore = hp.Health;
            mm.TestCopyNow(copy);
            float waited = 0f;
            while (mm.PlayerHits == hitsBefore && waited < 5f) { yield return null; waited += Time.deltaTime; }
            Check(mm.PlayerHits > hitsBefore && hp.Health < hpBefore && hpBefore - hp.Health < 30f, $"its copy of the {copy} hits for about half ({hpBefore - hp.Health:0} damage, {waited:0.0} s)");
            if (copy == MimicBoss.Copy.Lantern) Check(InputReader.Stunned, "the copied flare still blinds you");
            InputReader.StunnedUntil = 0f;
            waited = 0f;
            while (mm.CurrentMove != MimicBoss.Move.Idle && waited < 4f) { yield return null; waited += Time.deltaTime; }
        }
        // Up high, the copied slam rolls past underneath.
        hp.ResetForTest();
        Vector3 high = boss.transform.position + boss.transform.forward * 16f * TitanBody.SizeScale; high.y = boss.transform.position.y + mm.SafeHeight + 3f;
        yield return Place(high);
        int hb = mm.PlayerHits;
        mm.TestCopyNow(MimicBoss.Copy.Tide);
        yield return new WaitForSeconds(3.2f);
        Check(mm.PlayerHits == hb, "up high, its copied slam can't reach you");
        hp.ResetForTest();

        for (int round = 1; round <= mm.napeCutsNeeded; round++)
        {
            float waited = 0f;
            while (mm.CurrentMove != MimicBoss.Move.Idle && waited < 4f) { yield return null; waited += Time.deltaTime; }
            mm.TestFadeCopyNow();
            yield return null;
            Check(mm.CurrentPhase == MimicBoss.Phase.Changeover && !boss.NapeHardened && Mathf.Abs(boss.transform.localScale.x - boss.transform.localScale.z) > 0.01f, $"round {round}: the copy fades and it changes over, shape shifting, nape open");
            blades.ResetBlades();
            blades.ForceNapeCut(Part(boss, TitanPart.PartType.Nape), boss.transform.forward, 50f);
            yield return null;
            Check(mm.NapeCuts == round, $"round {round}: a cut while it changes over lands ({mm.NapeCuts}/{mm.napeCutsNeeded})");
            if (round < mm.napeCutsNeeded) Check(mm.CurrentPhase == MimicBoss.Phase.Copying, $"round {round}: it grabs another power at once");
        }
        Check(boss.IsDead, "three cuts break The Mimic");
        float w2 = 0f;
        while (!Cutscene.Playing && w2 < 8f) { yield return null; w2 += Time.unscaledDeltaTime; }
        Check(Cutscene.Playing, "victory cutscene plays");
        Cutscene.SkipNow();
        yield return null;
        Check(mission.Won, "boss mission marked won");
        InputReader.StunnedUntil = 0f;
        body.isKinematic = false;
    }

    IEnumerator BurrowerTest()
    {
        Log("--- Primal Titan: The Burrower");
        UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex);
        yield return null; yield return null; yield return null;
        FindRefs();
        mission.StartMission(MissionDirector.MissionType.BossBurrower);
        yield return null;
        Check(Cutscene.Playing, "boss intro cutscene plays");
        Cutscene.SkipNow();
        yield return null;
        var bw = FindAnyObjectByType<BurrowerBoss>();
        Check(bw != null && bw.Body != null, "The Burrower spawned");
        if (bw == null || bw.Body == null) yield break;
        var boss = bw.Body;
        var blades = FindAnyObjectByType<Blades>();
        var hp = player.GetComponent<PlayerHealth>();
        body.isKinematic = true;
        yield return Place(boss.transform.position + boss.transform.forward * 28f * TitanBody.SizeScale + Vector3.up * 16f * TitanBody.SizeScale);
        yield return new WaitForSeconds(0.6f);
        Check(bw.CurrentPhase == BurrowerBoss.Phase.Crawl && boss.NapeHardened, "it starts crawling, nape out of reach");
        yield return Shot("burrower.png", boss.transform.position + boss.transform.forward * 20f * TitanBody.SizeScale + Vector3.up * 9f * TitanBody.SizeScale + boss.transform.right * 9f * TitanBody.SizeScale, boss.transform.position + Vector3.up * boss.height * 0.3f);
        blades.ResetBlades();
        blades.ForceNapeCut(Part(boss, TitanPart.PartType.Nape), boss.transform.forward, 50f);
        yield return null;
        Check(bw.NapeCuts == 0, "on the move, its nape can't be cut");

        // Low and close in front of it: a long arm rakes you.
        hp.ResetForTest();
        float before = hp.Health;
        yield return Place(boss.transform.position + boss.transform.forward * boss.height * 0.6f + Vector3.up * 1f);
        float waited = 0f;
        while (bw.Swipes == 0 && waited < 4f) { yield return null; waited += Time.deltaTime; }
        yield return new WaitForSeconds(0.2f);
        Check(bw.Swipes > 0 && hp.Health < before, $"low and close in front of it, it rakes you ({before:0} -> {hp.Health:0})");
        hp.ResetForTest();

        // It digs in and vanishes, then cracks the street open under you.
        Vector3 street = boss.transform.position + boss.transform.forward * 30f * TitanBody.SizeScale + boss.transform.right * 10f * TitanBody.SizeScale; street.y = 1f;
        yield return Place(street);
        bw.TestDigNow();
        waited = 0f;
        while (bw.CurrentPhase != BurrowerBoss.Phase.Tunnel && waited < 2f) { yield return null; waited += Time.deltaTime; }
        Check(bw.CurrentPhase == BurrowerBoss.Phase.Tunnel && !PartAny(boss, TitanPart.PartType.Nape).GetComponent<Collider>().enabled, "it digs into the street and vanishes underground");
        waited = 0f;
        while (bw.CurrentPhase != BurrowerBoss.Phase.Tell && waited < 6f) { yield return null; waited += Time.deltaTime; }
        float off = Vector2.Distance(new Vector2(bw.EruptPoint.x, bw.EruptPoint.z), new Vector2(street.x, street.z));
        Check(bw.CurrentPhase == BurrowerBoss.Phase.Tell && off < 3f, $"cracks spread in the street right under you ({off:0.0} m off, {waited:0.0} s of tunnelling)");
        before = hp.Health; int hitsBefore = bw.EruptHits;
        waited = 0f;
        while (bw.CurrentPhase != BurrowerBoss.Phase.Lodged && waited < 4f) { yield return null; waited += Time.deltaTime; }
        Check(bw.EruptHits == hitsBefore + 1 && hp.Health < before, $"stay on the street and it erupts under you ({before:0} -> {hp.Health:0})");
        Check(bw.CurrentPhase == BurrowerBoss.Phase.Lodged && !boss.NapeHardened, "after erupting it's stuck half out of the street, nape open");
        hp.ResetForTest();

        // Round 1: cut it while it's lodged.
        blades.ResetBlades();
        blades.ForceNapeCut(Part(boss, TitanPart.PartType.Nape), boss.transform.forward, 50f);
        yield return null;
        Check(bw.NapeCuts == 1, "round 1: a cut while it's lodged lands (1/3)");

        // Now hook high: it comes up twice, and both miss you.
        street = boss.transform.position + boss.transform.right * 30f * TitanBody.SizeScale; street.y = 0f;
        Vector3 high = street + Vector3.up * (bw.SafeHeight + 4f);
        yield return Place(high);
        int eruptionsBefore = bw.Eruptions; hitsBefore = bw.EruptHits;
        waited = 0f;
        while (bw.CurrentPhase != BurrowerBoss.Phase.Lodged && waited < 16f) { yield return null; waited += Time.deltaTime; }
        Check(bw.Eruptions == eruptionsBefore + 2, $"after its first wound it erupts twice in a row ({bw.Eruptions - eruptionsBefore})");
        Check(bw.EruptHits == hitsBefore, "up high above the cracks, the eruptions can't reach you");

        blades.ResetBlades();
        blades.ForceNapeCut(Part(boss, TitanPart.PartType.Nape), boss.transform.forward, 50f);
        yield return null;
        Check(bw.NapeCuts == 2, "round 2: a cut while it's lodged lands (2/3)");
        bw.TestLodgeNow();
        yield return null;
        blades.ResetBlades();
        blades.ForceNapeCut(Part(boss, TitanPart.PartType.Nape), boss.transform.forward, 50f);
        yield return null;
        Check(bw.NapeCuts == 3 && boss.IsDead, "round 3: three cuts dig out The Burrower");
        waited = 0f;
        while (!Cutscene.Playing && waited < 16f) { yield return null; waited += Time.unscaledDeltaTime; }
        Check(Cutscene.Playing, "victory cutscene plays");
        Cutscene.SkipNow();
        yield return null;
        Check(mission.Won, "boss mission marked won");
        body.isKinematic = false;
    }

    IEnumerator WardenTest()
    {
        Log("--- Primal Titan: The Warden");
        UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex);
        yield return null; yield return null; yield return null;
        FindRefs();
        mission.StartMission(MissionDirector.MissionType.BossWarden);
        yield return null;
        Check(Cutscene.Playing, "boss intro cutscene plays");
        Cutscene.SkipNow();
        yield return null;
        var wd = FindAnyObjectByType<WardenBoss>();
        Check(wd != null && wd.Body != null, "The Warden spawned");
        if (wd == null || wd.Body == null) yield break;
        var boss = wd.Body;
        var blades = FindAnyObjectByType<Blades>();
        var hp = player.GetComponent<PlayerHealth>();
        body.isKinematic = true;
        Check(wd.CurrentPhase == WardenBoss.Phase.Guard && boss.NapeHardened, "it starts on guard, nape covered");
        Check(boss.GetComponentsInChildren<WardenShield>().Length == 2, "it has a shield on each forearm");

        // It squares up to you: go round behind it and it turns to face you.
        Vector3 c = boss.transform.position;
        yield return Place(c - boss.transform.forward * 30f * TitanBody.SizeScale + Vector3.up * 8f * TitanBody.SizeScale);
        yield return new WaitForSeconds(2.2f);
        float facing = Vector3.Dot(Flat3(boss.transform.forward).normalized, Flat3(player.transform.position - boss.transform.position).normalized);
        Check(facing > 0.9f, $"on guard, it turns to face you wherever you go ({facing:0.00})");
        yield return Shot("warden.png", boss.transform.position + boss.transform.forward * 22f * TitanBody.SizeScale + Vector3.up * 12f * TitanBody.SizeScale + boss.transform.right * 8f * TitanBody.SizeScale, boss.transform.position + Vector3.up * boss.height * 0.6f);

        // Its forearms can't be cut, and the attempt makes it block.
        blades.ResetBlades();
        blades.ForcePartCut(Part(boss, TitanPart.PartType.ArmLeft), boss.transform.right, 40f);
        yield return null;
        Check(!boss.IsArmCut(0) && wd.BladesBlocked > 0, "blades clang off its shield-arms");
        Check(wd.CurrentPhase == WardenBoss.Phase.Block && !boss.NapeHardened, "the slash baits a block, and its nape opens up");
        // Planted: it doesn't turn while it holds the block.
        Vector3 fwd0 = boss.transform.forward;
        yield return Place(boss.transform.position + boss.transform.right * 25f * TitanBody.SizeScale + Vector3.up * 8f * TitanBody.SizeScale);
        yield return new WaitForSeconds(1f);
        Check(Vector3.Angle(fwd0, boss.transform.forward) < 3f, $"while blocking it can't turn ({Vector3.Angle(fwd0, boss.transform.forward):0} degrees)");
        blades.ResetBlades();
        blades.ForceNapeCut(Part(boss, TitanPart.PartType.Nape), -boss.transform.forward, 50f);
        yield return null;
        Check(wd.NapeCuts == 0, "even while it blocks, a cut from the front is turned aside");
        // Don't punish it and it bashes whatever's in front.
        hp.ResetForTest();
        float before = hp.Health;
        yield return Place(boss.transform.position + boss.transform.forward * boss.height * 0.6f + Vector3.up * 3f);
        float waited = 0f;
        while (wd.Bashes == 0 && waited < 6f) { yield return null; waited += Time.deltaTime; }
        yield return new WaitForSeconds(0.5f);
        Check(wd.BashHits > 0 && hp.Health < before, $"an unpunished block ends in a shield bash ({before:0} -> {hp.Health:0})");
        // A hook into its shield bounces off and baits a block too.
        waited = 0f;
        while (wd.CurrentPhase != WardenBoss.Phase.Guard && waited < 3f) { yield return null; waited += Time.deltaTime; }
        yield return Place(boss.transform.position + boss.transform.forward * 30f * TitanBody.SizeScale + Vector3.up * 8f * TitanBody.SizeScale);
        var shield = boss.GetComponentInChildren<WardenShield>();
        bool bounced = shield.DeflectHook(null, shield.transform.position);
        yield return null;
        Check(bounced && wd.HooksBlocked == 1 && wd.CurrentPhase == WardenBoss.Phase.Block, "a hook into its shield bounces off, and it braces into a block");
        // Loiter close in front of it on guard: it slams.
        waited = 0f;
        while (wd.CurrentPhase != WardenBoss.Phase.Guard && waited < 8f) { yield return null; waited += Time.deltaTime; }
        hp.ResetForTest();
        before = hp.Health;
        yield return Place(boss.transform.position + boss.transform.forward * boss.height * 0.5f + Vector3.up * 2f);
        waited = 0f;
        while (wd.SlamHits == 0 && waited < 5f) { yield return null; waited += Time.deltaTime; }
        Check(wd.SlamHits > 0 && hp.Health < before, $"hang about close in front of it and it slams its shields down ({before:0} -> {hp.Health:0})");
        hp.ResetForTest();
        yield return Place(boss.transform.position - boss.transform.forward * 20f * TitanBody.SizeScale + Vector3.up * 10f * TitanBody.SizeScale);

        for (int round = 1; round <= wd.napeCutsNeeded; round++)
        {
            waited = 0f;
            while (wd.CurrentPhase != WardenBoss.Phase.Guard && waited < 4f) { yield return null; waited += Time.deltaTime; }
            wd.TestBlockNow();
            yield return null;
            Check(wd.CurrentPhase == WardenBoss.Phase.Block, $"round {round}: baited into a block");
            blades.ResetBlades();
            blades.ForceNapeCut(Part(boss, TitanPart.PartType.Nape), boss.transform.forward, 50f);
            yield return null;
            Check(wd.NapeCuts == round, $"round {round}: a cut from behind while it's blocking lands ({wd.NapeCuts}/{wd.napeCutsNeeded})");
            if (round == 1)
            {
                // Now it's been cut it has a counter stance: bait it then and it bashes back instead of blocking.
                waited = 0f;
                while (wd.CurrentPhase != WardenBoss.Phase.Guard && waited < 4f) { yield return null; waited += Time.deltaTime; }
                wd.TestCounterStance();
                yield return null;
                int countersBefore = wd.Counters;
                blades.ResetBlades();
                blades.ForcePartCut(Part(boss, TitanPart.PartType.ArmRight), boss.transform.right, 40f);
                yield return null;
                Check(wd.Counters == countersBefore + 1 && wd.CurrentPhase == WardenBoss.Phase.Bash && boss.NapeHardened, "baited in its red counter stance, it bashes back instead of blocking");
            }
        }
        Check(boss.IsDead, "three cuts bring down The Warden");
        waited = 0f;
        while (!Cutscene.Playing && waited < 16f) { yield return null; waited += Time.unscaledDeltaTime; }
        Check(Cutscene.Playing, "victory cutscene plays");
        Cutscene.SkipNow();
        yield return null;
        Check(mission.Won, "boss mission marked won");
        body.isKinematic = false;
    }

    IEnumerator GlassTest()
    {
        Log("--- Primal Titan: The Glass");
        UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex);
        yield return null; yield return null; yield return null;
        FindRefs();
        mission.StartMission(MissionDirector.MissionType.BossGlass);
        yield return null;
        Check(Cutscene.Playing, "boss intro cutscene plays");
        Cutscene.SkipNow();
        yield return null;
        var gl = FindAnyObjectByType<GlassBoss>();
        Check(gl != null && gl.Body != null, "The Glass spawned");
        if (gl == null || gl.Body == null) yield break;
        var boss = gl.Body;
        var blades = FindAnyObjectByType<Blades>();
        var hp = player.GetComponent<PlayerHealth>();
        body.isKinematic = true;
        Vector3 start = boss.transform.position;
        Vector3 spot = start + boss.transform.forward * 28f * TitanBody.SizeScale + Vector3.up * 3f * TitanBody.SizeScale;
        body.position = spot; player.transform.position = spot; Physics.SyncTransforms();
        yield return new WaitForSeconds(1.5f);
        float moved = Vector3.Distance(Flat3(start), Flat3(boss.transform.position));
        Check(gl.CurrentPhase == GlassBoss.Phase.Prowl && moved > 8f, $"it prowls round you at a sprint ({moved:0} m in 1.5 s)");
        Check(boss.NapeHardened, "on its feet its nape can't be cut");
        yield return Shot("glass.png", boss.transform.position + boss.transform.forward * 22f * TitanBody.SizeScale + Vector3.up * 12f * TitanBody.SizeScale + boss.transform.right * 9f * TitanBody.SizeScale, boss.transform.position + Vector3.up * boss.height * 0.55f);

        // In its line, low: the dash runs you down.
        { var brb = boss.GetComponent<Rigidbody>(); Vector3 bp = new Vector3(0f, boss.transform.position.y, 0f); Quaternion bq = Quaternion.LookRotation(Vector3.back);
          if (brb != null) { brb.position = bp; brb.rotation = bq; } boss.transform.SetPositionAndRotation(bp, bq); Physics.SyncTransforms(); }   // open square, its line pointing away from the cliffs
        spot = boss.transform.position + boss.transform.forward * 26f * TitanBody.SizeScale; spot.y = 3f;
        body.position = spot; player.transform.position = spot; Physics.SyncTransforms();
        yield return new WaitForFixedUpdate(); yield return new WaitForFixedUpdate(); yield return null;
        hp.ResetForTest();
        float before = hp.Health; int hitsBefore = gl.DashHits;
        gl.TestDashNow();
        float waited = 0f;
        while (gl.CurrentPhase != GlassBoss.Phase.Skid && waited < 4f) { yield return null; waited += Time.deltaTime; }
        Check(gl.DashHits == hitsBefore + 1 && hp.Health < before, $"standing in its line, the dash runs you down ({before:0} -> {hp.Health:0})");
        Check(gl.CurrentPhase == GlassBoss.Phase.Skid, "after the dash it skids, off balance");
        var nape = Part(boss, TitanPart.PartType.Nape);
        blades.ResetBlades();
        blades.ForceNapeCut(nape, boss.transform.forward, 50f);
        yield return null;
        Check(gl.NapeCuts == 0, "even skidding, its nape can't be cut until a leg is shattered");

        // Above its line: safe.
        hp.ResetForTest();
        { var brb = boss.GetComponent<Rigidbody>(); Vector3 bp = new Vector3(0f, boss.transform.position.y, 0f); Quaternion bq = Quaternion.LookRotation(Vector3.back);
          if (brb != null) { brb.position = bp; brb.rotation = bq; } boss.transform.SetPositionAndRotation(bp, bq); Physics.SyncTransforms(); }   // open square, its line pointing away from the cliffs
        Vector3 c = boss.transform.position;
        Vector3 high = c + boss.transform.forward * 24f; high.y = boss.height + 6f;
        body.position = high; player.transform.position = high; Physics.SyncTransforms();
        yield return new WaitForFixedUpdate(); yield return new WaitForFixedUpdate(); yield return null;
        hitsBefore = gl.DashHits;
        gl.TestDashNow();
        waited = 0f;
        while (gl.CurrentPhase != GlassBoss.Phase.Skid && waited < 4f) { yield return null; waited += Time.deltaTime; }
        Check(gl.DashHits == hitsBefore, "above its line, the dash passes underneath you");

        // Camping high out of reach: it throws a volley of shards.
        waited = 0f;
        while (gl.CurrentPhase != GlassBoss.Phase.Prowl && waited < 4f) { yield return null; waited += Time.deltaTime; }
        hp.ResetForTest();
        { var brb = boss.GetComponent<Rigidbody>(); Vector3 bp = new Vector3(0f, boss.transform.position.y, 0f); Quaternion bq = Quaternion.LookRotation(Vector3.back);
          if (brb != null) { brb.position = bp; brb.rotation = bq; } boss.transform.SetPositionAndRotation(bp, bq); Physics.SyncTransforms(); }   // open square, its line pointing away from the cliffs
        Vector3 camp = boss.transform.position + boss.transform.forward * 30f; camp.y = boss.height + 12f;
        body.position = camp; player.transform.position = camp; Physics.SyncTransforms();
        int volleysBefore = gl.Volleys, shardHitsBefore = gl.ShardHits;
        waited = 0f;
        while ((gl.Volleys == volleysBefore || gl.ShardHits == shardHitsBefore) && waited < 9f)
        {
            if (gl.CurrentPhase == GlassBoss.Phase.Glint) gl.TestSkidNow();   // keep it prowling for this check
            yield return null; waited += Time.deltaTime;
        }
        Check(gl.Volleys > volleysBefore && gl.ShardHits > shardHitsBefore, $"camping high and still, it hurls crystal shards at you ({gl.ShardHits - shardHitsBefore} hit, {waited:0.0} s)");
        hp.ResetForTest();
        gl.TestSkidNow(); yield return null;

        for (int round = 1; round <= gl.napeCutsNeeded; round++)
        {
            if (round > 1) { gl.TestSkidNow(); yield return null; }
            Check(gl.CurrentPhase == GlassBoss.Phase.Skid, $"round {round}: it's skidding");
            blades.ResetBlades();
            var leg = Part(boss, round % 2 == 1 ? TitanPart.PartType.LegLeft : TitanPart.PartType.LegRight);
            blades.ForcePartCut(leg, boss.transform.right, 40f);
            yield return null;
            Check(gl.CurrentPhase == GlassBoss.Phase.Fallen && !boss.NapeHardened, $"round {round}: one cut shatters the leg and it crashes down, nape open");
            blades.ResetBlades();
            nape = Part(boss, TitanPart.PartType.Nape);
            blades.ForceNapeCut(nape, boss.transform.forward, 50f);
            yield return null;
            Check(gl.NapeCuts == round, $"round {round}: nape cut lands ({gl.NapeCuts}/{gl.napeCutsNeeded})");
            if (round < gl.napeCutsNeeded) Check(!boss.IsLegCut(0) && !boss.IsLegCut(1), $"round {round}: it regrows its crystal leg");
        }
        Check(boss.IsDead, "three cuts shatter The Glass");
        waited = 0f;
        while (!Cutscene.Playing && waited < 16f) { yield return null; waited += Time.unscaledDeltaTime; }
        Check(Cutscene.Playing, "victory cutscene plays");
        Cutscene.SkipNow();
        yield return null;
        Check(mission.Won, "boss mission marked won");
        body.isKinematic = false;
    }

    static Vector3 Flat3(Vector3 v) { v.y = 0f; return v; }

    IEnumerator HollowTest()
    {
        Log("--- Primal Titan: The Hollow");
        UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex);
        yield return null; yield return null; yield return null;
        FindRefs();
        mission.StartMission(MissionDirector.MissionType.BossHollow);
        yield return null;
        Check(Cutscene.Playing, "boss intro cutscene plays");
        Cutscene.SkipNow();
        yield return null;
        var hw = FindAnyObjectByType<HollowBoss>();
        Check(hw != null && hw.Body != null, "The Hollow spawned");
        if (hw == null || hw.Body == null) yield break;
        var boss = hw.Body;
        var blades = FindAnyObjectByType<Blades>();
        var hp = player.GetComponent<PlayerHealth>();
        body.isKinematic = true;
        Vector3 watch = boss.transform.position + boss.transform.forward * 30f * TitanBody.SizeScale + Vector3.up * 14f * TitanBody.SizeScale;
        body.position = watch; player.transform.position = watch; Physics.SyncTransforms();
        yield return new WaitForSeconds(0.4f);
        Check(hw.CurrentPhase == HollowBoss.Phase.Haunt && boss.NapeHardened, "it starts solid, its nape wreathed in smoke");
        yield return Shot("hollow.png", boss.transform.position + boss.transform.forward * 24f * TitanBody.SizeScale + Vector3.up * 16f * TitanBody.SizeScale + boss.transform.right * 10f * TitanBody.SizeScale, boss.transform.position + Vector3.up * boss.height * 0.6f);

        // Its lash: stand close in front of it.
        float before = hp.Health;
        Vector3 close = boss.transform.position + boss.transform.forward * boss.height * 0.6f + Vector3.up * 2f;
        body.position = close; player.transform.position = close; Physics.SyncTransforms();
        float waited = 0f;
        while (hw.Lashes == 0 && waited < 3f) { yield return null; waited += Time.deltaTime; }
        Check(hw.Lashes > 0 && hp.Health < before, $"standing close in front of it gets you lashed ({before:0} -> {hp.Health:0} health)");
        // Back off and wait until it's solid again.
        body.position = watch; player.transform.position = watch; Physics.SyncTransforms();
        waited = 0f;
        while (hw.CurrentPhase != HollowBoss.Phase.Haunt && waited < 8f) { yield return null; waited += Time.deltaTime; }
        Check(hw.CurrentPhase == HollowBoss.Phase.Haunt, "after the lash it slips away and comes back solid");
        hp.ResetForTest();

        // A cut while it's haunting slips through smoke and makes it dissolve.
        blades.ResetBlades();
        var nape = Part(boss, TitanPart.PartType.Nape);
        blades.ForceNapeCut(nape, boss.transform.forward, 50f);
        yield return null;
        Check(hw.NapeCuts == 0 && hw.CurrentPhase == HollowBoss.Phase.Dissolve, "a cut while it's haunting passes through smoke and it dissolves");
        Check(!nape.GetComponent<Collider>().enabled, "while it's smoke there's nothing to hook or cut");
        waited = 0f;
        while (hw.CurrentPhase != HollowBoss.Phase.Drift && waited < 2f) { yield return null; waited += Time.deltaTime; }
        float d = Vector3.Distance(new Vector3(watch.x, 0f, watch.z), new Vector3(hw.ReformPoint.x, 0f, hw.ReformPoint.z));
        Check(hw.CurrentPhase == HollowBoss.Phase.Drift && d > 12f * TitanBody.SizeScale && d < 40f * Mathf.Sqrt(TitanBody.SizeScale), $"it drifts to reform near you ({d:0} m away)");
        Check(Vector2.Distance(new Vector2(hw.ReformPoint.x, hw.ReformPoint.z), new Vector2(OuterWard.CliffCentre.x, OuterWard.CliffCentre.z)) > OuterWard.CliffRadius, "it never reforms inside the cliff");
        waited = 0f;
        while (hw.CurrentPhase != HollowBoss.Phase.Reform && waited < 4f) { yield return null; waited += Time.deltaTime; }
        Check(hw.CurrentPhase == HollowBoss.Phase.Reform && !boss.NapeHardened && nape.GetComponent<Collider>().enabled, $"it reforms where the smoke gathered, nape open ({waited:0.0} s after the drift)");
        Check(Vector3.Distance(boss.transform.position, hw.ReformPoint) < 1f, "it reforms exactly at the column");

        for (int round = 1; round <= hw.napeCutsNeeded; round++)
        {
            if (round == 2)
            {
                // Force an ambush and don't strike: it should reform right behind you and lash.
                hw.forceAmbush = true;
                waited = 0f;
                while (hw.CurrentPhase != HollowBoss.Phase.Drift && waited < 2f) { yield return null; waited += Time.deltaTime; }
                Vector3 me = player.transform.position;
                float dAmb = Vector2.Distance(new Vector2(me.x, me.z), new Vector2(hw.ReformPoint.x, hw.ReformPoint.z));
                Check(hw.Ambush && dAmb < 12f * TitanBody.SizeScale, $"an ambush reforms right behind you ({dAmb:0} m)");
                hp.ResetForTest();
                float hpAmb = hp.Health; int lashesBefore = hw.Lashes;
                waited = 0f;
                while (hw.Lashes == lashesBefore && waited < 6f) { yield return null; waited += Time.deltaTime; }
                Check(hw.Lashes > lashesBefore && hp.Health < hpAmb, $"if you don't strike, the ambush lashes you ({waited:0.0} s, {hpAmb:0} -> {hp.Health:0})");
                hp.ResetForTest();
            }
            if (round > 1)
            {
                waited = 0f;
                while (hw.CurrentPhase != HollowBoss.Phase.Drift && waited < 6f) { yield return null; waited += Time.deltaTime; }
                if (hw.Ambush) Check(Vector3.Distance(new Vector3(player.transform.position.x, 0f, player.transform.position.z), new Vector3(hw.ReformPoint.x, 0f, hw.ReformPoint.z)) < 12f * TitanBody.SizeScale, $"round {round}: an ambush reforms right behind you");
                else Check(hw.HasDecoy && Vector3.Distance(hw.DecoyPoint, hw.ReformPoint) > 5f, $"round {round}: it throws a decoy column as well");
                hw.TestReformNow();
                yield return null;
            }
            blades.ResetBlades();
            nape = Part(boss, TitanPart.PartType.Nape);
            blades.ForceNapeCut(nape, boss.transform.forward, 50f);
            yield return null;
            Check(hw.NapeCuts == round, $"round {round}: a cut the moment it reforms lands ({hw.NapeCuts}/{hw.napeCutsNeeded})");
        }
        Check(boss.IsDead, "three cuts catch The Hollow");
        waited = 0f;
        while (!Cutscene.Playing && waited < 16f) { yield return null; waited += Time.unscaledDeltaTime; }
        Check(Cutscene.Playing, "victory cutscene plays");
        Cutscene.SkipNow();
        yield return null;
        Check(mission.Won, "boss mission marked won");
        body.isKinematic = false;
    }

    IEnumerator LanternTest()
    {
        Log("--- Primal Titan: The Lantern");
        UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex);
        yield return null; yield return null; yield return null;
        FindRefs();
        mission.StartMission(MissionDirector.MissionType.BossLantern);
        yield return null;
        Check(Cutscene.Playing, "boss intro cutscene plays");
        Cutscene.SkipNow();
        yield return null;
        var ln = FindAnyObjectByType<LanternBoss>();
        Check(ln != null && ln.Body != null, "The Lantern spawned");
        if (ln == null || ln.Body == null) yield break;
        var boss = ln.Body;
        body.isKinematic = true;
        // In front of it, in plain sight: the flare must blind you.
        Vector3 front = boss.transform.position + boss.transform.forward * 35f * TitanBody.SizeScale + Vector3.up * 22f * TitanBody.SizeScale;
        body.position = front; player.transform.position = front;
        Physics.SyncTransforms();
        yield return new WaitForSeconds(1.2f);   // let it turn to face us
        yield return Shot("lantern.png", boss.transform.position + boss.transform.forward * 26f * TitanBody.SizeScale + Vector3.up * 30f * TitanBody.SizeScale + boss.transform.right * 10f * TitanBody.SizeScale, boss.transform.position + Vector3.up * boss.height * 0.55f);
        Check(ln.PlayerExposed(), "standing in front of it in the open counts as exposed");
        int stunsBefore = ln.PlayerStuns;
        var lnHealth = player.GetComponent<PlayerHealth>();
        float hpBefore = lnHealth.Health;
        // Core lit: the nape is closed even from behind.
        var litBlades = FindAnyObjectByType<Blades>();
        litBlades.ResetBlades();
        litBlades.ForceNapeCut(Part(boss, TitanPart.PartType.Nape), boss.transform.forward, 50f);
        yield return null;
        Check(ln.NapeCuts == 0, "while its core is lit the nape can't be cut, even from behind");
        ln.TestFlareNow();
        yield return null; yield return null;
        Check(ln.PlayerStuns == stunsBefore + 1 && InputReader.Stunned, "a flare in front of it blinds and stuns you");
        Check(lnHealth.Health < hpBefore, $"the flare burns ({hpBefore:0} -> {lnHealth.Health:0} health)");
        var inp = FindAnyObjectByType<InputReader>();
        Check(inp == null || (!inp.HookLeftHeld && !inp.JumpHeld && inp.Move == Vector2.zero), "while stunned the controls do nothing");
        InputReader.StunnedUntil = 0f;
        // Behind it: safe.
        yield return new WaitForSeconds(1f);
        Vector3 back = boss.transform.position - boss.transform.forward * 30f * TitanBody.SizeScale + Vector3.up * 6f * TitanBody.SizeScale;
        body.position = back; player.transform.position = back;
        Physics.SyncTransforms();
        yield return new WaitForFixedUpdate(); yield return new WaitForFixedUpdate(); yield return null;
        Check(!ln.PlayerExposed(), $"behind it you're out of the flare (player {Vector3.Distance(player.transform.position, back):0.0} m from the spot)");
        var blades = FindAnyObjectByType<Blades>();
        for (int round = 1; round <= ln.napeCutsNeeded; round++)
        {
            blades.ResetBlades();
            var nape = Part(boss, TitanPart.PartType.Nape);
            if (round == 1)
            {
                // Core lit: blocked even from behind.
                ln.TestFlareNow(); yield return null;   // flare, then it recharges
                InputReader.StunnedUntil = 0f;
                yield return new WaitForSeconds(0.6f);
            }
            else { ln.TestRechargeNow(); yield return null; }
            Check(ln.CurrentPhase == LanternBoss.Phase.Recharge, $"round {round}: after the flare its core goes dark");
            if (round == 1)
            {
                blades.ForceNapeCut(nape, -boss.transform.forward, 50f);   // from the front
                yield return null;
                Check(ln.NapeCuts == 0, "even while dark, a cut from the front is sensed and blocked");
                blades.ResetBlades();
            }
            blades.ForceNapeCut(nape, boss.transform.forward, 50f);        // from behind
            yield return null;
            Check(ln.NapeCuts == round, $"round {round}: a cut from behind while it's dark lands ({ln.NapeCuts}/{ln.napeCutsNeeded})");
            yield return new WaitForSeconds(0.4f);
        }
        Check(boss.IsDead, "three nape cuts put out The Lantern");
        float waited = 0f;
        while (!Cutscene.Playing && waited < 16f) { yield return null; waited += Time.unscaledDeltaTime; }
        Check(Cutscene.Playing, "victory cutscene plays");
        Cutscene.SkipNow();
        yield return null;
        Check(mission.Won, "boss mission marked won");
        InputReader.StunnedUntil = 0f;
        body.isKinematic = false;
    }

    IEnumerator WeaverTest()
    {
        Log("--- Primal Titan: The Weaver");
        UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex);
        yield return null; yield return null; yield return null;
        FindRefs();
        mission.StartMission(MissionDirector.MissionType.BossWeaver);
        yield return null;
        Check(Cutscene.Playing, "boss intro cutscene plays");
        Cutscene.SkipNow();
        yield return null;
        var wv = FindAnyObjectByType<WeaverBoss>();
        Check(wv != null && wv.Body != null, "The Weaver spawned");
        if (wv == null || wv.Body == null) yield break;
        var boss = wv.Body;
        Check(wv.AnchorCount >= 6, $"{wv.AnchorCount} towers and rooftops to swing from");
        // Keep the player safely out of reach while it does its thing.
        body.isKinematic = true;
        body.position = new Vector3(0f, 1f, -100f); player.transform.position = body.position;
        float waited = 0f;
        while (wv.CurrentPhase != WeaverBoss.Phase.Swinging && waited < 15f) { yield return null; waited += Time.deltaTime; }
        Check(wv.CurrentPhase == WeaverBoss.Phase.Swinging, $"it casts a cord and swings on its own ({waited:0.0} s)");
        if (wv.CurrentPhase == WeaverBoss.Phase.Swinging)
        {
            yield return new WaitForSeconds(0.5f);
            Check(boss.transform.position.y > 3f, $"it leaves the ground on the swing ({boss.transform.position.y:0} m up)");
            yield return Shot("weaver_swinging.png", boss.transform.position + new Vector3(30f, 10f, -30f), boss.transform.position + Vector3.up * boss.height * 0.5f);
        }
        var blades = FindAnyObjectByType<Blades>();
        blades.ResetBlades();
        var nape0 = Part(boss, TitanPart.PartType.Nape);
        blades.ForceNapeCut(nape0, boss.transform.forward, 50f);
        yield return null;
        Check(!boss.IsDead && wv.NapeCuts == 0, "airborne or standing, its nape is too quick to cut (blocked)");

        for (int round = 1; round <= wv.napeCutsNeeded; round++)
        {
            // Wait for (or prompt) the next swing, then fly into the cord with blades out.
            waited = 0f;
            while (wv.CurrentPhase != WeaverBoss.Phase.Swinging && waited < 8f)
            {
                if (wv.CurrentPhase == WeaverBoss.Phase.Grounded && waited > 1f) wv.TestCastNow();
                yield return null; waited += Time.deltaTime;
            }
            yield return new WaitForSeconds(0.4f);
            if (wv.Cord == null) { Check(false, $"round {round}: a cord to cut"); break; }
            int severedBefore = wv.CordsSevered;
            body.position = wv.Cord.transform.position - Vector3.up * 0.5f; player.transform.position = body.position;
            Physics.SyncTransforms();
            yield return null;
            blades.ResetBlades();
            blades.TestSlashNow();
            yield return null;
            Check(wv.CordsSevered == severedBefore + 1, $"round {round}: a slash through the cord severs it");
            waited = 0f;
            while (wv.CurrentPhase != WeaverBoss.Phase.Stunned && waited < 5f) { yield return null; waited += Time.deltaTime; }
            Check(wv.CurrentPhase == WeaverBoss.Phase.Stunned, $"round {round}: it falls and lies stunned ({waited:0.0} s)");
            if (round == 1) yield return Shot("weaver_down.png", boss.transform.position + new Vector3(18f, 9f, 18f), boss.transform.position + Vector3.up * 3f);
            body.position = new Vector3(0f, 1f, -100f); player.transform.position = body.position;
            blades.ResetBlades();
            var nape = Part(boss, TitanPart.PartType.Nape);
            if (nape != null) blades.ForceNapeCut(nape, boss.transform.forward, 50f);
            yield return null;
            Check(wv.NapeCuts == round, $"round {round}: nape cut lands while it's down ({wv.NapeCuts}/{wv.napeCutsNeeded})");
            yield return new WaitForSeconds(0.5f);
        }
        Check(boss.IsDead, "three nape cuts kill The Weaver");
        waited = 0f;
        while (!Cutscene.Playing && waited < 16f) { yield return null; waited += Time.unscaledDeltaTime; }
        Check(Cutscene.Playing, "victory cutscene plays");
        Cutscene.SkipNow();
        yield return null;
        Check(mission.Won, "boss mission marked won");
        body.isKinematic = false;
    }

    /// <summary>Starts a titan mission, checks titans arrive, then cuts every nape until it's won (or for a while, for Hold the Line).</summary>
    IEnumerator KillMissionTest(MissionDirector.MissionType type, string label, bool story)
    {
        Log($"--- {label}");
        UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex);
        yield return null; yield return null; yield return null;
        FindRefs();
        int salvageBefore = SaveSystem.Data.salvage;
        mission.StartMission(type);
        yield return null;
        if (story) { Check(Cutscene.Playing, "intro cutscene plays"); Cutscene.SkipNow(); yield return null; }
        if (type == MissionDirector.MissionType.NightHunt)
            Check(DayNightCycle.Night > 0.5f, $"it's night ({DayNightCycle.Night:0.00})");
        // Hold the player safely out of reach while titans spawn.
        body.isKinematic = true;
        body.position = new Vector3(0f, 70f, 0f); player.transform.position = body.position;
        float waited = 0f;
        while (mission.Spawned < 2 && waited < 25f) { yield return new WaitForSeconds(0.5f); waited += 0.5f; }
        Check(mission.Spawned >= 2, $"titans arrive ({mission.Spawned} spawned in {waited:0} s)");
        var blades = FindAnyObjectByType<Blades>();
        float limit = type == MissionDirector.MissionType.HoldTheLine ? 20f : 120f;
        float t = 0f; int cuts = 0;
        while (!mission.Won && !mission.Lost && t < limit)
        {
            foreach (var tb in FindObjectsByType<TitanBody>(FindObjectsSortMode.None))
            {
                if (tb.IsDead || tb.isDummy || blades == null) continue;
                TitanPart nape = null;
                foreach (var p in tb.GetComponentsInChildren<TitanPart>()) if (p.type == TitanPart.PartType.Nape) nape = p;
                if (nape == null) continue;
                blades.ResetBlades();
                blades.ForceNapeCut(nape, tb.transform.forward, 50f);
                cuts++;
            }
            yield return new WaitForSeconds(1f);
            t += 1f;
            if (Cutscene.Playing) Cutscene.SkipNow();
        }
        if (type == MissionDirector.MissionType.HoldTheLine)
            Check(!mission.Lost && cuts > 0, $"holding: {cuts} kills in {t:0} s, still alive");
        else
        {
            Check(mission.Won, $"{label} won after {cuts} cuts in {t:0} s");
            yield return null;
            if (Cutscene.Playing) { Check(true, "outro cutscene plays"); Cutscene.SkipNow(); }
            Check(SaveSystem.Data.salvage > salvageBefore, $"salvage saved ({salvageBefore} -> {SaveSystem.Data.salvage})");
        }
        body.isKinematic = false;
    }

    // ------------------------------------------------------------------ gameplay simulation

    PlayerCamera pcam;
    static Vector3 FlatV(Vector3 v) => new Vector3(v.x, 0f, v.z);
    GrappleHook[] hooks;
    NapeStrike strike;
    GasTank gas;
    InputReader.BotControls bot;

    bool AnyAttached { get { foreach (var h in hooks) if (h.IsAttached) return true; return false; } }
    bool AnyFlying { get { foreach (var h in hooks) if (h.CurrentState == GrappleHook.State.Flying) return true; return false; } }

    /// <summary>Point the camera (and so the hooks and the lock-on) straight at a world point.</summary>
    void Aim(Vector3 target)
    {
        if (pcam == null || cam == null) return;
        Vector3 d = (target - cam.transform.position).normalized;
        pcam.SetYaw(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, -Mathf.Asin(Mathf.Clamp(d.y, -1f, 1f)) * Mathf.Rad2Deg);
    }

    void Hooks(bool on) { bot.hookLeft = on; bot.hookRight = on; }

    /// <summary>A wall point ahead and above to swing from (what a player would look for).</summary>
    bool FindAnchor(Vector3 pos, Vector3 ahead, int side, out Vector3 anchor)
    {
        float[] yaws = { 30f * side, 15f * side, 45f * side, -30f * side, 0f };
        float[] pitches = { 32f, 22f, 45f };
        foreach (float p in pitches)
            foreach (float y in yaws)
            {
                Vector3 dir = Quaternion.AngleAxis(y, Vector3.up) * ahead;
                dir = Quaternion.AngleAxis(-p, Vector3.Cross(Vector3.up, dir)) * dir;
                if (Physics.Raycast(pos + Vector3.up * 1.5f, dir, out RaycastHit hit, 70f, ~(1 << 2), QueryTriggerInteraction.Ignore)
                    && hit.collider.attachedRigidbody == null && hit.point.y > pos.y + 4f && Vector3.Dot(hit.point - pos, ahead) > 12f)
                { anchor = hit.point; return true; }
            }
        anchor = Vector3.zero;
        return false;
    }

    IEnumerator GameplaySim()
    {
        yield return null; yield return null;
        FindRefs();
        Log($"Gameplay simulation {System.DateTime.Now:yyyy-MM-dd HH:mm}: a bot plays through the real controls (hooks, gas, slash, lock-on)");
        bot = InputReader.Bot = new InputReader.BotControls();
        yield return SimTraining();
        yield return SimTide();
        yield return SimWeaver();
        yield return SimLantern();
        yield return SimHollow();
        yield return SimGlass();
        yield return SimWarden();
        yield return SimBurrower();
        yield return SimMimic();
        yield return SimSovereign();
        InputReader.Bot = null;
        Finish();
    }

    void GrabRefs()
    {
        FindRefs();
        pcam = FindAnyObjectByType<PlayerCamera>();
        hooks = player.GetComponentsInChildren<GrappleHook>();
        strike = player.GetComponent<NapeStrike>();
        gas = player.GetComponent<GasTank>();
    }

    IEnumerator SimTraining()
    {
        Log("--- Training course, swinging for real");
        GrabRefs();
        mission.StartMission(MissionDirector.MissionType.Training);
        yield return null;
        Cutscene.SkipNow();
        yield return null;
        var ty = FindAnyObjectByType<TrainingYard>();
        if (ty == null) { Check(false, "training started"); yield break; }
        var capsule = player.GetComponent<CapsuleCollider>();

        int shots = 0, attaches = 0, embeds = 0, embedRun = 0, side = 1, botRing = 0;
        float t = 0f, maxSpeed = 0f, maxHeight = 0f, groundTime = 0f, attachedFor = 0f, sinceShot = 0f;
        bool wasAttached = false;
        Vector3 aimAt = Vector3.zero; int aimFrames = -1;
        Vector3 startPos = player.transform.position;
        float lastProgress = 0f, progressTimer = 0f; int stalls = 0;
        while (ty.Step <= 1 && t < 80f)
        {
            float dt = Time.deltaTime;
            t += dt; sinceShot += dt;
            if (gas != null && gas.Fraction < 0.3f) gas.Refill();     // resupply stand-in
            // The bot's target: the next ring, or the one after if it has already flown past this one.
            botRing = Mathf.Max(botRing, ty.RingsPassed);
            Vector3 pos = player.transform.position;
            if (botRing < ty.RingCount - 1 && pos.z < ty.Rings[botRing].z - 4f) botRing++;
            int ri = Mathf.Min(botRing, ty.RingCount - 1);
            Vector3 ring = ty.Rings[ri];
            Vector3 flat = ring - pos; flat.y = 0f;
            float flatDist = flat.magnitude;
            // Swing on down the avenue; only steer at the ring itself on the final approach.
            Vector3 ahead = flatDist > 20f ? flat / flatDist : Vector3.back;
            bool attached = AnyAttached;
            if (attached && !wasAttached) attaches++;
            wasAttached = attached;
            float speed = body.linearVelocity.magnitude;
            maxSpeed = Mathf.Max(maxSpeed, speed);
            maxHeight = Mathf.Max(maxHeight, pos.y);
            if (player.Grounded) groundTime += dt;
            bot.move = new Vector2(0f, 1f);

            if (aimFrames >= 0)
            {
                // Aiming at an anchor: look for two frames, then fire both hooks.
                Aim(aimAt);
                if (aimFrames++ >= 2) { Hooks(true); aimFrames = -1; shots++; sinceShot = 0f; }
            }
            else if (attached)
            {
                attachedFor += dt;
                Vector3 anchor = hooks[0].IsAttached ? hooks[0].AnchorPoint : hooks[1].AnchorPoint;
                Vector3 toAnchor = anchor - pos;
                bot.reel = toAnchor.magnitude > 22f;
                bot.jumpHeld = speed < 14f;
                Aim(anchor);
                Vector3 flatA = toAnchor; flatA.y = 0f;
                // Let go once we've swung past under the anchor, near the ring, or after a while.
                if (Vector3.Dot(flatA, ahead) < 3f || flatDist < 14f || attachedFor > 2.4f) { Hooks(false); attachedFor = 0f; }
            }
            else if (AnyFlying)
            {
                // Hook in the air: keep holding until it bites (letting go would reel it back in).
                Hooks(true);
                Aim(aimAt);
                if (sinceShot > 1.5f) Hooks(false);   // missed: try again
            }
            else
            {
                Hooks(false);
                bot.reel = false;
                if (player.Grounded && sinceShot > 0.6f) bot.jumpPressed = true;   // hop up, then hook
                bool lined = flatDist < 16f && flatDist > 2f && Mathf.Abs(ring.y - pos.y) < 5f && !player.Grounded;
                if (lined)
                {
                    // Close and level: fly through the ring on gas.
                    Aim(ring);
                    bot.jumpHeld = true;
                }
                else if (sinceShot > 0.35f && FindAnchor(pos, ahead, side, out Vector3 anchor))
                {
                    aimAt = anchor; aimFrames = 0; side = -side;
                }
                else { Aim(pos + ahead * 20f + Vector3.up * 6f); bot.jumpHeld = !player.Grounded; }
            }

            // Progress down the course (towards the gate).
            float progress = startPos.z - pos.z;
            progressTimer += dt;
            if (progressTimer > 4f)
            {
                if (progress - lastProgress < 2f) { stalls++; Log($"  stalled near {pos} (ring {ri + 1})"); }
                lastProgress = progress; progressTimer = 0f;
            }
            // Inside a wall for more than a few frames in a row = really stuck (a frame or two at 50 m/s is
            // just the physics pushing you back out).
            if (EmbeddedIn(capsule) != null) { if (++embedRun == 6) { embeds++; Log($"  stuck inside something at {pos}: {EmbeddedIn(capsule)}"); } }
            else embedRun = 0;
            if (pos.z < ty.Rings[ty.RingCount - 1].z - 10f) break;   // reached the end of the course
            yield return null;
        }
        Hooks(false); bot.jumpHeld = false; bot.reel = false; bot.move = Vector2.zero;
        float dist = startPos.z - player.transform.position.z;
        Log($"  {shots} hook shots, {attaches} hooked on, top speed {maxSpeed:0} m/s, highest {maxHeight:0} m, {groundTime:0.0} s on the ground, {dist:0} m down the course in {t:0} s");
        int resolved = shots - (AnyFlying || aimFrames >= 0 ? 1 : 0);   // a shot still in the air when the run stops hasn't missed yet
        Check(shots >= 2 && attaches >= Mathf.CeilToInt(resolved * 0.7f), $"hooks fire and bite ({attaches}/{resolved}{(resolved < shots ? ", 1 still in flight" : "")})");
        Check(maxHeight > 8f, $"swinging gains height ({maxHeight:0} m)");
        Check(maxSpeed > 20f, $"swinging builds speed ({maxSpeed:0} m/s)");
        Check(dist > 60f || ty.Step > 1, $"keeps moving down the course ({dist:0} m)");
        Check(embeds == 0, $"never ends up stuck inside a building ({embeds} times)");
        Log($"  rings flown through by the bot: {ty.RingsPassed}/{ty.RingCount}  (bot skill, not a game check)");
        Check(stalls <= 6, $"keeps flowing ({stalls} slow 4-second stretches)");

        // ---- Dummies: the lock-on strike and a hand-timed slash, through the real controls.
        while (ty.Step < 3) { ty.TestCompleteStep(); yield return null; }
        Log("--- Dummies: lock-on strike and a manual slash");
        for (int k = 0; k < 2; k++)
        {
            var dummy = ty.Dummies[k];
            var nape = Part(dummy, TitanPart.PartType.Nape);
            if (nape == null) { Check(false, "dummy nape"); continue; }
            gas?.Refill();
            Vector3 behind = nape.transform.position - dummy.transform.forward * (k == 0 ? 22f : 14f) + Vector3.up * (k == 0 ? 4f : 0f);
            Teleport(behind, k == 0 ? Vector3.zero : (nape.transform.position - behind).normalized * 32f);
            if (k == 0)
            {
                for (int f = 0; f < 4; f++) { Aim(nape.transform.position); yield return null; }
                Check(strike != null && strike.LockedPart == nape, "the lock-on ring finds the dummy's nape");
                bot.strikePressed = true;
                float w = 0f;
                while (!dummy.IsDead && w < 3.5f) { Aim(nape.transform.position); yield return null; w += Time.deltaTime; }
                Check(dummy.IsDead, $"lock-on strike fells a dummy ({w:0.0} s)");
            }
            else
            {
                float w = 0f, next = 0f, closest = 99f; bool slashed = false; int presses = 0;
                while (!dummy.IsDead && w < 2f)
                {
                    Aim(nape.transform.position);
                    next -= Time.deltaTime;
                    float d = Vector3.Distance(player.transform.position + Vector3.up * 1.1f, nape.transform.position);
                    closest = Mathf.Min(closest, d);
                    if (next <= 0f && d < 3.8f + body.linearVelocity.magnitude * Time.deltaTime)   // one frame ahead: at low frame rates a fast pass covers metres per frame
                    {
                        bot.slashPressed = true; slashed = true; next = 0.2f; presses++;
                        var blz = player.GetComponent<Blades>();
                        Log($"      press {presses}: {d:0.0} m from the nape at {body.linearVelocity.magnitude:0} m/s (last message: {(blz != null ? blz.LastMessage : "")})");
                    }
                    yield return null; w += Time.deltaTime;
                }
                var bl = player.GetComponent<Blades>();
                Log($"    manual slash: {presses} presses, got within {closest:0.0} m of the nape, blades {(bl != null ? bl.Durability : -1f):0}%, speed now {body.linearVelocity.magnitude:0} m/s, last message: {(bl != null ? bl.LastMessage : "")}");
                Check(slashed && dummy.IsDead, "a timed slash at speed fells a dummy");
            }
            yield return new WaitForSeconds(0.5f);
        }
        if (Cutscene.Playing) Cutscene.SkipNow();
        Check(ty.Step >= 5 || mission.Won, $"training finished by the bot (step {ty.Step + 1})");
    }

    IEnumerator SimTide(bool frontier = false)
    {
        Log(frontier ? "--- The Tide at the Old Outpost (Act 2-3)" : "--- The Tide: the bot fights it with real lock-on strikes");
        UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex);
        yield return null; yield return null; yield return null;
        GrabRefs();
        bot = InputReader.Bot = new InputReader.BotControls();
        mission.StartMission(frontier ? MissionDirector.MissionType.Expedition3 : MissionDirector.MissionType.BossTide);
        yield return null;
        Cutscene.SkipNow();
        yield return null;
        if (frontier)
        {
            for (int k = 0; k < 10 && FindAnyObjectByType<TideBoss>() == null; k++) { if (Cutscene.Playing) Cutscene.SkipNow(); yield return null; }
            yield return null; if (Cutscene.Playing) Cutscene.SkipNow(); yield return null;
            var tf = FindAnyObjectByType<TideBoss>();
            Check(tf != null && Frontier.Built, "the Tide comes for the Old Outpost");
            if (tf != null && tf.Body != null)
            {
                float off = tf.Body.transform.position.y - Frontier.Height(tf.Body.transform.position);
                Check(Mathf.Abs(off) < 1.5f, $"it stands on the plain ({off:0.0} m)");
                yield return Shot("tide_outpost.png", Frontier.Outpost + new Vector3(-70f, 30f, -60f), tf.Body.transform.position + Vector3.up * 25f);
                var pcam = FindAnyObjectByType<PlayerCamera>(); if (pcam != null) pcam.enabled = true;
            }
        }
        var tide = FindAnyObjectByType<TideBoss>();
        if (tide == null || tide.Body == null) { Check(false, "The Tide spawned"); yield break; }
        var boss = tide.Body;
        var health = player.GetComponent<PlayerHealth>();

        // A perch: the nearest watchtower deck or the wall top, the way a player would stay high.
        Vector3 perch = Vector3.zero; float best = float.MaxValue;
        foreach (var c in FindObjectsByType<Collider>(FindObjectsSortMode.None))
        {
            if (c.attachedRigidbody != null || (c.name != "Deck" && c.name != "Cornice")) continue;
            Vector3 top = new Vector3(c.bounds.center.x, c.bounds.max.y + 1.1f, c.bounds.center.z);
            float d = Vector2.Distance(new Vector2(top.x, top.z), new Vector2(boss.transform.position.x, boss.transform.position.z));
            if (d < 20f || d > 90f || top.y > 66f) continue;
            if (frontier) continue;
            if (d < best) { best = d; perch = top; }
        }
        if (best == float.MaxValue)
        {
            // No watchtower close by: stand on top of the nearest warehouse or house wall above rooftop height.
            foreach (var c in FindObjectsByType<Collider>(FindObjectsSortMode.None))
            {
                if (c.attachedRigidbody != null || c.name != "Walls" || c.bounds.max.y < 12f || c.bounds.max.y > 45f) continue;
                Vector3 top = new Vector3(c.bounds.center.x, c.bounds.max.y + 1.1f, c.bounds.center.z);
                if (Physics.CheckSphere(top + Vector3.up * 0.6f, 0.4f, ~0, QueryTriggerInteraction.Ignore)) continue;
                float d = Vector2.Distance(new Vector2(top.x, top.z), new Vector2(boss.transform.position.x, boss.transform.position.z));
                if (d < 20f || d > 70f) continue;
                if (d < best) { best = d; perch = top; }
            }
        }
        if (frontier) { perch = Frontier.SignalFire + new Vector3(-2.5f, 1.2f, -2.5f); best = Vector3.Distance(perch, boss.transform.position); }
        Check(best < float.MaxValue, $"a high perch exists near the fight ({best:0} m away, {perch.y:0} m up)");
        // Stand at the edge facing the fight, not in the middle (the ledge itself would block a downward aim).
        {
            Vector3 toBoss = boss.transform.position - perch; toBoss.y = 0f;
            Vector3 edge = perch + toBoss.normalized * 3.3f;
            if (Physics.Raycast(edge + Vector3.up * 3f, Vector3.down, out RaycastHit eh, 6f, ~0, QueryTriggerInteraction.Ignore)) perch = eh.point + Vector3.up * 1.1f;
        }
        Teleport(perch, Vector3.zero);

        int slams = 0, hitsWhileHigh = 0, strikesTried = 0, windows = 0, windowsUsed = 0, deaths = 0;
        float t = 0f; TideBoss.Phase lastPhase = tide.CurrentPhase;
        float hp = health.Health; bool wasDead = false;
        bool wasStriking = false; int tideStrikeLogs = 0;
        float strikeWait = 0f;
        var myBlades = player.GetComponent<Blades>();
        int swaps = 0;
        while (!boss.IsDead && t < 260f)
        {
            float dt = Time.deltaTime; t += dt; strikeWait -= dt;
            if (gas != null && gas.Fraction < 0.3f) gas.Refill();
            // Blades worn out: swap in a fresh pair (R), and restock at a supply point when the spares run out.
            if (myBlades != null && myBlades.Broken)
            {
                if (myBlades.SpareBlades > 0) { bot.swapPressed = true; swaps++; }
                else myBlades.ResetBlades();
            }
            if (wasStriking && !strike.IsStriking && tideStrikeLogs < 14) { tideStrikeLogs++; Log($"      strike ended ({tide.CurrentPhase}): {strike.LastEnd}, nape {Vector3.Distance(player.transform.position, LockPart(boss, TitanPart.PartType.Nape) != null ? LockPart(boss, TitanPart.PartType.Nape).transform.position : boss.transform.position):0} m away, nape hardened {boss.NapeHardened}"); }
            wasStriking = strike.IsStriking;
            var phase = tide.CurrentPhase;
            if (phase != lastPhase)
            {
                if (phase == TideBoss.Phase.Slam) slams++;
                if (phase == TideBoss.Phase.Recover) windows++;
                if (phase == TideBoss.Phase.Kneeling && (lastPhase == TideBoss.Phase.Recover || lastPhase == TideBoss.Phase.Stalk)) windowsUsed++;
                lastPhase = phase;
            }
            if (health.IsDead && !wasDead) deaths++;
            wasDead = health.IsDead;
            bool high = player.transform.position.y > 9f;
            if (health.Health < hp - 1f && high) hitsWhileHigh++;
            hp = health.Health;

            bool attack = phase == TideBoss.Phase.Recover || phase == TideBoss.Phase.Kneeling;
            if (!attack)
            {
                // Between windows: wait up high (re-hook onto the perch if we've dropped).
                if (!strike.IsStriking && player.transform.position.y < perch.y - 3f) Teleport(perch, Vector3.zero);
                Aim(boss.transform.position + Vector3.up * boss.height * 0.5f);
            }
            else
            {
                TitanPart target = null;
                if (phase == TideBoss.Phase.Kneeling) target = LockPart(boss, TitanPart.PartType.Nape);
                else if (!boss.IsLegCut(0)) target = LockPart(boss, TitanPart.PartType.LegLeft);
                else if (!boss.IsLegCut(1)) target = LockPart(boss, TitanPart.PartType.LegRight);
                float reach = strike.range * 0.85f;
                if (target != null && !strike.IsStriking && Vector3.Distance(player.transform.position, target.transform.position) > reach)
                {
                    // Too far for the lock-on: hook into the titan itself and reel in, like a player would.
                    Vector3 chest = boss.Chest != null ? boss.Chest.position : boss.transform.position + Vector3.up * boss.height * 0.6f;
                    if (Time.frameCount % 90 == 0)
                    {
                        string seen = "nothing";
                        var hitsC = Physics.RaycastAll(cam.transform.position, cam.transform.forward, 200f, ~(1 << 2), QueryTriggerInteraction.Ignore);
                        System.Array.Sort(hitsC, (x, y) => x.distance.CompareTo(y.distance));
                        var sbh = new StringBuilder();
                        foreach (var hh in hitsC) { if (sbh.Length > 160) break; sbh.Append($"{hh.collider.name}@{hh.distance:0}m(n.y {hh.normal.y:0.0}) "); }
                        if (sbh.Length > 0) seen = sbh.ToString();
                        Log($"    closing in on {target.type}: {Vector3.Distance(player.transform.position, target.transform.position):0} m away (reach {reach:0}), hooks {hooks[0].CurrentState}/{hooks[1].CurrentState}, cam->chest {Vector3.Distance(cam.transform.position, chest):0} m, centre ray hits: {seen}");
                    }
                    if (AnyAttached) { Hooks(true); bot.reel = true; Aim(chest); }
                    else if (AnyFlying) { Hooks(true); Aim(chest); }
                    else { Aim(chest); if (bot.hookLeft) Hooks(false); else if (strikeWait <= 0f) { Hooks(true); strikeWait = 0.4f; } }
                }
                else if (target != null && !strike.IsStriking)
                {
                    if (AnyAttached || AnyFlying) { Hooks(false); bot.reel = false; }
                    Aim(target.transform.position);
                    // Lock-on still recharging but right next to it: just slash, like a player would.
                    if (strikeWait <= 0f && Vector3.Distance(player.transform.position + Vector3.up * 1.1f, target.transform.position) < 2.8f) { bot.slashPressed = true; strikeWait = 0.4f; }
                    if (Time.frameCount % 120 == 0)
                    {
                        var parts = new List<TitanPart>();
                        boss.GetLockTargets(parts);
                        var sbp = new StringBuilder();
                        foreach (var lp in parts)
                            if (lp != null) sbp.Append($"{lp.type}:{Vector3.Angle(cam.transform.forward, lp.transform.position - cam.transform.position):0}deg/{Vector3.Distance(player.transform.position, lp.transform.position):0}m ");
                        Log($"    aiming at {target.type} ({target.name}), lock-on has {(strike.LockedPart != null ? strike.LockedPart.type.ToString() : "nothing")}, striking {strike.IsStriking}, player at {player.transform.position}, candidates {sbp}");
                    }
                    if (strikeWait <= 0f && strike.LockedPart != null && strike.LockedPart.type == target.type) { bot.strikePressed = true; strikesTried++; strikeWait = 0.25f; }
                }
            }
            yield return null;
        }
        Log($"  {slams} slams, {windows} knee windows, {windowsUsed} brought it down, {strikesTried} strikes, {swaps} blade swaps, {hitsWhileHigh} shockwave hits while high, {deaths} deaths, {t:0} s");
        Check(boss.IsDead, $"the bot beats The Tide with lock-on strikes ({t:0} s)");
        Check(hitsWhileHigh == 0, "staying high really avoids the shockwave");
        if (windows > 0) Log($"  knee window success rate: {windowsUsed}/{windows} (the window is {tide.recoverTime:0.0} s; lock-on cooldown is {strike.cooldown:0.0} s)");
        float waited = 0f;
        while (!Cutscene.Playing && waited < 16f) { yield return null; waited += Time.unscaledDeltaTime; }
        if (Cutscene.Playing) Cutscene.SkipNow();
        yield return null;
        Check(mission.Won, "boss mission won");
    }

    // ------------------------------------------------------------------ boss sims: shared bot skills

    /// <summary>
    /// A high place near a point to wait on: a watchtower or bell-tower deck, scaffolding, the wall top,
    /// or failing those a rooftop (found by dropping rays onto the town).
    /// </summary>
    Vector3 FindPerch(Vector3 centre, float minD, float maxD, out float dist)
    {
        Vector3 perch = Vector3.zero; dist = float.MaxValue;
        float score = float.MaxValue;
        foreach (var c in FindObjectsByType<Collider>(FindObjectsSortMode.None))
        {
            if (c.attachedRigidbody != null || !c.enabled) continue;
            if (c.name != "Deck" && c.name != "Cornice" && c.name != "BellTowerDeck" && c.name != "ScaffoldDeck") continue;
            Vector3 top = new Vector3(c.bounds.center.x, c.bounds.max.y + 1.1f, c.bounds.center.z);
            if (top.y > 66f) continue;
            if (Physics.SphereCast(top, 0.6f, Vector3.up, out _, 30f, ~(1 << 2), QueryTriggerInteraction.Ignore)) continue;   // under a roof (a belfry): boxed in
            bool cramped = false;
            foreach (var o in Physics.OverlapSphere(top + Vector3.up * 1.5f, 2.5f, ~(1 << 2), QueryTriggerInteraction.Ignore))
                if (o != c && o.attachedRigidbody == null) { cramped = true; break; }
            if (cramped) continue;   // spires and roofs right beside it: strikes would snag
            float d = Vector2.Distance(new Vector2(top.x, top.z), new Vector2(centre.x, centre.z));
            if (d < minD || d > maxD) continue;
            if (d < score) { score = d; perch = top; }
        }
        if (score == float.MaxValue)
        {
            // Rooftops: drop rays in rings round the centre and take the nearest high, clear landing spot.
            for (float r = minD; r <= maxD && score == float.MaxValue; r += 5f)
                for (int a = 0; a < 360; a += 10)
                {
                    Vector3 p = centre + Quaternion.Euler(0f, a, 0f) * Vector3.forward * r;
                    if (!Physics.Raycast(new Vector3(p.x, 90f, p.z), Vector3.down, out RaycastHit hit, 90f, ~(1 << 2), QueryTriggerInteraction.Ignore)) continue;
                    if (hit.collider.attachedRigidbody != null || hit.normal.y < 0.55f || hit.point.y < 9f || hit.point.y > 50f) continue;
                    Vector3 top = hit.point + Vector3.up * 1.1f;
                    if (Physics.CheckSphere(top + Vector3.up * 0.4f, 0.45f, ~(1 << 2), QueryTriggerInteraction.Ignore)) continue;
                    float s = r - hit.point.y * 0.2f;   // nearer and higher is better
                    if (s < score) { score = s; perch = top; }
                }
        }
        if (score < float.MaxValue) dist = Vector2.Distance(new Vector2(perch.x, perch.z), new Vector2(centre.x, centre.z));
        return perch;
    }

    static Vector3 ClosestOnSegment(Vector3 a, Vector3 b, Vector3 p)
    {
        Vector3 ab = b - a;
        float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 0.0001f));
        return a + ab * t;
    }

    /// <summary>True if a solid, static thing (a house, a tower) lies between two points.</summary>
    static bool Shielded(Vector3 from, Vector3 to)
    {
        Vector3 d = to - from;
        foreach (var h in Physics.RaycastAll(from, d.normalized, d.magnitude, ~(1 << 2), QueryTriggerInteraction.Ignore))
            if (h.collider.attachedRigidbody == null) return true;
        return false;
    }

    /// <summary>
    /// Go for one titan part like a player would: if the lock-on can't reach, hook into the titan and reel in;
    /// in reach, lock on and strike; right next to it with the lock-on recharging, just slash.
    /// </summary>
    void GoForPart(TitanBody boss, TitanPart target, Vector3 hookAt, ref float wait, ref int strikesTried)
    {
        if (target == null || strike.IsStriking) return;
        float reach = strike.range * 0.85f;
        float d = Vector3.Distance(player.transform.position, target.transform.position);
        if (d > reach)
        {
            if (AnyAttached) { Hooks(true); bot.reel = true; Aim(hookAt); }
            else if (AnyFlying) { Hooks(true); Aim(hookAt); }
            else { Aim(hookAt); if (bot.hookLeft) Hooks(false); else if (wait <= 0f) { Hooks(true); wait = 0.4f; } }
            return;
        }
        if (AnyAttached || AnyFlying) { Hooks(false); bot.reel = false; }
        Aim(target.transform.position);
        if (wait <= 0f && Vector3.Distance(player.transform.position + Vector3.up * 1.1f, target.transform.position) < 2.8f) { bot.slashPressed = true; wait = 0.4f; }
        if (wait <= 0f && strike.LockedPart != null && strike.LockedPart.type == target.type && strike.LockedPart.titan == target.titan) { bot.strikePressed = true; strikesTried++; wait = 0.25f; }
    }

    void KeepKit(Blades myBlades, ref int swaps)
    {
        if (gas != null && gas.Fraction < 0.3f) gas.Refill();
        if (myBlades != null && myBlades.Broken)
        {
            if (myBlades.SpareBlades > 0) { bot.swapPressed = true; swaps++; }
            else myBlades.ResetBlades();
        }
    }

    IEnumerator StartBossSim(MissionDirector.MissionType type)
    {
        UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex);
        yield return null; yield return null; yield return null;
        GrabRefs();
        bot = InputReader.Bot = new InputReader.BotControls();
        mission.StartMission(type);
        yield return null;
        Cutscene.SkipNow();
        yield return null;
    }

    IEnumerator EndBossSim()
    {
        Hooks(false); bot.reel = false;
        float waited = 0f;
        while (!Cutscene.Playing && waited < 16f) { yield return null; waited += Time.unscaledDeltaTime; }
        if (Cutscene.Playing) Cutscene.SkipNow();
        yield return null;
        Check(mission.Won, "boss mission won");
        InputReader.StunnedUntil = 0f;
    }

    // ------------------------------------------------------------------ The Weaver

    IEnumerator SimWeaver(bool forest = false)
    {
        Log(forest ? "--- The Weaver in the Greenwake (Act 2-2): cords between the giant trees" : "--- The Weaver: the bot rides a hook to its cord and cuts it mid-swing");
        yield return StartBossSim(forest ? MissionDirector.MissionType.Expedition2 : MissionDirector.MissionType.BossWeaver);
        if (forest)
        {
            for (int k = 0; k < 10 && FindAnyObjectByType<WeaverBoss>() == null; k++) { if (Cutscene.Playing) Cutscene.SkipNow(); yield return null; }
            yield return null; if (Cutscene.Playing) Cutscene.SkipNow(); yield return null;
            var wf = FindAnyObjectByType<WeaverBoss>();
            Check(wf != null && Frontier.Built && wf.AnchorCount >= 6, $"the Weaver hunts in the Greenwake ({(wf != null ? wf.AnchorCount : 0)} tree anchors)");
            if (wf != null && wf.Body != null)
            {
                float off = wf.Body.transform.position.y - Frontier.Height(wf.Body.transform.position);
                Check(Mathf.Abs(off) < 1.5f, $"it stands on the forest floor ({off:0.0} m)");
                yield return Shot("weaver_forest.png", wf.Body.transform.position + new Vector3(-60f, 25f, -70f), wf.Body.transform.position + Vector3.up * 20f);
                var pcam = FindAnyObjectByType<PlayerCamera>(); if (pcam != null) pcam.enabled = true;
            }
        }
        var wv = FindAnyObjectByType<WeaverBoss>();
        if (wv == null || wv.Body == null) { Check(false, "The Weaver spawned"); yield break; }
        var boss = wv.Body;
        var health = player.GetComponent<PlayerHealth>();
        var myBlades = player.GetComponent<Blades>();
        Vector3 perch = FindPerch(boss.transform.position, 18f, 60f, out float pd);
        if (!forest) Check(pd < float.MaxValue, $"a perch exists near the Weaver ({pd:0} m away, {perch.y:0} m up)");
        if (pd < float.MaxValue) Teleport(perch, Vector3.zero);

        int casts = 0, slashes = 0, swaps = 0, strikes = 0, deaths = 0, hits = 0, reperch = 0, cordChases = 0;
        float t = 0f, wait = 0f, hp = health.Health; bool wasDead = false, chasing = false;
        var last = wv.CurrentPhase;
        while (!boss.IsDead && t < 300f)
        {
            float dt = Time.deltaTime; t += dt; wait -= dt;
            KeepKit(myBlades, ref swaps);
            var phase = wv.CurrentPhase;
            if (phase != last) { if (phase == WeaverBoss.Phase.Casting) casts++; last = phase; }
            if (health.IsDead && !wasDead) deaths++;
            wasDead = health.IsDead;
            if (health.Health < hp - 1f) hits++;
            hp = health.Health;
            if (health.IsDead) { Hooks(false); bot.reel = false; yield return null; continue; }

            var cord = wv.Cord;
            if ((phase == WeaverBoss.Phase.Casting || phase == WeaverBoss.Phase.Swinging) && cord != null)
            {
                var cap = cord.GetComponent<CapsuleCollider>();
                Vector3 a = cord.transform.position - cord.transform.forward * cap.height * 0.5f;   // its hand
                Vector3 b = cord.transform.position + cord.transform.forward * cap.height * 0.5f;   // the anchor
                Vector3 me = player.transform.position + Vector3.up * 1.1f;
                Vector3 near = ClosestOnSegment(a, b, me);
                if (!chasing) { chasing = true; cordChases++; }
                if (Vector3.Distance(me, near) < 3.6f)
                {
                    Aim(near);
                    if (wait <= 0f) { bot.slashPressed = true; slashes++; wait = 0.2f; }
                }
                else if (AnyAttached) { Hooks(true); bot.reel = true; Aim(near); }
                else if (AnyFlying) Hooks(true);
                else
                {
                    // Hook the same tower it latched onto, just under its anchor, and reel up the cord.
                    Aim(Vector3.Lerp(b, a, 0.06f) - Vector3.up * 1.2f);
                    if (bot.hookLeft) Hooks(false); else if (wait <= 0f) { Hooks(true); wait = 0.3f; }
                }
            }
            else if (phase == WeaverBoss.Phase.Stunned || phase == WeaverBoss.Phase.Falling)
            {
                chasing = false;
                var nape = LockPart(boss, TitanPart.PartType.Nape);
                Vector3 back = boss.Chest != null ? boss.Chest.position : boss.transform.position + Vector3.up * 2f;
                if (phase == WeaverBoss.Phase.Stunned) GoForPart(boss, nape, back, ref wait, ref strikes);
                else Aim(back);
            }
            else
            {
                chasing = false;
                if (!strike.IsStriking)
                {
                    if (AnyAttached || AnyFlying) { Hooks(false); bot.reel = false; }
                    float far = Vector2.Distance(new Vector2(player.transform.position.x, player.transform.position.z), new Vector2(boss.transform.position.x, boss.transform.position.z));
                    // Dropped to the street or left behind: back up high near the fight (a player would swing back up).
                    if (body.linearVelocity.magnitude < 2f && (player.transform.position.y < 5f || far > 80f))
                    {
                        Vector3 p2 = FindPerch(boss.transform.position, 18f, 60f, out float d2);
                        if (d2 < float.MaxValue) { perch = p2; Teleport(perch, Vector3.zero); reperch++; }
                    }
                    Aim(boss.transform.position + Vector3.up * boss.height * 0.5f);
                }
            }
            yield return null;
        }
        Log($"  {casts} cords cast, {cordChases} chased, {wv.CordsSevered} severed, {slashes} slashes at cords, {strikes} nape strikes, {swaps} blade swaps, {hits} hits taken, {deaths} deaths, {reperch} re-perches, {t:0} s");
        Check(wv.CordsSevered >= wv.napeCutsNeeded, $"the bot severs cords mid-swing with real slashes ({wv.CordsSevered})");
        Check(boss.IsDead, $"the bot beats The Weaver ({t:0} s)");
        yield return EndBossSim();
    }

    // ------------------------------------------------------------------ The Lantern

    /// <summary>A hook point that puts a building between the player and the Lantern's core.</summary>
    bool FindCover(Vector3 core, float titanHeight, out Vector3 hookPoint)
    {
        hookPoint = Vector3.zero;
        Vector3 me = player.transform.position + Vector3.up * 1.1f;
        float best = float.MaxValue;
        for (int yaw = 0; yaw < 360; yaw += 20)
            for (int pitch = -30; pitch <= 20; pitch += 10)
            {
                Vector3 dir = Quaternion.Euler(-pitch, yaw, 0f) * Vector3.forward;
                if (!Physics.Raycast(me, dir, out RaycastHit hit, 60f, ~(1 << 2), QueryTriggerInteraction.Ignore)) continue;
                if (hit.collider.attachedRigidbody != null || hit.normal.y > 0.6f || hit.distance < 6f || hit.distance > 22f) continue;   // the flare comes in under two seconds: only cover you can reach
                Vector3 stand = hit.point + hit.normal * 1.6f;
                // Hidden from the core and from the bloom of light that rises above it.
                if (!Shielded(core, stand) || !Shielded(core + Vector3.up * titanHeight * 0.6f, stand) || !Shielded(core, stand + Vector3.up * 0.9f)) continue;
                if (hit.distance < best) { best = hit.distance; hookPoint = hit.point; }
            }
        return best < float.MaxValue;
    }

    /// <summary>A hook point behind the Lantern, reachable round its side.</summary>
    bool FindFlank(TitanBody boss, out Vector3 hookPoint)
    {
        hookPoint = Vector3.zero;
        Vector3 fwd = boss.transform.forward; fwd.y = 0f; fwd.Normalize();
        Vector3 right = Vector3.Cross(Vector3.up, fwd);
        float side = Vector3.Dot(player.transform.position - boss.transform.position, right) >= 0f ? 1f : -1f;
        Vector3 from = cam.transform.position;
        foreach (float s in new[] { side, -side })
            foreach (float back in new[] { 18f, 28f, 10f })
                foreach (float up in new[] { 10f, 4f, 18f })
                {
                    Vector3 goal = boss.transform.position - fwd * back + right * s * 14f + Vector3.up * up;
                    Vector3 d = goal - from;
                    if (!Physics.Raycast(from, d.normalized, out RaycastHit hit, Mathf.Min(85f, d.magnitude + 25f), ~(1 << 2), QueryTriggerInteraction.Ignore)) continue;
                    if (hit.collider.attachedRigidbody != null || hit.normal.y > 0.6f) continue;
                    if (Vector3.Dot(hit.point - boss.transform.position, fwd) > -4f) continue;   // must be behind it
                    hookPoint = hit.point;
                    return true;
                }
        return false;
    }

    IEnumerator SimLantern()
    {
        Log("--- The Lantern: the bot hides from the flares and strikes from behind while it's dark");
        yield return StartBossSim(MissionDirector.MissionType.BossLantern);
        var ln = FindAnyObjectByType<LanternBoss>();
        if (ln == null || ln.Body == null) { Check(false, "The Lantern spawned"); yield break; }
        var boss = ln.Body;
        var health = player.GetComponent<PlayerHealth>();
        var myBlades = player.GetComponent<Blades>();
        var core = boss.Chest;
        Vector3 perch = FindPerch(boss.transform.position, 25f, 70f, out float pd);
        Check(pd < float.MaxValue, $"a perch exists near the Lantern ({pd:0} m away, {perch.y:0} m up)");
        if (pd < float.MaxValue) Teleport(perch, Vector3.zero);
        float diag = 0f;

        int swaps = 0, strikes = 0, deaths = 0, reperch = 0, coverFound = 0, flanks = 0, windows = 0, windowsUsed = 0;
        float t = 0f, wait = 0f; bool wasDead = false, haveGoal = false;
        Vector3 goal = Vector3.zero;
        var last = ln.CurrentPhase; int cutsAtWindow = 0;
        while (!boss.IsDead && t < 320f)
        {
            float dt = Time.deltaTime; t += dt; wait -= dt;
            KeepKit(myBlades, ref swaps);
            var phase = ln.CurrentPhase;
            if (phase != last)
            {
                if (last == LanternBoss.Phase.Recharge && ln.NapeCuts > cutsAtWindow) windowsUsed++;
                if (phase == LanternBoss.Phase.Recharge) { windows++; cutsAtWindow = ln.NapeCuts; }
                haveGoal = false;
                last = phase;
            }
            if (health.IsDead && !wasDead) deaths++;
            wasDead = health.IsDead;
            bot.move = Vector2.zero;
            if (health.IsDead || InputReader.Stunned) { Hooks(false); bot.reel = false; yield return null; continue; }

            Vector3 fwd = boss.transform.forward; fwd.y = 0f; fwd.Normalize();
            Vector3 rel = player.transform.position - boss.transform.position; rel.y = 0f;
            diag -= dt;
            if (diag <= 0f)
            {
                diag = 2.5f;
                Log($"    t {t:0} {phase}: bot at {player.transform.position:F0} ({rel.magnitude:0} m, {(Vector3.Dot(rel.normalized, fwd) > 0f ? "in front" : "behind")} {Vector3.Dot(rel.normalized, fwd):0.00}), exposed {ln.PlayerExposed()}, hooks {hooks[0].CurrentState}/{hooks[1].CurrentState}, goal {(haveGoal ? goal.ToString("F0") : "none")}, lock {(strike.LockedPart != null ? strike.LockedPart.type.ToString() : "-")}, cuts {ln.NapeCuts}");
            }
            switch (phase)
            {
                case LanternBoss.Phase.Charge:
                    // It's about to flare: get a building between you and the core.
                    if (!ln.PlayerExposed()) { if (AnyAttached) { Hooks(false); bot.reel = false; } break; }
                    if (!haveGoal) { haveGoal = FindCover(core.position, boss.height, out goal); if (haveGoal) coverFound++; }
                    if (haveGoal)
                    {
                        if (AnyAttached) { Hooks(true); bot.reel = true; }
                        else if (AnyFlying) Hooks(true);
                        else { Aim(goal); if (bot.hookLeft) Hooks(false); else if (wait <= 0f) { Hooks(true); wait = 0.25f; } }
                    }
                    else { Hooks(false); Aim(boss.transform.position); bot.move = new Vector2(0f, -1f); }   // back off the edge, out of sight
                    break;
                case LanternBoss.Phase.Recharge:
                {
                    // Dark and slow: go for the nape. The lock-on strike swings round behind it by itself;
                    // if it's out of reach, hook round its flank (or into its back) and reel in first.
                    var nape = LockPart(boss, TitanPart.PartType.Nape);
                    bool behind = Vector3.Dot(rel.normalized, fwd) < -0.25f;
                    float reach = strike.range * 0.85f;
                    bool far = nape != null && Vector3.Distance(player.transform.position, nape.transform.position) > reach;
                    if (far && !behind && !haveGoal && wait <= 0f) { haveGoal = FindFlank(boss, out goal); if (haveGoal) flanks++; else wait = 0.5f; }
                    Vector3 back = boss.NapeTransform != null ? boss.NapeTransform.position - Vector3.up * boss.height * 0.12f : boss.transform.position + Vector3.up * boss.height * 0.7f;
                    GoForPart(boss, nape, far && haveGoal && !behind ? goal : back, ref wait, ref strikes);
                    break;
                }
                default:
                {
                    // Stalking: stay up high at a distance, out of its reach.
                    if (!strike.IsStriking)
                    {
                        if (AnyAttached || AnyFlying) { Hooks(false); bot.reel = false; }
                        float far = rel.magnitude;
                        if (body.linearVelocity.magnitude < 2f && (player.transform.position.y < 5f || far > 85f || far < boss.height * 0.8f))
                        {
                            Vector3 p2 = FindPerch(boss.transform.position, 25f, 70f, out float d2);
                            if (d2 < float.MaxValue) { perch = p2; Teleport(perch, Vector3.zero); reperch++; }
                        }
                        Aim(boss.transform.position + Vector3.up * boss.height * 0.5f);
                    }
                    break;
                }
            }
            yield return null;
        }
        Log($"  {ln.Flares} flares, {ln.PlayerStuns} stunned the bot, {coverFound} dives into cover, {flanks} flanking runs, {windows} dark windows, {windowsUsed} used, {strikes} strikes, {swaps} blade swaps, {deaths} deaths, {reperch} re-perches, {t:0} s");
        Check(boss.IsDead, $"the bot beats The Lantern from behind ({t:0} s)");
        Check(ln.Flares == 0 || ln.PlayerStuns < ln.Flares, $"hiding works: not every flare caught the bot ({ln.PlayerStuns}/{ln.Flares})");
        yield return EndBossSim();
    }

    // ------------------------------------------------------------------ The Hollow

    IEnumerator SimHollow(bool sunken = false)
    {
        Log(sunken ? "--- The Hollow in the Sunken City (Act 3-2)" : "--- The Hollow: the bot baits it into smoke, reads the column and strikes as it reforms");
        yield return StartBossSim(sunken ? MissionDirector.MissionType.Sunken2 : MissionDirector.MissionType.BossHollow);
        if (sunken)
        {
            for (int k = 0; k < 10 && FindAnyObjectByType<HollowBoss>() == null; k++) { if (Cutscene.Playing) Cutscene.SkipNow(); yield return null; }
            yield return null; if (Cutscene.Playing) Cutscene.SkipNow(); yield return null;
            var hs = FindAnyObjectByType<HollowBoss>();
            Check(hs != null && SunkenCity.Built, "Rhea, the Hollow, rises in the Sunken City");
            if (hs != null && hs.Body != null)
            {
                float off = hs.Body.transform.position.y - SunkenCity.Height(hs.Body.transform.position);
                Check(Mathf.Abs(off) < 1.5f, $"it stands on the drowned street, not the water ({off:0.0} m)");
                yield return Shot("hollow_sunken.png", hs.Body.transform.position + new Vector3(-45f, 25f, -50f), hs.Body.transform.position + Vector3.up * 20f);
                var pcam = FindAnyObjectByType<PlayerCamera>(); if (pcam != null) pcam.enabled = true;
            }
        }
        var hw = FindAnyObjectByType<HollowBoss>();
        if (hw == null || hw.Body == null) { Check(false, "The Hollow spawned"); yield break; }
        var boss = hw.Body;
        var health = player.GetComponent<PlayerHealth>();
        var myBlades = player.GetComponent<Blades>();
        Vector3 perch = Vector3.zero; float pd = float.MaxValue;
        if (sunken)
        {
            foreach (var tt in SunkenCity.TowerTops)
            {
                float dd = Vector2.Distance(new Vector2(tt.x, tt.z), new Vector2(boss.transform.position.x, boss.transform.position.z));
                if (dd > 18f && dd < 90f && tt.y > 10f && tt.y < 34f && Mathf.Abs(dd - 30f) < Mathf.Abs(pd - 30f)) { pd = dd; perch = tt + Vector3.up * 1.2f; }
            }
            if (pd == float.MaxValue)
                foreach (var tt in SunkenCity.TowerTops)
                {
                    float dd = Vector2.Distance(new Vector2(tt.x, tt.z), new Vector2(boss.transform.position.x, boss.transform.position.z));
                    if (dd > 15f && dd < 160f && tt.y > 8f && Mathf.Abs(dd - 35f) < Mathf.Abs(pd - 35f)) { pd = dd; perch = tt + Vector3.up * 1.2f; }
                }
        }
        else perch = FindPerch(boss.transform.position, 20f, 55f, out pd);
        Check(pd < float.MaxValue, $"a perch exists near the Hollow ({pd:0} m away, {perch.y:0} m up)");
        if (pd < float.MaxValue) Teleport(perch, Vector3.zero);

        int swaps = 0, strikes = 0, deaths = 0, windows = 0, windowsUsed = 0, hits = 0;
        float t = 0f, wait = 0f, hp = health.Health, diag = 0f; bool wasDead = false;
        var last = hw.CurrentPhase; int cutsAtWindow = 0;
        while (!boss.IsDead && t < 300f)
        {
            float dt = Time.deltaTime; t += dt; wait -= dt; diag -= dt;
            KeepKit(myBlades, ref swaps);
            var phase = hw.CurrentPhase;
            if (phase != last)
            {
                if (last == HollowBoss.Phase.Reform && hw.NapeCuts > cutsAtWindow) windowsUsed++;
                if (phase == HollowBoss.Phase.Reform) { windows++; cutsAtWindow = hw.NapeCuts; }
                if (phase == HollowBoss.Phase.Dissolve || phase == HollowBoss.Phase.Drift) { Hooks(false); bot.reel = false; }
                last = phase;
            }
            if (health.IsDead && !wasDead) deaths++;
            wasDead = health.IsDead;
            if (health.Health < hp - 1f) hits++;
            hp = health.Health;
            if (diag <= 0f)
            {
                diag = 3f;
                Log($"    t {t:0} {phase}: bot at {player.transform.position:F0}, {Vector3.Distance(player.transform.position, boss.transform.position):0} m from it, hooks {hooks[0].CurrentState}/{hooks[1].CurrentState}, lock {(strike.LockedPart != null ? strike.LockedPart.type.ToString() : "-")}, cuts {hw.NapeCuts}");
            }
            if (health.IsDead) { Hooks(false); bot.reel = false; yield return null; continue; }
            Vector3 chest = boss.Chest != null ? boss.Chest.position : boss.transform.position + Vector3.up * boss.height * 0.6f;
            switch (phase)
            {
                case HollowBoss.Phase.Haunt:
                    // Bait it: fly at it (hook into its chest and reel). It melts away before we arrive.
                    if (AnyAttached) { Hooks(true); bot.reel = true; Aim(chest); }
                    else if (AnyFlying) Hooks(true);
                    else { Aim(chest); if (bot.hookLeft) Hooks(false); else if (wait <= 0f) { Hooks(true); wait = 0.35f; } }
                    break;
                case HollowBoss.Phase.Drift:
                {
                    // Read the column (the one with embers) and get close to it before it solidifies.
                    Vector3 col = hw.ReformPoint;
                    float flat = Vector2.Distance(new Vector2(player.transform.position.x, player.transform.position.z), new Vector2(col.x, col.z));
                    if (flat < 20f) { if (AnyAttached || AnyFlying) { Hooks(false); bot.reel = false; } Aim(col + Vector3.up * boss.height * 0.8f); break; }
                    Vector3 aimAt = col + Vector3.up * boss.height * 0.9f;
                    if (AnyAttached) { Hooks(true); bot.reel = true; }
                    else if (AnyFlying) Hooks(true);
                    else { Aim(aimAt); if (bot.hookLeft) Hooks(false); else if (wait <= 0f) { Hooks(true); wait = 0.3f; } }
                    break;
                }
                case HollowBoss.Phase.Reform:
                {
                    var nape = LockPart(boss, TitanPart.PartType.Nape);
                    GoForPart(boss, nape, chest, ref wait, ref strikes);
                    break;
                }
                default:
                    if (AnyAttached || AnyFlying) { Hooks(false); bot.reel = false; }
                    break;
            }
            yield return null;
        }
        Log($"  {hw.Dissolves} dissolves, {hw.Reforms} reforms, {windows} windows, {windowsUsed} used, {strikes} strikes, {hw.Lashes} lashes hit the bot, {hits} hits taken, {swaps} blade swaps, {deaths} deaths, {t:0} s");
        Check(boss.IsDead, $"the bot catches The Hollow as it reforms ({t:0} s)");
        yield return EndBossSim();
    }

    // ------------------------------------------------------------------ The Glass

    /// <summary>A hook point well clear of a line (the Glass's dash), preferably high.</summary>
    bool FindDodge(Vector3 lineA, Vector3 lineB, float titanHeight, out Vector3 hookPoint)
    {
        hookPoint = Vector3.zero;
        Vector3 me = player.transform.position + Vector3.up * 1.1f;
        float best = float.MaxValue;
        for (int yaw = 0; yaw < 360; yaw += 20)
            for (int pitch = 10; pitch <= 60; pitch += 10)
            {
                Vector3 dir = Quaternion.Euler(-pitch, yaw, 0f) * Vector3.forward;
                if (!Physics.Raycast(me, dir, out RaycastHit hit, 70f, ~(1 << 2), QueryTriggerInteraction.Ignore)) continue;
                if (hit.collider.attachedRigidbody != null || hit.distance < 8f) continue;
                Vector3 p = hit.point;
                Vector3 onLine = ClosestOnSegment(new Vector3(lineA.x, p.y, lineA.z), new Vector3(lineB.x, p.y, lineB.z), p);
                float clear = Vector3.Distance(p, onLine);
                bool above = p.y > titanHeight + 3f;
                if (clear < 14f && !above) continue;
                float score = hit.distance - (above ? 15f : 0f);
                if (score < best) { best = score; hookPoint = p; }
            }
        return best < float.MaxValue;
    }

    IEnumerator SimGlass()
    {
        Log("--- The Glass: the bot dodges its dash, cuts a leg while it skids, then the nape");
        yield return StartBossSim(MissionDirector.MissionType.BossGlass);
        var gl = FindAnyObjectByType<GlassBoss>();
        if (gl == null || gl.Body == null) { Check(false, "The Glass spawned"); yield break; }
        var boss = gl.Body;
        var health = player.GetComponent<PlayerHealth>();
        var myBlades = player.GetComponent<Blades>();
        Vector3 perch = FindPerch(player.transform.position, 0f, 40f, out float pd);
        Check(pd < float.MaxValue, $"a perch exists by the market ({pd:0} m away, {perch.y:0} m up)");
        if (pd < float.MaxValue) Teleport(perch, Vector3.zero);

        int swaps = 0, strikes = 0, deaths = 0, dodgeRuns = 0, reperch = 0, skids = 0, skidsUsed = 0;
        float t = 0f, wait = 0f, diag = 0f; bool wasDead = false, haveGoal = false;
        Vector3 goal = Vector3.zero;
        var last = gl.CurrentPhase;
        while (!boss.IsDead && t < 300f)
        {
            float dt = Time.deltaTime; t += dt; wait -= dt; diag -= dt;
            KeepKit(myBlades, ref swaps);
            var phase = gl.CurrentPhase;
            if (phase != last)
            {
                if (phase == GlassBoss.Phase.Skid) skids++;
                if (last == GlassBoss.Phase.Skid && phase == GlassBoss.Phase.Fallen) skidsUsed++;
                haveGoal = false;
                last = phase;
            }
            if (health.IsDead && !wasDead) deaths++;
            wasDead = health.IsDead;
            if (diag <= 0f)
            {
                diag = 3f;
                Log($"    t {t:0} {phase}: bot at {player.transform.position:F0}, {Vector3.Distance(player.transform.position, boss.transform.position):0} m from it, hooks {hooks[0].CurrentState}/{hooks[1].CurrentState}, lock {(strike.LockedPart != null ? strike.LockedPart.type.ToString() : "-")}, cuts {gl.NapeCuts}");
            }
            if (health.IsDead) { Hooks(false); bot.reel = false; yield return null; continue; }
            Vector3 chest = boss.Chest != null ? boss.Chest.position : boss.transform.position + Vector3.up * boss.height * 0.6f;
            switch (phase)
            {
                case GlassBoss.Phase.Volley:
                {
                    // Shards coming: get off the line of fire.
                    if (!haveGoal) { haveGoal = FindDodge(boss.transform.position, player.transform.position, 1000f, out goal); if (haveGoal) dodgeRuns++; }
                    if (haveGoal)
                    {
                        if (AnyAttached) { Hooks(true); bot.reel = true; }
                        else if (AnyFlying) Hooks(true);
                        else { Aim(goal); if (bot.hookLeft) Hooks(false); else if (wait <= 0f) { Hooks(true); wait = 0.2f; } }
                    }
                    break;
                }
                case GlassBoss.Phase.Glint:
                case GlassBoss.Phase.Dash:
                {
                    // Off its line, or up above it.
                    Vector3 me = player.transform.position;
                    Vector3 on = ClosestOnSegment(gl.DashFrom, gl.DashTo, new Vector3(me.x, 0f, me.z));
                    bool inLine = Vector2.Distance(new Vector2(me.x, me.z), new Vector2(on.x, on.z)) < 9f && me.y < boss.height + 1f;
                    if (!inLine && !AnyAttached) break;
                    if (!haveGoal) { haveGoal = FindDodge(gl.DashFrom, gl.DashTo, boss.height, out goal); if (haveGoal) dodgeRuns++; }
                    if (haveGoal)
                    {
                        if (AnyAttached) { Hooks(true); bot.reel = true; }
                        else if (AnyFlying) Hooks(true);
                        else { Aim(goal); if (bot.hookLeft) Hooks(false); else if (wait <= 0f) { Hooks(true); wait = 0.2f; } }
                    }
                    break;
                }
                case GlassBoss.Phase.Skid:
                {
                    // One cut to a leg: whichever is nearer.
                    var l = LockPart(boss, TitanPart.PartType.LegLeft);
                    var r = LockPart(boss, TitanPart.PartType.LegRight);
                    var leg = l == null ? r : r == null ? l : (Vector3.Distance(player.transform.position, l.transform.position) <= Vector3.Distance(player.transform.position, r.transform.position) ? l : r);
                    if (leg != null) GoForPart(boss, leg, leg.transform.position + Vector3.up * 2f, ref wait, ref strikes);
                    break;
                }
                case GlassBoss.Phase.Fallen:
                    GoForPart(boss, LockPart(boss, TitanPart.PartType.Nape), chest, ref wait, ref strikes);
                    break;
                default:
                    // Prowling: wait up high and watch it.
                    if (!strike.IsStriking)
                    {
                        if (AnyAttached || AnyFlying) { Hooks(false); bot.reel = false; }
                        if (body.linearVelocity.magnitude < 2f && player.transform.position.y < 4f)
                        {
                            Vector3 p2 = FindPerch(boss.transform.position, 15f, 60f, out float d2);
                            if (d2 < float.MaxValue) { perch = p2; Teleport(perch, Vector3.zero); reperch++; }
                        }
                        Aim(chest);
                    }
                    break;
            }
            yield return null;
        }
        Log($"  {gl.Volleys} shard volleys, {gl.ShardHits} shards hit, {gl.Dashes} dashes, {gl.DashHits} hit the bot, {dodgeRuns} dodge runs, {skids} skids, {skidsUsed} shattered a leg, {gl.Shatters} shatters, {gl.Dodges} lock-ons dodged, {strikes} strikes, {swaps} blade swaps, {deaths} deaths, {reperch} re-perches, {t:0} s");
        Check(boss.IsDead, $"the bot shatters The Glass ({t:0} s)");
        Check(gl.Dashes == 0 || gl.DashHits < gl.Dashes, $"dodging works: not every dash ran the bot down ({gl.DashHits}/{gl.Dashes})");
        yield return EndBossSim();
    }

    // ------------------------------------------------------------------ The Warden

    IEnumerator SimWarden()
    {
        Log("--- The Warden: the bot baits a block, swings round behind it and strikes the nape");
        yield return StartBossSim(MissionDirector.MissionType.BossWarden);
        var wd = FindAnyObjectByType<WardenBoss>();
        if (wd == null || wd.Body == null) { Check(false, "The Warden spawned"); yield break; }
        var boss = wd.Body;
        var health = player.GetComponent<PlayerHealth>();
        var myBlades = player.GetComponent<Blades>();
        Vector3 perch = FindPerch(boss.transform.position, 25f, 60f, out float pd);
        Check(pd < float.MaxValue, $"a perch exists near the Warden ({pd:0} m away, {perch.y:0} m up)");
        if (pd < float.MaxValue) Teleport(perch, Vector3.zero);

        int swaps = 0, strikes = 0, deaths = 0, flanks = 0, reperch = 0, hits = 0, flankFails = 0;
        float t = 0f, wait = 0f, diag = 0f, hp = health.Health; bool wasDead = false, haveGoal = false;
        Vector3 goal = Vector3.zero;
        var last = wd.CurrentPhase;
        while (!boss.IsDead && t < 300f)
        {
            float dt = Time.deltaTime; t += dt; wait -= dt; diag -= dt;
            KeepKit(myBlades, ref swaps);
            var phase = wd.CurrentPhase;
            if (phase != last) { haveGoal = false; last = phase; }
            if (health.IsDead && !wasDead) deaths++;
            wasDead = health.IsDead;
            if (health.Health < hp - 1f) hits++;
            hp = health.Health;
            Vector3 fwd = boss.transform.forward; fwd.y = 0f; fwd.Normalize();
            Vector3 rel = player.transform.position - boss.transform.position; rel.y = 0f;
            bool behind = Vector3.Dot(rel.normalized, fwd) < -0.25f;
            if (diag <= 0f)
            {
                diag = 3f;
                Log($"    t {t:0} {phase}: bot at {player.transform.position:F0}, {rel.magnitude:0} m, {(behind ? "behind" : "not behind")}, hooks {hooks[0].CurrentState}/{hooks[1].CurrentState}, lock {(strike.LockedPart != null ? strike.LockedPart.type.ToString() : "-")}, cuts {wd.NapeCuts}");
            }
            if (health.IsDead) { Hooks(false); bot.reel = false; yield return null; continue; }
            Vector3 chest = boss.Chest != null ? boss.Chest.position : boss.transform.position + Vector3.up * boss.height * 0.6f;
            switch (phase)
            {
                case WardenBoss.Phase.Guard:
                {
                    // Shields glowing red: it would counter. Hang back and wait for its guard to change.
                    if (wd.CounterStance) { if (AnyAttached || AnyFlying) { Hooks(false); bot.reel = false; } Aim(chest); break; }
                    // Bait: a lock-on strike at a leg (it blocks). Close in first if it's out of reach.
                    var leg = LockPart(boss, TitanPart.PartType.LegLeft) ?? LockPart(boss, TitanPart.PartType.LegRight);
                    if (leg != null) GoForPart(boss, leg, chest, ref wait, ref strikes);
                    if (!strike.IsStriking && body.linearVelocity.magnitude < 2f && player.transform.position.y < 4f && rel.magnitude > 60f)
                    {
                        Vector3 p2 = FindPerch(boss.transform.position, 25f, 60f, out float d2);
                        if (d2 < float.MaxValue) { Teleport(p2, Vector3.zero); reperch++; }
                    }
                    break;
                }
                case WardenBoss.Phase.Block:
                case WardenBoss.Phase.Stagger:
                {
                    var nape = LockPart(boss, TitanPart.PartType.Nape);
                    if (!behind)
                    {
                        // Round its flank to its back while it's planted.
                        if (!haveGoal && wait <= 0f)
                        {
                            haveGoal = FindFlank(boss, out goal);
                            if (haveGoal) { flanks++; flankFails = 0; }
                            else if (++flankFails >= 3)
                            {
                                // No way round from here: climb up somewhere behind it instead.
                                flankFails = 0;
                                Vector3 pb = FindPerch(boss.transform.position - fwd * 30f, 0f, 30f, out float db);
                                if (db < float.MaxValue) { Hooks(false); bot.reel = false; Teleport(pb, Vector3.zero); reperch++; }
                            }
                            else wait = 0.4f;
                        }
                        if (haveGoal)
                        {
                            if (AnyAttached) { Hooks(true); bot.reel = true; }
                            else if (AnyFlying) Hooks(true);
                            else { Aim(goal); if (bot.hookLeft) Hooks(false); else if (wait <= 0f) { Hooks(true); wait = 0.25f; } }
                        }
                        // The lock-on goes round by itself if it's ready.
                        if (strike.LockedPart == nape && nape != null && !strike.IsStriking) { Aim(nape.transform.position); bot.strikePressed = true; strikes++; }
                    }
                    else
                    {
                        if (haveGoal && AnyAttached) { Hooks(false); bot.reel = false; haveGoal = false; }
                        Vector3 back = boss.NapeTransform != null ? boss.NapeTransform.position - fwd * 2f : chest;
                        GoForPart(boss, nape, back, ref wait, ref strikes);
                    }
                    break;
                }
                case WardenBoss.Phase.SlamWindup:
                case WardenBoss.Phase.Bash:
                {
                    // Get out from in front of it.
                    bool inFront = Vector3.Dot(rel.normalized, fwd) > 0.2f && rel.magnitude < boss.height * 1.2f;
                    if (!inFront) { if (AnyAttached || AnyFlying) { Hooks(false); bot.reel = false; } break; }
                    if (!haveGoal) haveGoal = FindDodge(boss.transform.position, boss.transform.position + fwd * boss.height * 1.2f, 1000f, out goal);
                    if (haveGoal)
                    {
                        if (AnyAttached) { Hooks(true); bot.reel = true; }
                        else if (AnyFlying) Hooks(true);
                        else { Aim(goal); if (bot.hookLeft) Hooks(false); else if (wait <= 0f) { Hooks(true); wait = 0.2f; } }
                    }
                    break;
                }
                default:
                    if (AnyAttached || AnyFlying) { Hooks(false); bot.reel = false; }
                    break;
            }
            yield return null;
        }
        Log($"  {wd.Blocks} blocks ({wd.StrikesBlocked} strikes, {wd.HooksBlocked} hooks, {wd.BladesBlocked} blades), {wd.Counters} counters, {flanks} flanking runs, {wd.Bashes} bashes ({wd.BashHits} hit), {wd.SlamHits} slams hit, {strikes} strikes, {hits} hits taken, {swaps} blade swaps, {deaths} deaths, {reperch} re-perches, {t:0} s");
        Check(boss.IsDead, $"the bot baits The Warden and cuts it down from behind ({t:0} s)");
        yield return EndBossSim();
    }

    // ------------------------------------------------------------------ The Burrower

    IEnumerator SimBurrower()
    {
        Log("--- The Burrower: the bot keeps off the streets, hooks high when the cracks spread and cuts it while it's stuck");
        yield return StartBossSim(MissionDirector.MissionType.BossBurrower);
        var bw = FindAnyObjectByType<BurrowerBoss>();
        if (bw == null || bw.Body == null) { Check(false, "The Burrower spawned"); yield break; }
        var boss = bw.Body;
        var health = player.GetComponent<PlayerHealth>();
        var myBlades = player.GetComponent<Blades>();
        Vector3 perch = FindPerch(boss.transform.position, 25f, 60f, out float pd);
        Check(pd < float.MaxValue, $"a perch exists near the Burrower ({pd:0} m away, {perch.y:0} m up)");
        if (pd < float.MaxValue) Teleport(perch, Vector3.zero);

        int swaps = 0, strikes = 0, deaths = 0, climbs = 0, reperch = 0, hits = 0, lodges = 0, lodgesUsed = 0;
        float t = 0f, wait = 0f, diag = 0f, hp = health.Health; bool wasDead = false, haveGoal = false;
        Vector3 goal = Vector3.zero;
        var last = bw.CurrentPhase; int cutsAtLodge = 0;
        while (!boss.IsDead && t < 300f)
        {
            float dt = Time.deltaTime; t += dt; wait -= dt; diag -= dt;
            KeepKit(myBlades, ref swaps);
            var phase = bw.CurrentPhase;
            if (phase != last)
            {
                if (last == BurrowerBoss.Phase.Lodged && bw.NapeCuts > cutsAtLodge) lodgesUsed++;
                if (phase == BurrowerBoss.Phase.Lodged) { lodges++; cutsAtLodge = bw.NapeCuts; }
                haveGoal = false;
                last = phase;
            }
            if (health.IsDead && !wasDead) deaths++;
            wasDead = health.IsDead;
            if (health.Health < hp - 1f) hits++;
            hp = health.Health;
            if (diag <= 0f)
            {
                diag = 3f;
                Log($"    t {t:0} {phase}: bot at {player.transform.position:F0}, hooks {hooks[0].CurrentState}/{hooks[1].CurrentState}, lock {(strike.LockedPart != null ? strike.LockedPart.type.ToString() : "-")}, cuts {bw.NapeCuts}");
            }
            bot.move = Vector2.zero;
            if (health.IsDead) { Hooks(false); bot.reel = false; yield return null; continue; }
            Vector3 chest = boss.Chest != null ? boss.Chest.position : boss.transform.position + Vector3.up * boss.height * 0.4f;
            switch (phase)
            {
                case BurrowerBoss.Phase.Tunnel:
                case BurrowerBoss.Phase.Tell:
                case BurrowerBoss.Phase.Erupt:
                {
                    // Cracks coming: get high, or well clear of them.
                    Vector3 danger = phase == BurrowerBoss.Phase.Tunnel ? new Vector3(player.transform.position.x, 0f, player.transform.position.z) : bw.EruptPoint;
                    bool low = player.transform.position.y < bw.SafeHeight + 1f;
                    bool near = Vector2.Distance(new Vector2(player.transform.position.x, player.transform.position.z), new Vector2(danger.x, danger.z)) < bw.eruptRadius + 2f;
                    if (!(low && near) && !AnyAttached) break;
                    if (!haveGoal) { haveGoal = FindDodge(danger, danger, bw.SafeHeight, out goal); if (haveGoal) climbs++; }
                    if (haveGoal)
                    {
                        if (AnyAttached) { Hooks(true); bot.reel = true; }
                        else if (AnyFlying) Hooks(true);
                        else { Aim(goal); if (bot.hookLeft) Hooks(false); else if (wait <= 0f) { Hooks(true); wait = 0.2f; } }
                    }
                    break;
                }
                case BurrowerBoss.Phase.Lodged:
                {
                    var nape = LockPart(boss, TitanPart.PartType.Nape);
                    // Standing on a ledge right above it: step off the edge first, the strike can't go through the floor.
                    if (nape != null && !strike.IsStriking && body.linearVelocity.magnitude < 3f)
                    {
                        Vector3 toN = nape.transform.position - player.transform.position;
                        if (toN.y < -10f && new Vector2(toN.x, toN.z).magnitude < 30f)
                        {
                            // Jump the rail and walk off the edge towards it.
                            Aim(nape.transform.position); bot.move = new Vector2(0f, 1f);
                            if (wait <= 0f) { bot.jumpPressed = true; wait = 0.5f; }
                            break;
                        }
                    }
                    GoForPart(boss, nape, chest, ref wait, ref strikes);
                    break;
                }
                default:
                    if (!strike.IsStriking)
                    {
                        if (AnyAttached || AnyFlying) { Hooks(false); bot.reel = false; }
                        if (body.linearVelocity.magnitude < 2f && player.transform.position.y < 4f)
                        {
                            Vector3 p2 = FindPerch(boss.transform.position, 20f, 60f, out float d2);
                            if (d2 < float.MaxValue) { Teleport(p2, Vector3.zero); reperch++; }
                        }
                        Aim(chest);
                    }
                    break;
            }
            yield return null;
        }
        Log($"  {bw.Eruptions} eruptions, {bw.EruptHits} hit the bot, {climbs} climbs to safety, {bw.Swipes} swipes, {lodges} times lodged, {lodgesUsed} used, {strikes} strikes, {hits} hits taken, {swaps} blade swaps, {deaths} deaths, {reperch} re-perches, {t:0} s");
        Check(boss.IsDead, $"the bot digs out The Burrower ({t:0} s)");
        Check(bw.Eruptions == 0 || bw.EruptHits < bw.Eruptions, $"hooking high works: not every eruption caught the bot ({bw.EruptHits}/{bw.Eruptions})");
        yield return EndBossSim();
    }

    // ------------------------------------------------------------------ The Mimic

    IEnumerator SimMimic()
    {
        Log("--- The Mimic: the bot reads each copied power and strikes while it changes over");
        yield return StartBossSim(MissionDirector.MissionType.BossMimic);
        var mm = FindAnyObjectByType<MimicBoss>();
        if (mm == null || mm.Body == null) { Check(false, "The Mimic spawned"); yield break; }
        var boss = mm.Body;
        var health = player.GetComponent<PlayerHealth>();
        var myBlades = player.GetComponent<Blades>();
        Vector3 perch = FindPerch(boss.transform.position, 25f, 60f, out float pd);
        Check(pd < float.MaxValue, $"a perch exists near the Mimic ({pd:0} m away, {perch.y:0} m up)");
        if (pd < float.MaxValue) Teleport(perch, Vector3.zero);

        int swaps = 0, strikes = 0, deaths = 0, dodges = 0, reperch = 0, hits = 0, windows = 0, windowsUsed = 0;
        float t = 0f, wait = 0f, diag = 0f, hp = health.Health; bool wasDead = false, haveGoal = false;
        Vector3 goal = Vector3.zero;
        var lastPhase = mm.CurrentPhase; var lastMove = mm.CurrentMove; int cutsAtWindow = 0;
        while (!boss.IsDead && t < 360f)
        {
            float dt = Time.deltaTime; t += dt; wait -= dt; diag -= dt;
            KeepKit(myBlades, ref swaps);
            if (mm.CurrentPhase != lastPhase)
            {
                if (lastPhase == MimicBoss.Phase.Changeover && mm.NapeCuts > cutsAtWindow) windowsUsed++;
                if (mm.CurrentPhase == MimicBoss.Phase.Changeover) { windows++; cutsAtWindow = mm.NapeCuts; }
                lastPhase = mm.CurrentPhase; haveGoal = false;
            }
            if (mm.CurrentMove != lastMove) { lastMove = mm.CurrentMove; haveGoal = false; }
            if (health.IsDead && !wasDead) deaths++;
            wasDead = health.IsDead;
            if (health.Health < hp - 1f) hits++;
            hp = health.Health;
            bot.move = Vector2.zero;
            if (diag <= 0f)
            {
                diag = 3f;
                Log($"    t {t:0} {mm.CurrentPhase}/{mm.CurrentCopy}/{mm.CurrentMove} ({mm.CopyTimeLeft:0}s): bot at {player.transform.position:F0}, {Vector3.Distance(player.transform.position, boss.transform.position):0} m, hooks {hooks[0].CurrentState}/{hooks[1].CurrentState}, lock {(strike.LockedPart != null ? strike.LockedPart.type.ToString() : "-")}, cuts {mm.NapeCuts}");
            }
            if (health.IsDead || InputReader.Stunned) { Hooks(false); bot.reel = false; yield return null; continue; }
            Vector3 chest = boss.Chest != null ? boss.Chest.position : boss.transform.position + Vector3.up * boss.height * 0.6f;
            Vector3 fwd = boss.transform.forward; fwd.y = 0f; fwd.Normalize();
            if (mm.CurrentPhase == MimicBoss.Phase.Changeover)
            {
                GoForPart(boss, LockPart(boss, TitanPart.PartType.Nape), chest, ref wait, ref strikes);
                yield return null;
                continue;
            }
            // Read the copied move and get out of its way.
            bool threatened = false;
            if (mm.CurrentMove == MimicBoss.Move.Windup || mm.CurrentMove == MimicBoss.Move.Active)
            {
                Vector3 me = player.transform.position;
                switch (mm.CurrentCopy)
                {
                    case MimicBoss.Copy.Tide:
                        threatened = me.y - boss.transform.position.y < mm.SafeHeight + 1f;
                        if (threatened && !haveGoal) { haveGoal = FindDodge(me, me, mm.SafeHeight + boss.transform.position.y, out goal); if (haveGoal) dodges++; }
                        break;
                    case MimicBoss.Copy.Lantern:
                        threatened = mm.CurrentMove == MimicBoss.Move.Windup && mm.PlayerExposed();
                        if (threatened && !haveGoal) { haveGoal = FindCover(mm.CorePosition, boss.height, out goal); if (haveGoal) dodges++; }
                        break;
                    case MimicBoss.Copy.Glass:
                    {
                        Vector3 on = ClosestOnSegment(mm.DashFrom, mm.DashTo, new Vector3(me.x, 0f, me.z));
                        threatened = Vector2.Distance(new Vector2(me.x, me.z), new Vector2(on.x, on.z)) < 8f && me.y < boss.height;
                        if (threatened && !haveGoal) { haveGoal = FindDodge(mm.DashFrom, mm.DashTo, boss.height, out goal); if (haveGoal) dodges++; }
                        break;
                    }
                    case MimicBoss.Copy.Hollow:
                        threatened = Vector3.Distance(me, mm.CurrentMove == MimicBoss.Move.Windup ? mm.BlinkPoint : boss.transform.position) < boss.height * 1.1f;
                        if (threatened && !haveGoal) { haveGoal = FindDodge(me, me, 1000f, out goal); if (haveGoal) dodges++; }
                        break;
                }
            }
            if ((threatened || AnyAttached) && haveGoal)
            {
                if (AnyAttached) { Hooks(true); bot.reel = true; }
                else if (AnyFlying) Hooks(true);
                else { Aim(goal); if (bot.hookLeft) Hooks(false); else if (wait <= 0f) { Hooks(true); wait = 0.2f; } }
            }
            else if (mm.CopyTimeLeft < 4f && Vector3.Distance(player.transform.position, chest) > 30f)
            {
                // The copy's about to fade: close in, ready to strike.
                if (AnyAttached) { Hooks(true); bot.reel = true; Aim(chest); }
                else if (AnyFlying) Hooks(true);
                else { Aim(chest); if (bot.hookLeft) Hooks(false); else if (wait <= 0f) { Hooks(true); wait = 0.3f; } }
            }
            else if (!strike.IsStriking)
            {
                if (AnyAttached || AnyFlying) { Hooks(false); bot.reel = false; }
                if (body.linearVelocity.magnitude < 2f && player.transform.position.y < 4f)
                {
                    Vector3 p2 = FindPerch(boss.transform.position, 20f, 60f, out float d2);
                    if (d2 < float.MaxValue) { Teleport(p2, Vector3.zero); reperch++; }
                }
                Aim(chest);
            }
            yield return null;
        }
        Log($"  {mm.CopiesUsed} copies, {mm.MovesDone} copied moves, {mm.PlayerHits} hit the bot, {dodges} dodges, {mm.Changeovers} changeovers, {windowsUsed} used, {strikes} strikes, {hits} hits taken, {swaps} blade swaps, {deaths} deaths, {reperch} re-perches, {t:0} s");
        Check(boss.IsDead, $"the bot breaks The Mimic ({t:0} s)");
        yield return EndBossSim();
    }

    // ------------------------------------------------------------------ The Sovereign

    IEnumerator SimSovereign(MissionDirector.MissionType type = MissionDirector.MissionType.BossSovereign)
    {
        Log($"--- The Sovereign ({type}): the bot survives the swarm, cuts the swollen sac, then the nape");
        if (type == MissionDirector.MissionType.LastLight) LastLight.TestChoice = 1;
        yield return StartBossSim(type);
        for (int i = 0; i < 6; i++) { if (Cutscene.Playing) Cutscene.SkipNow(); yield return null; }   // story missions: a scene before its own entrance
        var sv = FindAnyObjectByType<SovereignBoss>();
        if (type == MissionDirector.MissionType.Hearts && sv != null)
        {
            Check(Bonefields.Built && Mathf.Abs(sv.Body.transform.position.y - Bonefields.Height(sv.Body.transform.position)) < 1.5f, "it wakes in the ribs of the First, standing on the ash");
            yield return Shot("hearts_sovereign.png", sv.Body.transform.position + new Vector3(-50f, 25f, -70f), sv.Body.transform.position + Vector3.up * 30f);
        }
        if (sv == null || sv.Body == null) { Check(false, "The Sovereign spawned"); yield break; }
        var boss = sv.Body;
        var health = player.GetComponent<PlayerHealth>();
        var myBlades = player.GetComponent<Blades>();
        Vector3 perch = FindPerch(boss.transform.position, 35f, 70f, out float pd);
        Check(pd < float.MaxValue, $"a perch exists near the Sovereign ({pd:0} m away, {perch.y:0} m up)");
        if (pd < float.MaxValue) Teleport(perch, Vector3.zero);

        int swaps = 0, strikes = 0, deaths = 0, dodges = 0, reperch = 0, hits = 0, grabs = 0, sacWindows = 0, kneels = 0, preyHunted = 0;
        TitanBody lastPrey = null; float sinceKill = 0f, lockTime = 0f, lockBlockedUntil = 0f, diveStall = 0f, kneelBest = float.MaxValue; int stalls = 0, lastSwarm = 0, noPerch = 0, staged = 0; bool wasStriking = false;
        float t = 0f, wait = 0f, diag = 0f, hp = health.Health; bool wasDead = false, wasHeld = false, haveGoal = false;
        Vector3 goal = Vector3.zero;
        var last = sv.CurrentPhase;
        while (!boss.IsDead && sv.CurrentPhase != SovereignBoss.Phase.Flee && !sv.Fled && !mission.Lost && t < 600f)
        {
            float dt = Time.deltaTime; t += dt; wait -= dt; diag -= dt;
            KeepKit(myBlades, ref swaps);
            if (sv.CurrentPhase != last)
            {
                if (sv.CurrentPhase == SovereignBoss.Phase.Tone)
                {
                    sacWindows++;
                    // Get into position while it winds up: just outside the blast, inside lock-on range of the sac.
                    float ds = Vector3.Distance(player.transform.position, sv.Sac.transform.position);
                    if ((ds < sv.toneBlastRadius + 1f || ds > sv.Sac.maxLockRange - 2f) && !strike.IsStriking)
                    {
                        Vector3 best = Vector3.zero; float bestErr = float.MaxValue;
                        foreach (float r in new[] { 26f, 30f, 34f })
                        {
                            Vector3 ps = FindPerch(sv.Sac.transform.position, r - 4f, r + 4f, out float dps);
                            if (dps == float.MaxValue) continue;
                            float d3 = Vector3.Distance(ps, sv.Sac.transform.position);
                            float err = Mathf.Abs(d3 - (sv.toneBlastRadius + sv.Sac.maxLockRange) * 0.5f);
                            if (err < bestErr) { bestErr = err; best = ps; }
                        }
                        if (bestErr < 6f) { Hooks(false); bot.reel = false; Teleport(best, Vector3.zero); reperch++; staged++; }
                    }
                }
                if (sv.CurrentPhase == SovereignBoss.Phase.Kneel) kneels++;
                if (sv.CurrentPhase == SovereignBoss.Phase.Kneel)
                {
                    kneelBest = float.MaxValue; diveStall = 0f;
                    // Far off finishing the last lost titan: head straight back up near it.
                    if (Vector3.Distance(player.transform.position, boss.transform.position) > 55f && !strike.IsStriking)
                    {
                        Hooks(false); bot.reel = false;
                        Vector3 pk = FindPerch(boss.transform.position, 20f, 45f, out float dk2);
                        if (dk2 < float.MaxValue) { Teleport(pk, Vector3.zero); reperch++; }
                    }
                }
                if (sv.CurrentPhase == SovereignBoss.Phase.Shaken) { sinceKill = 0f; lastSwarm = sv.Swarm.Count; lockTime = 0f; lockBlockedUntil = 0f; }
                last = sv.CurrentPhase; haveGoal = false;
            }
            if (health.IsDead && !wasDead) deaths++;
            wasDead = health.IsDead;
            if (health.IsHeld && !wasHeld) grabs++;
            wasHeld = health.IsHeld;
            if (health.Health < hp - 1f) hits++;
            hp = health.Health;
            bot.move = Vector2.zero;
            if (diag <= 0f)
            {
                diag = 3f;
                Log($"    t {t:0} {sv.CurrentPhase}: bot at {player.transform.position:F0}, {Vector3.Distance(player.transform.position, boss.transform.position):0} m, swarm {sv.Swarm.Count}{(sv.HoldBroken ? " (lost)" : "")}, hooks {hooks[0].CurrentState}/{hooks[1].CurrentState}, lock {(strike.LockedPart != null ? strike.LockedPart.type.ToString() : "-")}, cuts {sv.NapeCuts}, hp {health.Health:0}");
            }
            if (wasStriking && !strike.IsStriking) Log($"      strike ({sv.CurrentPhase}) ended: {strike.LastEnd} ({strike.climbs} climbs), blades say \"{myBlades.LastMessage}\"");
            wasStriking = strike.IsStriking;
            if (health.IsDead) { Hooks(false); bot.reel = false; yield return null; continue; }
            // Grabbed by a swarm titan: slash free.
            if (health.IsHeld) { Hooks(false); if (wait <= 0f) { bot.slashPressed = true; wait = 0.12f; } yield return null; continue; }
            Vector3 chest = boss.Chest != null ? boss.Chest.position : boss.transform.position + Vector3.up * boss.height * 0.6f;
            if (sv.CurrentPhase == SovereignBoss.Phase.Tone)
            {
                // Out of the blast, then in the moment it booms.
                float dTone = Vector3.Distance(player.transform.position, sv.Sac.transform.position);
                if (dTone < sv.toneBlastRadius + 1f && !haveGoal) { haveGoal = FindDodge(sv.Sac.transform.position, sv.Sac.transform.position, 1000f, out goal); if (haveGoal) dodges++; }
                if (haveGoal && dTone < sv.toneBlastRadius + 1f)
                {
                    if (AnyAttached) { Hooks(true); bot.reel = true; }
                    else if (AnyFlying) Hooks(true);
                    else { Aim(goal); if (bot.hookLeft) Hooks(false); else if (wait <= 0f) { Hooks(true); wait = 0.2f; } }
                }
                else if (AnyAttached || AnyFlying) { Hooks(false); bot.reel = false; }
                yield return null; continue;
            }
            if (sv.SacExposed && sv.Sac != null)
            {
                // The ring's on the swollen sac: strike now.
                if (strike.LockedPart == sv.Sac && !strike.IsStriking && wait <= 0f) { Hooks(false); bot.reel = false; Aim(sv.Sac.transform.position); bot.strikePressed = true; strikes++; wait = 0.3f; yield return null; continue; }
                float dSac = Vector3.Distance(player.transform.position, sv.Sac.transform.position);
                if (dSac > sv.Sac.maxLockRange * 0.85f && !strike.IsStriking)
                {
                    // Dive in: hook into its chest and reel. Hooked but not moving (caught on our own perch): let go and fire again.
                    if (AnyAttached && body.linearVelocity.magnitude < 3f) diveStall += dt; else diveStall = 0f;
                    if (diveStall > 0.5f) { diveStall = 0f; Hooks(false); bot.reel = false; wait = 0.1f; }
                    else if (AnyAttached) { Hooks(true); bot.reel = true; Aim(sv.Sac.transform.position); }
                    else if (AnyFlying) Hooks(true);
                    else { Aim(chest); if (bot.hookLeft) Hooks(false); else if (wait <= 0f) { Hooks(true); wait = 0.3f; } }
                }
                else GoForPart(boss, sv.Sac, chest, ref wait, ref strikes);
                yield return null; continue;
            }
            if (sv.CurrentPhase == SovereignBoss.Phase.Kneel)
            {
                var kn = LockPart(boss, TitanPart.PartType.Nape);
                // The ring's already on its nape (it reaches 80 m): go now.
                if (kn != null && strike.LockedPart == kn && !strike.IsStriking && wait <= 0f) { Hooks(false); bot.reel = false; bot.strikePressed = true; strikes++; wait = 0.3f; yield return null; continue; }
                // Not getting any closer (snagged, or swinging to and fro): let go and climb back up near it.
                float dk = kn != null ? Vector3.Distance(player.transform.position, kn.transform.position) : 0f;
                if (dk < kneelBest - 2f) { kneelBest = dk; diveStall = 0f; } else diveStall += dt;
                if (diveStall > 1.5f)
                {
                    diveStall = 0f; kneelBest = float.MaxValue; Hooks(false); bot.reel = false;
                    Vector3 p3 = FindPerch(boss.transform.position, 20f, 45f, out float d3);
                    if (d3 < float.MaxValue) { Teleport(p3, Vector3.zero); reperch++; }
                    yield return null; continue;
                }
                if (kn != null && Vector3.Distance(player.transform.position, kn.transform.position) < strike.range * 0.9f && !AnyAttached) Aim(kn.transform.position);
                else GoForPart(boss, kn, chest, ref wait, ref strikes);
                yield return null; continue;
            }
            if (sv.CurrentPhase == SovereignBoss.Phase.Shaken)
            {
                // Its hold is broken: hunt down the lost swarm, nearest first.
                // Progress is measured in kills: none for 6 s and the bot climbs back up near the next one.
                if (sv.Swarm.Count < lastSwarm) sinceKill = 0f; else sinceKill += dt;
                lastSwarm = sv.Swarm.Count;
                TitanBody prey = null; float pd2 = float.MaxValue;
                foreach (var s in sv.Swarm) { if (s == null || s.IsDead) continue; float d = Vector3.Distance(s.transform.position, player.transform.position); if (d < pd2) { pd2 = d; prey = s; } }
                if (prey == null) { yield return null; continue; }
                if (prey != lastPrey) { lastPrey = prey; preyHunted++; }
                if (sinceKill > 4f)
                {
                    sinceKill = 2f; stalls++;
                    Hooks(false); bot.reel = false;
                    Vector3 p2 = FindPerch(prey.transform.position, 10f, 45f, out float d2);
                    if (d2 < float.MaxValue) { Teleport(p2, Vector3.zero); reperch++; }
                    else noPerch++;
                    yield return null; continue;
                }
                // Whichever lost titan the lock-on ring is already on is fair game: strike it (for a couple of seconds; then hunt properly).
                bool lockedLost = strike.LockedPart != null && strike.LockedPart.type == TitanPart.PartType.Nape && strike.LockedPart.titan != null && strike.LockedPart.titan != boss && !strike.LockedPart.titan.IsDead;
                if (!strike.IsStriking && lockedLost && t > lockBlockedUntil)
                {
                    lockTime += dt;
                    if (lockTime > 2f) { lockTime = 0f; lockBlockedUntil = t + 3f; }
                    if (wait <= 0f) { if (AnyAttached || AnyFlying) { Hooks(false); bot.reel = false; } bot.strikePressed = true; strikes++; wait = 0.3f; }
                    yield return null; continue;
                }
                if (strike.IsStriking) lockTime = 0f;
                var pn = LockPart(prey, TitanPart.PartType.Nape);
                if (pn == null) { yield return null; continue; }
                float dn = Vector3.Distance(player.transform.position, pn.transform.position);
                if (diag >= 2.999f) Log($"      prey {prey.name} {dn:0} m, lock on {(strike.LockedPart != null && strike.LockedPart.titan != null ? strike.LockedPart.titan.name : "-")}, since kill {sinceKill:0.0} s");
                if (dn < strike.range * 0.55f && !strike.IsStriking)
                {
                    // In range: drop the hooks, put the ring on its nape, strike.
                    if (AnyAttached || AnyFlying) { Hooks(false); bot.reel = false; }
                    Aim(pn.transform.position);
                    if (wait <= 0f && strike.LockedPart == pn) { bot.strikePressed = true; strikes++; wait = 0.3f; }
                }
                else
                {
                    Vector3 pc = prey.Head != null ? prey.Head.position + Vector3.up * 2f : prey.transform.position + Vector3.up * prey.height;
                    GoForPart(prey, pn, pc, ref wait, ref strikes);
                }
                yield return null; continue;
            }
            // Keep clear of the swarm: if a titan's close, hook away from it.
            TitanBody nearest = null; float nd = float.MaxValue;
            foreach (var s in sv.Swarm) { if (s == null || s.IsDead) continue; float d = Vector3.Distance(s.transform.position, player.transform.position); if (d < nd) { nd = d; nearest = s; } }
            if (nearest != null && nd < nearest.height * 1.6f && !sv.HoldBroken)
            {
                if (!haveGoal) { haveGoal = FindDodge(nearest.transform.position, player.transform.position, 1000f, out goal); if (haveGoal) dodges++; }
                if (haveGoal)
                {
                    if (AnyAttached) { Hooks(true); bot.reel = true; }
                    else if (AnyFlying) Hooks(true);
                    else { Aim(goal); if (bot.hookLeft) Hooks(false); else if (wait <= 0f) { Hooks(true); wait = 0.2f; } }
                }
                yield return null; continue;
            }
            haveGoal = false;
            if (!strike.IsStriking)
            {
                if (AnyAttached || AnyFlying) { Hooks(false); bot.reel = false; }
                if (body.linearVelocity.magnitude < 2f && (player.transform.position.y < 4f || Vector3.Distance(player.transform.position, boss.transform.position) > 90f))
                {
                    Vector3 p2 = FindPerch(boss.transform.position, 35f, 70f, out float d2);
                    if (d2 < float.MaxValue) { Teleport(p2, Vector3.zero); reperch++; }
                }
                Aim(chest);
            }
            yield return null;
        }
        Log($"  {sv.Tones} tones ({sv.ToneHits} blasts hit the bot), {sv.Summoned} titans called, {sacWindows} sac windows ({staged} staged), {sv.SacCuts} sac cuts, {kneels} kneels, {preyHunted} lost titans hunted ({stalls} stalls, {noPerch} with no perch), {strikes} strikes, {dodges} dodges from the swarm, {grabs} grabs, {sv.SwatHits} swats hit, {hits} hits taken, {swaps} blade swaps, {deaths} deaths, {reperch} re-perches, {t:0} s");
        if (type == MissionDirector.MissionType.Hearts)
        {
            Check(sv.NapeCuts == 1 && sv.CurrentPhase == SovereignBoss.Phase.Flee, $"one deep cut and it tears free ({sv.CurrentPhase}, cuts {sv.NapeCuts})");
            float t2 = 0f; Vector3 p0 = boss.transform.position; bool shot = false;
            while (!sv.Fled && t2 < 15f) { t2 += Time.deltaTime; if (!shot && t2 > 5f) { shot = true; yield return Shot("hearts_flee.png", boss.transform.position + new Vector3(70f, 25f, 20f), boss.transform.position + Vector3.up * 25f); } yield return null; }
            Vector3 p1 = boss.transform.position;
            Log($"  it ran {Vector3.Distance(p0, p1):0} m north-ish ({p1 - p0}), ground gap {p1.y - Bonefields.Height(p1):0.0}");
            Check(sv.Fled && Flat(p1 - p0).magnitude > 40f && Mathf.Abs(p1.y - Bonefields.Height(p1)) < 1.5f, "it runs (out between the ribs, then north) on its feet, not floating or sinking");
        }
        else Check(boss.IsDead, $"the bot brings down The Sovereign ({t:0} s)");
        if (type != MissionDirector.MissionType.BossSovereign)
        {
            float rt = 0f; int skipped = 0;
            while (!mission.Won && rt < 40f) { if (Cutscene.Playing) { Cutscene.SkipNow(); skipped++; } yield return null; rt += Time.unscaledDeltaTime; }
            var ll = FindAnyObjectByType<LastLight>();
            Log($"  story scenes skipped {skipped}{(ll != null ? ", ending: " + ll.Ending : "")}, result: {mission.ResultExtra}");
            Check(mission.Won, "the story mission completes");
            if (ll != null) Check(ll.Ending == StoryAct5.ChoiceTell, "the ending choice is made and played");
            InputReader.StunnedUntil = 0f;
            yield break;
        }
        yield return EndBossSim();
    }

    // ------------------------------------------------------------------ walls, camera and rubble

    IEnumerator WallAndRubbleTest()
    {
        Log($"Walls, camera and rubble {System.DateTime.Now:yyyy-MM-dd HH:mm}");
        GrabRefs();
        bot = InputReader.Bot = new InputReader.BotControls();
        mission.StartMission(MissionDirector.MissionType.Training);
        yield return null;
        Cutscene.SkipNow();
        yield return null;
        Time.timeScale = 1f;
        foreach (var t in FindObjectsByType<TitanBody>(FindObjectsSortMode.None)) if (!t.isDummy) t.gameObject.SetActive(false);

        // House walls, away from the edge of the world.
        var walls = new List<Collider>();
        foreach (var c in FindObjectsByType<Collider>(FindObjectsSortMode.None))
            if (c.name == "Walls" && c.attachedRigidbody == null && c.enabled && c.bounds.size.y > 4f && new Vector2(c.bounds.center.x, c.bounds.center.z).magnitude < 260f) walls.Add(c);
        Check(walls.Count >= 10, $"houses to test against ({walls.Count})");
        int stuckInAir = 0, tested = 0, camInside = 0, camTooClose = 0, camChecks = 0;
        float worstClear = 99f;
        for (int i = 0; i < walls.Count && tested < 12; i += Mathf.Max(1, walls.Count / 12))
        {
            Collider w = walls[i];
            Bounds b = w.bounds;
            var box = w as BoxCollider;
            if (box == null) continue;
            // Try each side of the (possibly rotated) house; use the first that opens onto a street.
            Transform bt = box.transform;
            Vector3 centre = bt.TransformPoint(box.center);
            Vector3 half = Vector3.Scale(box.size, bt.lossyScale) * 0.5f;
            Vector3 n = Vector3.zero, face = Vector3.zero;
            foreach (var (axis, ext) in new[] { (bt.right, half.x), (-bt.right, half.x), (bt.forward, half.z), (-bt.forward, half.z) })
            {
                Vector3 a = new Vector3(axis.x, 0f, axis.z).normalized;
                Vector3 f = centre + a * (ext + 0.45f);
                f.y = b.min.y;
                if (Physics.CheckSphere(f + Vector3.up * 1.2f, 0.4f, ~(1 << 2), QueryTriggerInteraction.Ignore)) continue;
                if (Physics.CheckSphere(f + Vector3.up * 3.6f, 0.4f, ~(1 << 2), QueryTriggerInteraction.Ignore)) continue;
                n = a; face = f; break;
            }
            if (n == Vector3.zero) continue;
            tested++;
            float yaw = Mathf.Atan2(-n.x, -n.z) * Mathf.Rad2Deg;   // facing the wall

            // 1) In the air, pushing into the wall: you should slide down it, not hang there.
            Vector3 air = new Vector3(face.x, b.min.y + 3.5f, face.z);
            Teleport(air, Vector3.zero);
            pcam.SetYaw(yaw, 5f);
            bot.move = new Vector2(0f, 1f);
            yield return new WaitForSeconds(0.7f);
            float drop = air.y - player.transform.position.y;
            if (drop < 1.2f) { stuckInAir++; Log($"    stuck on {w.transform.parent?.name}/{w.name}: dropped only {drop:0.0} m in 0.7 s (grounded {player.Grounded})"); }

            // 2) Standing against it, turning the camera all the way round: the lens never goes inside it.
            Vector3 ground = new Vector3(face.x, b.min.y + 0.1f, face.z);
            Teleport(ground, Vector3.zero);
            yield return new WaitForSeconds(0.3f);
            for (int k = 0; k < 16; k++)
            {
                bot.move = new Vector2(0f, k % 2 == 0 ? 1f : 0f);
                pcam.SetYaw(yaw + k * 22.5f, -10f + (k % 4) * 15f);
                yield return null; yield return null; yield return null;
                Vector3 cp = cam.transform.position;
                camChecks++;
                float clear = 99f;
                foreach (var o in Physics.OverlapSphere(cp, 0.5f, ~(1 << 2), QueryTriggerInteraction.Ignore))
                {
                    if (o.attachedRigidbody != null) continue;
                    Vector3 q = o is MeshCollider mc && !mc.convex ? o.bounds.ClosestPoint(cp) : o.ClosestPoint(cp);
                    clear = Mathf.Min(clear, Vector3.Distance(q, cp));
                }
                worstClear = Mathf.Min(worstClear, clear);
                if (clear < 0.0001f) camInside++;
                else if (clear < 0.12f) camTooClose++;
            }
            bot.move = Vector2.zero;
        }
        Log($"  {tested} walls tested; camera checks {camChecks}, worst clearance {worstClear:0.00} m");
        Check(tested >= 8 && stuckInAir == 0, $"pushing into a wall in mid-air, you slide down it ({stuckInAir} of {tested} held you up)");
        Check(camInside == 0, $"the camera never ends up inside a wall ({camInside} of {camChecks})");
        Check(camTooClose == 0, $"the camera never gets close enough to a wall to see inside ({camTooClose} of {camChecks} under 0.12 m)");

        // 3) Rubble: collapse some houses, then land on the heaps and walk across them.
        var houses = new List<Crushable>();
        foreach (var c in FindObjectsByType<Crushable>(FindObjectsSortMode.None)) if (!c.Crushed && c.name.Contains("House") && c.WorldBounds.center.magnitude < 260f) houses.Add(c);
        int landed = 0, sankIn = 0, walkedIn = 0, mounds = 0;
        for (int i = 0; i < houses.Count && mounds < 6; i += Mathf.Max(1, houses.Count / 6))
        {
            var hs = houses[i];
            Vector3 c0 = hs.WorldBounds.center;
            hs.Crush(c0 + Vector3.forward * 20f);
            yield return null;
            Physics.SyncTransforms();
            MeshCollider mound = null;
            foreach (var m in hs.GetComponentsInChildren<MeshCollider>()) if (m.name == "RubbleMound") mound = m;
            if (mound == null) { Log($"    {hs.name}: no rubble mound"); continue; }
            mounds++;
            Bounds mb = mound.bounds;
            // Drop onto the top of the heap.
            Teleport(new Vector3(mb.center.x, mb.max.y + 2f, mb.center.z), Vector3.zero);
            bot.move = Vector2.zero;
            yield return new WaitForSeconds(1f);
            Vector3 pp = player.transform.position;
            if (pp.y > mb.min.y + mb.size.y * 0.4f) landed++;
            else { sankIn++; Log($"    fell through the heap at {hs.name}: player at {pp.y:0.0} m, heap {mb.min.y:0.0}-{mb.max.y:0.0} m"); }
            // Walk across it from one side to the other.
            Vector3 dir = new Vector3(1f, 0f, 0f);
            Vector3 start = new Vector3(mb.center.x, mb.min.y + 0.1f, mb.center.z) - dir * (mb.extents.x + 3f);
            if (Physics.CheckSphere(start + Vector3.up, 0.4f, ~(1 << 2), QueryTriggerInteraction.Ignore)) continue;
            Teleport(start, Vector3.zero);
            pcam.SetYaw(90f, 5f);
            bot.move = new Vector2(0f, 1f);
            bool inside = false;
            for (float t = 0f; t < 3f; t += Time.deltaTime)
            {
                Vector3 feet = player.transform.position + Vector3.up * 0.5f;
                if ((mound.ClosestPoint(feet) - feet).sqrMagnitude < 0.0001f) inside = true;
                yield return null;
            }
            bot.move = Vector2.zero;
            if (inside) { walkedIn++; Log($"    walked into the heap at {hs.name}"); }
        }
        Check(mounds >= 3, $"collapsed houses leave rubble heaps ({mounds})");
        Check(sankIn == 0, $"you land on rubble instead of falling through it ({landed} landed, {sankIn} fell in)");
        Check(walkedIn == 0, $"you walk over rubble instead of through it ({walkedIn} walked into a heap)");
        InputReader.Bot = null;
    }

    // ------------------------------------------------------------------ character model shots

    IEnumerator CharacterShots()
    {
        Log($"Character shots {System.DateTime.Now:yyyy-MM-dd HH:mm}");
        GrabRefs();
        bot = InputReader.Bot = new InputReader.BotControls();
        mission.StartMission(MissionDirector.MissionType.Training);
        yield return null;
        Cutscene.SkipNow();
        yield return null;
        Time.timeScale = 1f;
        foreach (var t in FindObjectsByType<TitanBody>(FindObjectsSortMode.None)) t.gameObject.SetActive(false);
        var visual = player.transform.Find("Visual");
        var model = visual != null ? visual.Find("CharacterModel") : null;
        Check(model != null, "the character model is on the player");
        int skinned = model != null ? model.GetComponentsInChildren<SkinnedMeshRenderer>().Length : 0;
        Check(skinned > 0, $"it has skinned meshes ({skinned})");
        if (model != null)
        {
            var b = new Bounds(model.position, Vector3.zero);
            foreach (var r in model.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
            Log($"  model height {b.size.y:0.00} m, feet at {b.min.y - player.transform.position.y:0.00} m from the player's feet");
            foreach (var r in model.GetComponentsInChildren<Renderer>()) if (r.bounds.size.y > 2.5f) Log($"    oversized: {r.name} {r.bounds.size} at {r.bounds.center}");
        }
        Vector3 spot = new Vector3(0f, 0f, 40f);
        Teleport(spot + Vector3.up * 0.2f, Vector3.zero);
        yield return new WaitForSeconds(0.8f);
        // The old block body must be gone, not just hidden (the camera re-shows hidden body parts).
        var rigT = visual != null ? visual.Find("Rig") : null;
        int leftover = 0;
        if (rigT != null) foreach (var r in rigT.GetComponentsInChildren<Renderer>(true)) leftover++;
        Check(leftover == 0, $"no block-body parts left on the old rig ({leftover})");
        Transform pt = player.transform;
        Vector3 fwd = visual != null ? visual.forward : pt.forward;
        yield return Shot("char_front.png", pt.position + fwd * 2.6f + Vector3.up * 1.4f, pt.position + Vector3.up * 1.0f);
        yield return Shot("char_side.png", pt.position + Vector3.Cross(Vector3.up, fwd) * 2.6f + Vector3.up * 1.3f, pt.position + Vector3.up * 1.0f);
        yield return Shot("char_back.png", pt.position - fwd * 2.6f + Vector3.up * 1.5f, pt.position + Vector3.up * 1.1f);
        yield return Shot("char_face.png", pt.position + fwd * 0.9f + Vector3.up * 1.55f, pt.position + Vector3.up * 1.5f);
        // Running.
        pcam.SetYaw(0f, 5f);
        bot.move = new Vector2(0f, 1f);
        yield return new WaitForSeconds(0.9f);
        fwd = visual.forward;
        {
            Vector3 foot = player.transform.position;
            foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                var bb = r.bounds; if (bb.size.x > 400f) { }
                if (foot.x < bb.min.x || foot.x > bb.max.x || foot.z < bb.min.z || foot.z > bb.max.z || bb.max.y < foot.y - 1.2f || bb.min.y > foot.y + 0.3f) continue;
                var m = r.sharedMaterial;
                Log($"    under the feet: {r.name} ({r.transform.parent?.name}) mat {m?.name} layer {(m != null && m.HasProperty("_SurfaceId") ? m.GetFloat("_SurfaceId") : -1)} colour {(m != null && m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor").ToString() : "")} top {bb.max.y:0.00}");
            }
        }
        yield return Shot("char_run.png", pt.position + Vector3.Cross(Vector3.up, fwd) * 3f + Vector3.up * 1.3f + fwd * 0.6f, pt.position + Vector3.up * 1.0f);
        bot.move = Vector2.zero;
        // Flying fast through the air.
        Teleport(spot + new Vector3(0f, 25f, 0f), new Vector3(0f, 4f, 32f));
        yield return new WaitForSeconds(0.35f);
        Time.timeScale = 0f;   // hold the moment still while the camera is placed and the picture taken
        fwd = visual.forward;
        yield return Shot("char_fly.png", pt.position + Vector3.Cross(Vector3.up, fwd) * 3.5f + Vector3.up * 0.8f, pt.position + Vector3.up * 1.0f);
        Time.timeScale = 1f;
        // Swinging on the ropes: hook a house and hang from it.
        var hooksAll = player.GetComponentsInChildren<GrappleHook>();
        bool hooked = false;
        for (int tryYaw = 0; tryYaw < 8 && !hooked; tryYaw++)
        {
            Teleport(spot + new Vector3(0f, 10f, 0f), Vector3.zero);
            pcam.SetYaw(tryYaw * 45f, -25f);
            yield return null;
            bot.hookLeft = bot.hookRight = true;
            yield return new WaitForSeconds(0.9f);
            foreach (var h in hooksAll) if (h.IsAttached) hooked = true;
            if (!hooked) { bot.hookLeft = bot.hookRight = false; yield return new WaitForSeconds(0.3f); }
        }
        Check(hooked, "a hook caught a house for the swing shot");
        if (hooked)
        {
            yield return new WaitForSeconds(0.5f);
            Time.timeScale = 0f;
            fwd = visual.forward;
            yield return Shot("char_swing.png", pt.position + Vector3.Cross(Vector3.up, fwd) * 4f + Vector3.up * 0.5f - fwd * 1f, pt.position + Vector3.up * 1.0f);
            Time.timeScale = 1f;
        }
        bot.hookLeft = bot.hookRight = false;
        // Blades stay in the hilts until they're used.
        Teleport(spot + Vector3.up * 0.2f, Vector3.zero);
        yield return new WaitForSeconds(0.6f);
        Check(!Blades.Drawn, "blades are sheathed while not fighting");
        bot.slashPressed = true;
        yield return new WaitForSeconds(0.1f);
        Time.timeScale = 0f;
        fwd = visual.forward;
        yield return Shot("char_slash.png", pt.position + fwd * 3f + Vector3.Cross(Vector3.up, fwd) * 1.2f + Vector3.up * 1.4f, pt.position + Vector3.up * 1.0f);
        Time.timeScale = 1f;
        Check(Blades.Drawn, "slashing draws the blades");
        InputReader.Bot = null;
    }

    // ------------------------------------------------------------------ gear tricks

    readonly Dictionary<string, int> handStates = new Dictionary<string, int>();
    bool handWatch; int handFrames, handCrossed, ropeFrames, ropeCrossed; float worstCross;
    /// <summary>In the air on the gear, each hand stays on its own side of the body (no arms crossing over the chest).</summary>
    IEnumerator HandWatch(GearTricks tricks)
    {
        Animator an = null;
        foreach (var a in player.GetComponentsInChildren<Animator>()) if (a.isHuman) { an = a; break; }
        Transform vis = player.transform.Find("Visual");
        if (an == null || vis == null) yield break;
        var hooks = player.GetComponentsInChildren<GrappleHook>();
        while (handWatch)
        {
            yield return null;
            if (player.Grounded || tricks.IsFlipping || tricks.IsSpinning || Time.timeScale <= 0f) continue;
            Transform lh = an.GetBoneTransform(HumanBodyBones.LeftHand), rh = an.GetBoneTransform(HumanBodyBones.RightHand);
            Transform ch = an.GetBoneTransform(HumanBodyBones.Chest) ?? an.GetBoneTransform(HumanBodyBones.Spine);
            // Measured across the chest's own left-right axis, so leaning and swinging don't count.
            float lx = Vector3.Dot(lh.position - ch.position, ch.right), rx = Vector3.Dot(rh.position - ch.position, ch.right);
            // Which way is "left" for this skeleton: decided by the shoulders, not assumed.
            float side = Mathf.Sign(Vector3.Dot(an.GetBoneTransform(HumanBodyBones.LeftUpperArm).position - ch.position, ch.right));
            bool crossed = lx * side < 0.02f || rx * side > -0.02f;
            bool rope = false; foreach (var h in hooks) if (h.IsAttached) rope = true;
            handFrames++;
            if (crossed)
            {
                handCrossed++; worstCross = Mathf.Max(worstCross, Mathf.Max(-lx * side, rx * side));
                string st = tricks.IsWallRunning ? "wall-run" : tricks.IsDashing ? "dash" : rope ? "rope" : "air";
                st += lx * side < 0.02f ? " (left hand)" : " (right hand)";
                handStates.TryGetValue(st, out int c0); handStates[st] = c0 + 1;
                if (handCrossed <= 12) Log($"      crossed: {st} t {Time.time:0.00} v {player.Body.linearVelocity} lx {lx * side:0.00} rx {rx * side:0.00} spin {tricks.IsSpinning} dash {tricks.IsDashing} lastFlip {tricks.CurrentTrick} {PlayerAvatar.DebugPose}");
            }
            if (rope) { ropeFrames++; if (crossed) ropeCrossed++; }
        }
    }

    IEnumerator TricksTest()
    {
        Log($"Gear tricks {System.DateTime.Now:yyyy-MM-dd HH:mm}");
        GrabRefs();
        bot = InputReader.Bot = new InputReader.BotControls();
        mission.StartMission(MissionDirector.MissionType.Training);
        yield return null;
        Cutscene.SkipNow();
        yield return null;
        Time.timeScale = 1f;
        foreach (var t in FindObjectsByType<TitanBody>(FindObjectsSortMode.None)) t.gameObject.SetActive(false);
        var tricks = player.GetComponent<GearTricks>();
        Check(tricks != null, "the gear tricks are on the player");
        handWatch = true; StartCoroutine(HandWatch(tricks));
        if (tricks == null) yield break;
        var visual = player.transform.Find("Visual");

        // 1) Air dash: a hard burst sideways.
        Teleport(new Vector3(0f, 30f, 40f), new Vector3(0f, 0f, 15f));
        yield return new WaitForSeconds(0.2f);
        Vector3 before = body.linearVelocity;
        tricks.TestDash(Vector3.right);
        yield return new WaitForFixedUpdate(); yield return new WaitForFixedUpdate();
        Vector3 after = body.linearVelocity;
        Check(tricks.Dashes == 1 && after.x - before.x > 15f, $"an air dash bursts you that way ({before.x:0} -> {after.x:0} m/s sideways)");
        tricks.TestDash(Vector3.left);
        yield return new WaitForFixedUpdate(); yield return new WaitForFixedUpdate();
        Check(tricks.Dashes == 1, "dashes have a cooldown");

        // 2) Wall-run: fly in alongside a house wall.
        var walls = new List<BoxCollider>();
        foreach (var c in FindObjectsByType<BoxCollider>(FindObjectsSortMode.None))
            if (c.name == "Walls" && c.attachedRigidbody == null && c.bounds.size.y > 7f && new Vector2(c.bounds.center.x, c.bounds.center.z).magnitude < 240f) walls.Add(c);
        int runs = 0, held = 0, kicked = 0, tried = 0;
        float bestRun = 0f, worstSink = 0f; int kickCarts = 0;
        int wrSamples = 0, wrHeadOut = 0, wrFacing = 0;
        var kickKinds = new HashSet<GearTricks.Trick>();
        Animator wrAnim = null;
        foreach (var an in player.GetComponentsInChildren<Animator>()) if (an.isHuman) { wrAnim = an; break; }
        foreach (var w in walls)
        {
            if (tried >= 8) break;
            Transform bt = w.transform;
            Vector3 centre = bt.TransformPoint(w.center);
            Vector3 half = Vector3.Scale(w.size, bt.lossyScale) * 0.5f;
            // A long face that opens onto the street.
            Vector3 n = new Vector3(bt.forward.x, 0f, bt.forward.z).normalized; float ext = half.z, len = half.x;
            if (half.x < half.z) { n = new Vector3(bt.right.x, 0f, bt.right.z).normalized; ext = half.x; len = half.z; }
            if (len < 5f) continue;
            bool open = false;
            foreach (float sgn in new[] { 1f, -1f })
            {
                Vector3 f0 = centre + n * sgn * (ext + 0.6f); f0.y = w.bounds.min.y + 5f;
                if (!Physics.CheckSphere(f0, 0.45f, ~(1 << 2), QueryTriggerInteraction.Ignore) && !Physics.CheckSphere(f0 + Vector3.up * 1.5f, 0.45f, ~(1 << 2), QueryTriggerInteraction.Ignore)) { n *= sgn; open = true; break; }
            }
            if (!open) continue;
            tried++;
            Vector3 along = Vector3.Cross(Vector3.up, n).normalized;
            Vector3 start = centre + n * (ext + 0.6f) - along * (len * 0.8f); start.y = w.bounds.min.y + 5f;
            if (Physics.CheckSphere(start + Vector3.up, 0.45f, ~(1 << 2), QueryTriggerInteraction.Ignore)) continue;
            Teleport(start, along * 18f);
            pcam.SetYaw(Mathf.Atan2(along.x, along.z) * Mathf.Rad2Deg, 5f);
            float t = 0f, startY = start.y, runStart = -1f; bool ran = false, kick = tried % 2 == 0;
            // Every other run, hold the key that points into the wall (players do): you should still face along it.
            if (tried % 4 == 1) { Vector3 rgt = new Vector3(along.z, 0f, -along.x); bot.move = new Vector2(Mathf.Sign(Vector3.Dot(-n, rgt)), 0f); }
            else if (tried % 4 == 3) bot.move = new Vector2(0f, -1f);
            Vector3 runFrom = Vector3.zero;
            while (t < 2.5f)
            {
                yield return null; t += Time.deltaTime;
                if (tricks.IsWallRunning && !ran) { ran = true; runStart = t; runFrom = player.transform.position; }
                if (ran && tricks.IsWallRunning && t - runStart > 0.25f && wrAnim != null)
                {
                    // Pose check: feet on the wall side, head out away from it, facing along the run.
                    Vector3 headP = wrAnim.GetBoneTransform(HumanBodyBones.Head).position;
                    Vector3 feetP = (wrAnim.GetBoneTransform(HumanBodyBones.LeftFoot).position + wrAnim.GetBoneTransform(HumanBodyBones.RightFoot).position) * 0.5f;
                    wrSamples++;
                    if (Vector3.Dot(headP - feetP, tricks.WallNormal) > 0.15f) wrHeadOut++;
                    Vector3 fv = FlatV(body.linearVelocity); Transform vis = player.transform.Find("Visual");
                    if (vis != null && fv.sqrMagnitude > 1f && Vector3.Dot(vis.forward, fv.normalized) > 0.7f) wrFacing++;
                }
                if (ran && tricks.IsWallRunning && runs == 0 && t - runStart > 0.2f && t - runStart < 0.25f)
                { Time.timeScale = 0f; var fw = body.linearVelocity.normalized; yield return Shot("trick_wallrun.png", player.transform.position + tricks.WallNormal * 4f - fw * 3f + Vector3.up * 1.5f, player.transform.position + Vector3.up); Time.timeScale = 1f; }
                if (ran && kick && tricks.IsWallRunning && t - runStart > 0.3f)
                {
                    Vector3 pre = body.linearVelocity; Vector3 nrm = tricks.WallNormal;
                    bot.jumpPressed = true;
                    yield return new WaitForFixedUpdate(); yield return new WaitForFixedUpdate(); yield return null;
                    // Stay off the wall for a moment: no snapping straight back onto it while you're still touching it.
                    for (int f = 0; f < 10; f++) yield return new WaitForFixedUpdate();
                    if (!tricks.IsWallRunning && Vector3.Dot(body.linearVelocity - pre, nrm) > 5f) kicked++;
                    if (tricks.IsFlipping && tricks.InSlowMo) { kickCarts++; kickKinds.Add(tricks.CurrentTrick); }
                    Log($"    kick: still wall-running {tricks.IsWallRunning}, pushed out {Vector3.Dot(body.linearVelocity - pre, nrm):0.0} m/s, trick {tricks.CurrentTrick} (flipping {tricks.IsFlipping}), ended: {tricks.LastWallRunEnd}");
                    break;
                }
                if (ran && !tricks.IsWallRunning) break;
            }
            bot.move = Vector2.zero;
            if (kick) Log($"    kick attempt: ran {ran}, run time {tricks.LastWallRunTime:0.00}, ended: {tricks.LastWallRunEnd}");
            if (ran) runs++;
            if (ran && !kick)
            {
                // Did it carry you to the end of the wall (rather than dropping you part-way)?
                float covered = Vector3.Dot(player.transform.position - runFrom, along);
                float available = Vector3.Dot(centre + along * len - runFrom, along);
                float sink = runFrom.y - player.transform.position.y;
                if (tricks.LastWallRunTime >= 0.5f) worstSink = Mathf.Max(worstSink, sink / tricks.LastWallRunTime);   // m/s (short runs are mostly the drop as they end)
                bool carried = covered >= available * 0.7f || tricks.LastWallRunEnd == "ran out of time" || tricks.LastWallRunEnd == "landed";
                if (carried) held++;
                Log($"    wall-run on {w.transform.parent?.name}: {tricks.LastWallRunTime:0.00} s, {covered:0} of {available:0} m along the wall, sank {sink:0.0} m, ended: {tricks.LastWallRunEnd}");
            }
            bestRun = Mathf.Max(bestRun, tricks.LastWallRunTime);
        }
        Log($"  wall-runs: {runs} of {tried} approaches caught the wall, {held} carried to the end, {kicked} kicked off with Space, longest {bestRun:0.00} s");
        int notKicked = (tried + 1) / 2 - (tried % 2 == 1 ? 0 : 0);
        Check(tried >= 4 && runs >= tried - 2, $"flying in alongside a wall starts a wall-run ({runs}/{tried})");
        Check(held >= (runs + 1) / 2 - 1 && held >= 1, $"a wall-run carries you along to the end of the wall ({held} of the runs left to finish)");
        Check(worstSink < 3.2f, $"on the wall you sink slowly instead of falling (at most {worstSink:0.0} m/s)");
        Log($"  wall-run pose: head out from the wall in {wrHeadOut}/{wrSamples} frames, facing along the run in {wrFacing}/{wrSamples}");
        Check(wrSamples > 10 && wrHeadOut >= wrSamples * 0.9f, $"on a wall-run your feet are on the wall and your head leans away ({wrHeadOut}/{wrSamples})");
        Check(wrSamples > 10 && wrFacing >= wrSamples * 0.9f, $"on a wall-run you face the way you're running ({wrFacing}/{wrSamples})");
        Check(kicked >= 1, $"Space kicks you off the wall ({kicked})");
        // A few seconds of real rope swinging (both hooks, then each on its own, anchors either side) for the hand check.
        {
            BoxCollider tall = null;
            foreach (var w in walls) if (tall == null || w.bounds.size.y > tall.bounds.size.y) tall = w;
            if (tall != null)
            {
                var hs = player.GetComponentsInChildren<GrappleHook>();
                Vector3 c = tall.bounds.center; Vector3 top = new Vector3(c.x, tall.bounds.max.y - 1f, c.z);
                Vector3 off = new Vector3(tall.bounds.extents.x + 14f, 0f, 0f);
                for (int pass = 0; pass < 3; pass++)
                {
                    Teleport(top - off + Vector3.down * 6f + Vector3.forward * (pass - 1) * 6f, new Vector3(0f, 2f, 14f));
                    yield return new WaitForFixedUpdate();
                    Vector3 anchor = tall.ClosestPoint(top - off * 0.3f);
                    foreach (var h in hs)
                    {
                        bool left = h.side == GrappleHook.Side.Left;
                        if (pass == 1 && !left) continue; if (pass == 2 && left) continue;
                        h.TestAttachAt(tall, anchor + (left ? Vector3.forward : Vector3.back) * 3f);
                    }
                    for (float tt = 0f; tt < 2.2f; tt += Time.deltaTime) yield return null;
                    foreach (var h in hs) h.Release();
                    yield return new WaitForSeconds(0.4f);
                }
            }
        }
        handWatch = false;
        foreach (var kv in handStates) Log($"    hands crossed while {kv.Key}: {kv.Value} frames");
        Log($"  hands in the air: crossed over in {handCrossed}/{handFrames} frames ({ropeCrossed}/{ropeFrames} on a rope), worst {worstCross:0.00} m past the middle");
        Check(handFrames > 50 && handCrossed <= handFrames * 0.02f, $"on the gear the hands stay on their own sides, never crossing over the chest ({handCrossed}/{handFrames})");
        Check(kickCarts >= 1 && kickCarts >= kicked, $"kicking off a wall throws a move in slow motion ({kickCarts}/{kicked}: {string.Join(", ", kickKinds)})");
        // Space off a wall throws a different move each press: run a few quick kick-offs and count the kinds.
        var kickSeq = new List<GearTricks.Trick>();
        for (int k = 0; k < 6; k++) kickSeq.Add(tricks.TestKickPick());
        bool noRepeat = true; for (int k = 1; k < kickSeq.Count; k++) if (kickSeq[k] == kickSeq[k - 1]) noRepeat = false;
        Log($"  six kick-offs in a row: {string.Join(", ", kickSeq)}");
        Check(noRepeat && new HashSet<GearTricks.Trick>(kickSeq).Count >= 3, "each Space off a wall throws a different move from the last (cartwheel, kick-away, back flip, corkscrew)");

        // 3) Gas spin: slash while flying fast.
        Teleport(new Vector3(0f, 30f, 40f), new Vector3(0f, 0f, 26f));
        yield return new WaitForSeconds(0.1f);
        tricks.TestSpin();
        yield return new WaitForFixedUpdate(); yield return null;
        Check(tricks.IsSpinning && tricks.SpinReachBonus > 0f, "slashing at speed spins you through it, blades reaching further");
        yield return new WaitForSeconds(0.15f);
        Time.timeScale = 0f;
        var vdir = body.linearVelocity.normalized;
        yield return Shot("trick_spin.png", player.transform.position + Vector3.Cross(Vector3.up, vdir) * 4f + Vector3.up * 0.8f, player.transform.position + Vector3.up);
        Time.timeScale = 1f;
        yield return new WaitForSeconds(0.5f);
        Check(!tricks.IsSpinning, "the spin ends by itself");

        // 4) Flips: Ctrl with a direction. Each turns the body right over and nudges you that way.
        string[] flipNames = { "front flip", "back flip", "cartwheel", "twist" };
        Vector2[] flipMoves = { new Vector2(0f, 1f), new Vector2(0f, -1f), new Vector2(1f, 0f), Vector2.zero };
        var rigT = visual != null ? visual.Find("Rig") : null;
        int flipsOk = 0;
        Vector3 baseDv = Vector3.zero;   // what gravity alone does over the same steps (from the twist, which has no nudge)
        foreach (int f in new[] { 3, 0, 1, 2 })
        {
            Teleport(new Vector3(0f, 40f, 40f), new Vector3(0f, 2f, 8f));
            pcam.SetYaw(0f, 10f);
            yield return new WaitForSeconds(0.6f);   // past the cooldown of the one before
            Vector3 v0 = body.linearVelocity;
            int n0 = tricks.Flips;
            // Tab taps: once = spin, twice = front flip, three times = back flip. (Air cartwheel: test hook.)
            // Keys: Shift = twist, 1 = front flip, 2 = back flip. (Air cartwheel: test hook.)
            if (f == 3) tricks.TestTaps(0); else if (f == 0) tricks.TestTaps(1); else if (f == 1) tricks.TestTaps(2); else tricks.TestFlip(flipMoves[f]);
            yield return null; yield return new WaitForFixedUpdate(); yield return null;
            Vector3 dv = body.linearVelocity - v0;
            if (f == 3) baseDv = dv;
            dv -= baseDv;
            float maxTurn = 0f; Quaternion startRot = rigT != null ? rigT.rotation : Quaternion.identity;
            Quaternion mid = startRot; bool shotTaken = false;
            while (tricks.IsFlipping)
            {
                if (rigT != null) maxTurn = Mathf.Max(maxTurn, Quaternion.Angle(startRot, rigT.rotation));
                if (tricks.FlipProgress > 0.45f && tricks.FlipProgress < 0.55f && rigT != null) mid = rigT.rotation;
                if ((f == 1 || f == 2) && tricks.FlipProgress > 0.4f && !shotTaken)
                {
                    shotTaken = true;
                    Time.timeScale = 0f;
                    Vector3 pp = player.transform.position;
                    yield return Shot(f == 1 ? "trick_backflip.png" : "trick_cartwheel.png", pp + new Vector3(3.5f, 0.6f, 1.5f), pp + Vector3.up);
                    Time.timeScale = 1f;
                }
                yield return null;
            }
            bool nudged = f == 0 ? dv.z > 1.5f : f == 1 ? dv.y > 2.5f : f == 2 ? dv.x > 2.5f : true;
            bool ok = tricks.Flips == n0 + 1 && maxTurn > 120f && nudged;
            if (ok) flipsOk++;
            Log($"    {flipNames[f]}: body turned up to {maxTurn:0} deg, nudge ({dv.x:0.0}, {dv.y:0.0}, {dv.z:0.0}) m/s{(ok ? "" : "  <-- wrong")}");
        }
        Check(flipsOk == 4, $"Shift twist, 1 front flip, 2 back flip and the cartwheel all turn the body over ({flipsOk}/4)");
        Teleport(new Vector3(0f, 40f, 40f), Vector3.zero);
        yield return new WaitForSeconds(0.1f);
        Teleport(new Vector3(0f, 0.2f, 40f), Vector3.zero);
        yield return new WaitForSeconds(0.3f);
        tricks.TestTaps(2);
        yield return null; yield return new WaitForFixedUpdate(); yield return null;
        Check(!tricks.IsFlipping, "no flipping while standing still on the ground");

        // Skid: hitting the ground faster than you can run slides you along on your boots.
        Teleport(new Vector3(0f, 0.2f, 40f), new Vector3(0f, 0f, 18f));
        yield return new WaitForFixedUpdate(); yield return new WaitForFixedUpdate();
        float slideStart = Time.time; bool slid = false;
        while (Time.time - slideStart < 2f) { yield return new WaitForFixedUpdate(); if (player.IsSliding) slid = true; else if (slid) break; }
        float slideTime = Time.time - slideStart;
        Log($"  skid from 18 m/s: slid for {slideTime:0.00} s");
        Check(slid && slideTime > 0.4f, $"landing fast you skid along instead of stopping dead ({slideTime:0.00} s)");
        // Wall bounce: clip a house wall at speed in the air and you cartwheel off it.
        int bounced = 0, bounceTries = 0;
        foreach (var w in walls)
        {
            if (bounceTries >= 4) break;
            Transform bt = w.transform;
            Vector3 c = bt.TransformPoint(w.center);
            Vector3 n = bt.forward; n.y = 0f; n.Normalize();
            float ext = Vector3.Scale(w.size, bt.lossyScale).z * 0.5f;
            Vector3 along = Vector3.Cross(Vector3.up, n).normalized;
            Vector3 start = c + n * (ext + 4f) - along * 3f; start.y = w.bounds.min.y + 4f;
            if (Physics.CheckSphere(start + Vector3.up, 0.6f, ~(1 << 2), QueryTriggerInteraction.Ignore)) continue;
            bounceTries++;
            int b0 = tricks.Bounces, wr0 = tricks.WallRuns; bool flipped = false;
            Teleport(start, (-n * 0.7f + along * 0.7f).normalized * 16f + Vector3.up * 2f);
            float tb = 0f;
            while (tb < 1f && tricks.Bounces == b0 && tricks.WallRuns == wr0) { yield return new WaitForFixedUpdate(); tb += Time.fixedDeltaTime; if (tricks.IsFlipping) flipped = true; }
            yield return new WaitForFixedUpdate();
            if (tricks.IsFlipping) flipped = true;
            // Either way in (the impact, or the side check a moment before it) counts: feet on the wall, no flip.
            bool ok = (tricks.Bounces > b0 || tricks.WallRuns > wr0) && !flipped;
            if (ok) bounced++;
            Log($"    hit a wall on {w.transform.parent?.name}: {(tricks.Bounces > b0 ? "caught" : "missed")}, wall-running {tricks.IsWallRunning}, flipping {tricks.IsFlipping}, speed along it {FlatV(body.linearVelocity).magnitude:0.0} m/s");
            yield return new WaitForSeconds(0.7f);
        }
        Check(bounceTries >= 2 && bounced >= bounceTries - 1, $"hitting a wall fast puts your feet on it, running along it, no flip ({bounced}/{bounceTries})");

        // 5) Weight: falling from 15 m is a heavy landing that costs you speed.
        Teleport(new Vector3(0f, 15f, 40f), new Vector3(0f, 0f, 8f));
        yield return new WaitForFixedUpdate(); yield return new WaitForFixedUpdate();
        float t0 = Time.time - 2f * Time.fixedDeltaTime;
        while (!player.Grounded && Time.time - t0 < 4f) yield return new WaitForFixedUpdate();
        float fallTime = Time.time - t0;
        yield return new WaitForFixedUpdate();
        float landFlat = new Vector2(body.linearVelocity.x, body.linearVelocity.z).magnitude;
        Log($"  15 m drop: {fallTime:0.00} s to land, landed at {player.LastLandingSpeed:0} m/s, kept {landFlat:0.0} of 8 m/s forward");
        Check(fallTime < 1.05f, $"falls feel heavy: 15 m takes {fallTime:0.00} s (was about 1.1 s)");
        Check(player.LastLandingSpeed > 14f && landFlat < 6.5f, "a hard landing buckles you and costs speed");

        // 6) Sprinting along the ground behind a low rope instead of floating off.
        BoxCollider runWall = null; Vector3 runFromPos = Vector3.zero, anchorPt = Vector3.zero;
        foreach (var w in walls)
        {
            Transform bt = w.transform;
            Vector3 c = bt.TransformPoint(w.center);
            Vector3 n = bt.forward; n.y = 0f; n.Normalize();
            for (int sgn = -1; sgn <= 1 && runWall == null; sgn += 2)
            {
                Vector3 face = c + n * sgn * Vector3.Scale(w.size, bt.lossyScale).z * 0.5f;
                Vector3 start = face + n * sgn * 30f;
                start.y = 0.2f;
                // Clear, flat ground all the way to the wall.
                if (Physics.Raycast(start + Vector3.up * 1f, FlatV(face - start).normalized, out RaycastHit hh, 40f, ~(1 << 2), QueryTriggerInteraction.Ignore)
                    && hh.collider == w && Physics.Raycast(start + Vector3.up * 3f, Vector3.down, out RaycastHit gg, 5f, ~(1 << 2), QueryTriggerInteraction.Ignore) && gg.point.y < 0.3f && gg.point.y > -0.2f
                    && !Physics.CheckCapsule(start + Vector3.up * 0.5f, start + Vector3.up * 1.6f, 0.4f, ~(1 << 2), QueryTriggerInteraction.Ignore))
                { runWall = w; runFromPos = new Vector3(start.x, gg.point.y + 0.05f, start.z); anchorPt = new Vector3(hh.point.x, 1.6f, hh.point.z); }
            }
            if (runWall != null) break;
        }
        Check(runWall != null, "found a wall across open ground for the rope-run test");
        if (runWall != null)
        {
            var hookR = player.GetComponentsInChildren<GrappleHook>();
            GrappleHook hr = null; foreach (var h in hookR) if (h.side == GrappleHook.Side.Right) hr = h;
            float yawTo = Quaternion.LookRotation(FlatV(anchorPt - runFromPos)).eulerAngles.y;
            Vector3 toward = FlatV(anchorPt - runFromPos).normalized;
            Log($"  rope tests from {runFromPos} to {anchorPt} on {runWall.transform.parent?.name}, {FlatV(anchorPt - runFromPos).magnitude:0} m");

            // a) Standing still, hook the wall: it takes you straight there. No slide, no flips.
            Teleport(runFromPos, Vector3.zero);
            pcam.SetYaw(yawTo, 5f);
            yield return new WaitForSeconds(0.4f);
            int f0 = tricks.Flips;
            bot.hookRight = true;
            hr.TestAttachAt(runWall, anchorPt);
            int frames = 0, slidSteps = 0, grounded = 0; float tStart = Time.time; bool arrived = false;
            while (hr.IsAttached && Time.time - tStart < 4f)
            {
                yield return new WaitForFixedUpdate();
                frames++;
                if (player.IsSliding) slidSteps++;
                if (player.Grounded && frames > 20) grounded++;
                if ((anchorPt - (player.transform.position + Vector3.up)).magnitude < 4f) { arrived = true; break; }
            }
            bot.hookRight = false;
            Log($"  hook from standing: {(arrived ? "reached the wall" : "didn't reach the wall")} in {Time.time - tStart:0.0} s, sliding {slidSteps} steps, on the ground {grounded} steps, flips {tricks.Flips - f0}");
            Check(arrived && slidSteps == 0 && tricks.Flips == f0, "hooking from a standstill takes you straight to the wall: no slide, no flips");
            yield return new WaitForSeconds(0.5f);

            // b) Coming in low and fast with the rope out: you touch down, slide on your backside along the
            // street, then the rope lifts you up as you near the wall.
            Teleport(runFromPos + Vector3.up * 0.6f, toward * 17f + Vector3.down * 2f);
            pcam.SetYaw(yawTo, 5f);
            bot.hookRight = true;
            yield return new WaitForFixedUpdate();
            hr.TestAttachAt(runWall, anchorPt);
            frames = 0; int onFloor = 0, slideSteps = 0; tStart = Time.time; float topSpeed = 0f; bool shot = false;
            while (hr.IsAttached && Time.time - tStart < 3f && FlatV(anchorPt - player.transform.position).magnitude > 4f)
            {
                yield return new WaitForFixedUpdate();
                frames++;
                if (player.Grounded) onFloor++;
                if (player.IsSliding) slideSteps++;
                topSpeed = Mathf.Max(topSpeed, FlatV(body.linearVelocity).magnitude);
                if (!shot && player.IsSliding && frames > 12)
                {
                    shot = true;
                    Time.timeScale = 0f;
                    Vector3 pp = player.transform.position, vv = FlatV(body.linearVelocity).normalized;
                    yield return Shot("trick_roperun.png", pp + Vector3.Cross(Vector3.up, vv) * 3.5f + Vector3.up * 1.2f + vv * 1.5f, pp + Vector3.up);
                    Time.timeScale = 1f;
                }
            }
            bot.hookRight = false;
            Log($"  fast touchdown on a rope: on the street {onFloor}/{frames} steps, sliding {slideSteps}, top speed {topSpeed:0.0} m/s");
            Check(frames > 10 && slideSteps > frames * 0.5f, $"touching down fast with a rope out slides you along the street ({slideSteps}/{frames})");
            yield return new WaitForSeconds(0.3f);
        }

        // Gas jets, streaks and motion blur while boosting fast through the air.
        var fx = player.GetComponent<GearFX>();
        Check(fx != null, "gear effects are on the player");
        if (fx != null)
        {
            Teleport(new Vector3(0f, 45f, 40f), new Vector3(0f, 2f, 34f));
            pcam.SetYaw(0f, 5f);
            yield return new WaitForSeconds(0.2f);
            bot.jumpHeld = true;
            yield return new WaitForSeconds(0.45f);
            int parts = fx.LiveJetParticles;
            Log($"  boosting at {body.linearVelocity.magnitude:0} m/s: jets {fx.JetsOn} ({parts} puffs live), streaks {fx.StreaksOn}, motion blur {fx.CurrentBlur:0.00}");
            Check(fx.JetsOn && parts > 20, $"boosting blows white jets out of the tanks ({parts} puffs)");
            Check(fx.StreaksOn, "flying fast leaves speed streaks");
            Check(fx.CurrentBlur > 0.05f, $"motion blur fades in at speed ({fx.CurrentBlur:0.00})");
            Time.timeScale = 0f;
            Vector3 pp = player.transform.position, vv = body.linearVelocity.normalized;
            yield return Shot("trick_boost.png", pp - vv * 4.5f + Vector3.Cross(Vector3.up, vv) * 2.2f + Vector3.up * 1.4f, pp + Vector3.up + vv * 2f);
            yield return Shot("trick_boost_side.png", pp + Vector3.Cross(Vector3.up, vv) * 5f + Vector3.up * 1f - vv * 1.5f, pp + Vector3.up - vv * 1.5f);
            Time.timeScale = 1f;
            bot.jumpHeld = false;
            Teleport(new Vector3(0f, 0.06f, 40f), Vector3.zero);
            yield return new WaitForSeconds(1.2f);
            Check(fx.CurrentBlur < 0.03f, $"standing still, no blur ({fx.CurrentBlur:0.00})");
        }

        // Plain running and hopping never slides.
        Teleport(new Vector3(0f, 0.06f, 40f), Vector3.zero);
        yield return new WaitForSeconds(0.3f);
        bot.move = new Vector2(0f, 1f); bot.reel = true;   // sprint
        yield return new WaitForSeconds(1f);
        bot.jumpPressed = true;
        bool hopSlid = false;
        for (int k = 0; k < 90; k++) { yield return new WaitForFixedUpdate(); if (player.IsSliding) hopSlid = true; }
        bot.move = Vector2.zero; bot.reel = false;
        Check(!hopSlid, "sprinting and hopping never puts you into a slide");

        // Coming down steeply at speed: a cartwheel over the hands, and you keep going.
        Teleport(new Vector3(0f, 9f, 40f), new Vector3(0f, -4f, 12f));
        int fa = tricks.Flips;
        bool handCart = false; float keptSpeed = 0f;
        for (int k = 0; k < 120; k++)
        {
            yield return new WaitForFixedUpdate();
            if (tricks.IsFlipping && tricks.CurrentTrick == GearTricks.Trick.RunningCartwheel && !handCart) { handCart = true; keptSpeed = FlatV(body.linearVelocity).magnitude; }
            if (handCart && !tricks.IsFlipping) break;
        }
        Log($"  steep fast landing: cartwheel {(handCart ? "yes" : "no")}, kept {keptSpeed:0.0} of 12 m/s");
        Check(!handCart, "hitting the ground fast at a steep angle doesn't throw a flip");
        InputReader.Bot = null;
    }

    // ------------------------------------------------------------------ finish

    void Finish()
    {
        Time.timeScale = 1f;
        Log(problems == 0 ? "RESULT: no problems found" : $"RESULT: {problems} problem(s) found");
        File.WriteAllText(Path.Combine(folder, mode == 2 ? "missions.txt" : mode == 3 ? "gaps.txt" : mode == 4 ? "gameplay.txt" : mode == 5 || mode == 6 ? "bosses.txt" : mode == 7 ? "walls.txt" : mode == 8 ? "menu.txt" : mode == 9 ? "character.txt" : mode == 10 ? "tricks.txt" : mode == 11 ? "trials.txt" : mode == 12 ? "crush.txt" : mode == 13 ? "killcam.txt" : mode == 14 ? "touch.txt" : mode == 15 ? "expedition.txt" : mode == 16 ? "drowned.txt" : mode == 17 ? "bones.txt" : mode == 18 ? "shifter.txt" : mode == 19 ? "ride.txt" : mode == 20 ? "tiers.txt" : mode == 21 ? "coast.txt" : "report.txt"), report.ToString());
        InputReader.Bot = null;
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#endif
    }
}
