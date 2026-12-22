using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// シーン内の部屋とプレイヤーをまとめてリセットする。
/// 部屋（RoomBuilder）は自分から登録し、無ければこのオブジェクトを自動で作る。
/// </summary>
public class StageRuntimeManager : MonoBehaviour
{
    public static StageRuntimeManager Instance { get; private set; }

    private readonly List<RoomBuilder> rooms = new List<RoomBuilder>();

    private Rigidbody playerRb;
    private Vector3 playerStartPos;
    private Quaternion playerStartRot;
    private bool startPositionRecorded;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
    }

    // 無ければ作る
    public static StageRuntimeManager EnsureExists()
    {
        if (Instance != null)
            return Instance;

        var go = new GameObject("StageRuntimeManager");
        return go.AddComponent<StageRuntimeManager>();
    }

    public void RegisterRoom(RoomBuilder room)
    {
        if (room == null || rooms.Contains(room))
            return;

        rooms.Add(room);
    }

    // 最初に登録されたときの位置を、リセット先として覚える
    public void RegisterPlayer(Transform player)
    {
        if (player == null)
            return;

        playerRb = player.GetComponent<Rigidbody>();

        if (playerRb == null)
        {
            Debug.LogWarning("[StageRuntimeManager] Player に Rigidbody がありません");
            return;
        }

        if (!startPositionRecorded)
        {
            playerStartPos = player.position;
            playerStartRot = player.rotation;
            startPositionRecorded = true;
        }
    }

    public void ResetStage()
    {
        foreach (var room in rooms)
        {
            if (room != null)
                room.ResetRoom();
        }

        ResetPlayer();
    }

    private void ResetPlayer()
    {
        if (!startPositionRecorded || playerRb == null)
            return;

        playerRb.velocity = Vector3.zero;
        playerRb.angularVelocity = Vector3.zero;
        playerRb.position = playerStartPos;
        playerRb.rotation = playerStartRot;

        Physics.SyncTransforms();
    }
}
