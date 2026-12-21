using System;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using static FloorplanObject;

/// <summary>
/// Places catalog items where the right controller points, on the miniature or the full-scale floor,
/// and marks the grid cell under the ray.
/// </summary>
public class PlacementTool : MonoBehaviour
{
    private const float CursorLift = 0.02f;
    private const float GridLift = 0.005f;
    private const float MaxRayDistance = 30f;
    // A controller this close to a floor (in world meters) places by touch instead of by ray.
    private const float TouchHeight = 0.08f;

    [SerializeField] private NearFarInteractor hand;
    [SerializeField] private FloorplanBuilder[] rooms;
    [SerializeField] private FloorplanBuilder realRoom;
    [SerializeField] private Material highlightMaterial;
    [SerializeField] private Material gridMaterial;

    public static bool IsPlacing => _instance != null && _instance._item != null;
    public string PlacingKey { get; private set; }
    public event Action Changed;

    private static PlacementTool _instance;

    private Furniture _item;
    private GameObject _prefab;
    private GameObject _ghost;
    private Renderer _ghostBox;
    private Transform _cursor;
    private Renderer _realGrid;
    private bool _fits;
    private int _furnitureMask;

    private void Awake()
    {
        _instance = this;
        _furnitureMask = LayerMask.GetMask("Furniture");
        _cursor = GameObject.CreatePrimitive(PrimitiveType.Quad).transform;
        _cursor.name = "Cell Cursor";
        Destroy(_cursor.GetComponent<Collider>());
        Renderer cursor = _cursor.GetComponent<Renderer>();
        cursor.sharedMaterial = highlightMaterial;
        cursor.material.color = EditorColors.Cursor;
        _cursor.gameObject.SetActive(false);
    }

    private void OnDisable() => End();

    public void Begin(string key, string itemName, GameObject prefab, Vector3 size)
    {
        End();
        PlacingKey = key;
        _prefab = prefab;
        _item = RoomRules.Create(itemName, size);
        Changed?.Invoke();
    }

    public void End()
    {
        if (_ghost) Destroy(_ghost);
        bool wasPlacing = _item != null;
        _item = null;
        PlacingKey = null;
        if (wasPlacing) Changed?.Invoke();
    }

    private void Update()
    {
        bool hasFloor = TryFindFloor(out FloorplanBuilder room, out Vector2 point);
        ShowCursor(hasFloor ? room : null, point);
        ShowRealGrid(IsPlacing || PlacedObject.IsDragging);

        if (EditorInput.Back.WasPerformedThisFrame())
        {
            if (IsPlacing) End();
            else if (!PlacedObject.IsDragging) PlacedObject.Selected = null;
        }
        if (!IsPlacing) return;

        if (!RoomRules.IsDoor(_item) && EditorInput.Rotate.WasPerformedThisFrame())
            _item.r = Mathf.Repeat(_item.r + EditorInput.RotationStep, 360f);

        if (!hasFloor)
        {
            if (_ghost) _ghost.SetActive(false);
            return;
        }
        MoveGhost(room, point);

        if (!hand.selectInput.ReadWasPerformedThisFrame()) return;
        if (_fits) Place();
        else hand.SendHapticImpulse(0.4f, 0.08f);
    }

    private void MoveGhost(FloorplanBuilder room, Vector2 point)
    {
        if (!_ghost)
        {
            Vector3 size = new(_item.w, _item.z, _item.h);
            _ghost = FloorplanBuilder.CreateModel(_prefab, size, "Ghost");
            _ghostBox = PlacedObject.CreateHighlight(_ghost.transform, size, highlightMaterial);
            _ghostBox.enabled = true;
        }
        _ghost.SetActive(true);
        // Both views use the builder's local space in room meters, so the ghost only changes parent.
        if (_ghost.transform.parent != room.transform) _ghost.transform.SetParent(room.transform, false);

        RoomRules.MoveTo(FloorplanManager.Room, _item, point);
        _fits = RoomRules.Evaluate(FloorplanManager.Room, _item, out _item.offset);
        _ghost.transform.localPosition = new Vector3(_item.x, _item.offset + FloorplanBuilder.FLOOR_TOP, _item.y);
        _ghost.transform.localRotation = Quaternion.Euler(0, _item.r, 0);
        _ghostBox.material.color = _fits ? EditorColors.Valid : EditorColors.Invalid;
    }

    private void Place()
    {
        Furniture item = _item;
        End();
        FloorplanManager.Room.objects.Add(item);
        PlacedObject.Selected = item;
        FloorplanManager.Commit();
    }

