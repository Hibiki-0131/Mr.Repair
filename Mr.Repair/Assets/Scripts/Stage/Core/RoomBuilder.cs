using System.Collections.Generic;
using UnityEngine;

#if UNITY_EDITOR
using UnityEditor;
#endif

public class RoomBuilder : MonoBehaviour
{
    [Header("Room Settings")]
    [SerializeField] private float voxelSize = 1f;
    [SerializeField] private int yOffset = 0;

    [Header("References")]
    [SerializeField] private Transform contentRoot;
    [SerializeField] private RoomMetadataHolder metadataHolder;

    public bool[,,] SolidGrid { get; private set; }
    public Transform ContentRoot => contentRoot;
    public float VoxelSize => voxelSize;
    public int YOffset => yOffset;

    private int[,,] csvGrid;
    private int[,,] colorGrid;

    // ================================
    // ? Awake依存を排除
    // ================================
    private void Awake()
    {
        // 何もしない
    }

    // ================================
    // ? 参照保証
    // ================================
    private void EnsureReferences()
    {
        if (metadataHolder == null)
            ResolveMetadataHolder();

        if (contentRoot == null)
        {
            var found = transform.Find("ContentRoot");
            if (found != null)
                contentRoot = found;
        }
    }

    private void ResolveMetadataHolder()
    {
        metadataHolder = GetComponentInChildren<RoomMetadataHolder>();

        if (metadataHolder == null)
            Debug.LogError("[RoomBuilder] RoomMetadataHolder NOT FOUND", this);
    }

    // ================================
    // ? 参照検証
    // ================================
    private bool ValidateReferences()
    {
        if (contentRoot == null)
        {
            Debug.LogError("[RoomBuilder] ContentRoot is NULL", this);
            return false;
        }

        if (metadataHolder == null || metadataHolder.metadata == null)
        {
            Debug.LogError("[RoomBuilder] Metadata missing", this);
            return false;
        }

        return true;
    }

    // ================================
    // ? Editor / Runtime 共通API
    // ================================
    public void SetContentRoot(Transform root)
    {
        contentRoot = root;
    }

#if UNITY_EDITOR
    public void BuildForEditor(RoomMetadata metadata)
    {
        EnsureReferences();

        if (metadataHolder == null)
            metadataHolder = GetComponentInChildren<RoomMetadataHolder>();

        if (metadataHolder != null)
            metadataHolder.metadata = metadata;

        BuildRoom();
    }
#endif

    // ================================
    // BuildRoom
    // ================================
    public void BuildRoom()
    {
        EnsureReferences();

        if (!ValidateReferences())
            return;

        ClearContent();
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
                    int csv = csvGrid[x, y, z];
                    int colorIdx = colorGrid[x, y, z];

                    if (csv == 1 || csv == 2)
                    {
                        var prefab = BlockFactory.GetPrefab(csv == 1 ? '1' : '2');
                        if (prefab == null) continue;

                        var go = Instantiate(prefab, contentRoot);
                        go.transform.localPosition = GridToLocal(x, y, z);

                        ApplyColorByIndex(go, colorIdx);

                        SolidGrid[x, y, z] = true;
                    }
                    else
                    {
                        SolidGrid[x, y, z] = false;
                    }
                }

        RebuildColliders();
    }

    public TerrainState BuildTerrain()
    {
        BuildRoom();
        return new TerrainState(csvGrid, SolidGrid, voxelSize, yOffset);
    }

    // ================================
    // CarryBlock生成
    // ================================
    public void SpawnInitialCarryBlocks(GameObject prefab, SettlementCoordinator sc)
    {
        if (prefab == null || contentRoot == null)
            return;

        foreach (var localPos in GetCarryBlockPositions())
        {
            Vector3 worldPos = contentRoot.TransformPoint(localPos);

            var b = Instantiate(prefab, worldPos, Quaternion.identity, contentRoot);
            b.GetComponent<BlockSettlementSensor>()?.SetCoordinator(sc);
        }
    }

    public IEnumerable<Vector3> GetCarryBlockPositions()
    {
        if (csvGrid == null)
            yield break;

        for (int y = 0; y < csvGrid.GetLength(1); y++)
            for (int z = 0; z < csvGrid.GetLength(2); z++)
                for (int x = 0; x < csvGrid.GetLength(0); x++)
                    if (csvGrid[x, y, z] == 3)
                        yield return GridToLocal(x, y, z);
    }

    // CSVを読み込む。間違いがあれば場所を表示して false を返す
    private bool LoadAllCsvs()
    {
        var meta = metadataHolder.metadata;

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
    private void ApplyColorByIndex(GameObject target, int colorIdx)
    {
        var meta = metadataHolder.metadata;

        Color targetColor = meta.defaultFloorColor;

        if (colorIdx > 0 && colorIdx <= meta.floorPalette.Length)
            targetColor = meta.floorPalette[colorIdx - 1];

        var renderer = target.GetComponentInChildren<Renderer>();

        if (renderer != null)
        {
            MaterialPropertyBlock prop = new MaterialPropertyBlock();
            prop.SetColor("_Color", targetColor);
            renderer.SetPropertyBlock(prop);
        }
    }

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

        VoxelColliderUtility.BuildColliders(
            contentRoot,
            SolidGrid,
            voxelSize,
            yOffset,
            this
        );
    }

    private void ClearContent()
    {
        if (contentRoot == null) return;

        for (int i = contentRoot.childCount - 1; i >= 0; i--)
        {
            if (!Application.isPlaying)
                DestroyImmediate(contentRoot.GetChild(i).gameObject);
            else
                Destroy(contentRoot.GetChild(i).gameObject);
        }
    }
}
