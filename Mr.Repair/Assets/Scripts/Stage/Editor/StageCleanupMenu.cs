using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 消したスクリプトの跡（Missing Script）を、部屋のPrefabとシーンから取り除く。
/// 使わなくなった StageResetController オブジェクトも消す。
/// 1回使ったら、このファイルも消す。
/// </summary>
public static class StageCleanupMenu
{
    private const string Tag = "[Stage Cleanup]";
    private const string SceneFolder = "Assets/Scenes";
    private const string OldResetObjectName = "StageResetController";

    private static readonly string[] RoomPrefabPaths =
    {
        "Assets/Prefabs/RoomCube.prefab",
        "Assets/Prefabs/RoomCube 1.prefab",
    };

    [MenuItem("Tools/Stage Cleanup")]
    public static void Run()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        string startScene = SceneManager.GetActiveScene().path;

        // 先にPrefabを直す。シーンに置いた部屋は、Prefabから付いた部品をシーン側では外せないため
        foreach (string path in RoomPrefabPaths)
            CleanPrefab(path);

        foreach (string guid in AssetDatabase.FindAssets("t:Scene", new[] { SceneFolder }))
            CleanScene(AssetDatabase.GUIDToAssetPath(guid));

        if (!string.IsNullOrEmpty(startScene))
            EditorSceneManager.OpenScene(startScene);

        Debug.Log($"{Tag} 終わりました");
    }

    private static void CleanPrefab(string path)
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
            return;

        GameObject root = PrefabUtility.LoadPrefabContents(path);
        int removed = RemoveMissingScripts(root);

        if (removed > 0)
            PrefabUtility.SaveAsPrefabAsset(root, path);

        PrefabUtility.UnloadPrefabContents(root);
        Debug.Log($"{Tag} {path}：Missing Script を {removed} 個外しました");
    }

    private static void CleanScene(string path)
    {
        Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);

        int removed = 0;
        var oldResetObjects = new List<GameObject>();

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            removed += RemoveMissingScripts(root);

            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == OldResetObjectName)
                    oldResetObjects.Add(t.gameObject);
            }
        }

        foreach (GameObject go in oldResetObjects)
            Object.DestroyImmediate(go);

        if (removed == 0 && oldResetObjects.Count == 0)
            return;

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log($"{Tag} {path}：Missing Script を {removed} 個外し、{OldResetObjectName} を {oldResetObjects.Count} 個消しました");
    }

    // root とその子すべてから、Missing Script を外す
    private static int RemoveMissingScripts(GameObject root)
    {
        int removed = 0;

        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            removed += GameObjectUtility.RemoveMonoBehavioursWithMissingScript(t.gameObject);

        return removed;
    }
}
