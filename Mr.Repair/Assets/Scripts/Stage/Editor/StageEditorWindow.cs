using UnityEditor;
using UnityEngine;

/// <summary>
/// 部屋のPrefab・RoomMetadata・BlockPaletteを選んで、シーンに部屋を置くウィンドウ。
/// </summary>
public class StageEditorWindow : EditorWindow
{
    private RoomMetadata selectedMetadata;
    private BlockPalette palette;
    private GameObject roomPrefab;
    private Vector3 spawnPosition = Vector3.zero;

    [MenuItem("Tools/Stage Editor")]
    public static void Open()
    {
        GetWindow<StageEditorWindow>("Stage Editor");
    }

    // パレットはプロジェクトに1つだけの想定なので、開いたときに自動で入れる
    private void OnEnable()
    {
        if (palette == null)
            palette = FindPalette();
    }

    private static BlockPalette FindPalette()
    {
        string[] guids = AssetDatabase.FindAssets("t:BlockPalette");
        if (guids.Length == 0) return null;

        return AssetDatabase.LoadAssetAtPath<BlockPalette>(AssetDatabase.GUIDToAssetPath(guids[0]));
    }

    private void OnGUI()
    {
        GUILayout.Label("Room Placement", EditorStyles.boldLabel);

        roomPrefab = (GameObject)EditorGUILayout.ObjectField(
            "RoomRoot Prefab", roomPrefab, typeof(GameObject), false);

        selectedMetadata = (RoomMetadata)EditorGUILayout.ObjectField(
            "Room Metadata", selectedMetadata, typeof(RoomMetadata), false);

        palette = (BlockPalette)EditorGUILayout.ObjectField(
            "Block Palette", palette, typeof(BlockPalette), false);

        spawnPosition = EditorGUILayout.Vector3Field("Spawn Position", spawnPosition);

        GUILayout.Space(10);

        using (new EditorGUI.DisabledScope(roomPrefab == null || selectedMetadata == null || palette == null))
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

        // 部屋に必要なコンポーネントは RoomBuilder だけ。
        // RoomCube.prefab では子オブジェクトに付いているので、子まで探す
        var builder = room.GetComponentInChildren<RoomBuilder>();
        if (builder == null)
            builder = room.AddComponent<RoomBuilder>();

        EnsureContentRoot(room, builder);

        builder.BuildForEditor(selectedMetadata, palette);

        Selection.activeGameObject = room;
        EditorGUIUtility.PingObject(room);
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