    /// <summary>
    /// The floor point under the controller when it touches a floor; otherwise the nearest floor under the ray,
    /// or the top of a piece of furniture when that is closer.
    /// </summary>
    private bool TryFindFloor(out FloorplanBuilder found, out Vector2 point)
    {
        found = null;
        point = default;
        RoomFromJson data = FloorplanManager.Room;
        if (data == null) return false;
        if (TryTouchFloor(data, out found, out point)) return true;
        if (hand.TryGetCurrentUIRaycastResult(out _)) return false;

        Transform origin = PlacedObject.RayOf(hand);
        float best = MaxRayDistance;
        foreach (FloorplanBuilder room in rooms)
        {
            if (!room.isActiveAndEnabled || room.Room == null) continue;
            if (!PlacedObject.TryHitFloor(hand, room.transform, out Vector2 hit)) continue;
            if (hit.x < 0 || hit.y < 0 || hit.x > data.width || hit.y > data.height) continue;
            float distance = Vector3.Distance(origin.position, room.transform.TransformPoint(new Vector3(hit.x, 0, hit.y)));
            if (distance >= best) continue;
            (best, found, point) = (distance, room, hit);
        }

        if (Physics.Raycast(origin.position, origin.forward, out RaycastHit top, best, _furnitureMask))
            foreach (FloorplanBuilder room in rooms)
                if (room.Room != null && top.transform.IsChildOf(room.Room))
                {
                    Vector3 local = room.transform.InverseTransformPoint(top.point);
                    (found, point) = (room, new Vector2(local.x, local.z));
                }
        return found != null;
    }

    private bool TryTouchFloor(RoomFromJson data, out FloorplanBuilder found, out Vector2 point)
    {
        Vector3 tip = hand.transform.position;
        foreach (FloorplanBuilder room in rooms)
        {
            if (!room.isActiveAndEnabled || room.Room == null) continue;
            Vector3 local = room.transform.InverseTransformPoint(tip);
            Vector3 floor = room.transform.TransformPoint(new Vector3(local.x, FloorplanBuilder.FLOOR_TOP, local.z));
            float above = Vector3.Dot(tip - floor, room.transform.up);
            bool inside = local.x >= 0 && local.z >= 0 && local.x <= data.width && local.z <= data.height;
            if (!inside || above < -TouchHeight || above > TouchHeight) continue;
            (found, point) = (room, new Vector2(local.x, local.z));
            return true;
        }
        (found, point) = (null, default);
        return false;
    }

    private void ShowCursor(FloorplanBuilder room, Vector2 point)
    {
        _cursor.gameObject.SetActive(room != null);
        if (room == null) return;
        RoomFromJson data = FloorplanManager.Room;
        float cell = RoomRules.CellSize;
        Vector2 index = new(Mathf.Min(Mathf.Floor(point.x / cell), Mathf.Ceil(data.width / cell) - 1),
                            Mathf.Min(Mathf.Floor(point.y / cell), Mathf.Ceil(data.height / cell) - 1));
        if (_cursor.parent != room.transform) _cursor.SetParent(room.transform, false);
        _cursor.localPosition = new Vector3((index.x + 0.5f) * cell, FloorplanBuilder.FLOOR_TOP + CursorLift, (index.y + 0.5f) * cell);
        _cursor.localRotation = Quaternion.Euler(90, 0, 0);
        _cursor.localScale = Vector3.one * cell;
    }

    /// <summary>The full-scale floor shows its grid only while something is being placed or moved.</summary>
    private void ShowRealGrid(bool show)
    {
        show &= realRoom.isActiveAndEnabled;
        if (!show)
        {
            if (_realGrid) _realGrid.gameObject.SetActive(false);
            return;
        }
        if (!_realGrid)
        {
            _realGrid = GameObject.CreatePrimitive(PrimitiveType.Quad).GetComponent<Renderer>();
            _realGrid.name = "Real Grid";
            Destroy(_realGrid.GetComponent<Collider>());
            _realGrid.sharedMaterial = gridMaterial;
            _realGrid.transform.SetParent(realRoom.transform, false);
            _realGrid.transform.localRotation = Quaternion.Euler(90, 0, 0);
        }
        RoomFromJson data = FloorplanManager.Room;
        _realGrid.gameObject.SetActive(true);
        _realGrid.transform.localPosition = new Vector3(data.width / 2f, FloorplanBuilder.FLOOR_TOP + GridLift, data.height / 2f);
        _realGrid.transform.localScale = new Vector3(data.width, data.height, 1);
        // One texture repeat is one meter, drawn as 10 x 10 cells.
        _realGrid.material.mainTextureScale = new Vector2(data.width, data.height);
    }
}
