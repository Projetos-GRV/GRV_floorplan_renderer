using TMPro;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using static FloorplanObject;

/// <summary>Floating board: shows the miniature room over a 10 cm grid and resizes the room by its corner.</summary>
public class GridBoard : MonoBehaviour
{
    private const float BoardSize = 0.8f;
    private const float GridLift = 0.01f;
    private const float EdgeGap = 0.06f;

    [SerializeField] private Transform miniature;
    [SerializeField] private Renderer grid;
    [SerializeField] private XRSimpleInteractable corner;
    [SerializeField] private TMP_Text label;
    [SerializeField] private Transform moveHandle;

    private Vector2 _size;
    private string _message;

    private void Awake()
    {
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
        _message = null;
        ShowSize(new Vector2(room.width, room.height));
    }

    private void ShowSize(Vector2 size)
    {
        _size = size;
        float height = FloorplanBuilder.FLOOR_TOP + GridLift;
        grid.transform.localPosition = new Vector3(size.x / 2f, height, size.y / 2f);
        grid.transform.localScale = new Vector3(size.x, size.y, 1);
        // One texture repeat is one meter, drawn as 10 x 10 cells.
        grid.material.mainTextureScale = size;
        corner.transform.localPosition = new Vector3(size.x, height, size.y);
        RefreshLabel();
    }

    private void Update()
    {
        if (corner.isSelected && PlacedObject.TryGetFloorPoint(corner.firstInteractorSelecting, miniature, out Vector2 size))
            ShowSize(new Vector2(SnapSize(size.x), SnapSize(size.y)));
    }

    private void ShowMessage(string message)
    {
        _message = message;
        RefreshLabel();
    }

    private void RefreshLabel() => label.text = $"{Meters(_size)}\n{_message}";

    public static string Meters(Vector2 size) => $"{size.x:0.00} × {size.y:0.00} m".Replace('.', ',');

    public static string Meters(float value) => $"{value:0.00} m".Replace('.', ',');

    private void FinishResize(bool canceled)
    {
        RoomFromJson room = FloorplanManager.Room;
        if (!canceled && RoomRules.TryResize(room, _size.x, _size.y))
        {
            FloorplanManager.Commit();
            return;
        }
        ShowSize(new Vector2(room.width, room.height));
        if (!canceled) ShowMessage("Os móveis não cabem nesse tamanho");
    }

    private static float SnapSize(float value) =>
        Mathf.Round(Mathf.Clamp(value, RoomRules.MinRoomSize, RoomRules.MaxRoomSize) / RoomRules.CellSize) * RoomRules.CellSize;
}
