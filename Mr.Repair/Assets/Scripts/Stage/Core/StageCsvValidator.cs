using System.Collections.Generic;

/// <summary>
/// ステージCSVの間違いを探す。間違いごとに、ファイルの何行目かが分かる文を返す。
/// StageCsv.Parse() は間違いのあるCSVを読むと止まってしまうため、先にこちらで調べる。
/// </summary>
public static class StageCsvValidator
{
    public const int MaxRoomCode = 3;  // 地形CSV  0:空間 1:床 2:ゴール 3:運べるブロック
    public const int MaxColorCode = 9; // 色CSV    0:標準の色 1?9:パレットの番号

    private const string LayerSeparator = "---";

    // 1行分の文字と、ファイルでの行番号
    private struct Row
    {
        public string Text;
        public int LineNumber;
    }

    // CSVの間違いを探す。間違いがなければ空のリストを返す
    public static List<string> Validate(string text, int maxCode)
    {
        var errors = new List<string>();
        List<List<Row>> layers = ReadLayers(text, errors);

        if (layers.Count == 0 || layers[0].Count == 0)
        {
            errors.Add("1段目に行がありません");
            return errors;
        }

        int width = layers[0][0].Text.Length;
        int depth = layers[0].Count;

        for (int y = 0; y < layers.Count; y++)
        {
            if (layers[y].Count != depth)
            {
                errors.Add($"{y + 1}段目：行の数が{layers[y].Count}行です（1段目と同じ{depth}行にしてください）");
            }

            foreach (Row row in layers[y])
            {
                CheckRow(row, width, maxCode, errors);
            }
        }

        return errors;
    }

    // 地形CSVと色CSVの大きさを比べる。色CSVの方が小さいと、色を読むときに範囲の外になる
    public static bool IsColorLargeEnough(int[,,] room, int[,,] color)
    {
        for (int axis = 0; axis < 3; axis++)
            if (color.GetLength(axis) < room.GetLength(axis)) return false;

        return true;
    }

    public static bool IsSameSize(int[,,] a, int[,,] b)
    {
        for (int axis = 0; axis < 3; axis++)
            if (a.GetLength(axis) != b.GetLength(axis)) return false;

        return true;
    }

    // 大きさの説明。例「横13 × 高さ14 × 奥行き13」
    public static string SizeText(int[,,] grid)
    {
        return $"横{grid.GetLength(0)} × 高さ{grid.GetLength(1)} × 奥行き{grid.GetLength(2)}";
    }

    // 区切り線ごとに、1段分の行をまとめる。StageCsv.Parse() と同じく空行は読み飛ばす
    private static List<List<Row>> ReadLayers(string text, List<string> errors)
    {
        var layers = new List<List<Row>>();
        var current = new List<Row>();
        string[] lines = text.Replace("\r", "").Split('\n');

        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i];
            if (string.IsNullOrWhiteSpace(line)) continue;

            if (line.StartsWith(LayerSeparator))
            {
                if (current.Count == 0)
                    errors.Add($"{i + 1}行目：区切り線の前に行がありません（「---」が続いていないか見てください）");

                layers.Add(current);
                current = new List<Row>();
                continue;
            }

            current.Add(new Row { Text = line, LineNumber = i + 1 });
        }

        if (current.Count == 0 && layers.Count > 0)
            errors.Add("最後の区切り線の後に行がありません（ファイルの最後の「---」を消してください）");

        layers.Add(current);
        return layers;
    }

    // 1行の文字数と、使える文字かを調べる。1行に間違いが多くても、文字の間違いは最初の1つだけ出す
    private static void CheckRow(Row row, int width, int maxCode, List<string> errors)
    {
        if (row.Text.Length != width)
        {
            errors.Add($"{row.LineNumber}行目：{row.Text.Length}文字あります（{width}文字にしてください）");
        }

        if (row.Text.Contains(","))
        {
            errors.Add($"{row.LineNumber}行目：カンマが入っています（数字だけを並べてください）");
            return;
        }

        for (int x = 0; x < row.Text.Length; x++)
        {
            char c = row.Text[x];
            if (c >= '0' && c <= '0' + maxCode) continue;

            string shown = c == ' ' ? "空白" : $"「{c}」";
            errors.Add($"{row.LineNumber}行目の{x + 1}文字目：{shown}は使えません（0?{maxCode}の数字にしてください）");
            return;
        }
    }
}