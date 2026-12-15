using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static FloorplanObject;

/// <summary>Palette on the left controller: picks a model, places it on the selected area, removes the selected item.</summary>
public class ModelCatalog : MonoBehaviour
{
    private static readonly Dictionary<string, string> Labels = new()
    {
        { "bed", "Cama de casal" },
        { "singleBed", "Cama de solteiro" },
        { "bedside_table", "Bidê" },
        { "closet", "Armário" },
        { "abajour", "Luminária" },
        { "desk", "Bancada" },
        { "SingleDoor", "Porta" },
    };

    [SerializeField] private ModelList modelList;
    [SerializeField] private GridBoard board;
    [SerializeField] private Toggle itemTemplate;
    [SerializeField] private Button confirm;
    [SerializeField] private Button remove;

    private readonly Dictionary<string, Vector3> _sizes = new();
    private string _key;
    private Furniture _candidate;
    private Furniture _removing;

    private void Awake()
    {
        HashSet<GameObject> seen = new();
        foreach (GameObjectEntry entry in modelList.GetEntries())
        {
            // "lamp" and "abajour" point to the same prefab.
            if (entry.value == null || !seen.Add(entry.value)) continue;
            string key = entry.key;
            _sizes[key] = NaturalSize(entry.value);
            Toggle item = Instantiate(itemTemplate, itemTemplate.transform.parent);
            item.name = key;
            item.GetComponentInChildren<TMP_Text>().text = Labels.TryGetValue(key, out string text) ? text : key;
            item.onValueChanged.AddListener(on => { if (on) Choose(key); else if (_key == key) Choose(null); });
            item.gameObject.SetActive(true);
        }
        itemTemplate.gameObject.SetActive(false);
        confirm.onClick.AddListener(Place);
        remove.onClick.AddListener(Remove);
        board.AreaChanged += Refresh;
    }

    private void OnDestroy() => board.AreaChanged -= Refresh;

    private void Update()
    {
        bool hasSelection = PlacedObject.Selected != null && FloorplanManager.Room.objects.Contains(PlacedObject.Selected);
        if (_removing != PlacedObject.Selected) _removing = null;
        remove.interactable = hasSelection;
        remove.GetComponentInChildren<TMP_Text>().text = _removing != null ? "Confirmar remoção" : "Remover selecionado";
    }

    private void Choose(string key)
    {
        _key = key;
        Refresh();
    }

    private void Refresh()
    {
        _candidate = null;
        confirm.interactable = false;
        if (_key == null || board.Area == null)
        {
            board.ShowStatus(true, _key == null ? "Escolha um objeto no controle esquerdo" : "Selecione a área no grid");
            return;
        }

        Furniture item = RoomRules.FromArea(FloorplanManager.Room, _key == "SingleDoor" ? "door" : _key, board.Area.Value, _sizes[_key]);
        bool fits = item != null && RoomRules.Evaluate(FloorplanManager.Room, item, out item.offset);
        confirm.interactable = fits;
        if (fits) _candidate = item;
        board.ShowStatus(fits, fits ? $"Área de {GridBoard.Meters(board.Area.Value.size)}"
            : item == null ? "A porta precisa encostar numa parede" : "Não cabe nessa área");
    }

    private void Place()
    {
        if (_candidate == null) return;
        FloorplanManager.Room.objects.Add(_candidate);
        PlacedObject.Selected = _candidate;
        FloorplanManager.Commit();
    }

    private void Remove()
    {
        if (_removing == null)
        {
            _removing = PlacedObject.Selected;
            return;
        }
        RoomRules.Remove(FloorplanManager.Room, _removing);
        PlacedObject.Selected = _removing = null;
        FloorplanManager.Commit();
    }

    private static Vector3 NaturalSize(GameObject prefab)
    {
        GameObject instance = Instantiate(prefab);
        Vector3 size = Rescale3DObject.WorldBounds(instance).size;
        instance.SetActive(false);
        Destroy(instance);
        return size;
    }
}
