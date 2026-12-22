using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 地形のコライダーを作り直す。まとめ方は GreedyMerger に任せ、
/// このクラスは Unity の BoxCollider を付け外しするだけにする。
/// </summary>
public static class VoxelColliderUtility
{
    public static void BuildColliders(
        Transform contentRoot,
        bool[,,] solid,
        float voxelSize,
        int yOffset,
        RoomBuilder owner)
    {
        if (contentRoot == null || solid == null)
            return;

        RemoveTerrainColliders(contentRoot);

        foreach (VoxelBox box in GreedyMerger.Merge(solid))
        {
            AddCollider(contentRoot, box, voxelSize, yOffset);
        }

        // この Collider 群がどの部屋のものかを示す印を、contentRoot に 1 つだけ付ける
        var ownerTag = contentRoot.GetComponent<RoomColliderOwner>();
        if (ownerTag == null)
            ownerTag = contentRoot.gameObject.AddComponent<RoomColliderOwner>();

        ownerTag.Owner = owner;
    }

    // contentRoot と、その子に付いた地形の Collider を消す。運べるブロックの Collider は残す
    private static void RemoveTerrainColliders(Transform contentRoot)
    {
        foreach (var col in contentRoot.GetComponents<BoxCollider>())
            DestroyCollider(col);

        foreach (Transform child in contentRoot)
        {
            if (child.GetComponent<PushableBlock>() != null)
                continue;

            var childCol = child.GetComponent<BoxCollider>();
            if (childCol != null)
                DestroyCollider(childCol);
        }
    }

    // エディタで再生していないときは Destroy が使えないため、すぐに消す
    private static void DestroyCollider(Collider col)
    {
        if (Application.isPlaying)
            Object.Destroy(col);
        else
            Object.DestroyImmediate(col);
    }

    // セルの範囲を、contentRoot ローカル座標の BoxCollider にする
    private static void AddCollider(Transform parent, VoxelBox box, float voxelSize, int yOffset)
    {
        // RoomBuilder がブロックを置くセル中心と同じ計算にする
        float centerX = (box.MinX + box.MaxX + 1) * 0.5f * voxelSize;
        float centerY = ((box.MinY + box.MaxY + 1) * 0.5f + yOffset) * voxelSize;
        float centerZ = (box.MinZ + box.MaxZ + 1) * 0.5f * voxelSize;

        var col = parent.gameObject.AddComponent<BoxCollider>();
        col.center = new Vector3(centerX, centerY, centerZ);
        col.size = new Vector3(box.SizeX, box.SizeY, box.SizeZ) * voxelSize;
    }
}