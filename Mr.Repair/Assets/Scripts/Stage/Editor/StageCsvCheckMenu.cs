using UnityEditor;
using UnityEngine;

/// <summary>
/// すべてのステージCSVを読み込み、書き出して読み直しても同じ内容になるかを確かめる。
/// </summary>
public static class StageCsvCheckMenu
{
    private const string CsvFolder = "Assets/Data/Room_Data/CSV";

    [MenuItem("Tools/Stage CSV Check")]
    public static void CheckAll()
    {
        int okCount = 0;
        string[] guids = AssetDatabase.FindAssets("t:TextAsset", new[] { CsvFolder });

        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var csv = AssetDatabase.LoadAssetAtPath<TextAsset>(path);

            int[,,] before = StageCsv.Parse(csv.text);
            int[,,] after = StageCsv.Parse(StageCsv.ToText(before));

            if (IsSame(before, after)) okCount++;
            else Debug.LogError($"[Stage CSV Check] 内容が変わりました: {path}", csv);
        }

        Debug.Log($"[Stage CSV Check] {okCount} / {guids.Length} 個のCSVが問題ありません");
    }

    private static bool IsSame(int[,,] a, int[,,] b)
    {
        for (int axis = 0; axis < 3; axis++)
            if (a.GetLength(axis) != b.GetLength(axis)) return false;

        for (int x = 0; x < a.GetLength(0); x++)
            for (int y = 0; y < a.GetLength(1); y++)
                for (int z = 0; z < a.GetLength(2); z++)
                    if (a[x, y, z] != b[x, y, z]) return false;

        return true;
    }
}