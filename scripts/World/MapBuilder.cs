using System.Collections.Generic;
using Godot;

namespace LittleAcre;

/// <summary>
/// Builds the Farm and Town maps in code from the Overworld tileset of the original project.
/// Layouts are plain data below so they're easy to tweak.
/// </summary>
public static class MapBuilder
{
    const int T = WorldMap.Tile;
    static TileSet _tileSet;
    static TileSetAtlasSource _ow;

    // Overworld.png atlas cells
    static readonly Vector2I[] GrassVariants = { new(0, 0), new(0, 0), new(0, 0), new(0, 0), new(0, 10), new(1, 9), new(5, 9), new(5, 10), new(7, 10), new(8, 10), new(0, 5) };
    static readonly Vector2I[] FlowerVariants = { new(0, 8), new(3, 11) };
    static readonly Vector2I Stone = new(14, 11);
    // dirt autotile (3x3 block at cells 0..2, 29..31) - same tiles the Unity "Dirt" rule tile used
    static readonly Vector2I DirtC = new(1, 30), DirtT = new(1, 29), DirtB = new(1, 31), DirtL = new(0, 30), DirtR = new(2, 30),
        DirtTL = new(0, 29), DirtTR = new(2, 29), DirtBL = new(0, 31), DirtBR = new(2, 31);

    static TileSet GetTileSet()
    {
        if (_tileSet != null) return _tileSet;
        _tileSet = new TileSet { TileSize = new Vector2I(T, T) };
        _ow = new TileSetAtlasSource { Texture = Art.Sheet("Overworld"), TextureRegionSize = new Vector2I(T, T) };
        _tileSet.AddSource(_ow, 0);
        var soil = new TileSetAtlasSource { Texture = Art.Sheet("soil"), TextureRegionSize = new Vector2I(T, T) };
        soil.CreateTile(new Vector2I(0, 0)); soil.CreateTile(new Vector2I(1, 0));
        _tileSet.AddSource(soil, FarmLand.SoilSource);
        return _tileSet;
    }

    static void Set(TileMapLayer layer, int x, int y, Vector2I atlas)
    {
        if (!_ow.HasTile(atlas)) _ow.CreateTile(atlas);
        layer.SetCell(new Vector2I(x, y), 0, atlas);
    }

    static WorldMap NewMap(string id, string name, int w, int h, int seed)
    {
        var map = new WorldMap { Id = id, DisplayName = name, W = w, H = h, Name = id };
        var ts = GetTileSet();
        map.Ground = new TileMapLayer { TileSet = ts, Name = "Ground" };
        map.SoilLayer = new TileMapLayer { TileSet = ts, Name = "Soil" };
        map.Decor = new TileMapLayer { TileSet = ts, Name = "Decor" };
        map.AddChild(map.Ground); map.AddChild(map.SoilLayer); map.AddChild(map.Decor);
        map.Entities = new Node2D { YSortEnabled = true, Name = "Entities" };
        map.AddChild(map.Entities);
        var rng = new RandomNumberGenerator { Seed = (ulong)seed };
        for (int x = 0; x < w; x++)
            for (int y = 0; y < h; y++)
                Set(map.Ground, x, y, GrassVariants[rng.RandiRange(0, GrassVariants.Length - 1)]);
        // invisible walls just outside the map
        map.AddSolid(new Rect2(-T, -T, w * T + 2 * T, T));
        map.AddSolid(new Rect2(-T, h * T, w * T + 2 * T, T));
        map.AddSolid(new Rect2(-T, 0, T, h * T));
        map.AddSolid(new Rect2(w * T, 0, T, h * T));
        return map;
    }

    /// <summary>Paints a rectangle of the dirt autotile (with grassy edges).</summary>
    static void DirtRect(WorldMap m, int x0, int y0, int w, int h, bool tillable)
    {
        for (int x = x0; x < x0 + w; x++)
            for (int y = y0; y < y0 + h; y++)
            {
                bool l = x == x0, r = x == x0 + w - 1, t = y == y0, b = y == y0 + h - 1;
                var a = (t, b, l, r) switch
                {
                    (true, _, true, _) => DirtTL, (true, _, _, true) => DirtTR,
                    (_, true, true, _) => DirtBL, (_, true, _, true) => DirtBR,
                    (true, _, _, _) => DirtT, (_, true, _, _) => DirtB,
                    (_, _, true, _) => DirtL, (_, _, _, true) => DirtR,
                    _ => DirtC,
                };
                Set(m.Ground, x, y, a);
                if (tillable && !(l || r || t || b)) m.Tillable.Add(new Vector2I(x, y));
            }
    }

