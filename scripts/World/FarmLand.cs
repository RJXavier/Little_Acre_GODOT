using System.Collections.Generic;
using System.Linq;
using Godot;

namespace LittleAcre;

/// <summary>
/// Tilled soil + crops on the farm (port of Unity TilemapCropsManager / CropsManager, rewritten so that
/// crops grow by watered days, wither out of season, and can't be re-seeded on top of each other).
/// </summary>
public partial class FarmLand : Node
{
    public const int SoilSource = 1;
    static readonly Vector2I DryTile = new(0, 0), WetTile = new(1, 0);

    WorldMap _map;
    MapState _state;
    readonly Dictionary<Vector2I, SoilData> _soil = new();
    readonly Dictionary<Vector2I, Sprite2D> _cropSprites = new();

    public FarmLand() { }
    public FarmLand(WorldMap map, MapState state)
    {
        _map = map; _state = state;
        foreach (var s in state.Soil) _soil[new Vector2I(s.X, s.Y)] = s;
    }

    public override void _Ready()
    {
        foreach (var c in _soil.Keys.ToList()) RefreshCell(c);
    }

    public SoilData SoilAt(Vector2I c) => _soil.TryGetValue(c, out var s) ? s : null;
    public IEnumerable<SoilData> AllSoil => _soil.Values;

    public bool Till(Vector2I c)
    {
        if (!_map.Tillable.Contains(c)) { Game.I.Toast("You can only till the brown field soil."); return false; }
        if (_soil.ContainsKey(c) || !_map.IsFree(c)) return false;
        var s = new SoilData { X = c.X, Y = c.Y, Watered = Game.I.S.Raining };
        _soil[c] = s; _state.Soil.Add(s);
        Audio.I.Play("sfx_hoe");
        RefreshCell(c);
        return true;
    }

    public bool Water(Vector2I c)
    {
        var s = SoilAt(c);
        if (s == null || s.Watered) return false;
        s.Watered = true;
        RefreshCell(c);
        return true;
    }

    public bool Plant(Vector2I c, string seedId)
    {
        var s = SoilAt(c);
        var item = Db.Item(seedId);
        var crop = Db.Crop(item?.CropId);
        if (crop == null) return false;
        if (s == null) { Game.I.Toast("Till the soil with the Hoe first."); return false; }
        if (s.Crop != null) return false;
        if (!crop.Seasons.Contains(Game.I.S.Season))
        {
            Game.I.Toast($"{crop.Name} won't grow in {Game.I.S.Season}.");
            Audio.I.Play("sfx_error");
            return false;
        }
        s.Crop = crop.Id; s.Days = 0; s.Dead = false;
        Audio.I.Play("sfx_seed");
        RefreshCell(c);
        return true;
    }

    public bool IsReady(Vector2I c)
    {
        var s = SoilAt(c);
        var crop = Db.Crop(s?.Crop);
        return crop != null && !s.Dead && s.Days >= crop.DaysToGrow;
    }

    public bool Harvest(Vector2I c)
    {
        var s = SoilAt(c);
        if (s == null || s.Crop == null) return false;
        if (s.Dead) { ClearCrop(c); Game.I.Toast("You cleared the withered crop."); return true; }
        if (!IsReady(c)) return false;
        var crop = Db.Crop(s.Crop);
        int yield = crop.Yield + (GD.Randf() < 0.2f ? 1 : 0);
        Game.I.SpawnPickups(WorldMap.CellCenter(c), crop.ProduceId, yield);
        Game.I.S.CropsHarvested += yield;
        if (crop.RegrowDays > 0) s.Days = crop.DaysToGrow - crop.RegrowDays;
        else { s.Crop = null; s.Days = 0; }
        RefreshCell(c);
        return true;
    }

    public void ClearCrop(Vector2I c)
    {
        var s = SoilAt(c);
        if (s == null) return;
        s.Crop = null; s.Days = 0; s.Dead = false;
        RefreshCell(c);
    }

    /// <summary>Pickaxe on empty soil turns it back into untilled ground.</summary>
    public bool Untill(Vector2I c)
    {
        var s = SoilAt(c);
        if (s == null) return false;
        if (s.Crop != null && !s.Dead) { Game.I.Toast("There's a crop growing here."); return false; }
        _soil.Remove(c); _state.Soil.Remove(s);
        RefreshCell(c);
        return true;
    }

    public void RefreshCell(Vector2I c)
    {
        var s = SoilAt(c);
        if (s == null) _map.SoilLayer.EraseCell(c);
        else _map.SoilLayer.SetCell(c, SoilSource, s.Watered ? WetTile : DryTile);

        var crop = Db.Crop(s?.Crop);
        if (crop == null)
        {
            if (_cropSprites.Remove(c, out var old)) old.QueueFree();
            return;
        }
        if (!_cropSprites.TryGetValue(c, out var spr))
        {
            spr = new Sprite2D { Centered = false, Scale = Vector2.One * 0.5f, Offset = new Vector2(-16, -30) };
            spr.Position = WorldMap.CellBottom(c) + new Vector2(0, 1);
            _map.AddEntity(spr);
            _cropSprites[c] = spr;
        }
        int stage = crop.StageFor(s.Days);
        spr.Texture = Art.CropStage(crop, stage);
        spr.Modulate = s.Dead ? new Color(0.55f, 0.42f, 0.3f) : Colors.White;
    }
}
