using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 部屋の地形を、1層ずつマス目で塗るウィンドウ。CSVを手で書かなくても部屋を作れる。
/// ・左クリック／ドラッグ：選んだブロックで塗る
/// ・右クリック／ドラッグ：消す（空間にする）
/// ・数字キー 0〜3：塗るブロックを選ぶ
/// ・PageUp / PageDown：上の層／下の層へ
/// ・Ctrl+Z / Ctrl+Y：元に戻す／やり直す（Unity の Undo を使う）
/// </summary>
public class RoomPaintWindow : EditorWindow
{
    // 塗れるブロックの名前と、マス目での色。番号は CSV と同じ
    private static readonly string[] BlockNames = { "空間", "床", "ゴール", "運べるブロック" };
    private static readonly Color[] BlockColors =
    {
        new Color(0.18f, 0.18f, 0.18f),
        new Color(0.75f, 0.75f, 0.75f),
        new Color(0.35f, 0.80f, 0.40f),
        new Color(0.95f, 0.60f, 0.20f),
    };

    private static readonly Color GridLineColor = new Color(0f, 0f, 0f, 0.6f);
    private static readonly Color BelowLayerColor = new Color(0.45f, 0.45f, 0.70f); // 1つ下の層にある床

    // Unity が保存する値。ゲームの再生やスクリプトの再読み込みの後も、塗った内容を残す
    [SerializeField] private RoomMetadata metadata;
    [SerializeField] private int[] blocksSnapshot; // 今の地形。Undo はこの値を記録して戻す

    private RoomEditData data;
    private int strokeUndoGroup = -1; // 1回のドラッグを、1回の Undo にまとめる
    private List<string> messages = new List<string>(); // 読み込めなかった理由や警告
    private MessageType messageType = MessageType.None;

    private int layer;              // 表示している層（y）
    private int selectedBlock = 1;  // 塗るブロック
    private float cellSize = 24f;
    private bool showBelowLayer = true;
    private Vector2 scroll;

    [MenuItem("Tools/Room Paint")]
    public static void Open()
    {
        var window = GetWindow<RoomPaintWindow>("Room Paint");
        window.LoadFromSelection();
    }

    private void OnEnable()
    {
        saveChangesMessage = "Room Paint に保存していない変更があります。保存しますか？";
        Undo.undoRedoPerformed += OnUndoRedo;

        // ゲームの再生などでウィンドウが作り直されたら、保存していない内容ごと戻す
        if (metadata != null && data == null)
            Restore();
    }

    private void OnDisable()
    {
        Undo.undoRedoPerformed -= OnUndoRedo;
    }

    // ウィンドウを閉じるときの「保存しますか？」で「保存」を選んだら呼ばれる
    public override void SaveChanges()
    {
        if (Save())
            base.SaveChanges();
    }

    // ================================
    // 画面
    // ================================

    private void OnGUI()
    {
        HandleShortcuts();

        DrawRoomSelector();

        if (messages.Count > 0)
            EditorGUILayout.HelpBox(string.Join("\n", messages), messageType);

        if (data == null)
            return;

        EditorGUILayout.Space();
        DrawLayerSelector();
        DrawBlockSelector();
        DrawViewOptions();

        EditorGUILayout.Space();
        DrawGrid();

        EditorGUILayout.Space();
        DrawSaveButtons();
    }

    private void DrawRoomSelector()
    {
        using (new EditorGUILayout.HorizontalScope())
        {
            var picked = (RoomMetadata)EditorGUILayout.ObjectField("部屋", metadata, typeof(RoomMetadata), false);
            if (picked != metadata && ConfirmDiscard())
                Load(picked);

            if (GUILayout.Button("選んでいる部屋", GUILayout.Width(110)))
                LoadFromSelection();
        }

        if (data != null)
        {
            string dirty = data.IsDirty ? "　＊保存していない変更があります" : "";
            EditorGUILayout.LabelField($"大きさ：横{data.SizeX} × 高さ{data.SizeY} × 奥行き{data.SizeZ}{dirty}");
        }
    }

    private void DrawLayerSelector()
    {
        using (new EditorGUILayout.HorizontalScope())
        {
            layer = EditorGUILayout.IntSlider($"層（高さ）", layer, 0, data.SizeY - 1);

            if (GUILayout.Button("▲ 上", GUILayout.Width(50))) ChangeLayer(1);
            if (GUILayout.Button("▼ 下", GUILayout.Width(50))) ChangeLayer(-1);
        }
    }

    private void DrawBlockSelector()
    {
        using (new EditorGUILayout.HorizontalScope())
        {
            EditorGUILayout.PrefixLabel("塗るブロック");

            for (int code = 0; code < BlockNames.Length; code++)
            {
                Color old = GUI.backgroundColor;
                GUI.backgroundColor = BlockColors[code];

                bool on = GUILayout.Toggle(selectedBlock == code, $"{code}：{BlockNames[code]}", "Button");
                if (on) selectedBlock = code;

                GUI.backgroundColor = old;
            }
        }
    }

