using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 1つの部屋。部屋に必要なコンポーネントはこれ1つだけにする。
/// ・CSVから床とゴールを並べ、Greedy Merge でコライダーをまとめる
/// ・ゲーム中は、運べるブロックを置き、着地とリセットを受け持つ
/// </summary>
public class RoomBuilder : MonoBehaviour
{
    [Header("Room Settings")]
    [SerializeField] private float voxelSize = 1f;
    [SerializeField] private int yOffset = 0;

    [Header("References")]
    [SerializeField] private RoomMetadata metadata; // この部屋のCSVと色の設定
    [SerializeField] private Transform contentRoot;

    // 以前の部屋で、CSVの設定を子オブジェクトに持たせていたときの参照。移し終えたら消す
    [SerializeField, HideInInspector] private RoomMetadataHolder metadataHolder;

    public bool[,,] SolidGrid { get; private set; }
    public RoomMetadata Metadata => metadata;
    public RoomMetadataHolder LegacyHolder => metadataHolder;
    public Transform ContentRoot => contentRoot;
    public float VoxelSize => voxelSize;
    public int YOffset => yOffset;

    private int[,,] csvGrid;
    private int[,,] colorGrid;

    private BlockSettlement settlement; // ゲーム中だけ使う。作り直している間は null
    private bool isResetting;

    // ================================
    // ゲーム中の流れ
    // ================================

    private void Awake()
    {
        EnsureReferences();

        if (!HasRoomSettings())
        {
            Debug.LogWarning("[RoomBuilder] 部屋の設定（ContentRoot と RoomMetadata）がないため動きません", this);
            enabled = false;
            return;
        }

        StageRuntimeManager.EnsureExists().RegisterRoom(this);
    }

    private void Start()
    {
        BuildForPlay();
    }

    // 同じフレームに着地したブロックをまとめて処理し、コライダーの作り直しを1回で済ませる
    private void LateUpdate()
    {
        if (settlement != null && settlement.SettlePending())
            RebuildColliders();
    }

    // 運べるブロックが床に触れたときに、BlockSettlementSensor から呼ばれる
    public void RequestSettle(PushableBlock block)
    {
        settlement?.Enqueue(block);
    }

    // プレイヤーが落ちたときに、StageRuntimeManager から呼ばれる
    public void ResetRoom()
    {
        if (isResetting || !enabled) return;

        StartCoroutine(ResetRoutine());
    }

    private IEnumerator ResetRoutine()
    {
        isResetting = true;
        settlement = null;

        foreach (var block in contentRoot.GetComponentsInChildren<PushableBlock>())
            Destroy(block.gameObject);

        // Destroy が反映されるのを待ってから作り直す
        yield return null;
        yield return new WaitForEndOfFrame();
        yield return new WaitForFixedUpdate();

        BuildForPlay();
        isResetting = false;
    }

    // 床を並べ直し、地形の状態を作り、運べるブロックを置く
    private void BuildForPlay()
    {
        BuildRoom();
        if (SolidGrid == null) return;

        settlement = new BlockSettlement(new TerrainState(csvGrid, SolidGrid, voxelSize, yOffset));
        SpawnCarryBlocks();
    }

    // ================================
    // エディタから使う
    // ================================

    public void SetContentRoot(Transform root)
    {
        contentRoot = root;
    }

#if UNITY_EDITOR
    public void BuildForEditor(RoomMetadata roomMetadata)
    {
        metadata = roomMetadata;
        EnsureReferences();
        BuildRoom();
    }
#endif

    // ================================
    // 部屋を組み立てる
    // ================================

    public void BuildRoom()
    {
        EnsureReferences();

        if (!ValidateReferences())
            return;

        ClearContent();
        SolidGrid = null;

        if (!LoadAllCsvs())
            return;

        int w = csvGrid.GetLength(0);
        int h = csvGrid.GetLength(1);
        int d = csvGrid.GetLength(2);

        SolidGrid = new bool[w, h, d];

        for (int y = 0; y < h; y++)
            for (int z = 0; z < d; z++)
                for (int x = 0; x < w; x++)
                {
                    int code = csvGrid[x, y, z];
                    if (code != 1 && code != 2) continue; // 床(1)とゴール(2)だけが地形

                    var prefab = BlockFactory.GetPrefab(code == 1 ? '1' : '2');
                    if (prefab == null) continue;

                    var go = Instantiate(prefab, contentRoot);
                    go.transform.localPosition = GridToLocal(x, y, z);
                    ApplyColorByIndex(go, colorGrid[x, y, z]);

                    SolidGrid[x, y, z] = true;
                }

        RebuildColliders();
    }

