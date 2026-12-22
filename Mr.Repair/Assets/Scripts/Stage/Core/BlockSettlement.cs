using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 運べるブロックの着地。止まったブロックが穴にはまっていれば、地形の一部にする。
/// MonoBehaviour にはせず、RoomBuilder が持って LateUpdate から呼ぶ。
/// </summary>
public class BlockSettlement
{
    private readonly TerrainState terrain;
    private readonly List<PushableBlock> pending = new List<PushableBlock>();

    public BlockSettlement(TerrainState terrain)
    {
        this.terrain = terrain;
    }

    public void Enqueue(PushableBlock block)
    {
        if (!pending.Contains(block)) pending.Add(block);
    }

    // 待っているブロックをまとめて着地させる。地形が変わったら true を返す
    public bool SettlePending()
    {
        if (pending.Count == 0) return false;

        bool changed = false;
        foreach (PushableBlock block in pending)
        {
            if (block != null && TrySettle(block)) changed = true;
        }

        pending.Clear();
        return changed;
    }

    // まだ動いているブロックや、穴の上にないブロックは着地させない
    private bool TrySettle(PushableBlock block)
    {
        if (block.IsSettled) return false;
        if (block.GetComponent<Rigidbody>().velocity.sqrMagnitude > 0.01f) return false;

        if (!terrain.TryFillFromCarryBlock(block.transform.localPosition, out Vector3 snapped))
            return false;

        block.transform.localPosition = snapped;
        block.Freeze();
        block.MarkSettled();
        return true;
    }
}
