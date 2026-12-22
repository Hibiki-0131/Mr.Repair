using UnityEditor;
using UnityEngine;

/// <summary>
/// 部屋ごとに、まとめる前と後のコライダーの数を表示する。
/// </summary>
public static class StageColliderReportMenu
{
    private const string MetadataFolder = "Assets/Data/Room_Data";
    private const string Tag = "[Stage Collider Report]";

    [MenuItem("Tools/Stage Collider Report")]
    public static void Report()
    {
        int totalBefore = 0;
        int totalAfter = 0;

        foreach (string guid in AssetDatabase.FindAssets("t:RoomMetadata", new[] { MetadataFolder }))
        {
            var meta = AssetDatabase.LoadAssetAtPath<RoomMetadata>(AssetDatabase.GUIDToAssetPath(guid));
            if (meta.roomCsv == null) continue;
            if (StageCsvValidator.Validate(meta.roomCsv.text, StageCsvValidator.MaxRoomCode).Count > 0) continue;

            bool[,,] solid = ToSolid(StageCsv.Parse(meta.roomCsv.text));
            int before = GreedyMerger.CountSolid(solid);
            int after = GreedyMerger.Merge(solid).Count;

            totalBefore += before;
            totalAfter += after;
            Debug.Log($"{Tag} {meta.name}：{before}個 → {after}個", meta);
        }

        Debug.Log($"{Tag} 合計：{totalBefore}個 → {totalAfter}個");
    }

    // RoomBuilder と同じく、床(1)とゴール(2)を地形として扱う
    private static bool[,,] ToSolid(int[,,] grid)
    {
        var solid = new bool[grid.GetLength(0), grid.GetLength(1), grid.GetLength(2)];

        for (int x = 0; x < grid.GetLength(0); x++)
            for (int y = 0; y < grid.GetLength(1); y++)
                for (int z = 0; z < grid.GetLength(2); z++)
                    solid[x, y, z] = grid[x, y, z] == 1 || grid[x, y, z] == 2;

        return solid;
    }
}