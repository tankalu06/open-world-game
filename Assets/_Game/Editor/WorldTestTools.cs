#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

/// <summary>Editor checks for the generated world, runnable without pressing Play.</summary>
public static class WorldTestTools
{
    [MenuItem("Titan Game/Test Build Outer Ward")]
    public static void TestBuildOuterWard()
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("[WorldTest] Stop Play mode first: the test would build inside the running game."); return; }
        var city = Object.FindFirstObjectByType<GreyboxCity>();
        if (city == null) { Debug.LogError("[WorldTest] No GreyboxCity in the scene"); return; }
        var t0 = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            city.Build();
            int renderers = city.GetComponentsInChildren<Renderer>().Length;
            int colliders = city.GetComponentsInChildren<Collider>().Length;
            int houses = city.GetComponentsInChildren<Crushable>().Length;
            int smokes = city.GetComponentsInChildren<ParticleSystem>().Length;
            Debug.Log($"[WorldTest] Outer Ward OK in {t0.ElapsedMilliseconds} ms: {renderers} renderers, {colliders} colliders, {houses} crushable buildings, {smokes} chimney smokes");
        }
        catch (System.Exception e)
        {
            Debug.LogError($"[WorldTest] Outer Ward FAILED: {e}");
        }
    }

    [MenuItem("Titan Game/Clear Built City")]
    public static void ClearCity()
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("[WorldTest] Stop Play mode first."); return; }
        foreach (var city in Object.FindObjectsByType<GreyboxCity>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            int before = city.transform.childCount;
            city.Clear();
            Debug.Log($"[WorldTest] {city.name}: children {before} -> {city.transform.childCount}; renderers left {city.GetComponentsInChildren<Renderer>(true).Length}");
        }
        int stray = 0;
        foreach (var c in Object.FindObjectsByType<Crushable>(FindObjectsInactive.Include, FindObjectsSortMode.None)) stray++;
        Debug.Log($"[WorldTest] City cleared; crushable houses still in scene: {stray}");
    }
}
#endif
