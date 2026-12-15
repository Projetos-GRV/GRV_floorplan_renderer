using System;
using TMPro;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using static FloorplanObject;

/// <summary>Floating board: shows the miniature room over a 5 cm grid, selects areas and resizes the room.</summary>
public class GridBoard : MonoBehaviour
{
    private const float BoardSize = 0.8f;
    private const float GridLift = 0.01f;
    private const float EdgeGap = 0.06f;

    [SerializeField] private Transform miniature;
    [SerializeField] private XRSimpleInteractable grid;
    [SerializeField] private XRSimpleInteractable corner;
    [SerializeField] private Renderer areaMarker;
    [SerializeField] private TMP_Text label;
    [SerializeField] private Transform moveHandle;

    public event Action AreaChanged;
    public Rect? Area { get; private set; }

    private Vector2Int? _firstCell;
    private Vector2 _size;
    private string _message;

    private void Awake()
    {
        grid.selectEntered.AddListener(_ => _firstCell = null);
        corner.selectExited.AddListener(args => FinishResize(args.isCanceled));
    }

    private void OnEnable()
    {
        FloorplanManager.OnRoomChanged += Layout;
        if (FloorplanManager.Room != null) Layout();
    }

    private void OnDisable() => FloorplanManager.OnRoomChanged -= Layout;

    private void Layout()
    {
        RoomFromJson room = FloorplanManager.Room;
        float scale = BoardSize / Mathf.Max(room.width, room.height);
        miniature.localScale = Vector3.one * scale;
        miniature.localPosition = new Vector3(-room.width, 0, -room.height) * scale / 2f;
        corner.transform.localScale = Vector3.one * 0.035f / scale;
        float edge = room.height * scale / 2f + EdgeGap;
        moveHandle.localPosition = Vector3.back * edge;
        label.transform.localPosition = Vector3.back * (edge + EdgeGap);
        ShowSize(new Vector2(room.width, room.height));
        ClearArea();
    }

    private void ShowSize(Vector2 size)
    {
        _size = size;
        float height = FloorplanBuilder.FLOOR_TOP + GridLift;
        grid.transform.localPosition = new Vector3(size.x / 2f, height, size.y / 2f);
        grid.transform.localScale = new Vector3(size.x, size.y, 1);
        // One texture repeat is one meter, drawn as 20 x 20 cells of 5 cm.
        grid.GetComponent<Renderer>().material.mainTextureScale = size;
        corner.transform.localPosition = new Vector3(size.x, height, size.y);
        RefreshLabel();
    }

    private void Update()
    {
        if (grid.isSelected && PlacedObject.TryHitFloor(grid.firstInteractorSelecting, miniature, out Vector2 point))
            SelectArea(point);
        if (corner.isSelected && PlacedObject.TryHitFloor(corner.firstInteractorSelecting, miniature, out Vector2 size))
            ShowSize(new Vector2(SnapSize(size.x), SnapSize(size.y)));
    }

    private void SelectArea(Vector2 point)
    {
        Vector2Int cell = new(CellAt(point.x, _size.x), CellAt(point.y, _size.y));
        _firstCell ??= cell;
        Vector2 min = (Vector2)Vector2Int.Min(_firstCell.Value, cell) * RoomRules.CellSize;
        Vector2 max = (Vector2)(Vector2Int.Max(_firstCell.Value, cell) + Vector2Int.one) * RoomRules.CellSize;
        Rect area = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        if (Area == area) return;

        Area = area;
        areaMarker.gameObject.SetActive(true);
        areaMarker.transform.localPosition = new Vector3(area.center.x, FloorplanBuilder.FLOOR_TOP + 2 * GridLift, area.center.y);
        areaMarker.transform.localScale = new Vector3(area.width, area.height, 1);
        AreaChanged?.Invoke();
    }

    public void ClearArea()
    {
        Area = null;
        _firstCell = null;
        areaMarker.gameObject.SetActive(false);
        AreaChanged?.Invoke();
    }

    /// <summary>Colors the selected area and explains it next to the room size.</summary>
    public void ShowStatus(bool valid, string message)
    {
        areaMarker.material.color = valid ? EditorColors.Valid : EditorColors.Invalid;
        _message = message;
        RefreshLabel();
    }

    private void RefreshLabel() => label.text = $"{Meters(_size)}\n{_message}";

    public static string Meters(Vector2 size) => $"{size.x:0.00} × {size.y:0.00} m".Replace('.', ',');

    private void FinishResize(bool canceled)
    {
        RoomFromJson room = FloorplanManager.Room;
        if (!canceled && RoomRules.TryResize(room, _size.x, _size.y))
        {
            FloorplanManager.Commit();
            return;
        }
        ShowSize(new Vector2(room.width, room.height));
        if (!canceled) ShowStatus(false, "Os móveis não cabem nesse tamanho");
    }

    private static int CellAt(float value, float size) =>
        Mathf.Clamp(Mathf.FloorToInt(value / RoomRules.CellSize), 0, Mathf.RoundToInt(size / RoomRules.CellSize) - 1);

    private static float SnapSize(float value) =>
        Mathf.Round(Mathf.Clamp(value, RoomRules.MinRoomSize, RoomRules.MaxRoomSize) / RoomRules.CellSize) * RoomRules.CellSize;
}
