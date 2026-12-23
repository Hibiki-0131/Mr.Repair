using UnityEngine;

/// <summary>
/// CSVの番号ごとに、置くブロックのPrefabを決めるアセット。
/// ブロックの見た目を変えたいときは、ここのPrefabを差し替える。
/// </summary>
[CreateAssetMenu(menuName = "Stage/BlockPalette")]
public class BlockPalette : ScriptableObject
{
    public const int Floor = 1;
    public const int Goal = 2;
    public const int CarryBlock = 3;

    [Tooltip("CSV の 1")]
    public GameObject floorPrefab;

    [Tooltip("CSV の 2")]
    public GameObject goalPrefab;

    [Tooltip("CSV の 3")]
    public GameObject carryBlockPrefab;

    /// <summary>CSVの番号に対応するPrefab。何も置かない番号（0など）は null</summary>
    public GameObject GetPrefab(int code)
    {
        switch (code)
        {
            case Floor: return floorPrefab;
            case Goal: return goalPrefab;
            case CarryBlock: return carryBlockPrefab;
            default: return null;
        }
    }
}
