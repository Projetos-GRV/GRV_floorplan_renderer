using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Attachment;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using static FloorplanObject;

/// <summary>Moves and rotates one item on the room floor, in the miniature or at full scale.</summary>
public class PlacedObject : MonoBehaviour
{
    private const float TurnSpeed = 90f;
    private const float StickDeadZone = 0.3f;
    // Below this slope the ray is nearly parallel to the floor, so the hit point jumps and the grab point is used instead.
    private const float MinRaySlope = 0.35f;

    public static Furniture Selected { get; set; }

    private Furniture _item;
    private Transform _room;
    private Renderer _highlight;
    private IXRSelectInteractor _hand;
    private bool _usePlane, _fits, _started;
    private Vector2 _grabOffset;
    private float _grabHeight;
    private (float x, float y, float r, float offset) _original;
    private List<Furniture> _riders;

    public void Init(Furniture item, Transform room, Material highlightMaterial)
    {
        _item = item;
        _room = room;

        GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(box.GetComponent<Collider>());
        BoxCollider body = GetComponent<BoxCollider>();
        box.transform.SetParent(transform, false);
        box.transform.localPosition = body.center;
        box.transform.localScale = body.size + Vector3.one * 0.02f;
        _highlight = box.GetComponent<Renderer>();
        _highlight.sharedMaterial = highlightMaterial;
        _highlight.enabled = false;

        XRSimpleInteractable interactable = GetComponent<XRSimpleInteractable>();
        interactable.selectEntered.AddListener(Grab);
        interactable.selectExited.AddListener(Release);
    }

    private void Grab(SelectEnterEventArgs args)
    {
        Selected = _item;
        _hand = args.interactorObject;
        _started = false;
        _fits = true;
        _original = (_item.x, _item.y, _item.r, _item.offset);
        _riders = RoomRules.Riders(FloorplanManager.Room, _item);
        foreach (PlacedObject other in _room.GetComponentsInChildren<PlacedObject>())
            if (_riders.Contains(other._item)) other.transform.SetParent(transform, true);
        _usePlane = Mathf.Abs(Vector3.Dot(RayOf(_hand).forward, _room.up)) > MinRaySlope;
        float hitHeight = _hand is IXRRayProvider ray ? _room.InverseTransformPoint(ray.rayEndPoint).y : 0;
        float bottom = transform.localPosition.y;
        _grabHeight = Mathf.Clamp(hitHeight, bottom, bottom + GetComponent<BoxCollider>().size.y);
    }

    private void Update()
    {
        if (_hand == null)
        {
            _highlight.enabled = Selected == _item;
            _highlight.material.color = EditorColors.Selected;
            return;
        }

        if (!TryGetPoint(out Vector2 point)) return;
        if (!_started)
        {
            _grabOffset = new Vector2(_item.x, _item.y) - point;
            _started = true;
        }

        _item.x = point.x + _grabOffset.x;
        _item.y = point.y + _grabOffset.y;
        if (RoomRules.IsDoor(_item)) RoomRules.SnapToWall(FloorplanManager.Room, _item);
        else _item.r = Mathf.Repeat(_item.r + StickX() * TurnSpeed * Time.deltaTime, 360f);

        bool fits = RoomRules.Evaluate(FloorplanManager.Room, _item, out _item.offset, _riders);
        if (_fits && !fits) (_hand as XRBaseInputInteractor)?.SendHapticImpulse(0.4f, 0.08f);
        _fits = fits;

        transform.localPosition = new Vector3(_item.x, _item.offset + FloorplanBuilder.FLOOR_TOP, _item.y);
        transform.localRotation = Quaternion.Euler(0, _item.r, 0);
        _highlight.enabled = true;
        _highlight.material.color = fits ? EditorColors.Valid : EditorColors.Invalid;
    }

    private void Release(SelectExitEventArgs args)
    {
        _hand = null;
        if (args.isCanceled || !_fits)
            (_item.x, _item.y, _item.r, _item.offset) = _original;
        else
            foreach (PlacedObject rider in GetComponentsInChildren<PlacedObject>().Where(p => p != this))
            {
                Vector3 position = _room.InverseTransformPoint(rider.transform.position);
                rider._item.x = position.x;
                rider._item.y = position.z;
                rider._item.r = Mathf.Repeat(rider._item.r + _item.r - _original.r, 360f);
                rider._item.offset += _item.offset - _original.offset;
            }

        // Canceled means the view itself is going away, so there is nothing to rebuild.
        if (!args.isCanceled) FloorplanManager.Commit();
    }

    private bool TryGetPoint(out Vector2 point)
    {
        if (_usePlane) return TryHitPlane(_hand, _room, _grabHeight, out point);
        Vector3 local = _room.InverseTransformPoint(_hand.GetAttachTransform(null).position);
        point = new Vector2(local.x, local.z);
        return true;
    }

    private float StickX()
    {
        if (_hand is not NearFarInteractor hand || hand.interactionAttachController is not InteractionAttachController attach) return 0;
        float x = attach.manipulationInput.ReadValue().x;
        return Mathf.Abs(x) > StickDeadZone ? x : 0;
    }

    private static Transform RayOf(IXRInteractor hand) =>
        hand is IXRRayProvider ray ? ray.GetOrCreateRayOrigin() : hand.transform;

    /// <summary>Where the controller ray crosses the room floor, in room meters.</summary>
    public static bool TryHitFloor(IXRInteractor hand, Transform room, out Vector2 point) =>
        TryHitPlane(hand, room, FloorplanBuilder.FLOOR_TOP, out point);

    private static bool TryHitPlane(IXRInteractor hand, Transform room, float height, out Vector2 point)
    {
        Transform origin = RayOf(hand);
        Plane plane = new(room.up, room.TransformPoint(Vector3.up * height));
        bool hit = plane.Raycast(new Ray(origin.position, origin.forward), out float distance);
        Vector3 local = room.InverseTransformPoint(origin.position + origin.forward * distance);
        point = new Vector2(local.x, local.z);
        return hit;
    }
}

public static class EditorColors
{
    public static readonly Color Valid = new(0.16f, 0.75f, 0.42f, 0.45f);
    public static readonly Color Invalid = new(0.90f, 0.22f, 0.24f, 0.50f);
    public static readonly Color Selected = new(0.35f, 0.65f, 1f, 0.25f);
}