    static void StoneRect(WorldMap m, int x0, int y0, int w, int h)
    {
        for (int x = x0; x < x0 + w; x++)
            for (int y = y0; y < y0 + h; y++) Set(m.Ground, x, y, Stone);
    }

    static void ScatterFlowers(WorldMap m, int count, int seed, Rect2I avoid1, Rect2I avoid2)
    {
        var rng = new RandomNumberGenerator { Seed = (ulong)seed };
        for (int i = 0; i < count; i++)
        {
            var c = new Vector2I(rng.RandiRange(2, m.W - 3), rng.RandiRange(7, m.H - 3));
            if (avoid1.HasPoint(c) || avoid2.HasPoint(c) || m.Blocked.Contains(c) || m.Water.Contains(c)) continue;
            Set(m.Decor, c.X, c.Y, FlowerVariants[rng.RandiRange(0, 1)]);
        }
    }

    /// <summary>Forest wall along the top edge and bushes around the other edges, leaving gaps for exits.</summary>
    static void Borders(WorldMap m, HashSet<int> gapLeftRows, HashSet<int> gapRightRows)
    {
        for (int x = 0; x < m.W * T; x += 64)
            m.AddProp(Art.BigTree, new Vector2(x + 32, 6 * T), new Rect2(-32, -96, 64, 96));
        for (int y = 6; y < m.H; y += 2)
        {
            if (!gapLeftRows.Contains(y) && !gapLeftRows.Contains(y + 1))
                m.AddProp(Art.Bush, new Vector2(T, (y + 2) * T), new Rect2(-16, -30, 32, 30));
            if (!gapRightRows.Contains(y) && !gapRightRows.Contains(y + 1))
                m.AddProp(Art.Bush, new Vector2((m.W - 1) * T, (y + 2) * T), new Rect2(-16, -30, 32, 30));
        }
        for (int x = 2; x < m.W - 2; x += 2)
            m.AddProp(Art.Bush, new Vector2((x + 1) * T, m.H * T), new Rect2(-16, -30, 32, 30));
    }

    static void AddNode(WorldMap m, MapState st, string kind, int x, int y, bool fresh)
    {
        if (fresh)
        {
            var d = new NodeData { Kind = kind, X = x, Y = y, Stage = kind == "tree" ? Art.TreeMaxStage : 0 };
            d.Hp = ResourceNode.MaxHp(d);
            st.Nodes.Add(d);
        }
    }

    public static WorldMap Build(string id, SaveData save)
    {
        var st = save.MapStateFor(id);
        bool fresh = !st.Initialized;
        var map = id == "town" ? BuildTown(st, fresh) : BuildFarm(st, fresh);
        st.Initialized = true;
        foreach (var n in st.Nodes)
        {
            var node = new ResourceNode(n, map);
            map.Nodes[node.Cell] = node;
            map.AddEntity(node);
        }
        foreach (var p in st.Placed) AddPlaced(map, p);
        return map;
    }

    public static PlacedObject AddPlaced(WorldMap map, PlacedData p)
    {
        var obj = new PlacedObject(p);
        map.Placed[obj.Cell] = obj;
        map.Blocked.Add(obj.Cell);
        map.Interactables.Add(obj);
        map.AddEntity(obj);
        return obj;
    }

