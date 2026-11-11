using System.Collections.Generic;
using Godot;

namespace LittleAcre;

/// <summary>Loads textures and cuts regions out of the sprite sheets (all from the original project).</summary>
public static class Art
{
    static readonly Dictionary<string, Texture2D> Cache = new();
    static readonly Dictionary<string, AtlasTexture> Regions = new();

    public static Texture2D Tex(string path)
    {
        if (!Cache.TryGetValue(path, out var t))
        {
            t = GD.Load<Texture2D>(path);
            Cache[path] = t;
        }
        return t;
    }

    public static Texture2D Sheet(string name) => Tex($"res://assets/sprites/{name}.png");

    public static AtlasTexture Region(string sheet, int x, int y, int w, int h)
    {
        string key = $"{sheet}:{x},{y},{w},{h}";
        if (!Regions.TryGetValue(key, out var a))
        {
            a = new AtlasTexture { Atlas = Sheet(sheet), Region = new Rect2(x, y, w, h) };
            Regions[key] = a;
        }
        return a;
    }

    public static Texture2D Icon(string itemId) => Tex($"res://assets/icons/{itemId}.png");

    // ---- Overworld props (Overworld.png, 16px tiles) ---------------------------------
    public static AtlasTexture House => Region("Overworld", 96, 0, 80, 80);
    public static AtlasTexture Shed => Region("Overworld", 208, 80, 32, 48);
    public static AtlasTexture Pond => Region("Overworld", 32, 96, 48, 48);
    public static AtlasTexture Fountain => Region("Overworld", 352, 144, 48, 48);
    public static AtlasTexture Stall => Region("Overworld", 288, 352, 64, 80);
    public static AtlasTexture BigTree => Region("Overworld", 64, 144, 64, 96);
    public static AtlasTexture Bush => Region("Overworld", 80, 256, 32, 32);
    public static AtlasTexture Log => Region("Overworld", 48, 80, 48, 16);
    public static AtlasTexture Sign => Region("Overworld", 544, 32, 32, 32);
    public static AtlasTexture FlowerPot => Region("Overworld", 512, 16, 32, 32);
    public static AtlasTexture ProduceCrates => Region("Overworld", 416, 320, 64, 32);
    public static AtlasTexture ShippingBin => Region("Overworld", 432, 320, 32, 32);
    public static AtlasTexture FenceH => Region("Overworld", 32, 272, 32, 16);
    public static AtlasTexture BigRock => Region("Overworld", 64, 16, 32, 32);

    // ---- objects.png: tree growth stages (stump -> full tree) ----------------------------
    static readonly Vector2I[] TreeStages = { new(0, 160), new(96, 160), new(224, 160), new(64, 192), new(128, 192), new(256, 192) };
    public static AtlasTexture Tree(int stage)
    {
        var p = TreeStages[Mathf.Clamp(stage, 0, TreeStages.Length - 1)];
        return Region("objects", p.X, p.Y, 32, 32);
    }
    public static int TreeMaxStage => TreeStages.Length - 1;

    public static Texture2D RockTex => Tex("res://assets/icons/stone.png");
    public static Texture2D OreTex => Tex("res://assets/icons/iron_ore.png");

    // ---- crops.png: 32x32 cells, stage rows at y = 32, 96, 160, 224 ----------------------
    public static AtlasTexture CropStage(CropDef c, int stage) =>
        stage < 0 ? Region("crops", 0, 288, 32, 32)              // planted seed mound
                  : Region("crops", c.SheetX, 32 + 64 * stage, 32, 32);

    // ---- placed objects -----------------------------------------------------------------
    public static AtlasTexture ChestClosed => Region("chest2", 1, 0, 30, 32);
    public static AtlasTexture ChestOpen => Region("chest2", 33, 0, 30, 32);
    public static AtlasTexture SmelterFrame(int i) => Region("furnace2", 64 * Mathf.Clamp(i, 0, 4), 0, 64, 96);

    // ---- characters ---------------------------------------------------------------------
    /// <summary>Player: spriteshadowless.png, 30x45 frames. Row per direction, frames 0-2 walk, 3-5 tool swing.</summary>
    public static AtlasTexture PlayerFrame(int row, int col) => Region("spriteshadowless", col * 30, row * 45, 30, 45);
    /// <summary>Aria the bard: rpg_sprite_walk.png, 24x32 frames, 8 per row.</summary>
    public static AtlasTexture BardFrame(int row, int col) => Region("rpg_sprite_walk", col * 24, row * 32, 24, 32);
    /// <summary>Theo the shopkeeper: character.png, 16x32 frames.</summary>
    public static AtlasTexture ShopkeeperFrame(int row, int col) => Region("character", col * 16, row * 32, 16, 32);
}
