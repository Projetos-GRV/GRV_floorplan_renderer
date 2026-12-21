using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Left-hand menu: tabs for the catalog (models by category, which start placement), the room and online import.</summary>
public class ModelCatalog : MonoBehaviour
{
    private const int ThumbnailLayer = 30;
    private const int ThumbnailSize = 160;
    private static readonly Vector3 ThumbnailView = new(0.8f, 0.7f, -1f);

    [SerializeField] private ModelList modelList;
    [SerializeField] private PlacementTool placement;
    // Same order in both; the first page is the catalog.
    [SerializeField] private Toggle[] tabs;
    [SerializeField] private GameObject[] pages;
    [SerializeField] private Toggle categoryTemplate;
    [SerializeField] private Toggle itemTemplate;
    [SerializeField] private TMP_Text hint;
    [SerializeField] private Color thumbnailBackground;

    private static readonly Dictionary<string, string> Labels = new();
    private readonly Dictionary<string, Toggle> _items = new();
    private readonly Dictionary<Toggle, string> _categoryOf = new();
    private readonly List<string> _categories = new();
    private string _category;

    public static string LabelOf(string itemName) =>
        Labels.TryGetValue(itemName, out string label) ? label : ModelLibrary.Find(itemName)?.label ?? itemName;

    /// <summary>Author and license of an imported model, or null for the project's own models.</summary>
    public static string CreditOf(string itemName) => ModelLibrary.Find(itemName)?.Credit;

    private void Awake()
    {
        HashSet<GameObject> seen = new();
        foreach (GameObjectEntry entry in modelList.GetEntries())
        {
            // "lamp" and "abajour" point to the same prefab; entries without a label are not offered.
            if (entry.value == null || string.IsNullOrEmpty(entry.label) || !seen.Add(entry.value)) continue;
            string itemName = entry.key == "SingleDoor" ? "door" : entry.key;
            Labels[itemName] = entry.label;
            Vector3 size = entry.size != Vector3.zero ? entry.size : Rescale3DObject.WorldBounds(entry.value).size;
            AddItem(entry.key, itemName, entry.label, entry.category, entry.value, size);
        }
        foreach (ImportedModel model in ModelLibrary.Models)
            if (ModelLibrary.Get(model.key) != null) AddImported(model);
        ModelLibrary.Added += AddImported;
        itemTemplate.gameObject.SetActive(false);
        categoryTemplate.gameObject.SetActive(false);

        for (int i = 0; i < tabs.Length; i++)
        {
            int page = i;
            tabs[i].onValueChanged.AddListener(on => { if (on) ShowPage(page); });
        }
        placement.Changed += SyncItems;
        ShowCategory(_categories[0]);
        ShowPage(System.Array.FindIndex(tabs, t => t.isOn));
        SyncItems();
    }

    private void AddImported(ImportedModel model)
    {
        if (!_items.ContainsKey(model.key))
            AddItem(model.key, model.key, model.label, ModelLibrary.Category, ModelLibrary.Get(model.key), model.Size);
    }

    private void AddItem(string key, string itemName, string label, string category, GameObject prefab, Vector3 size)
    {
        if (!_categories.Contains(category))
        {
            _categories.Add(category);
            CreateCategory(category, _categories.Count == 1);
        }

        Toggle item = Instantiate(itemTemplate, itemTemplate.transform.parent);
        item.name = key;
        item.gameObject.SetActive(_category == null || _category == category);
        item.GetComponentInChildren<TMP_Text>().text = label;
        item.GetComponentInChildren<RawImage>().texture = RenderThumbnail(prefab, size);
        item.onValueChanged.AddListener(on =>
        {
            if (on) placement.Begin(key, itemName, prefab, size);
            else if (placement.PlacingKey == key) placement.End();
        });
        _items[key] = item;
        _categoryOf[item] = category;
    }

    private void OnDestroy()
    {
        placement.Changed -= SyncItems;
        ModelLibrary.Added -= AddImported;
    }

    private void CreateCategory(string category, bool on)
    {
        Toggle toggle = Instantiate(categoryTemplate, categoryTemplate.transform.parent);
        toggle.name = category;
        toggle.GetComponentInChildren<TMP_Text>().text = category;
        toggle.SetIsOnWithoutNotify(on);
        toggle.gameObject.SetActive(true);
        toggle.onValueChanged.AddListener(isOn => { if (isOn) ShowCategory(category); });
    }

    private void ShowCategory(string category)
    {
        _category = category;
        foreach (var (item, itemCategory) in _categoryOf) item.gameObject.SetActive(itemCategory == category);
    }

    private void ShowPage(int index)
    {
        for (int i = 0; i < pages.Length; i++) pages[i].SetActive(i == index);
        if (index != 0) placement.End();
    }

    private void SyncItems()
    {
        foreach (var (key, item) in _items) item.SetIsOnWithoutNotify(key == placement.PlacingKey);
        hint.text = placement.PlacingKey != null
            ? "Aponte para o chão. Gatilho coloca, A gira 45°, B cancela."
            : "Escolha um objeto para colocar no cômodo.";
    }

    /// <summary>Renders the model at its catalog size, three-quarter view, into a texture for its tile.</summary>
    private Texture RenderThumbnail(GameObject prefab, Vector3 size)
    {
        GameObject model = FloorplanBuilder.CreateModel(prefab, size, "Thumbnail");
        model.transform.position = Vector3.down * 500f;
        foreach (Transform part in model.GetComponentsInChildren<Transform>(true)) part.gameObject.layer = ThumbnailLayer;
        Bounds bounds = Rescale3DObject.WorldBounds(model);

        Camera camera = new GameObject("Thumbnail Camera").AddComponent<Camera>();
        camera.enabled = false;
        camera.stereoTargetEye = StereoTargetEyeMask.None;
        camera.cullingMask = 1 << ThumbnailLayer;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = thumbnailBackground;
        camera.fieldOfView = 30f;
        float distance = bounds.extents.magnitude / Mathf.Sin(camera.fieldOfView * Mathf.Deg2Rad / 2f);
        camera.transform.position = bounds.center + ThumbnailView.normalized * distance;
        camera.transform.LookAt(bounds.center);
        camera.nearClipPlane = distance / 10f;
        camera.farClipPlane = distance * 3f;

        RenderTexture texture = new(ThumbnailSize, ThumbnailSize, 16) { antiAliasing = 4 };
        camera.targetTexture = texture;
#if UNITY_EDITOR
        // The editor draws a cyan placeholder while shaders compile in the background; builds ship them compiled.
        bool asyncShaders = UnityEditor.ShaderUtil.allowAsyncCompilation;
        UnityEditor.ShaderUtil.allowAsyncCompilation = false;
        camera.Render();
        UnityEditor.ShaderUtil.allowAsyncCompilation = asyncShaders;
#else
        camera.Render();
#endif
        camera.targetTexture = null;

        model.SetActive(false);
        Destroy(model);
        Destroy(camera.gameObject);
        return texture;
    }
}