    // ------------------------------------------------------------------------------------------
    static WorldMap BuildFarm(MapState st, bool fresh)
    {
        var m = NewMap("farm", "Little Acre Farm", 44, 32, 7);
        Borders(m, new HashSet<int>(), new HashSet<int> { 15, 16, 17 });

        // the field (tillable interior of a dirt patch), like the original "Plowable" area
        DirtRect(m, 10, 15, 18, 10, true);
        // stone paths: house -> field, field -> east exit
        StoneRect(m, 8, 13, 1, 3); StoneRect(m, 8, 15, 2, 1);
        StoneRect(m, 28, 16, 16, 1);

        // farmhouse: walk up to the door and press E to sleep
        m.AddProp(Art.House, new Vector2(8 * T, 13 * T), new Rect2(-36, -54, 72, 52));
        m.Interactables.Add(Spot(m, new Vector2(8 * T, 13 * T + 2), "Go to bed (end the day)", () => Game.I.UI.AskSleep()));

        // shipping bin + sign + decoration
        m.AddProp(Art.ShippingBin, new Vector2(11.5f * T, 13 * T), new Rect2(-14, -14, 28, 14));
        m.Interactables.Add(Spot(m, new Vector2(11.5f * T, 13 * T), "Shipping bin (sold overnight)", () => Game.I.UI.OpenShipping()));
        m.AddProp(Art.Sign, new Vector2(14 * T, 13 * T), new Rect2(-8, -6, 16, 6));
        m.Interactables.Add(Spot(m, new Vector2(14 * T, 13 * T), "Read sign", () =>
            Game.I.UI.Dialogue.Show("Sign", Art.Sign, new[] {
                "LITTLE ACRE FARM",
                "Till the brown soil with the Hoe, plant seeds, and water them every day.",
                "Put crops in the shipping bin by the house - they're sold overnight. The town is to the east." }, null)));
        m.AddProp(Art.Log, new Vector2(3.5f * T, 13 * T), new Rect2(-22, -10, 44, 10));
        m.AddProp(Art.FlowerPot, new Vector2(4.5f * T, 10 * T), new Rect2(-6, -6, 12, 6));
        m.AddProp(Art.Shed, new Vector2(18 * T, 12 * T), new Rect2(-15, -26, 30, 26));
        for (int x = 10; x < 28; x += 2)
            if (x != 18) m.AddProp(Art.FenceH, new Vector2(x * T + T, 26 * T), new Rect2(-16, -6, 32, 6));

        // pond (refill the watering can here)
        m.AddProp(Art.Pond, new Vector2(33 * T, 11 * T), new Rect2(-16, -40, 32, 34));
        for (int x = 31; x <= 33; x++) for (int y = 8; y <= 10; y++) m.Water.Add(new Vector2I(x, y));
        m.Interactables.Add(Spot(m, new Vector2(33 * T, 11 * T + 4), "Pond", () => Game.I.Toast("Use the Watering Can on the pond to refill it.")));

        // trees and the rocky corner
        if (fresh)
        {
            int[,] trees = { { 3, 16 }, { 5, 20 }, { 3, 24 }, { 6, 28 }, { 12, 28 }, { 19, 29 }, { 25, 28 }, { 30, 26 }, { 38, 13 }, { 40, 9 }, { 28, 9 }, { 23, 9 }, { 36, 7 }, { 14, 9 }, { 30, 20 } };
            for (int i = 0; i < trees.GetLength(0); i++) AddNode(m, st, "tree", trees[i, 0], trees[i, 1], true);
            int[,] rocks = { { 34, 22 }, { 36, 23 }, { 38, 21 }, { 35, 26 }, { 37, 27 }, { 40, 24 }, { 33, 28 }, { 39, 28 }, { 32, 24 } };
            for (int i = 0; i < rocks.GetLength(0); i++) AddNode(m, st, i % 3 == 1 ? "ore" : "rock", rocks[i, 0], rocks[i, 1], true);
        }

        m.Spawns["bed"] = new Vector2(8 * T, 13 * T + 12);
        m.Spawns["from_town"] = new Vector2(m.W * T - 24, 16 * T + 8);
        m.Warps.Add((new Rect2(m.W * T - 6, 15 * T, 12, 3 * T), "town", "from_farm"));
        m.Farm = new FarmLand(m, st);
        m.AddChild(m.Farm);
        ScatterFlowers(m, 70, 3, new Rect2I(9, 12, 21, 15), new Rect2I(27, 15, 17, 3));
        return m;
    }

