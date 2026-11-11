using System.Collections.Generic;
using Godot;

namespace LittleAcre;

/// <summary>
/// One playable area (Farm or Town). Built in code by <see cref="MapBuilder"/>.
/// Holds the tile layers, the y-sorted entity layer and fast cell lookups used by tools.
/// </summary>
public partial class WorldMap : Node2D
{
    public const int Tile = 16;

    public string Id;
    public string DisplayName;
    public int W, H;
    public TileMapLayer Ground, Decor, SoilLayer;
    public Node2D Entities;
    public FarmLand Farm;                 // only on the farm

    public readonly HashSet<Vector2I> Blocked = new();      // props, nodes, placed objects
    public readonly HashSet<Vector2I> Tillable = new();
    public readonly HashSet<Vector2I> Water = new();
    public readonly Dictionary<Vector2I, ResourceNode> Nodes = new();
    public readonly Dictionary<Vector2I, PlacedObject> Placed = new();
    public readonly List<Interactable> Interactables = new();
    public readonly List<(Rect2 Area, string Target, string Spawn)> Warps = new();
    public readonly Dictionary<string, Vector2> Spawns = new();

    public static Vector2I CellOf(Vector2 p) => new(Mathf.FloorToInt(p.X / Tile), Mathf.FloorToInt(p.Y / Tile));
    public static Vector2 CellCenter(Vector2I c) => new(c.X * Tile + Tile / 2f, c.Y * Tile + Tile / 2f);
    public static Vector2 CellBottom(Vector2I c) => new(c.X * Tile + Tile / 2f, (c.Y + 1) * Tile);

    public bool InBounds(Vector2I c) => c.X >= 0 && c.Y >= 0 && c.X < W && c.Y < H;
    public Rect2 PixelBounds => new(0, 0, W * Tile, H * Tile);

    /// <summary>Is the cell free for placing an object / planting (nothing solid on it)?</summary>
    public bool IsFree(Vector2I c) => InBounds(c) && !Blocked.Contains(c) && !Water.Contains(c);

    public ResourceNode NodeAt(Vector2I c) => Nodes.TryGetValue(c, out var n) && n.Active ? n : null;
    public PlacedObject PlacedAt(Vector2I c) => Placed.TryGetValue(c, out var p) ? p : null;

    public Interactable NearestInteractable(Vector2 point, float maxDist)
    {
        Interactable best = null; float bestD = maxDist;
        foreach (var i in Interactables)
        {
            if (!IsInstanceValid(i) || !i.Visible) continue;
            float d = i.InteractPoint.DistanceTo(point);
            if (d < bestD) { bestD = d; best = i; }
        }
        return best;
    }

    public void AddEntity(Node2D n) => Entities.AddChild(n);

    /// <summary>Static collision box (pixels, top-left based).</summary>
    public StaticBody2D AddSolid(Rect2 r)
    {
        var body = new StaticBody2D { Position = r.Position + r.Size / 2 };
        body.AddChild(new CollisionShape2D { Shape = new RectangleShape2D { Size = r.Size } });
        AddChild(body);
        return body;
    }

    public void BlockRect(Rect2 r)
    {
        var a = CellOf(r.Position);
        var b = CellOf(r.End - Vector2.One);
        for (int x = a.X; x <= b.X; x++)
            for (int y = a.Y; y <= b.Y; y++) Blocked.Add(new Vector2I(x, y));
    }

    /// <summary>Places a decorative sprite whose origin is its bottom-centre (so y-sorting works).</summary>
    public Sprite2D AddProp(Texture2D tex, Vector2 bottomCenter, Rect2? solid = null, float scale = 1f)
    {
        var s = new Sprite2D
        {
            Texture = tex, Centered = false, Position = bottomCenter, Scale = Vector2.One * scale,
            Offset = new Vector2(-tex.GetWidth() / 2f, -tex.GetHeight()),
        };
        AddEntity(s);
        if (solid is Rect2 r)
        {
            var abs = new Rect2(bottomCenter + r.Position, r.Size);
            AddSolid(abs);
            BlockRect(abs);
        }
        return s;
    }
}
