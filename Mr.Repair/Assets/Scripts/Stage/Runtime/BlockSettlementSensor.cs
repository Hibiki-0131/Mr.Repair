using System.Collections;
using UnityEngine;

/// <summary>
/// 運べるブロックが地形に触れたことを、部屋（RoomBuilder）に知らせる。
/// 部屋の ContentRoot の子として置かれる前提で、親から部屋を探す。
/// </summary>
[RequireComponent(typeof(PushableBlock))]
public class BlockSettlementSensor : MonoBehaviour
{
    private PushableBlock block;
    private RoomBuilder room;

    private void Awake()
    {
        block = GetComponent<PushableBlock>();
    }

    private void Start()
    {
        room = GetComponentInParent<RoomBuilder>();

        if (room == null)
            Debug.LogWarning("[BlockSettlementSensor] 部屋の外に置かれているため、着地しません", this);
    }

    // 地形のコライダー（Ground タグ）に触れたときだけ知らせる
    private void OnCollisionEnter(Collision collision)
    {
        if (room == null) return;
        if (!collision.collider.CompareTag("Ground")) return;

        StartCoroutine(WaitAndReport());
    }

    // 物理の計算が終わり、速度が落ち着いてから知らせる
    private IEnumerator WaitAndReport()
    {
        yield return new WaitForFixedUpdate();
        room.RequestSettle(block);
    }
}