    // CSVで 3 のセルに、運べるブロックを置く
    private void SpawnCarryBlocks()
    {
        var positions = new List<Vector3>(GetCarryBlockPositions());
        if (positions.Count == 0) return;

        GameObject prefab = BlockFactory.GetPrefab('3');
        if (prefab == null)
        {
            Debug.LogError("[RoomBuilder] 運べるブロックのPrefabがありません。シーンに BlockFactoryInitializer があるか確かめてください", this);
            return;
        }

        foreach (Vector3 localPos in positions)
            Instantiate(prefab, contentRoot.TransformPoint(localPos), Quaternion.identity, contentRoot);
    }

    private IEnumerable<Vector3> GetCarryBlockPositions()
    {
        for (int y = 0; y < csvGrid.GetLength(1); y++)
            for (int z = 0; z < csvGrid.GetLength(2); z++)
                for (int x = 0; x < csvGrid.GetLength(0); x++)
                    if (csvGrid[x, y, z] == 3)
                        yield return GridToLocal(x, y, z);
    }

    // ================================
    // 参照
    // ================================

    // Inspector で未設定のときは、子オブジェクトから探す
    private void EnsureReferences()
    {
        // 以前の部屋は、子オブジェクトの RoomMetadataHolder から設定を読む
        if (metadata == null && metadataHolder != null)
            metadata = metadataHolder.metadata;

        if (contentRoot == null)
            contentRoot = transform.Find("ContentRoot");
    }

    private bool HasRoomSettings()
    {
        return contentRoot != null && metadata != null;
    }

    private bool ValidateReferences()
    {
        if (contentRoot == null)
        {
            Debug.LogError("[RoomBuilder] ContentRoot がありません", this);
            return false;
        }

        if (metadata == null)
        {
            Debug.LogError("[RoomBuilder] RoomMetadata が設定されていません", this);
            return false;
        }

        return true;
    }

    // ================================
    // CSV
    // ================================

    // CSVを読み込む。間違いがあれば場所を表示して false を返す
    private bool LoadAllCsvs()
    {
        var meta = metadata;

        if (!TryParseCsv(meta.roomCsv, StageCsvValidator.MaxRoomCode, out csvGrid))
            return false;

        if (meta.colorCsv == null)
        {
            colorGrid = new int[
                csvGrid.GetLength(0),
                csvGrid.GetLength(1),
                csvGrid.GetLength(2)
            ];
            return true;
        }

        if (!TryParseCsv(meta.colorCsv, StageCsvValidator.MaxColorCode, out colorGrid))
            return false;

        if (!StageCsvValidator.IsColorLargeEnough(csvGrid, colorGrid))
        {
            Debug.LogError(
                $"[RoomBuilder] {meta.colorCsv.name} が {meta.roomCsv.name} より小さいです" +
                $"（地形 {StageCsvValidator.SizeText(csvGrid)}、色 {StageCsvValidator.SizeText(colorGrid)}）",
                meta);
            return false;
        }

        return true;
    }

    // 1つのCSVを調べてから読み込む
    private bool TryParseCsv(TextAsset csv, int maxCode, out int[,,] grid)
    {
        grid = null;

        if (csv == null)
        {
            Debug.LogError("[RoomBuilder] 地形CSVが設定されていません", this);
            return false;
        }

        List<string> errors = StageCsvValidator.Validate(csv.text, maxCode);
        if (errors.Count > 0)
        {
            Debug.LogError($"[RoomBuilder] {csv.name} に間違いがあります\n" + string.Join("\n", errors), csv);
            return false;
        }

        grid = StageCsv.Parse(csv.text);
        return true;
    }

    // ================================
    // 見た目とコライダー
    // ================================

    // 色CSVの番号に合わせて色を付ける。0 は標準の色
    private void ApplyColorByIndex(GameObject target, int colorIdx)
    {
        var meta = metadata;

        Color targetColor = meta.defaultFloorColor;
        if (colorIdx > 0 && colorIdx <= meta.floorPalette.Length)
            targetColor = meta.floorPalette[colorIdx - 1];

        var renderer = target.GetComponentInChildren<Renderer>();
        if (renderer == null) return;

        var prop = new MaterialPropertyBlock();
        prop.SetColor("_Color", targetColor);
        renderer.SetPropertyBlock(prop);
    }

    // セル番号を、contentRoot から見たセルの中心の位置にする
    private Vector3 GridToLocal(int x, int y, int z)
    {
        return new Vector3(
            (x + 0.5f) * voxelSize,
            (y + yOffset + 0.5f) * voxelSize,
            (z + 0.5f) * voxelSize
        );
    }

    private void RebuildColliders()
    {
        if (SolidGrid == null) return;

        VoxelColliderUtility.BuildColliders(contentRoot, SolidGrid, voxelSize, yOffset);
    }

    // エディタで再生していないときは Destroy が使えないため、すぐに消す
    private void ClearContent()
    {
        if (contentRoot == null) return;

        for (int i = contentRoot.childCount - 1; i >= 0; i--)
        {
            if (Application.isPlaying)
                Destroy(contentRoot.GetChild(i).gameObject);
            else
                DestroyImmediate(contentRoot.GetChild(i).gameObject);
        }
    }
}