    private void DrawViewOptions()
    {
        using (new EditorGUILayout.HorizontalScope())
        {
            cellSize = EditorGUILayout.Slider("マスの大きさ", cellSize, 12f, 48f);
            showBelowLayer = EditorGUILayout.ToggleLeft("1つ下の層の床を表示", showBelowLayer, GUILayout.Width(160));
        }
    }

    private void DrawSaveButtons()
    {
        using (new EditorGUILayout.HorizontalScope())
        {
            using (new EditorGUI.DisabledScope(!data.IsDirty))
            {
                if (GUILayout.Button("保存", GUILayout.Height(28)))
                    Save();
            }

            if (GUILayout.Button("読み込み直す（変更を捨てる）", GUILayout.Height(28)) && ConfirmDiscard())
                Load(metadata);
        }

        EditorGUILayout.LabelField("左クリック：塗る　右クリック：消す　0〜3：ブロックを選ぶ　PageUp/PageDown：層を移動　Ctrl+Z：元に戻す", EditorStyles.miniLabel);
    }

    // ================================
    // マス目
    // ================================

    // CSV と同じ向きで並べる：左から右が x、上の行ほど奥（z が大きい）
    private void DrawGrid()
    {
        float width = data.SizeX * cellSize;
        float height = data.SizeZ * cellSize;

        scroll = EditorGUILayout.BeginScrollView(scroll);
        Rect area = GUILayoutUtility.GetRect(width, height, GUILayout.ExpandWidth(false), GUILayout.ExpandHeight(false));

        HandlePaint(area);

        if (Event.current.type == EventType.Repaint)
        {
            for (int row = 0; row < data.SizeZ; row++)
                for (int x = 0; x < data.SizeX; x++)
                    DrawCell(CellRect(area, x, row), x, RowToZ(row));

            DrawGridLines(area);
        }

        EditorGUILayout.EndScrollView();
    }

    private void DrawCell(Rect rect, int x, int z)
    {
        int code = data.GetBlock(x, layer, z);

        Color color = BlockColors[code];
        if (code == 0 && showBelowLayer && layer > 0 && data.GetBlock(x, layer - 1, z) != 0)
            color = BelowLayerColor;

        EditorGUI.DrawRect(rect, color);
    }

    private void DrawGridLines(Rect area)
    {
        for (int x = 0; x <= data.SizeX; x++)
            EditorGUI.DrawRect(new Rect(area.x + x * cellSize, area.y, 1, area.height), GridLineColor);

        for (int row = 0; row <= data.SizeZ; row++)
            EditorGUI.DrawRect(new Rect(area.x, area.y + row * cellSize, area.width, 1), GridLineColor);
    }

    private void HandlePaint(Rect area)
    {
        Event e = Event.current;

        // ボタンを離したら、そのドラッグで塗った分を1回の Undo にまとめる
        if (e.type == EventType.MouseUp)
        {
            EndStroke();
            return;
        }

        if (e.type != EventType.MouseDown && e.type != EventType.MouseDrag) return;
        if (e.button != 0 && e.button != 1) return;
        if (!area.Contains(e.mousePosition)) return;

        if (e.type == EventType.MouseDown)
            BeginStroke();

        int x = Mathf.FloorToInt((e.mousePosition.x - area.x) / cellSize);
        int row = Mathf.FloorToInt((e.mousePosition.y - area.y) / cellSize);
        int code = e.button == 0 ? selectedBlock : 0;
        int z = RowToZ(row);

        if (data.InBounds(x, layer, z) && data.GetBlock(x, layer, z) != code)
        {
            // 書き換える前の状態を記録してから塗る
            Undo.RecordObject(this, "Room Paint");
            data.SetBlock(x, layer, z, code);
            AfterEdit();
        }

        e.Use();
    }

    private void BeginStroke()
    {
        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Room Paint");
        strokeUndoGroup = Undo.GetCurrentGroup();
    }

    private void EndStroke()
    {
        if (strokeUndoGroup < 0) return;

        Undo.CollapseUndoOperations(strokeUndoGroup);
        strokeUndoGroup = -1;
    }

    // マスを書き換えた後、Undo 用の値と「保存していない変更」の表示を合わせる
    private void AfterEdit()
    {
        blocksSnapshot = data.ExportBlocks();
        hasUnsavedChanges = data.IsDirty;

        if (messageType == MessageType.Info) // 「保存しました」は、塗り始めたら消す
            ShowMessages(new List<string>(), MessageType.None);

        Repaint();
    }

    private void OnUndoRedo()
    {
        if (data == null || !data.ImportBlocks(blocksSnapshot)) return;

        hasUnsavedChanges = data.IsDirty;
        Repaint();
    }

    // 保存していない変更があれば、捨ててよいか聞く。続けてよければ true
    private bool ConfirmDiscard()
    {
        if (data == null || !data.IsDirty) return true;

        int choice = EditorUtility.DisplayDialogComplex(
            "保存していない変更があります",
            $"{metadata.name} の変更を保存しますか？",
            "保存", "キャンセル", "保存しない");

        switch (choice)
        {
            case 0: return Save();  // 保存
            case 2: return true;    // 保存しない
            default: return false;  // キャンセル
        }
    }

