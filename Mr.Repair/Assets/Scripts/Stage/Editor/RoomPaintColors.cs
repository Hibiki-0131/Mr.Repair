using UnityEngine;

/// <summary>
/// Room Paint の2Dマス目と3Dプレビューで使う、ブロックの名前と色。番号は CSV と同じ。
/// 両方で同じ色を使うために、1か所にまとめる。
/// </summary>
public static class RoomPaintColors
{
    public static readonly string[] BlockNames = { "空間", "床", "ゴール", "運べるブロック" };

    public static readonly Color[] BlockColors =
    {
        new Color(0.18f, 0.18f, 0.18f),
        new Color(0.75f, 0.75f, 0.75f),
        new Color(0.35f, 0.80f, 0.40f),
        new Color(0.95f, 0.60f, 0.20f),
    };

    public static readonly Color EditingLayer = new Color(0.89f, 0.29f, 0.29f); // 編集中の層の枠
}