    // ------------------------------------------------------------------------------------------
    static WorldMap BuildTown(MapState st, bool fresh)
    {
        var m = NewMap("town", "Willow Town", 40, 28, 11);
        Borders(m, new HashSet<int> { 12, 13, 14, 15 }, new HashSet<int>());

        DirtRect(m, 0, 12, 15, 4, false);       // road from the farm
        StoneRect(m, 14, 9, 18, 13);            // town square

        // general store (market stall) with Theo the shopkeeper
        m.AddProp(Art.Stall, new Vector2(18 * T, 13 * T), new Rect2(-30, -22, 60, 20));
        m.Interactables.Add(Spot(m, new Vector2(18 * T, 13 * T + 2), "Shop (buy seeds, sell items)", () => Game.I.UI.OpenShop()));
        var theo = new Npc("Theo", Art.ShopkeeperFrame, new[] { 0, 2, 3, 1 }, 4, 0.8f, new Vector2(21.3f * T, 12.6f * T), default, false)
        {
            Lines = TownDialogue.Theo,
            AfterTalk = () => Game.I.UI.OpenShop(),
        };
        m.Interactables.Add(theo); m.AddEntity(theo);
        m.AddProp(Art.ProduceCrates, new Vector2(25 * T, 12 * T + 8), new Rect2(-30, -10, 60, 10));

        // fountain in the middle of the square
        m.AddProp(Art.Fountain, new Vector2(23 * T, 17 * T), new Rect2(-22, -28, 44, 26));

        // houses
        m.AddProp(Art.House, new Vector2(6 * T, 10 * T), new Rect2(-36, -52, 72, 50));
        m.AddProp(Art.House, new Vector2(34 * T, 10 * T), new Rect2(-36, -52, 72, 50));
        m.AddProp(Art.Shed, new Vector2(29 * T, 9 * T), new Rect2(-15, -26, 30, 26));
        m.AddProp(Art.FlowerPot, new Vector2(15 * T, 21 * T), new Rect2(-6, -6, 12, 6));
        m.AddProp(Art.FlowerPot, new Vector2(31 * T, 21 * T), new Rect2(-6, -6, 12, 6));
        m.AddProp(Art.Sign, new Vector2(4 * T, 12 * T), new Rect2(-8, -6, 16, 6));
        m.Interactables.Add(Spot(m, new Vector2(4 * T, 12 * T), "Read sign", () =>
            Game.I.UI.Dialogue.Show("Sign", Art.Sign, new[] { "WILLOW TOWN", "General store open every day. Farm to the west." }, null)));

        // Aria the bard (the NPC from the original project) wanders around the square
        var aria = new Npc("Aria", Art.BardFrame, new[] { 0, 1, 3, 2 }, 8, 0.66f, new Vector2(21 * T, 20 * T),
            new Rect2(16 * T, 18 * T, 14 * T, 3 * T), true) { Lines = TownDialogue.Aria };
        m.Interactables.Add(aria); m.AddEntity(aria);

        if (fresh)
        {
            int[,] trees = { { 4, 20 }, { 8, 24 }, { 34, 24 }, { 37, 17 }, { 10, 18 } };
            for (int i = 0; i < trees.GetLength(0); i++) AddNode(m, st, "tree", trees[i, 0], trees[i, 1], true);
        }

        m.Spawns["from_farm"] = new Vector2(24, 13.5f * T + 8);
        m.Warps.Add((new Rect2(-6, 12 * T, 12, 4 * T), "farm", "from_town"));
        ScatterFlowers(m, 50, 5, new Rect2I(13, 8, 20, 15), new Rect2I(0, 11, 16, 6));
        return m;
    }

    static ActionSpot Spot(WorldMap m, Vector2 pos, string prompt, System.Action act)
    {
        var s = new ActionSpot { Position = pos, PromptText = prompt, OnInteract = act };
        m.AddChild(s);
        return s;
    }
}

/// <summary>What the villagers say. Lines change with the season, weather and how your farm is doing.</summary>
public static class TownDialogue
{
    public static string[] Aria()
    {
        var s = Game.I.S;
        var lines = new List<string> { "Greetings, traveler. My name is Aria, a humble bard of these lands." };
        if (s.Raining) lines.Add("Rain on the cobbles... it keeps time better than any drummer. Your crops will be glad of it.");
        else if (s.Season == Season.Spring) lines.Add("Spring is for potatoes and carrots, they say. I say it's for songs about potatoes and carrots.");
        else if (s.Season == Season.Summer) lines.Add("Summer melons! Slow to grow, but worth every verse.");
        else if (s.Season == Season.Fall) lines.Add("Pumpkins in fall - the town square smells of pie for weeks.");
        else lines.Add("Nothing grows in winter. A good season for gathering wood and stone... and writing ballads.");
        if (s.CropsHarvested > 20) lines.Add($"I hear you've harvested {s.CropsHarvested} crops already! I'm writing a song about you.");
        else lines.Add("With my melodies, I weave tales of heroism and love that echo through time.");
        return lines.ToArray();
    }

    public static string[] Theo()
    {
        var s = Game.I.S;
        return s.Season == Season.Winter
            ? new[] { "Hi there! No seeds in winter, I'm afraid. But I'll still buy anything you bring me." }
            : new[] { $"Welcome to the general store! I've got fresh {s.Season.ToString().ToLower()} seeds in stock." };
    }
}
