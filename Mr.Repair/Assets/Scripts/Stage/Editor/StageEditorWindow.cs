using UnityEditor;
using UnityEngine;

/// <summary>
/// 部屋のPrefabとRoomMetadataを選んで、シーンに部屋を置くウィンドウ。
/// </summary>
public class StageEditorWindow : EditorWindow
{
    private RoomMetadata selectedMetadata;
    private GameObject roomPrefab;
    private Vector3 spawnPosition = Vector3.zero;

    [MenuItem("Tools/Stage Editor")]
    public static void Open()
    {
        GetWindow<StageEditorWindow>("Stage Editor");
    }

    private void OnGUI()
    {
        GUILayout.Label("Room Placement", EditorStyles.boldLabel);

        roomPrefab = (GameObject)EditorGUILayout.ObjectField(
            "RoomRoot Prefab", roomPrefab, typeof(GameObject), false);

        selectedMetadata = (RoomMetadata)EditorGUILayout.ObjectField(
            "Room Metadata", selectedMetadata, typeof(RoomMetadata), false);

        spawnPosition = EditorGUILayout.Vector3Field("Spawn Position", spawnPosition);

        GUILayout.Space(10);

        using (new EditorGUI.DisabledScope(roomPrefab == null || selectedMetadata == null))
        {
            if (GUILayout.Button("Create Room in Scene"))
                CreateRoomInScene();
        }
    }

    private void CreateRoomInScene()
    {
        var room = (GameObject)PrefabUtility.InstantiatePrefab(roomPrefab);
        if (room == null)
        {
            Debug.LogError("[Stage Editor] Prefab をシーンに置けませんでした");
            return;
        }

        Undo.RegisterCreatedObjectUndo(room, "Create Room");

        room.name = selectedMetadata.roomName;
        room.transform.position = spawnPosition;
        room.transform.rotation = Quaternion.identity;
        room.transform.localScale = Vector3.one;

        // 部屋に必要なコンポーネントは RoomBuilder だけ
        var builder = room.GetComponent<RoomBuilder>() ?? room.AddComponent<RoomBuilder>();

        EnsureMetadataHolder(room).metadata = selectedMetadata;
        EnsureContentRoot(room, builder);

        builder.BuildForEditor(selectedMetadata);

        Selection.activeGameObject = room;
        EditorGUIUtility.PingObject(room);
    }

    // CSVの設定を持つ子オブジェクト。無ければ作る
    private static RoomMetadataHolder EnsureMetadataHolder(GameObject room)
    {
        var holder = room.GetComponentInChildren<RoomMetadataHolder>();
        if (holder != null) return holder;

        var holderGO = new GameObject("RoomMetadataHolder");
        holderGO.transform.SetParent(room.transform, false);
        return holderGO.AddComponent<RoomMetadataHolder>();
    }

    // 床やブロックを並べる親オブジェクト。部屋に1つだけ作る
    private static void EnsureContentRoot(GameObject room, RoomBuilder builder)
    {
        if (builder.ContentRoot != null) return;

        Transform existing = room.transform.Find("ContentRoot");
        if (existing != null)
        {
            builder.SetContentRoot(existing);
            return;
        }

        var contentRootGO = new GameObject("ContentRoot");
        contentRootGO.transform.SetParent(room.transform, false);
        builder.SetContentRoot(contentRootGO.transform);
    }
}
