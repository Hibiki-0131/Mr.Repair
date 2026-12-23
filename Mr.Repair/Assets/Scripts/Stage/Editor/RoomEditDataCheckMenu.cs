using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// すべての RoomMetadata を RoomEditData で読み、ファイルを書き換えずに次のことを確かめる。
/// ・読み込める
/// ・何も変えずにCSVに戻すと、元のファイルと1文字も変わらない（保存しても差分が出ない）
/// ・マスを書き換えると、CSVのその1文字だけが変わる
/// ・元に戻すと「変更なし」に戻り、Undo 用の配列から地形を戻せる
/// </summary>
public static class RoomEditDataCheckMenu
{
    private const string Tag = "[Room Edit Data Check]";

    [MenuItem("Tools/Room Edit Data Check")]
    public static void Run()
    {
        int ok = 0;
        int ng = 0;

        foreach (string guid in AssetDatabase.FindAssets("t:RoomMetadata"))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var meta = AssetDatabase.LoadAssetAtPath<RoomMetadata>(path);
            if (meta == null || meta.roomCsv == null) continue;

            if (Check(meta, out string message))
            {
                ok++;
                Debug.Log($"{Tag} {meta.name}：{message}", meta);
            }
            else
            {
                ng++;
                Debug.LogError($"{Tag} {meta.name}：{message}", meta);
            }
        }

        Debug.Log($"{Tag} 終わりました（問題なし {ok} 部屋、問題あり {ng} 部屋）");
    }

    private static bool Check(RoomMetadata meta, out string message)
    {
        string roomText = meta.roomCsv.text;
        string colorText = meta.colorCsv != null ? meta.colorCsv.text : "";

        if (!RoomEditData.TryLoad(roomText, colorText, out RoomEditData data,
                out List<string> errors, out List<string> warnings))
        {
            message = "読み込めません\n" + string.Join("\n", errors);
            return false;
        }

        foreach (string w in warnings)
            Debug.LogWarning($"{Tag} {meta.name}：{w}", meta);

        // 何も変えずに戻すと、元と同じになるか
        if (data.RoomToText() != roomText)
        {
            message = "地形CSVを書き戻すと、元のファイルと変わってしまいます";
            return false;
        }

        if (meta.colorCsv != null && warnings.Count == 0 && data.ColorToText() != colorText)
        {
            message = "色CSVを書き戻すと、元のファイルと変わってしまいます";
            return false;
        }

        if (data.IsDirty)
        {
            message = "何も変えていないのに、変更ありになっています";
            return false;
        }

        // 1マス書き換えると、そのマスだけが変わるか
        if (!CheckOneCellEdit(data, out message))
            return false;

        message = $"OK（横{data.SizeX} × 高さ{data.SizeY} × 奥行き{data.SizeZ}）";
        return true;
    }

    private static bool CheckOneCellEdit(RoomEditData data, out string message)
    {
        int x = data.SizeX - 1, y = data.SizeY - 1, z = 0;
        int before = data.GetBlock(x, y, z);
        int after = before == 1 ? 0 : 1;

        string beforeText = data.RoomToText();
        data.SetBlock(x, y, z, after);
        string afterText = data.RoomToText();

        int[,,] parsed = StageCsv.Parse(afterText);
        int changed = CountDifferentChars(beforeText, afterText);
        bool dirtyAfterEdit = data.IsDirty;
        int[] snapshot = data.ExportBlocks();

        data.SetBlock(x, y, z, before); // 元に戻す（ファイルには書かない）

        if (!dirtyAfterEdit || parsed[x, y, z] != after || changed != 1)
        {
            message = $"マス ({x}, {y}, {z}) を書き換えたときの結果がおかしいです（変わった文字数 {changed}）";
            return false;
        }

        if (data.IsDirty)
        {
            message = "書き換えたマスを元に戻しても、変更ありのままになっています";
            return false;
        }

        // Undo 用の配列から戻せるか
        if (!data.ImportBlocks(snapshot) || data.GetBlock(x, y, z) != after || !data.IsDirty)
        {
            message = "Undo 用の配列から地形を戻せません";
            return false;
        }

        data.SetBlock(x, y, z, before);

        if (data.SetBlock(x, y, z, 9) || data.SetBlock(-1, 0, 0, 1))
        {
            message = "使えない番号や範囲の外のマスを書き換えられてしまいます";
            return false;
        }

        message = null;
        return true;
    }

    private static int CountDifferentChars(string a, string b)
    {
        if (a.Length != b.Length) return -1;

        int count = 0;
        for (int i = 0; i < a.Length; i++)
            if (a[i] != b[i]) count++;
        return count;
    }
}
