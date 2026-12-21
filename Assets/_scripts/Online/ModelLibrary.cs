using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using GLTFast;
using Newtonsoft.Json;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>A downloaded model as recorded in the library index; file is relative to the library folder.</summary>
[Serializable]
public class ImportedModel
{
    public string key, label, author, license, source, file;
    public float width, height, depth;

    [JsonIgnore] public Vector3 Size => new(width, height, depth);

    /// <summary>Credit line, required for CC-BY models.</summary>
    [JsonIgnore] public string Credit => string.IsNullOrEmpty(author) ? license : $"{author}, {license}";
}

/// <summary>Models downloaded from online libraries: kept on disk, loaded at startup as hidden templates.</summary>
public static class ModelLibrary
{
    public const string Category = "Importados";
    private const string KeyPrefix = "ext:";
    private const float MinSide = 0.2f, MaxSide = 3f;

    public static List<ImportedModel> Models { get; private set; } = new();
    public static event Action<ImportedModel> Added;

    private static readonly Dictionary<string, GameObject> Templates = new();
    // glTFast owns the meshes, materials and textures of each template, so the importers stay alive.
    private static readonly List<GltfImport> Importers = new();
    private static Transform _root;

    private static string Folder => Path.Combine(Application.persistentDataPath, "models");
    private static string IndexPath => Path.Combine(Folder, "index.json");

    public static bool IsImported(string key) => key != null && key.StartsWith(KeyPrefix);

    public static GameObject Get(string key) => Templates.TryGetValue(key, out GameObject template) ? template : null;

    public static ImportedModel Find(string key) => Models.Find(m => m.key == key);

    /// <summary>Loads every model in the index, then rebuilds an open room so its imported items appear.</summary>
    public static async Task LoadAll()
    {
        try
        {
            if (File.Exists(IndexPath)) Models = JsonConvert.DeserializeObject<List<ImportedModel>>(File.ReadAllText(IndexPath)) ?? new();
        }
        catch (Exception e) when (e is IOException || e is JsonException || e is UnauthorizedAccessException)
        {
            Debug.LogError($"Could not read {IndexPath}: {e.Message}");
            return;
        }

        foreach (ImportedModel model in Models.ToList())
        {
            // Nobody awaits this method, so a failure here would otherwise vanish.
            try
            {
                if (await LoadTemplate(model)) Added?.Invoke(model);
                else Debug.LogWarning($"Imported model {model.key} could not be loaded from {model.file}");
            }
            catch (Exception e) { Debug.LogException(e); }
        }
        if (FloorplanManager.Room != null) FloorplanManager.OnRoomChanged?.Invoke();
    }

    /// <summary>Downloads, loads and records the model. Nothing is recorded unless all of that worked.</summary>
    public static async Task<ImportedModel> Import(OnlineModel online, Action<float> progress)
    {
        ImportedModel existing = Find(online.Key);
        if (existing != null) return existing;

        string name = $"{online.Source}_{Regex.Replace(online.Id, "[^A-Za-z0-9_-]", "_")}";
        string folder = Path.Combine(Folder, name), partial = folder + ".part";
        if (Directory.Exists(partial)) Directory.Delete(partial, true);
        try
        {
            string file = await OnlineModels.Download(online, partial, progress);
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
            Directory.Move(partial, folder);

            ImportedModel model = new()
            {
                key = online.Key,
                label = online.Title,
                author = online.Author,
                license = online.License,
                source = online.Source,
                file = Path.Combine(name, Path.GetFileName(file)),
            };
            if (!await LoadTemplate(model))
            {
                Directory.Delete(folder, true);
                throw new OnlineModelException("o arquivo baixado não é um glTF válido");
            }

            File.WriteAllText(IndexPath, JsonConvert.SerializeObject(Models.Append(model), Formatting.Indented));
            Models.Add(model);
            Added?.Invoke(model);
            return model;
        }
        finally
        {
            if (Directory.Exists(partial)) Directory.Delete(partial, true);
        }
    }

    /// <summary>Starting size: Poly Haven models are in meters; Poly Pizza ones have arbitrary scale and get a 1 m longest side.</summary>
    public static Vector3 DefaultSize(Vector3 natural, string source)
    {
        float longest = Mathf.Max(natural.x, natural.y, natural.z);
        if (longest <= 0) return Vector3.one;
        return source == OnlineModels.PolyPizza && (longest < MinSide || longest > MaxSide) ? natural / longest : natural;
    }

    private static async Task<bool> LoadTemplate(ImportedModel model)
    {
        string path = Path.Combine(Folder, model.file);
        GltfImport importer = new();
        if (!File.Exists(path) || !await importer.Load(path))
        {
            importer.Dispose();
            return false;
        }

        if (_root == null)
        {
            _root = new GameObject("Imported Models").transform;
            _root.gameObject.SetActive(false);
            Object.DontDestroyOnLoad(_root.gameObject);
        }
        GameObject template = new(model.key);
        template.transform.SetParent(_root, false);
        if (!await importer.InstantiateMainSceneAsync(template.transform))
        {
            Object.Destroy(template);
            importer.Dispose();
            return false;
        }
        template.AddComponent<Rescale3DObject>();
        Importers.Add(importer);
        Templates[model.key] = template;

        if (model.Size == Vector3.zero)
        {
            // The template sits under an inactive root, where renderers report no bounds; a loose copy does.
            GameObject probe = Object.Instantiate(template);
            Vector3 size = DefaultSize(Rescale3DObject.WorldBounds(probe).size, model.source);
            probe.SetActive(false);
            Object.Destroy(probe);
            (model.width, model.height, model.depth) = (size.x, size.y, size.z);
        }
        return true;
    }
}
