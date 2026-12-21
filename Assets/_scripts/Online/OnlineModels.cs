using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Networking;

/// <summary>A model found in an online library.</summary>
public class OnlineModel
{
    public string Source, Id, Title, Author, License, ThumbnailUrl, DownloadUrl;

    public string Key => $"ext:{Source}:{Id}";
}

/// <summary>A failed request; Offline means the device could not reach the server at all.</summary>
public class OnlineModelException : Exception
{
    public bool Offline { get; }

    public OnlineModelException(string message, bool offline = false) : base(message) => Offline = offline;
}

/// <summary>Searches Poly Haven and Poly Pizza and downloads their models to disk.</summary>
public static class OnlineModels
{
    public const string PolyHaven = "polyhaven";
    public const string PolyPizza = "polypizza";
    // Heavier models stutter on the Quest 3 next to the rest of the room.
    public const int MaxTriangles = 60000;
    private const string UserAgent = "GRV-floorplan-renderer";

    private static JObject _polyHavenIndex;

    /// <summary>Key for the Poly Pizza API, from Resources/polypizza_key.txt, which stays out of git.</summary>
    public static string PolyPizzaKey
    {
        get
        {
            TextAsset key = Resources.Load<TextAsset>("polypizza_key");
            return key != null && !string.IsNullOrWhiteSpace(key.text) ? key.text.Trim() : null;
        }
    }

    /// <summary>Results from both libraries, alternated. Fails only when neither library answers.</summary>
    public static async Task<List<OnlineModel>> Search(string query, int limit)
    {
        Task<List<OnlineModel>> polyHaven = SearchPolyHaven(query, limit);
        Task<List<OnlineModel>> polyPizza = PolyPizzaKey != null ? SearchPolyPizza(query, limit) : null;
        List<OnlineModel> first = await Settle(polyHaven);
        List<OnlineModel> second = polyPizza != null ? await Settle(polyPizza) : null;
        // Both failed (or Poly Haven failed with no Poly Pizza key): rethrow Poly Haven's error.
        if (first == null && second == null) await polyHaven;

        List<OnlineModel> results = new();
        for (int i = 0; results.Count < limit && (i < (first?.Count ?? 0) || i < (second?.Count ?? 0)); i++)
        {
            if (first != null && i < first.Count) results.Add(first[i]);
            if (second != null && i < second.Count && results.Count < limit) results.Add(second[i]);
        }
        return results;
    }

    private static async Task<List<OnlineModel>> Settle(Task<List<OnlineModel>> search)
    {
        try { return await search; }
        catch (OnlineModelException e)
        {
            Debug.LogWarning($"Model search failed: {e.Message}");
            return null;
        }
    }

    private static async Task<List<OnlineModel>> SearchPolyHaven(string query, int limit)
    {
        _polyHavenIndex ??= JObject.Parse(await GetText("https://api.polyhaven.com/assets?type=models"));
        return MatchPolyHaven(_polyHavenIndex, query, limit);
    }

    private static async Task<List<OnlineModel>> SearchPolyPizza(string query, int limit)
    {
        string url = $"https://api.poly.pizza/v1/search/{Uri.EscapeDataString(query)}?limit={limit}&format=glb&tricount=0-{MaxTriangles}";
        return ParsePolyPizza(await GetText(url, PolyPizzaKey));
    }

    /// <summary>Poly Haven has no search endpoint, so its model list is filtered here by name, tags and categories.</summary>
    public static List<OnlineModel> MatchPolyHaven(JObject index, string query, int limit)
    {
        string[] terms = query.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return index.Properties()
            .Where(p => ((int?)p.Value["polycount"] ?? 0) <= MaxTriangles)
            .Where(p =>
            {
                string text = string.Join(" ", new[] { p.Name, (string)p.Value["name"] }
                    .Concat(p.Value["tags"]?.Values<string>() ?? Enumerable.Empty<string>())
                    .Concat(p.Value["categories"]?.Values<string>() ?? Enumerable.Empty<string>())).ToLowerInvariant();
                return terms.All(text.Contains);
            })
            .OrderByDescending(p => (int?)p.Value["download_count"] ?? 0)
            .Take(limit)
            .Select(p => new OnlineModel
            {
                Source = PolyHaven,
                Id = p.Name,
                Title = (string)p.Value["name"] ?? p.Name,
                Author = string.Join(", ", (p.Value["authors"] as JObject)?.Properties().Select(a => a.Name) ?? Enumerable.Empty<string>()),
                License = "CC0",
                ThumbnailUrl = $"https://cdn.polyhaven.com/asset_img/thumbs/{Uri.EscapeDataString(p.Name)}.png?width=256&height=256&format=png", // the CDN answers WebP otherwise, which Unity cannot decode
            })
            .ToList();
    }

