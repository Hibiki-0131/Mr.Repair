using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 3Dプレビューに描く面の一覧を、部屋のデータから作る。
/// ・編集中の層より上は描かない（見下ろしたとき、今の層がいちばん上になる）
/// ・編集中の層は2Dのマス目と同じ色、下の層は薄くする（選べば半透明にする）
/// ・隣が埋まっている面は見えないので作らない
/// 視点には関係しないので、塗ったときや層を変えたときだけ作り直せばよい。
/// </summary>
public class RoomPreviewFaces
{
    public struct Face
    {
        public Vector3 A, B, C, D; // 部屋の中の4つの角
        public Vector3 Normal;     // 面の向き（外向き）
        public Color Color;
    }

    private const float BelowLayerAlpha = 0.25f;

    // 6方向の面：外向きの向き、4つの角（マスの角からのずれ）、明るさ
    private static readonly Vector3Int[] Normals =
    {
        Vector3Int.left, Vector3Int.right, Vector3Int.down, Vector3Int.up, new Vector3Int(0, 0, -1), new Vector3Int(0, 0, 1),
    };

    private static readonly Vector3[][] Corners =
    {
        new[] { new Vector3(0, 0, 0), new Vector3(0, 1, 0), new Vector3(0, 1, 1), new Vector3(0, 0, 1) },
        new[] { new Vector3(1, 0, 0), new Vector3(1, 0, 1), new Vector3(1, 1, 1), new Vector3(1, 1, 0) },
        new[] { new Vector3(0, 0, 0), new Vector3(0, 0, 1), new Vector3(1, 0, 1), new Vector3(1, 0, 0) },
        new[] { new Vector3(0, 1, 0), new Vector3(1, 1, 0), new Vector3(1, 1, 1), new Vector3(0, 1, 1) },
        new[] { new Vector3(0, 0, 0), new Vector3(1, 0, 0), new Vector3(1, 1, 0), new Vector3(0, 1, 0) },
        new[] { new Vector3(0, 0, 1), new Vector3(0, 1, 1), new Vector3(1, 1, 1), new Vector3(1, 0, 1) },
    };

    // 上の面を明るく、下の面を暗くして、立体に見せる
    private static readonly float[] Shades = { 0.6f, 0.6f, 0.4f, 1f, 0.75f, 0.75f };

    public List<Face> Faces { get; } = new List<Face>();

    public void Build(RoomEditData data, int layer, bool translucentBelow)
    {
        Faces.Clear();

        for (int y = 0; y <= layer && y < data.SizeY; y++)
            for (int z = 0; z < data.SizeZ; z++)
                for (int x = 0; x < data.SizeX; x++)
                {
                    int code = data.GetBlock(x, y, z);
                    if (code == 0) continue;

                    Color baseColor = RoomPaintColors.BlockColors[code];
                    if (y < layer)
                    {
                        baseColor = Color.Lerp(baseColor, Color.gray, 0.5f);
                        if (translucentBelow) baseColor.a = BelowLayerAlpha;
                    }

                    for (int i = 0; i < Normals.Length; i++)
                    {
                        Vector3Int n = Normals[i];
                        if (IsSolid(data, x + n.x, y + n.y, z + n.z, layer)) continue;

                        Vector3 cell = new Vector3(x, y, z);
                        Color shaded = baseColor * Shades[i];
                        shaded.a = baseColor.a;

                        Faces.Add(new Face
                        {
                            A = cell + Corners[i][0],
                            B = cell + Corners[i][1],
                            C = cell + Corners[i][2],
                            D = cell + Corners[i][3],
                            Normal = n,
                            Color = shaded,
                        });
                    }
                }
    }

    // 隠している上の層は、空いているものとして扱う（今の層の上の面を描くため）
    private static bool IsSolid(RoomEditData data, int x, int y, int z, int layer)
    {
        if (!data.InBounds(x, y, z) || y > layer) return false;
        return data.GetBlock(x, y, z) != 0;
    }
}
