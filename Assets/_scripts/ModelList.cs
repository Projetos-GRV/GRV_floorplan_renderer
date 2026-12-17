using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Unity.VisualScripting;
using UnityEngine;


[CreateAssetMenu(fileName = "ModelList", menuName = "ScriptableObjects/ModelList")]
public class ModelList : ScriptableObject
{
    [SerializeField]
    private List<GameObjectEntry> entries = new List<GameObjectEntry>();

    // Dicionário construído em OnEnable para buscas rápidas
    private Dictionary<string, GameObject> lookup;

    public List<GameObjectEntry> GetEntries() { return entries; }
    private void OnEnable()
    {
        // (Re)constrói o dicionário
        lookup = entries
            .Where(e => !string.IsNullOrEmpty(e.key) && e.value != null)
            .ToDictionary(e => e.key, e => e.value);
    }

    /// <summary>
    /// Retorna o GameObject associado à chave, ou null se não existir.
    /// </summary>
    public GameObject Get(string key)
    {
        if (lookup == null) OnEnable();
        if (lookup.TryGetValue(key, out var go))
            return go;
        Debug.LogWarning($"[GameObjectDatabase] Chave “{key}” não encontrada.");
        return null;
    }
}


[Serializable]
public class GameObjectEntry
{
    public string key;
    public GameObject value;
    // Catalog fields; an entry without a label stays out of the catalog. A zero size means the model's own size.
    public string label;
    public string category;
    public Vector3 size;
}

