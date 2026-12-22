using System.Collections.Generic;
using System.Text;

/// <summary>
/// ステージCSVの読み書き。文字列と3次元配列 [x, y, z] を相互に変換する。
/// 1行が横(x)、行の並びが奥行き(z)、"---" で区切ったまとまりが1段(y)を表す。
/// </summary>
public static class StageCsv
{
    private const string LayerSeparator = "---";

    // CSVの文字列を3次元配列にする
    public static int[,,] Parse(string text)
    {
        List<List<string>> layers = SplitLayers(text);

        int height = layers.Count;
        int depth = layers[0].Count;
        int width = layers[0][0].Length;

        int[,,] grid = new int[width, height, depth];

        for (int y = 0; y < height; y++)
            for (int row = 0; row < depth; row++)
                for (int x = 0; x < width; x++)
                    grid[x, y, RowToZ(row, depth)] = layers[y][row][x] - '0';

        return grid;
    }

    // 3次元配列をCSVの文字列にする
    public static string ToText(int[,,] grid)
    {
        int width = grid.GetLength(0);
        int height = grid.GetLength(1);
        int depth = grid.GetLength(2);

        var lines = new List<string>();

        for (int y = 0; y < height; y++)
        {
            if (y > 0) lines.Add(LayerSeparator);

            for (int row = 0; row < depth; row++)
            {
                var line = new StringBuilder(width);
                for (int x = 0; x < width; x++)
                    line.Append((char)('0' + grid[x, y, RowToZ(row, depth)]));
                lines.Add(line.ToString());
            }
        }

        return string.Join("\n", lines);
    }

    // 区切り線ごとに、1段分の行をまとめる。空行は読み飛ばす
    private static List<List<string>> SplitLayers(string text)
    {
        var layers = new List<List<string>>();
        var current = new List<string>();

        foreach (string line in text.Replace("\r", "").Split('\n'))
        {
            if (string.IsNullOrWhiteSpace(line)) continue;

            if (line.StartsWith(LayerSeparator))
            {
                layers.Add(current);
                current = new List<string>();
                continue;
            }

            current.Add(line);
        }

        layers.Add(current);
        return layers;
    }

    // CSVは上の行ほど奥になるように書くので、行番号とzは逆順になる
    private static int RowToZ(int row, int depth)
    {
        return depth - 1 - row;
    }
}