    private Rect CellRect(Rect area, int x, int row)
    {
        return new Rect(area.x + x * cellSize, area.y + row * cellSize, cellSize, cellSize);
    }

    // 画面の上の行ほど奥。StageCsv と同じ向き
    private int RowToZ(int row)
    {
        return data.SizeZ - 1 - row;
    }

    // ================================
    // キー操作
    // ================================

    private void HandleShortcuts()
    {
        Event e = Event.current;
        if (e.type != EventType.KeyDown || data == null) return;

        // 入力欄に文字を打っているときは、ショートカットにしない
        if (EditorGUIUtility.editingTextField) return;

        switch (e.keyCode)
        {
            case KeyCode.Alpha0: case KeyCode.Keypad0: selectedBlock = 0; break;
            case KeyCode.Alpha1: case KeyCode.Keypad1: selectedBlock = 1; break;
            case KeyCode.Alpha2: case KeyCode.Keypad2: selectedBlock = 2; break;
            case KeyCode.Alpha3: case KeyCode.Keypad3: selectedBlock = 3; break;
            case KeyCode.PageUp: ChangeLayer(1); break;
            case KeyCode.PageDown: ChangeLayer(-1); break;
            default: return;
        }

        e.Use();
        Repaint();
    }

    private void ChangeLayer(int delta)
    {
        layer = Mathf.Clamp(layer + delta, 0, data.SizeY - 1);
    }

    // ================================
    // 読み込みと保存
    // ================================

    // Hierarchy で選んでいる部屋（RoomBuilder）か、Project で選んでいる RoomMetadata を開く
    private void LoadFromSelection()
    {
        RoomMetadata picked = Selection.activeObject as RoomMetadata;

        if (picked == null && Selection.activeGameObject != null)
        {
            var builder = Selection.activeGameObject.GetComponentInChildren<RoomBuilder>();
            if (builder == null)
                builder = Selection.activeGameObject.GetComponentInParent<RoomBuilder>();
            if (builder != null)
                picked = builder.Metadata;
        }

        // 開いている部屋と同じなら、塗った内容をそのまま残す
        if (picked != null && picked != metadata && ConfirmDiscard())
            Load(picked);
    }

    private void Load(RoomMetadata target)
    {
        // 前の部屋の Undo が、新しい部屋に効かないように消す
        Undo.ClearUndo(this);

        metadata = target;
        blocksSnapshot = null;
        ReadMetadata();

        if (data != null)
            blocksSnapshot = data.ExportBlocks();
    }

    // ウィンドウが作り直されたときに、ファイルを読んでから保存していない内容を戻す
    private void Restore()
    {
        int[] unsaved = blocksSnapshot;
        ReadMetadata();

        if (data != null && !data.ImportBlocks(unsaved))
            blocksSnapshot = data.ExportBlocks(); // ファイルの大きさが変わっていたら、ファイルの方を使う

        if (data != null)
            hasUnsavedChanges = data.IsDirty;
    }

    private void ReadMetadata()
    {
        data = null;
        hasUnsavedChanges = false;
        messages = new List<string>();
        messageType = MessageType.None;

        if (metadata == null)
            return;

        if (metadata.roomCsv == null)
        {
            ShowMessages(new List<string> { "この RoomMetadata には地形CSVが設定されていません" }, MessageType.Error);
            return;
        }

        string colorText = metadata.colorCsv != null ? metadata.colorCsv.text : "";

        if (!RoomEditData.TryLoad(metadata.roomCsv.text, colorText,
                out RoomEditData loaded, out List<string> errors, out List<string> warnings))
        {
            ShowMessages(errors, MessageType.Error);
            return;
        }

        data = loaded;
        layer = Mathf.Clamp(layer, 0, data.SizeY - 1);

        // このウィンドウはまだ色を保存しないので、色CSVの大きさの警告は出さない
        Repaint();
    }

    private bool Save()
    {
        string assetPath = AssetDatabase.GetAssetPath(metadata.roomCsv);
        string fullPath = Path.GetFullPath(Path.Combine(Application.dataPath, "..", assetPath));

        try
        {
            File.WriteAllText(fullPath, data.RoomToText(), new UTF8Encoding(false));
        }
        catch (IOException ex)
        {
            ShowMessages(new List<string> { $"保存できませんでした：{ex.Message}" }, MessageType.Error);
            return false;
        }

        AssetDatabase.ImportAsset(assetPath);
        data.MarkSaved();
        hasUnsavedChanges = false;
        ShowMessages(new List<string> { $"{assetPath} に保存しました" }, MessageType.Info);
        Debug.Log($"[Room Paint] {assetPath} に保存しました", metadata.roomCsv);
        return true;
    }

    private void ShowMessages(List<string> list, MessageType type)
    {
        messages = list;
        messageType = type;
        Repaint();
    }
}
