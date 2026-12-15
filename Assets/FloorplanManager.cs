using System;
using System.IO;
using Newtonsoft.Json;
using UnityEngine;
using static FloorplanObject;

public class FloorplanManager : Singleton
{
    public static Action OnExecutionStart;
    public static Action OnExecutionEnd;
    public static Action OnRoomChanged;

    public static RoomFromJson Room { get; private set; }

    public static string SavePath => Path.Combine(Application.persistentDataPath, "room_data_file.json");

    public void CreateFloorplan()
    {
        if (File.Exists(SavePath)) File.Copy(SavePath, SavePath + ".bak", true);
        Open(new RoomFromJson { width = 5f, height = 3f });
    }

    public void UsePreviousFloorplan()
    {
        try
        {
            RoomFromJson saved = JsonConvert.DeserializeObject<RoomFromJson>(File.ReadAllText(SavePath));
            if (saved == null || saved.objects == null || !RoomRules.IsValidSize(saved.width, saved.height))
                throw new IOException("room size or object list is missing");
            Open(saved);
        }
        catch (Exception e) when (e is IOException || e is JsonException || e is UnauthorizedAccessException)
        {
            Debug.LogError($"Could not load {SavePath}: {e.Message}");
            OnExecutionEnd?.Invoke();
        }
    }

    public void GoBackToMainMenu()
    {
        OnExecutionEnd?.Invoke();
    }

    /// <summary>Saves the current room and tells every view to rebuild from it.</summary>
    public static void Commit()
    {
        string temp = SavePath + ".tmp";
        File.WriteAllText(temp, JsonConvert.SerializeObject(Room, Formatting.Indented));
        File.Copy(temp, SavePath, true);
        OnRoomChanged?.Invoke();
    }

    private static void Open(RoomFromJson room)
    {
        Room = room;
        OnExecutionStart?.Invoke();
        OnRoomChanged?.Invoke();
    }
}
