using System.Collections.Generic;

/// <summary>
/// グリッド上の直方体。最小と最大のセル番号を持ち、どちらのセルも含む。
/// </summary>
public readonly struct VoxelBox
{
    public readonly int MinX, MinY, MinZ;
    public readonly int MaxX, MaxY, MaxZ;

    public VoxelBox(int minX, int minY, int minZ, int maxX, int maxY, int maxZ)
    {
        MinX = minX; MinY = minY; MinZ = minZ;
        MaxX = maxX; MaxY = maxY; MaxZ = maxZ;
    }

    public int SizeX => MaxX - MinX + 1;
    public int SizeY => MaxY - MinY + 1;
    public int SizeZ => MaxZ - MinZ + 1;
}

/// <summary>
/// 埋まっているセルを、なるべく少ない直方体にまとめる（Greedy Meshing の考え方）。
/// 横(x) → 奥(z) → 上(y) の順に、伸ばせるだけ伸ばす。
/// Unity に依存しないので、エディタでもゲーム中でも、テストでも同じように使える。
/// </summary>
public static class GreedyMerger
{
    public static List<VoxelBox> Merge(bool[,,] solid)
    {
        int width = solid.GetLength(0);
        int height = solid.GetLength(1);
        int depth = solid.GetLength(2);

        var used = new bool[width, height, depth];
        var boxes = new List<VoxelBox>();

        for (int y = 0; y < height; y++)
            for (int z = 0; z < depth; z++)
                for (int x = 0; x < width; x++)
                {
                    if (!solid[x, y, z] || used[x, y, z]) continue;

                    int maxX = x;
                    while (maxX + 1 < width && CanUse(solid, used, maxX + 1, maxX + 1, y, y, z, z))
                        maxX++;

                    int maxZ = z;
                    while (maxZ + 1 < depth && CanUse(solid, used, x, maxX, y, y, maxZ + 1, maxZ + 1))
                        maxZ++;

                    int maxY = y;
                    while (maxY + 1 < height && CanUse(solid, used, x, maxX, maxY + 1, maxY + 1, z, maxZ))
                        maxY++;

                    var box = new VoxelBox(x, y, z, maxX, maxY, maxZ);
                    MarkUsed(used, box);
                    boxes.Add(box);
                }

        return boxes;
    }

    // 埋まっているセルの数。まとめる前のコライダーの数と同じ
    public static int CountSolid(bool[,,] solid)
    {
        int count = 0;
        foreach (bool cell in solid)
            if (cell) count++;
        return count;
    }

    // 範囲のセルがすべて埋まっていて、まだどの直方体にも使われていないか
    private static bool CanUse(bool[,,] solid, bool[,,] used,
        int minX, int maxX, int minY, int maxY, int minZ, int maxZ)
    {
        for (int y = minY; y <= maxY; y++)
            for (int z = minZ; z <= maxZ; z++)
                for (int x = minX; x <= maxX; x++)
                    if (!solid[x, y, z] || used[x, y, z]) return false;

        return true;
    }

    private static void MarkUsed(bool[,,] used, VoxelBox box)
    {
        for (int y = box.MinY; y <= box.MaxY; y++)
            for (int z = box.MinZ; z <= box.MaxZ; z++)
                for (int x = box.MinX; x <= box.MaxX; x++)
                    used[x, y, z] = true;
    }
}