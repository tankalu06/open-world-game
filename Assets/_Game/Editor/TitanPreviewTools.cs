#if UNITY_EDITOR
using System.Reflection;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Editor tools for checking titans without pressing Play.
/// Titan Game > Preview Titan Line-up builds a row of random, unique titans in the scene
/// (not saved with the scene). Titan Game > Clear Titan Line-up removes them.
/// </summary>
[InitializeOnLoad]
public static class TitanPreviewTools
{
    // The line-up is only for looking at in the editor: remove it before Play starts.
    static TitanPreviewTools()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.ExitingEditMode) ClearLineup();
        };
    }

    const string RootName = "~TitanLineup (preview, not saved)";

    [MenuItem("Titan Game/Preview Titan Line-up")]
    public static void BuildLineup()
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("[TitanPreview] Stop Play mode first."); return; }
        ClearLineup();
        var root = new GameObject(RootName) { hideFlags = HideFlags.DontSave };
        root.transform.position = new Vector3(-60f, 0f, 60f);
        MethodInfo awake = typeof(TitanBody).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic);
        int ok = 0;
        float x = 0f;
        for (int i = 0; i < 12; i++)
        {
            TitanType type = i < 7 ? TitanType.Wanderer : i < 10 ? TitanType.Erratic : TitanType.Brute;
            TitanTraits traits = TitanTraits.Random(type);
            var go = new GameObject($"{type} {traits.height:0.0}m {traits.archetype} {traits.build} {traits.hair} [{traits.quirk}] seed {traits.seed}");
            go.hideFlags = HideFlags.DontSave;
            go.transform.SetParent(root.transform, false);
            go.transform.localPosition = new Vector3(x, 0f, 0f);
            go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            x += traits.height * 0.6f + 4f;
            var body = go.AddComponent<TitanBody>();
            body.traits = traits;
            body.height = traits.height;
            body.randomiseLook = false;
            try
            {
                awake.Invoke(body, null);
                foreach (Transform t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.hideFlags = HideFlags.DontSave;
                ok++;
            }
            catch (System.Exception e)
            {
                Debug.LogError($"[TitanPreview] FAILED building {go.name}: {(e.InnerException ?? e)}");
            }
        }
        Debug.Log($"[TitanPreview] Built {ok}/12 titans at {root.transform.position}");
        faceIndex = -1;
        FrameNextFace();
    }

    static int faceIndex = -1;

    /// <summary>Points the Scene view at the next line-up titan's face, from the front.</summary>
    [MenuItem("Titan Game/Frame Next Titan Face")]
    public static void FrameNextFace()
    {
        GameObject root = null;
        foreach (GameObject go in Resources.FindObjectsOfTypeAll<GameObject>())
            if (go != null && go.name == RootName && !EditorUtility.IsPersistent(go)) root = go;
        if (root == null || root.transform.childCount == 0 || SceneView.lastActiveSceneView == null) return;
        faceIndex = (faceIndex + 1) % root.transform.childCount;
        Transform titan = root.transform.GetChild(faceIndex);
        var body = titan.GetComponent<TitanBody>();
        if (body == null || body.Head == null) return;
        Vector3 face = body.Head.position + Vector3.up * body.height * 0.05f;
        Quaternion lookAtFace = Quaternion.LookRotation(-titan.forward, Vector3.up);
        Selection.activeGameObject = null;
        SceneView.lastActiveSceneView.LookAt(face, lookAtFace, body.height * 0.35f);
        Debug.Log($"[TitanPreview] Face {faceIndex + 1}: {titan.name}");
    }

    [MenuItem("Titan Game/Clear Titan Line-up")]
    public static void ClearLineup()
    {
        foreach (GameObject go in Resources.FindObjectsOfTypeAll<GameObject>())
            if (go != null && go.name == RootName && !EditorUtility.IsPersistent(go)) Object.DestroyImmediate(go);
    }
}
#endif
