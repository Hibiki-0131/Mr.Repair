using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 部屋の子オブジェクト（RoomMetadataHolder）にあるCSVの設定を、RoomBuilder に移す。
/// 移し終えた RoomMetadataHolder オブジェクトは消す。1回使ったら、このファイルも消す。
/// </summary>
public static class StageMetadataMigrationMenu
{
    private const string Tag = "[Stage Metadata Migration]";
    private const string SceneFolder = "Assets/Scenes";

    private static readonly string[] RoomPrefabPaths =
    {
        "Assets/Prefabs/RoomCube.prefab",
        "Assets/Prefabs/RoomCube 1.prefab",
    };

    [MenuItem("Tools/Stage Metadata Migration")]
    public static void Run()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        string startScene = SceneManager.GetActiveScene().path;

        // 先にシーンの部屋へ設定を移す。Prefabの子を先に消すと、シーン側の設定が読めなくなる
        foreach (string guid in AssetDatabase.FindAssets("t:Scene", new[] { SceneFolder }))
            MigrateScene(AssetDatabase.GUIDToAssetPath(guid));

        foreach (string path in RoomPrefabPaths)
            MigratePrefab(path);

        if (!string.IsNullOrEmpty(startScene))
            EditorSceneManager.OpenScene(startScene);

        Debug.Log($"{Tag} 終わりました");
    }

    private static void MigrateScene(string path)
    {
        Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);

        var builders = new List<RoomBuilder>();
        var holders = new List<RoomMetadataHolder>();
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            builders.AddRange(root.GetComponentsInChildren<RoomBuilder>(true));
            holders.AddRange(root.GetComponentsInChildren<RoomMetadataHolder>(true));
        }

        if (builders.Count == 0 && holders.Count == 0)
            return;

        int moved = 0;
        foreach (RoomBuilder builder in builders)
        {
            if (MoveMetadata(builder)) moved++;
        }

        int removed = RemoveHolders(holders);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log($"{Tag} {path}：部屋 {builders.Count} 個のうち {moved} 個に設定を移し、RoomMetadataHolder を {removed} 個消しました");
    }

    private static void MigratePrefab(string path)
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
            return;

        GameObject root = PrefabUtility.LoadPrefabContents(path);

        foreach (RoomBuilder builder in root.GetComponentsInChildren<RoomBuilder>(true))
            MoveMetadata(builder);

        int removed = RemoveHolders(new List<RoomMetadataHolder>(root.GetComponentsInChildren<RoomMetadataHolder>(true)));

        PrefabUtility.SaveAsPrefabAsset(root, path);
        PrefabUtility.UnloadPrefabContents(root);
        Debug.Log($"{Tag} {path}：RoomMetadataHolder を {removed} 個消しました");
    }

    // RoomBuilder に設定がまだなければ、子オブジェクトから移す。移したら true
    private static bool MoveMetadata(RoomBuilder builder)
    {
        RoomMetadataHolder holder = builder.LegacyHolder;
        if (holder == null || holder.metadata == null)
            holder = FindHolderWithMetadata(builder);

        var so = new SerializedObject(builder);
        SerializedProperty metadata = so.FindProperty("metadata");

        bool moved = false;
        if (metadata.objectReferenceValue == null && holder != null)
        {
            metadata.objectReferenceValue = holder.metadata;
            moved = true;
        }

        so.FindProperty("metadataHolder").objectReferenceValue = null;
        so.ApplyModifiedPropertiesWithoutUndo();

        if (metadata.objectReferenceValue == null)
            Debug.LogWarning($"{Tag} {builder.name}：CSVの設定が見つかりません。Inspector で RoomMetadata を設定してください", builder);

        return moved;
    }

    private static RoomMetadataHolder FindHolderWithMetadata(RoomBuilder builder)
    {
        foreach (RoomMetadataHolder holder in builder.GetComponentsInChildren<RoomMetadataHolder>(true))
        {
            if (holder.metadata != null) return holder;
        }
        return null;
    }

    // RoomMetadataHolder だけが付いたオブジェクトは丸ごと消し、ほかの部品もあるときは部品だけ外す。
    // Prefab から来たものはシーン側で消せないので、Prefab の処理に任せる
    private static int RemoveHolders(List<RoomMetadataHolder> holders)
    {
        int removed = 0;

        foreach (RoomMetadataHolder holder in holders)
        {
            if (holder == null) continue;

            GameObject go = holder.gameObject;
            if (PrefabUtility.IsPartOfPrefabInstance(go) && !PrefabUtility.IsAddedGameObjectOverride(go))
                continue;

            if (go.transform.childCount == 0 && go.GetComponents<Component>().Length == 2)
                Object.DestroyImmediate(go);
            else
                Object.DestroyImmediate(holder);

            removed++;
        }

        return removed;
    }
}
