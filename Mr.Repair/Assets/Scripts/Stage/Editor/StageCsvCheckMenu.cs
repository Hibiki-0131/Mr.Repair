using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// すべてのステージCSVに間違いがないか、書き出して読み直しても同じ内容になるかを確かめる。
/// 部屋ごとに、地形CSVと色CSVの大きさがそろっているかも調べる。
/// </summary>
public static class StageCsvCheckMenu
{
    private const string CsvFolder = "Assets/Data/Room_Data/CSV";
    private const string MetadataFolder = "Assets/Data/Room_Data";
    private const string Tag = "[Stage CSV Check]";

    [MenuItem("Tools/Stage CSV Check")]
    public static void CheckAll()
    {
        int okCount = 0;
        string[] guids = AssetDatabase.FindAssets("t:TextAsset", new[] { CsvFolder });

        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var csv = AssetDatabase.LoadAssetAtPath<TextAsset>(path);

            if (CheckCsv(csv, path)) okCount++;
        }

        Debug.Log($"{Tag} {okCount} / {guids.Length} 個のCSVが問題ありません");

        CheckRoomPairs();
    }

    // 1つのCSVを調べる。問題なければ true
    private static bool CheckCsv(TextAsset csv, string path)
    {
        int maxCode = path.Contains("/ColorCSV/")
            ? StageCsvValidator.MaxColorCode
            : StageCsvValidator.MaxRoomCode;

        List<string> errors = StageCsvValidator.Validate(csv.text, maxCode);
        if (errors.Count > 0)
        {
            Debug.LogError($"{Tag} {path} に間違いがあります\n" + string.Join("\n", errors), csv);
            return false;
        }

        int[,,] before = StageCsv.Parse(csv.text);
        int[,,] after = StageCsv.Parse(StageCsv.ToText(before));

        if (!IsSame(before, after))
        {
            Debug.LogError($"{Tag} 書き出して読み直すと内容が変わりました: {path}", csv);
            return false;
        }

        return true;
    }

    // 部屋ごとに、地形CSVと色CSVの大きさを比べる
    private static void CheckRoomPairs()
    {
        foreach (string guid in AssetDatabase.FindAssets("t:RoomMetadata", new[] { MetadataFolder }))
        {
            var meta = AssetDatabase.LoadAssetAtPath<RoomMetadata>(AssetDatabase.GUIDToAssetPath(guid));

            if (meta.roomCsv == null)
            {
                Debug.LogError($"{Tag} {meta.name}：地形CSVが設定されていません", meta);
                continue;
            }
            if (meta.colorCsv == null) continue;

            if (StageCsvValidator.Validate(meta.roomCsv.text, StageCsvValidator.MaxRoomCode).Count > 0) continue;
            if (StageCsvValidator.Validate(meta.colorCsv.text, StageCsvValidator.MaxColorCode).Count > 0) continue;

            int[,,] room = StageCsv.Parse(meta.roomCsv.text);
            int[,,] color = StageCsv.Parse(meta.colorCsv.text);
            string sizes = $"地形 {StageCsvValidator.SizeText(room)}、色 {StageCsvValidator.SizeText(color)}";

            if (!StageCsvValidator.IsColorLargeEnough(room, color))
                Debug.LogError($"{Tag} {meta.name}：色CSVが地形CSVより小さいです（{sizes}）", meta);
            else if (!StageCsvValidator.IsSameSize(room, color))
                Debug.LogWarning($"{Tag} {meta.name}：地形CSVと色CSVの大きさが違います（{sizes}）", meta);
        }
    }

    private static bool IsSame(int[,,] a, int[,,] b)
    {
        if (!StageCsvValidator.IsSameSize(a, b)) return false;

        for (int x = 0; x < a.GetLength(0); x++)
            for (int y = 0; y < a.GetLength(1); y++)
                for (int z = 0; z < a.GetLength(2); z++)
                    if (a[x, y, z] != b[x, y, z]) return false;

        return true;
    }
}