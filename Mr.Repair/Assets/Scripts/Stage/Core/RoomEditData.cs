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

    // 読み込んだとき・最後に保存したときの中身。null ならまだファイルがない
    private int[,,] savedBlocks;
    private int[,,] savedColors;

    /// <summary>
    /// 読み込みか最後の保存のときと、中身が違うか。
    /// 塗ってから元に戻した（Undoした）ときは、変更なしに戻る。
    /// </summary>
    public bool IsDirty => !SameGrid(blocks, savedBlocks) || !SameGrid(colors, savedColors);

    private RoomEditData(int[,,] blocks, int[,,] colors, TextStyle roomStyle, TextStyle colorStyle, bool saved)
    {
        this.blocks = blocks;
        this.colors = colors;
        this.roomStyle = roomStyle;
        this.colorStyle = colorStyle;

        if (saved) MarkSaved();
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
        data = new RoomEditData(blocks, colors, roomStyle, hasColor ? TextStyle.Of(colorText) : roomStyle, saved: true);
        return true;
    }

    /// <summary>何も置いていない部屋を作る。大きさは 1 以上</summary>
    public static RoomEditData CreateEmpty(int sizeX, int sizeY, int sizeZ)
    {
        var style = new TextStyle("\n", true);
        // まだファイルがないので、保存が必要（IsDirty が true になる）
        return new RoomEditData(new int[sizeX, sizeY, sizeZ], new int[sizeX, sizeY, sizeZ], style, style, saved: false);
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
        return true;
    }

    // ================================
    // Undo 用に、地形を1列の配列にする
    // ================================

    /// <summary>地形を1列の配列にしたコピー。Unity が保存できる形なので、Undo に使う</summary>
    public int[] ExportBlocks()
    {
        var flat = new int[SizeX * SizeY * SizeZ];
        for (int y = 0; y < SizeY; y++)
            for (int z = 0; z < SizeZ; z++)
                for (int x = 0; x < SizeX; x++)
                    flat[FlatIndex(x, y, z)] = blocks[x, y, z];
        return flat;
    }

    /// <summary>ExportBlocks() で作った配列から地形を戻す。大きさが合わなければ何もせず false</summary>
    public bool ImportBlocks(int[] flat)
    {
        if (flat == null || flat.Length != SizeX * SizeY * SizeZ) return false;

        for (int y = 0; y < SizeY; y++)
            for (int z = 0; z < SizeZ; z++)
                for (int x = 0; x < SizeX; x++)
                {
                    int code = flat[FlatIndex(x, y, z)];
                    if (code < 0 || code > StageCsvValidator.MaxRoomCode) return false;
                    blocks[x, y, z] = code;
                }
        return true;
    }

    private int FlatIndex(int x, int y, int z)
    {
        return (y * SizeZ + z) * SizeX + x;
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
        savedBlocks = (int[,,])blocks.Clone();
        savedColors = (int[,,])colors.Clone();
    }

    // ================================

    private static bool SameGrid(int[,,] a, int[,,] b)
    {
        if (b == null) return false;

        for (int axis = 0; axis < 3; axis++)
            if (a.GetLength(axis) != b.GetLength(axis)) return false;

        int w = a.GetLength(0), h = a.GetLength(1), d = a.GetLength(2);
        for (int y = 0; y < h; y++)
            for (int z = 0; z < d; z++)
                for (int x = 0; x < w; x++)
                    if (a[x, y, z] != b[x, y, z]) return false;

        return true;
    }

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
