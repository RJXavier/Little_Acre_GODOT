using System.Collections.Generic;
using System.Linq;
using Godot;

namespace LittleAcre;

public enum ItemKind { Tool, Seed, Produce, Resource, Placeable }
public enum ToolType { None, Hoe, WateringCan, Axe, Pickaxe }
public enum Season { Spring, Summer, Fall, Winter }

/// <summary>Static definition of an item type. Items in inventories are just (Id, Count) pairs.</summary>
public class ItemDef
{
    public string Id;
    public string Name;
    public string Description;
    public ItemKind Kind;
    public ToolType Tool = ToolType.None;
    public int SellPrice;          // 0 = can't be sold
    public int BuyPrice;           // price in the shop (if stocked)
    public string CropId;          // seeds -> crop they plant
    public int Energy;             // > 0 = edible, restores this much energy
    public bool Stackable => Kind != ItemKind.Tool;
    public int MaxStack => Stackable ? 99 : 1;
    public Texture2D Icon => Art.Icon(Id);
}

/// <summary>Static definition of a crop. Growth is counted in watered days.</summary>
public class CropDef
{
    public string Id;
    public string Name;
    public string SeedId;
    public string ProduceId;
    public int DaysToGrow;
    public Season[] Seasons;
    public int SheetX;             // column (px) of this crop in crops.png
    public int RegrowDays;         // 0 = single harvest
    public int Yield = 1;

    /// <summary>Visual stage: -1 = freshly planted mound, 0..2 growing, 3 = ready to harvest.</summary>
    public int StageFor(int days)
    {
        if (days >= DaysToGrow) return 3;
        if (days == 0) return -1;
        return Mathf.Clamp(days * 3 / DaysToGrow, 0, 2);
    }
}

public class RecipeDef
{
    public string OutputId;
    public int OutputCount = 1;
    public (string Id, int Count)[] Inputs;
}

public static class Db
{
    public const int DaysPerSeason = 28;
    public static readonly Dictionary<string, ItemDef> Items = new();
    public static readonly Dictionary<string, CropDef> Crops = new();
    public static readonly List<RecipeDef> Recipes = new();

    static Db()
    {
        // --- Tools -----------------------------------------------------------------
        Add(new ItemDef { Id = "hoe", Name = "Hoe", Kind = ItemKind.Tool, Tool = ToolType.Hoe, Description = "Tills the brown field soil so seeds can be planted." });
        Add(new ItemDef { Id = "watering_can", Name = "Watering Can", Kind = ItemKind.Tool, Tool = ToolType.WateringCan, Description = "Waters tilled soil. Refill it at the pond." });
        Add(new ItemDef { Id = "axe", Name = "Axe", Kind = ItemKind.Tool, Tool = ToolType.Axe, Description = "Chops trees for wood. Trees regrow from their stumps." });
        Add(new ItemDef { Id = "pickaxe", Name = "Pickaxe", Kind = ItemKind.Tool, Tool = ToolType.Pickaxe, Description = "Breaks rocks and ore. Also picks up placed objects." });

        // --- Crops (seed + produce) ------------------------------------------------
        AddCrop("potato", "Potato", 0, 4, 0, 20, 60, 25, Season.Spring);
        AddCrop("carrot", "Carrot", 192, 3, 0, 15, 45, 20, Season.Spring);
        AddCrop("beet", "Beet", 288, 5, 0, 25, 90, 30, Season.Spring, Season.Fall);
        AddCrop("pepper", "Pepper", 608, 5, 2, 40, 50, 15, Season.Summer);
        AddCrop("melon", "Melon", 736, 8, 0, 80, 250, 45, Season.Summer);
        AddCrop("pumpkin", "Pumpkin", 864, 8, 0, 100, 320, 50, Season.Fall);

        // --- Resources ---------------------------------------------------------------
        Add(new ItemDef { Id = "wood", Name = "Wood", Kind = ItemKind.Resource, SellPrice = 2, Description = "Sturdy timber. Used for crafting." });
        Add(new ItemDef { Id = "stone", Name = "Stone", Kind = ItemKind.Resource, SellPrice = 2, Description = "A common building material." });
        Add(new ItemDef { Id = "iron_ore", Name = "Iron Ore", Kind = ItemKind.Resource, SellPrice = 10, Description = "Smelt it in a Smelter to make an Iron Ingot." });
        Add(new ItemDef { Id = "iron_ingot", Name = "Iron Ingot", Kind = ItemKind.Resource, SellPrice = 60, Description = "A bar of pure iron. Sells for a good price." });

        // --- Placeables -------------------------------------------------------------
        Add(new ItemDef { Id = "chest", Name = "Chest", Kind = ItemKind.Placeable, SellPrice = 20, Description = "Place it to store up to 18 stacks of items." });
        Add(new ItemDef { Id = "smelter", Name = "Smelter", Kind = ItemKind.Placeable, SellPrice = 50, Description = "Turns Iron Ore into Iron Ingots (1 hour each)." });
        Add(new ItemDef { Id = "stone_pile", Name = "Stone Pile", Kind = ItemKind.Placeable, SellPrice = 5, Description = "Decoration. A neat pile of stones." });

        // --- Crafting recipes (Chest + Stone Pile come from the original project) ----
        Recipes.Add(new RecipeDef { OutputId = "chest", Inputs = new[] { ("wood", 10) } });
        Recipes.Add(new RecipeDef { OutputId = "stone_pile", Inputs = new[] { ("stone", 5) } });
        Recipes.Add(new RecipeDef { OutputId = "smelter", Inputs = new[] { ("stone", 15), ("wood", 5) } });
    }

    static void Add(ItemDef d) => Items[d.Id] = d;

    static void AddCrop(string id, string name, int sheetX, int days, int regrow, int seedPrice, int sellPrice, int energy, params Season[] seasons)
    {
        string seasonText = string.Join(" & ", seasons);
        Add(new ItemDef
        {
            Id = id + "_seeds", Name = name + " Seeds", Kind = ItemKind.Seed, CropId = id,
            BuyPrice = seedPrice, SellPrice = seedPrice / 2,
            Description = $"Plant in tilled soil. Grows in {seasonText}. Ready in {days} days" + (regrow > 0 ? $", then regrows every {regrow}." : ".")
        });
        Add(new ItemDef { Id = id, Name = name, Kind = ItemKind.Produce, SellPrice = sellPrice, Energy = energy, Description = $"Fresh {name.ToLower()}. Eat it [F] for +{energy} energy, or sell it." });
        Crops[id] = new CropDef { Id = id, Name = name, SeedId = id + "_seeds", ProduceId = id, DaysToGrow = days, RegrowDays = regrow, SheetX = sheetX, Seasons = seasons };
    }

    public static ItemDef Item(string id) => id != null && Items.TryGetValue(id, out var d) ? d : null;
    public static CropDef Crop(string id) => id != null && Crops.TryGetValue(id, out var d) ? d : null;

    /// <summary>What the general store sells this season.</summary>
    public static List<ItemDef> ShopStock(Season s) =>
        Crops.Values.Where(c => c.Seasons.Contains(s)).Select(c => Items[c.SeedId]).ToList();

    public static string SeasonName(Season s) => s.ToString();
}
