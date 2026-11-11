using System.Collections.Generic;
using System.Text.Json;
using Godot;

namespace LittleAcre;

/// <summary>A tilled soil cell on the farm, optionally with a crop.</summary>
public class SoilData
{
    public int X { get; set; }
    public int Y { get; set; }
    public bool Watered { get; set; }
    public string Crop { get; set; }
    public int Days { get; set; }      // watered days of growth so far
    public bool Dead { get; set; }
}

/// <summary>A tree, rock or ore node. Trees keep their growth stage so stumps can regrow.</summary>
public class NodeData
{
    public string Kind { get; set; }   // "tree", "rock", "ore"
    public int X { get; set; }
    public int Y { get; set; }
    public int Hp { get; set; }
    public int Stage { get; set; }     // trees: 0 (stump) .. 5 (fully grown)
    public bool Gone { get; set; }     // rocks: broken, waiting to respawn
}

/// <summary>An object the player placed: chest, smelter, decoration.</summary>
public class PlacedData
{
    public string Item { get; set; }
    public int X { get; set; }
    public int Y { get; set; }
    public List<ItemStack> Contents { get; set; }  // chests
    public int SmeltQueue { get; set; }            // smelter: ore waiting / in progress
    public int SmeltMinutes { get; set; }          // smelter: minutes left on current ore
    public int SmeltDone { get; set; }             // smelter: ingots ready to collect
}

public class MapState
{
    public bool Initialized { get; set; }
    public List<SoilData> Soil { get; set; } = new();
    public List<NodeData> Nodes { get; set; } = new();
    public List<PlacedData> Placed { get; set; } = new();
}

/// <summary>The whole game state. Everything in here is written to the save file.</summary>
public class SaveData
{
    public int Version { get; set; } = 1;
    public string FarmName { get; set; } = "Little Acre";
    public int Day { get; set; } = 1;
    public int SeasonIndex { get; set; }
    public int Year { get; set; } = 1;
    public int Minutes { get; set; } = 6 * 60;
    public int Money { get; set; } = 500;
    public float Energy { get; set; } = 100;
    public int MaxEnergy { get; set; } = 100;
    public int Water { get; set; } = 40;
    public bool Raining { get; set; }
    public bool RainTomorrow { get; set; }
    public string Map { get; set; } = "farm";
    public float PlayerX { get; set; }
    public float PlayerY { get; set; }
    public int SelectedSlot { get; set; }
    public List<ItemStack> Inventory { get; set; } = new();
    public List<ItemStack> ShippingBin { get; set; } = new();
    public Dictionary<string, MapState> Maps { get; set; } = new();
    public int TotalEarned { get; set; }
    public int CropsHarvested { get; set; }
    public int TalkedToday { get; set; }

    [System.Text.Json.Serialization.JsonIgnore] public Season Season => (Season)SeasonIndex;
    [System.Text.Json.Serialization.JsonIgnore] public int MaxWater => 40;

    public MapState MapStateFor(string map)
    {
        if (!Maps.TryGetValue(map, out var s)) Maps[map] = s = new MapState();
        return s;
    }
}

public static class SaveSystem
{
    public const string SavePath = "user://savegame.json";
    static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public static bool HasSave() => FileAccess.FileExists(SavePath);

    public static void Save(SaveData data)
    {
        using var f = FileAccess.Open(SavePath, FileAccess.ModeFlags.Write);
        f.StoreString(JsonSerializer.Serialize(data, Options));
    }

    public static SaveData Load()
    {
        if (!HasSave()) return null;
        try
        {
            using var f = FileAccess.Open(SavePath, FileAccess.ModeFlags.Read);
            return JsonSerializer.Deserialize<SaveData>(f.GetAsText(), Options);
        }
        catch (System.Exception e)
        {
            GD.PushWarning("Could not read save: " + e.Message);
            return null;
        }
    }

    public static void Delete()
    {
        if (HasSave()) DirAccess.RemoveAbsolute(ProjectSettings.GlobalizePath(SavePath));
    }
}
