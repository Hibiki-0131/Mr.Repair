using System.Collections.Generic;

/// <summary>
/// エディタで編集中の1部屋分のデータ。地形と色を3次元配列 [x, y, z] で持つ。
/// CSVの文字列から作り、マスを書き換えて、CSVの文字列に戻す。
/// 画面やファイルには触らないので、ここだけで動きを確かめられる。
/// </summary>
public class RoomEditData
{
    private readonly int[,,] blocks; // 地形  0:空間 1:床 2:ゴール 3:運べるブロック
    private readonly int[,,] colors; // 色    0:標準の色 1〜9:パレットの番号

    // 保存するときに、元のファイルと同じ書き方に揃える（差分を最小にするため）
    private readonly TextStyle roomStyle;
    private readonly TextStyle colorStyle;

    public int SizeX => blocks.GetLength(0);
    public int SizeY => blocks.GetLength(1);
    public int SizeZ => blocks.GetLength(2);

    /// <summary>読み込みか最後の保存から、書き換えたマスがあるか</summary>
    public bool IsDirty { get; private set; }

    private RoomEditData(int[,,] blocks, int[,,] colors, TextStyle roomStyle, TextStyle colorStyle)
    {
        this.blocks = blocks;
        this.colors = colors;
        this.roomStyle = roomStyle;
        this.colorStyle = colorStyle;
    }

    // ================================
    // 作る
    // ================================

    /// <summary>
    /// 地形CSVと色CSVの文字列から作る。色CSVが空なら、すべて 0 で作る。
    /// 読めないときは false と、間違いの説明を返す。
    /// 色CSVの大きさが地形と違うときは、重なる部分だけ使い、warnings に書く。
    /// </summary>
    public static bool TryLoad(string roomText, string colorText,
        out RoomEditData data, out List<string> errors, out List<string> warnings)
    {
        data = null;
        errors = new List<string>();
        warnings = new List<string>();

        foreach (string e in StageCsvValidator.Validate(roomText, StageCsvValidator.MaxRoomCode))
            errors.Add($"地形CSV：{e}");

        bool hasColor = !string.IsNullOrWhiteSpace(colorText);
        if (hasColor)
        {
            foreach (string e in StageCsvValidator.Validate(colorText, StageCsvValidator.MaxColorCode))
                errors.Add($"色CSV：{e}");
        }

        if (errors.Count > 0)
            return false;

        int[,,] blocks = StageCsv.Parse(roomText);
        int[,,] colors = new int[blocks.GetLength(0), blocks.GetLength(1), blocks.GetLength(2)];

        if (hasColor)
        {
            int[,,] loaded = StageCsv.Parse(colorText);
            if (!StageCsvValidator.IsSameSize(blocks, loaded))
            {
                warnings.Add($"色CSVの大きさ（{StageCsvValidator.SizeText(loaded)}）が地形（{StageCsvValidator.SizeText(blocks)}）と違います。"
                    + "重なる部分だけ使い、保存すると地形と同じ大きさになります");
            }
            CopyOverlap(loaded, colors);
        }

        TextStyle roomStyle = TextStyle.Of(roomText);
        data = new RoomEditData(blocks, colors, roomStyle, hasColor ? TextStyle.Of(colorText) : roomStyle);
        return true;
    }

    /// <summary>何も置いていない部屋を作る。大きさは 1 以上</summary>
    public static RoomEditData CreateEmpty(int sizeX, int sizeY, int sizeZ)
    {
        var style = new TextStyle("\n", true);
        return new RoomEditData(new int[sizeX, sizeY, sizeZ], new int[sizeX, sizeY, sizeZ], style, style)
        {
            IsDirty = true, // まだファイルがないので、保存が必要
        };
    }

    // ================================
    // 読む・書き換える
    // ================================

    public bool InBounds(int x, int y, int z)
    {
        return x >= 0 && x < SizeX && y >= 0 && y < SizeY && z >= 0 && z < SizeZ;
    }

    public int GetBlock(int x, int y, int z) => blocks[x, y, z];
    public int GetColor(int x, int y, int z) => colors[x, y, z];

    /// <summary>地形を書き換える。範囲の外や使えない番号なら何もしない。変わったら true</summary>
    public bool SetBlock(int x, int y, int z, int code)
    {
        return Set(blocks, x, y, z, code, StageCsvValidator.MaxRoomCode);
    }

    /// <summary>色を書き換える。範囲の外や使えない番号なら何もしない。変わったら true</summary>
    public bool SetColor(int x, int y, int z, int code)
    {
        return Set(colors, x, y, z, code, StageCsvValidator.MaxColorCode);
    }

    private bool Set(int[,,] grid, int x, int y, int z, int code, int maxCode)
    {
        if (!InBounds(x, y, z) || code < 0 || code > maxCode) return false;
        if (grid[x, y, z] == code) return false;

        grid[x, y, z] = code;
        IsDirty = true;
        return true;
    }

    /// <summary>ゲームで使う形のコピー。RoomBuilder にそのまま渡せる</summary>
    public int[,,] CopyBlocks() => (int[,,])blocks.Clone();
    public int[,,] CopyColors() => (int[,,])colors.Clone();

    // ================================
    // CSVに戻す
    // ================================

    public string RoomToText() => roomStyle.Apply(StageCsv.ToText(blocks));
    public string ColorToText() => colorStyle.Apply(StageCsv.ToText(colors));

    /// <summary>ファイルに保存できたら呼ぶ</summary>
    public void MarkSaved()
    {
        IsDirty = false;
    }

    // ================================

    private static void CopyOverlap(int[,,] from, int[,,] to)
    {
        int w = System.Math.Min(from.GetLength(0), to.GetLength(0));
        int h = System.Math.Min(from.GetLength(1), to.GetLength(1));
        int d = System.Math.Min(from.GetLength(2), to.GetLength(2));

        for (int y = 0; y < h; y++)
            for (int z = 0; z < d; z++)
                for (int x = 0; x < w; x++)
                    to[x, y, z] = from[x, y, z];
    }

    // 改行コードと、最後に改行があるか
    private readonly struct TextStyle
    {
        private readonly string newLine;
        private readonly bool endsWithNewLine;

        public TextStyle(string newLine, bool endsWithNewLine)
        {
            this.newLine = newLine;
            this.endsWithNewLine = endsWithNewLine;
        }

        public static TextStyle Of(string text)
        {
            string newLine = text.Contains("\r\n") ? "\r\n" : "\n";
            return new TextStyle(newLine, text.EndsWith("\n"));
        }

        // StageCsv.ToText() は "\n" 区切りで、最後に改行がない
        public string Apply(string text)
        {
            if (newLine != "\n") text = text.Replace("\n", newLine);
            return endsWithNewLine ? text + newLine : text;
        }
    }
}
