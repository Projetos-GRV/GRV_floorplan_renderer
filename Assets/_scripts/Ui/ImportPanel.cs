using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Import tab: searches the online libraries and downloads a model into the catalog's "Importados" category.</summary>
public class ImportPanel : MonoBehaviour
{
    private const int MaxResults = 9;
    // The libraries index in English, so the shortcuts search the English word.
    private static readonly (string label, string query)[] Suggestions =
    {
        ("Cadeira", "chair"), ("Sofá", "sofa"), ("Mesa", "table"),
        ("Estante", "shelf"), ("Luminária", "lamp"), ("Planta", "plant"),
    };

    [SerializeField] private TMP_InputField query;
    [SerializeField] private Button searchButton;
    [SerializeField] private Button suggestionTemplate;
    [SerializeField] private Button resultTemplate;
    [SerializeField] private TMP_Text status;

    private readonly List<Button> _results = new();
    private readonly List<Texture2D> _thumbnails = new();
    private int _search;

    private void Awake()
    {
        foreach (var (label, text) in Suggestions)
        {
            Button chip = Instantiate(suggestionTemplate, suggestionTemplate.transform.parent);
            chip.name = label;
            chip.GetComponentInChildren<TMP_Text>().text = label;
            chip.onClick.AddListener(() => Search(text));
        }
        suggestionTemplate.gameObject.SetActive(false);
        resultTemplate.gameObject.SetActive(false);
        searchButton.onClick.AddListener(() => Search(query.text));
        status.text = OnlineModels.PolyPizzaKey == null
            ? "Busque em inglês ou toque numa sugestão. A Poly Pizza está sem chave, só o Poly Haven responde."
            : "Busque em inglês ou toque numa sugestão.";
    }

    /// <summary>Also called by the keyboard's submit event.</summary>
    public async void Search(string text)
    {
        text = text?.Trim();
        if (string.IsNullOrEmpty(text)) return;
        query.SetTextWithoutNotify(text);
        int search = ++_search;
        ClearResults();
        status.text = $"Buscando “{text}”…";

        List<OnlineModel> models;
        try { models = await OnlineModels.Search(text, MaxResults); }
        catch (OnlineModelException e)
        {
            if (search != _search) return;
            Debug.LogWarning(e.Message);
            status.text = e.Offline ? "Sem conexão. Confira o Wi-Fi do Quest e tente de novo." : "A busca falhou. Tente de novo em instantes.";
            return;
        }
        // A newer search started while this one waited.
        if (search != _search) return;

        status.text = models.Count == 0
            ? $"Nada encontrado para “{text}”. Tente outra palavra em inglês, como chair ou lamp."
            : "Toque num modelo para baixar. Ele vai para o Catálogo, em Importados.";
        foreach (OnlineModel model in models) AddResult(model, search);
    }

    private void AddResult(OnlineModel model, int search)
    {
        Button tile = Instantiate(resultTemplate, resultTemplate.transform.parent);
        tile.name = model.Key;
        tile.gameObject.SetActive(true);
        TMP_Text label = tile.GetComponentInChildren<TMP_Text>();
        label.text = ModelLibrary.Find(model.Key) != null ? "Importado" : model.Title;
        tile.onClick.AddListener(() => Import(model, tile, label));
        _results.Add(tile);
        LoadThumbnail(model, tile.GetComponentInChildren<RawImage>(), search);
    }

    private async void LoadThumbnail(OnlineModel model, RawImage image, int search)
    {
        try
        {
            Texture2D texture = await OnlineModels.GetTexture(model.ThumbnailUrl);
            if (search != _search || image == null)
            {
                Destroy(texture);
                return;
            }
            _thumbnails.Add(texture);
            image.texture = texture;
            // The template's image is transparent until there is something to show.
            image.color = Color.white;
        }
        catch (OnlineModelException e) { Debug.LogWarning(e.Message); }
    }

    private async void Import(OnlineModel model, Button tile, TMP_Text label)
    {
        if (ModelLibrary.Find(model.Key) != null) return;
        tile.interactable = false;
        try
        {
            await ModelLibrary.Import(model, p => { if (label != null) label.text = $"Baixando {p:P0}"; });
            if (label != null) label.text = "Importado";
            status.text = $"{model.Title} está no Catálogo, em Importados.";
        }
        catch (System.Exception e) when (e is OnlineModelException || e is System.IO.IOException || e is System.UnauthorizedAccessException)
        {
            Debug.LogWarning(e.Message);
            if (label != null) label.text = model.Title;
            if (tile != null) tile.interactable = true;
            status.text = e is OnlineModelException { Offline: true }
                ? "Sem conexão. O download parou; toque no modelo para tentar de novo."
                : $"Não deu para baixar {model.Title}. Toque nele para tentar de novo.";
        }
    }

    private void ClearResults()
    {
        foreach (Button tile in _results) Destroy(tile.gameObject);
        foreach (Texture2D texture in _thumbnails) Destroy(texture);
        _results.Clear();
        _thumbnails.Clear();
    }
}