    public static List<OnlineModel> ParsePolyPizza(string json) =>
        (JObject.Parse(json)["results"] as JArray ?? new JArray())
            .Select(r => new OnlineModel
            {
                Source = PolyPizza,
                Id = (string)r["ID"],
                Title = (string)r["Title"],
                Author = (string)r["Creator"]?["Username"],
                License = (string)r["Licence"],
                ThumbnailUrl = (string)r["Thumbnail"],
                DownloadUrl = (string)r["Download"],
            })
            .Where(m => !string.IsNullOrEmpty(m.Id) && !string.IsNullOrEmpty(m.DownloadUrl))
            .ToList();

    /// <summary>The 1k glTF of a Poly Haven model and the files it references, by path relative to the .gltf.</summary>
    public static (string url, Dictionary<string, string> includes) PolyHavenGltf(JObject files)
    {
        JToken gltf = files["gltf"]?["1k"]?["gltf"] ?? throw new OnlineModelException("model has no 1k glTF");
        Dictionary<string, string> includes = new();
        foreach (JProperty file in (gltf["include"] as JObject)?.Properties() ?? Enumerable.Empty<JProperty>())
        {
            // These paths come from the server and become file paths on the headset.
            if (Path.IsPathRooted(file.Name) || file.Name.Split('/', '\\').Contains(".."))
                throw new OnlineModelException($"unsafe file path {file.Name}");
            includes[file.Name] = (string)file.Value["url"];
        }
        return ((string)gltf["url"], includes);
    }

    /// <summary>Downloads the model into the folder and returns the path of the file to load.</summary>
    public static async Task<string> Download(OnlineModel model, string folder, Action<float> progress)
    {
        Directory.CreateDirectory(folder);
        if (model.Source == PolyPizza)
        {
            string glb = Path.Combine(folder, "model.glb");
            await GetFile(model.DownloadUrl, glb, progress);
            return glb;
        }

        var (url, includes) = PolyHavenGltf(JObject.Parse(await GetText($"https://api.polyhaven.com/files/{Uri.EscapeDataString(model.Id)}")));
        string main = Path.Combine(folder, Path.GetFileName(new Uri(url).AbsolutePath));
        List<(string url, string path)> files = new() { (url, main) };
        files.AddRange(includes.Select(i => (i.Value, Path.Combine(folder, i.Key))));
        for (int i = 0; i < files.Count; i++)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(files[i].path));
            int done = i;
            await GetFile(files[i].url, files[i].path, p => progress((done + p) / files.Count));
        }
        return main;
    }

    public static async Task<Texture2D> GetTexture(string url)
    {
        using UnityWebRequest request = UnityWebRequestTexture.GetTexture(url);
        await Send(request);
        return DownloadHandlerTexture.GetContent(request);
    }

    private static async Task<string> GetText(string url, string token = null)
    {
        using UnityWebRequest request = UnityWebRequest.Get(url);
        if (token != null) request.SetRequestHeader("X-Auth-Token", token);
        await Send(request);
        return request.downloadHandler.text;
    }

    private static async Task GetFile(string url, string path, Action<float> progress)
    {
        using UnityWebRequest request = new(url, UnityWebRequest.kHttpVerbGET, new DownloadHandlerFile(path) { removeFileOnAbort = true }, null);
        UnityWebRequestAsyncOperation operation = Start(request);
        while (!operation.isDone)
        {
            progress(request.downloadProgress);
            await Awaitable.NextFrameAsync();
        }
        Check(request);
        progress(1);
    }

    private static async Task Send(UnityWebRequest request)
    {
        await Start(request);
        Check(request);
    }

    private static UnityWebRequestAsyncOperation Start(UnityWebRequest request)
    {
        request.SetRequestHeader("User-Agent", UserAgent);
        request.timeout = 30;
        return request.SendWebRequest();
    }

    private static void Check(UnityWebRequest request)
    {
        if (request.result == UnityWebRequest.Result.Success) return;
        throw new OnlineModelException($"{request.url}: {request.error}", request.result == UnityWebRequest.Result.ConnectionError);
    }
}
