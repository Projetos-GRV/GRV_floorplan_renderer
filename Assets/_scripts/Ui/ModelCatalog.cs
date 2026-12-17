using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Left-hand menu: a catalog tab with models by category, which start placement, and a room tab.</summary>
public class ModelCatalog : MonoBehaviour
{
    private const int ThumbnailLayer = 30;
    private const int ThumbnailSize = 160;
    private static readonly Vector3 ThumbnailView = new(0.8f, 0.7f, -1f);

    [SerializeField] private ModelList modelList;
    [SerializeField] private PlacementTool placement;
    [SerializeField] private Toggle catalogTab;
    [SerializeField] private GameObject catalogPage;
    [SerializeField] private GameObject roomPage;
    [SerializeField] private Toggle categoryTemplate;
    [SerializeField] private Toggle itemTemplate;
    [SerializeField] private TMP_Text hint;
    [SerializeField] private Color thumbnailBackground;

    private static readonly Dictionary<string, string> Labels = new();
    private readonly Dictionary<string, Toggle> _items = new();
    private readonly Dictionary<Toggle, string> _categoryOf = new();

    public static string LabelOf(string itemName) =>
        Labels.TryGetValue(itemName, out string label) ? label : itemName;

    private void Awake()
    {
        HashSet<GameObject> seen = new();
        List<string> categories = new();
        foreach (GameObjectEntry entry in modelList.GetEntries())
        {
            // "lamp" and "abajour" point to the same prefab; entries without a label are not offered.
            if (entry.value == null || string.IsNullOrEmpty(entry.label) || !seen.Add(entry.value)) continue;
            string key = entry.key;
            string itemName = key == "SingleDoor" ? "door" : key;
            Labels[itemName] = entry.label;
            Vector3 size = entry.size != Vector3.zero ? entry.size : Rescale3DObject.WorldBounds(entry.value).size;

            if (!categories.Contains(entry.category))
            {
                categories.Add(entry.category);
                CreateCategory(entry.category, categories.Count == 1);
            }

            Toggle item = Instantiate(itemTemplate, itemTemplate.transform.parent);
            item.name = key;
            item.GetComponentInChildren<TMP_Text>().text = entry.label;
            item.GetComponentInChildren<RawImage>().texture = RenderThumbnail(entry.value, size);
            item.onValueChanged.AddListener(on =>
            {
                if (on) placement.Begin(key, itemName, entry.value, size);
                else if (placement.PlacingKey == key) placement.End();
            });
            _items[key] = item;
            _categoryOf[item] = entry.category;
        }
        itemTemplate.gameObject.SetActive(false);
        categoryTemplate.gameObject.SetActive(false);

        catalogTab.onValueChanged.AddListener(ShowCatalog);
        placement.Changed += SyncItems;
        ShowCategory(categories[0]);
        ShowCatalog(catalogTab.isOn);
        SyncItems();
    }

    private void OnDestroy() => placement.Changed -= SyncItems;

    private void CreateCategory(string category, bool on)
    {
        Toggle toggle = Instantiate(categoryTemplate, categoryTemplate.transform.parent);
        toggle.name = category;
        toggle.GetComponentInChildren<TMP_Text>().text = category;
        toggle.SetIsOnWithoutNotify(on);
        toggle.onValueChanged.AddListener(isOn => { if (isOn) ShowCategory(category); });
    }

    private void ShowCategory(string category)
    {
        foreach (var (item, itemCategory) in _categoryOf) item.gameObject.SetActive(itemCategory == category);
    }

    private void ShowCatalog(bool on)
    {
        catalogPage.SetActive(on);
        roomPage.SetActive(!on);
        if (!on) placement.End();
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
