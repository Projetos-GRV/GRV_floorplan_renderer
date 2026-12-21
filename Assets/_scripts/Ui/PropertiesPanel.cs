using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using static FloorplanObject;

/// <summary>Panel next to the left-hand menu that edits the size, rotation and presence of the selected item.</summary>
public class PropertiesPanel : MonoBehaviour
{
    private const float RotationStep = 15f;
    private const float Precision = 0.01f;
    // Removal is a quiet button with red text and only turns red itself while it waits for confirmation.
    private static readonly Color QuietFill = new(0.165f, 0.196f, 0.231f);
    private static readonly Color DangerText = new(0.94f, 0.48f, 0.49f);
    private static readonly Color DangerFill = new(0.79f, 0.24f, 0.25f);

    [Serializable]
    private struct Row
    {
        public GameObject root;
        public Button minus, plus;
        public TMP_Text value;
    }

    [SerializeField] private GameObject panel;
    [SerializeField] private TMP_Text title;
    [SerializeField] private Row width, depth, height, rotation;
    [SerializeField] private Toggle keepProportion;
    [SerializeField] private TMP_Text message;
    [SerializeField] private TMP_Text credit;
    [SerializeField] private Button remove;
    [SerializeField] private NearFarInteractor hand;

    private Furniture _item;
    private bool _confirmRemoval;

    private void Awake()
    {
        width.minus.onClick.AddListener(() => Resize(0, -1));
        width.plus.onClick.AddListener(() => Resize(0, 1));
        height.minus.onClick.AddListener(() => Resize(1, -1));
        height.plus.onClick.AddListener(() => Resize(1, 1));
        depth.minus.onClick.AddListener(() => Resize(2, -1));
        depth.plus.onClick.AddListener(() => Resize(2, 1));
        rotation.minus.onClick.AddListener(() => Rotate(-1));
        rotation.plus.onClick.AddListener(() => Rotate(1));
        remove.onClick.AddListener(Remove);
    }

    private void Update()
    {
        Furniture selected = PlacedObject.Selected;
        if (selected != null && (PlacementTool.IsPlacing || FloorplanManager.Room?.objects.Contains(selected) != true)) selected = null;
        if (selected != _item)
        {
            _item = selected;
            _confirmRemoval = false;
            message.text = "";
        }
        panel.SetActive(_item != null);
        if (_item == null) return;

        bool door = RoomRules.IsDoor(_item);
        depth.root.SetActive(!door);
        rotation.root.SetActive(!door);
        keepProportion.gameObject.SetActive(!door);
        title.text = ModelCatalog.LabelOf(_item.name);
        string author = ModelCatalog.CreditOf(_item.name);
        credit.gameObject.SetActive(author != null);
        credit.text = author;
        width.value.text = GridBoard.Meters(_item.w);
        depth.value.text = GridBoard.Meters(_item.h);
        height.value.text = GridBoard.Meters(_item.z);
        rotation.value.text = $"{_item.r:0}°";
        TMP_Text removeLabel = remove.GetComponentInChildren<TMP_Text>();
        removeLabel.text = _confirmRemoval ? "Confirmar remoção" : "Remover";
        removeLabel.color = _confirmRemoval ? Color.white : DangerText;
        remove.image.color = _confirmRemoval ? DangerFill : QuietFill;
    }

    /// <summary>Steps one axis (0 width, 1 height, 2 depth) to the next 10 cm mark, scaling the others along when proportion is kept.</summary>
    private void Resize(int axis, int direction)
    {
        Vector3 size = new(_item.w, _item.z, _item.h);
        float current = size[axis];
        float target = NextMark(current, direction);
        if (target < RoomRules.CellSize - Precision) return;

        if (keepProportion.isOn && !RoomRules.IsDoor(_item))
        {
            Vector3 scaled = size * (target / current);
            size = new Vector3(Round(scaled.x), Round(scaled.y), Round(scaled.z));
            size[axis] = target;
            if (Mathf.Min(size.x, size.y, size.z) < RoomRules.CellSize - Precision) return;
        }
        else size[axis] = target;

        Apply(() =>
        {
            (_item.w, _item.z, _item.h) = (size.x, size.y, size.z);
            RoomRules.MoveTo(FloorplanManager.Room, _item, new Vector2(_item.x, _item.y));
        });
    }

    private void Rotate(int direction) =>
        Commit(RoomRules.TryRotate(FloorplanManager.Room, _item, direction * RotationStep));

    private void Apply(Action change) => Commit(RoomRules.TryChange(FloorplanManager.Room, _item, change));

    private void Commit(bool changed)
    {
        _confirmRemoval = false;
        message.text = changed ? "" : "Não cabe nesse espaço";
        if (changed) FloorplanManager.Commit();
        else hand.SendHapticImpulse(0.4f, 0.08f);
    }

    private void Remove()
    {
        if (!_confirmRemoval)
        {
            _confirmRemoval = true;
            return;
        }
        RoomRules.Remove(FloorplanManager.Room, _item);
        PlacedObject.Selected = null;
        FloorplanManager.Commit();
    }

    private static float NextMark(float value, int direction)
    {
        float cells = value / RoomRules.CellSize;
        float mark = direction > 0 ? Mathf.Floor(cells + Precision) + 1 : Mathf.Ceil(cells - Precision) - 1;
        return mark * RoomRules.CellSize;
    }

    private static float Round(float value) => Mathf.Round(value / Precision) * Precision;
}
