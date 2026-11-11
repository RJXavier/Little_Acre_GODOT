using System;
using Godot;

namespace LittleAcre;

/// <summary>Anything the player can interact with using [E] / right click.</summary>
public partial class Interactable : Node2D
{
    public virtual string Prompt => "Interact";
    public virtual Vector2 InteractPoint => GlobalPosition;
    public virtual void Interact() { }
}

/// <summary>A simple interactable spot driven by a callback (door, shipping bin, signs, shop counter).</summary>
public partial class ActionSpot : Interactable
{
    public string PromptText = "Interact";
    public Action OnInteract;
    public override string Prompt => PromptText;
    public override void Interact() => OnInteract?.Invoke();
}

/// <summary>
/// Trees, rocks and iron ore. Trees are chopped down to a stump that regrows a stage each day;
/// rocks break and may respawn overnight. (Port of Unity ResourceNode / GatherResourceNode.)
/// </summary>
public partial class ResourceNode : Node2D
{
    public NodeData Data;
    WorldMap _map;
    Sprite2D _sprite;
    StaticBody2D _body;

    public bool Active => !Data.Gone;
    public Vector2I Cell => new(Data.X, Data.Y);

    public static int MaxHp(NodeData d) => d.Kind switch
    {
        "tree" => d.Stage >= Art.TreeMaxStage ? 4 : 2,
        "ore" => 3,
        _ => 2,
    };

    public ResourceNode(NodeData data, WorldMap map)
    {
        Data = data; _map = map;
        Position = WorldMap.CellBottom(Cell);
        _sprite = new Sprite2D { Centered = false };
        AddChild(_sprite);
        _body = new StaticBody2D();
        _body.AddChild(new CollisionShape2D { Shape = new RectangleShape2D { Size = new Vector2(12, 7) }, Position = new Vector2(0, -4) });
        AddChild(_body);
        Refresh();
    }

    public ResourceNode() { }

    public void Refresh()
    {
        Visible = !Data.Gone;
        _body.ProcessMode = Data.Gone ? ProcessModeEnum.Disabled : ProcessModeEnum.Inherit;
        if (Data.Gone) _map.Blocked.Remove(Cell); else _map.Blocked.Add(Cell);
        Texture2D tex; float scale;
        switch (Data.Kind)
        {
            case "tree": tex = Art.Tree(Data.Stage); scale = 1f; break;
            case "ore": tex = Art.OreTex; scale = 0.62f; break;
            default: tex = Art.RockTex; scale = 0.62f; break;
        }
        _sprite.Texture = tex;
        _sprite.Scale = Vector2.One * scale;
        _sprite.Offset = new Vector2(-tex.GetWidth() / 2f, -tex.GetHeight() + (Data.Kind == "tree" ? 2 : 4));
    }

    /// <summary>Returns true if the tool did something (so energy is spent).</summary>
    public bool Hit(ToolType tool)
    {
        if (Data.Gone) return false;
        bool tree = Data.Kind == "tree";
        if (tree && tool != ToolType.Axe) { Game.I.Toast("Use the Axe on trees."); return false; }
        if (!tree && tool != ToolType.Pickaxe) { Game.I.Toast("Use the Pickaxe on rocks."); return false; }
        if (tree && Data.Stage == 0) { Game.I.Toast("This stump will grow back into a tree."); return false; }

        Audio.I.Play(tree ? "sfx_axe" : "sfx_mine");
        Shake();
        Data.Hp -= 1;
        if (Data.Hp > 0) return true;

        var drop = GlobalPosition + new Vector2(0, -6);
        if (tree)
        {
            int wood = Data.Stage >= Art.TreeMaxStage ? (int)GD.RandRange(4, 6) : 1 + Data.Stage / 2;
            Game.I.SpawnPickups(drop, "wood", wood);
            Data.Stage = 0;
            Data.Hp = MaxHp(Data);
        }
        else
        {
            if (Data.Kind == "ore")
            {
                Game.I.SpawnPickups(drop, "iron_ore", (int)GD.RandRange(1, 2));
                Game.I.SpawnPickups(drop, "stone", 1);
            }
            else Game.I.SpawnPickups(drop, "stone", (int)GD.RandRange(2, 3));
            Data.Gone = true;
            Data.Hp = MaxHp(Data);
        }
        Refresh();
        return true;
    }

    void Shake()
    {
        var t = CreateTween();
        _sprite.Position = Vector2.Zero;
        t.TweenProperty(_sprite, "position", new Vector2(2, 0), 0.04);
        t.TweenProperty(_sprite, "position", new Vector2(-2, 0), 0.06);
        t.TweenProperty(_sprite, "position", Vector2.Zero, 0.04);
    }
}

/// <summary>An item the player placed on the ground: Chest, Smelter or Stone Pile.</summary>
public partial class PlacedObject : Interactable
{
    public PlacedData Data;
    public Inventory Storage;            // chests
    Sprite2D _sprite;
    StaticBody2D _body;
    float _anim;
    bool _open;

    public Vector2I Cell => new(Data.X, Data.Y);
    public override Vector2 InteractPoint => GlobalPosition + new Vector2(0, -6);

    public PlacedObject() { }

    public PlacedObject(PlacedData data)
    {
        Data = data;
        Position = WorldMap.CellBottom(Cell);
        _sprite = new Sprite2D { Centered = false };
        AddChild(_sprite);
        _body = new StaticBody2D();
        _body.AddChild(new CollisionShape2D { Shape = new RectangleShape2D { Size = new Vector2(14, 8) }, Position = new Vector2(0, -4) });
        AddChild(_body);
        if (data.Item == "chest")
        {
            Storage = new Inventory(18);
            Storage.FromList(data.Contents);
            Storage.Changed += () => Data.Contents = Storage.ToList();
        }
        Refresh();
    }

    public override string Prompt => Data.Item switch
    {
        "chest" => "Open chest",
        "smelter" => Data.SmeltDone > 0 ? $"Collect {Data.SmeltDone} Iron Ingot" :
                     Data.SmeltQueue > 0 ? $"Smelting... ({Data.SmeltQueue} ore, {Data.SmeltMinutes} min)" : "Add Iron Ore",
        _ => "Stone Pile",
    };

    public void SetOpen(bool open) { _open = open; Refresh(); }

    public void Refresh()
    {
        Texture2D tex; float scale;
        switch (Data.Item)
        {
            case "chest": tex = _open ? Art.ChestOpen : Art.ChestClosed; scale = 0.55f; break;
            case "smelter":
                int frame = Data.SmeltQueue > 0 ? 1 + (int)(_anim * 8) % 4 : 0;
                tex = Art.SmelterFrame(frame); scale = 0.36f; break;
            default: tex = Art.Icon("stone_pile"); scale = 0.6f; break;
        }
        _sprite.Texture = tex;
        _sprite.Scale = Vector2.One * scale;
        _sprite.Offset = new Vector2(-tex.GetWidth() / 2f, -tex.GetHeight() + 2 / scale);
    }

    public override void _Process(double delta)
    {
        if (Data.Item == "smelter" && Data.SmeltQueue > 0)
        {
            _anim += (float)delta;
            Refresh();
        }
    }

    public override void Interact()
    {
        switch (Data.Item)
        {
            case "chest":
                Audio.I.Play("sfx_chest");
                Game.I.UI.OpenChest(this);
                break;
            case "smelter":
                if (Data.SmeltDone > 0)
                {
                    int left = Game.I.Inv.Add("iron_ingot", Data.SmeltDone);
                    int got = Data.SmeltDone - left;
                    Data.SmeltDone = left;
                    if (got > 0) { Audio.I.Play("sfx_pickup"); Game.I.Toast($"+{got} Iron Ingot", Art.Icon("iron_ingot")); }
                    else Game.I.Toast("Your inventory is full.");
                    return;
                }
                int ore = Game.I.Inv.CountOf("iron_ore");
                int room = 10 - Data.SmeltQueue;
                if (ore == 0) { Game.I.Toast(Data.SmeltQueue > 0 ? "It's smelting. Come back later." : "You need Iron Ore. Break ore rocks with the Pickaxe."); return; }
                if (room <= 0) { Game.I.Toast("The smelter is full (10 ore)."); return; }
                int n = Mathf.Min(ore, room);
                Game.I.Inv.Remove("iron_ore", n);
                if (Data.SmeltQueue == 0) Data.SmeltMinutes = 60;
                Data.SmeltQueue += n;
                Audio.I.Play("sfx_chest");
                Game.I.Toast($"Added {n} Iron Ore to the smelter.", Art.Icon("iron_ore"));
                Refresh();
                break;
            default:
                Game.I.Toast("A neat pile of stones.");
                break;
        }
    }

    /// <summary>Advance smelting by in-game minutes (called every 10 minutes and overnight).</summary>
    public void AdvanceMinutes(int minutes)
    {
        if (Data.Item != "smelter") return;
        while (minutes > 0 && Data.SmeltQueue > 0)
        {
            if (Data.SmeltMinutes <= 0) Data.SmeltMinutes = 60;
            int step = Mathf.Min(minutes, Data.SmeltMinutes);
            Data.SmeltMinutes -= step; minutes -= step;
            if (Data.SmeltMinutes <= 0)
            {
                Data.SmeltQueue--; Data.SmeltDone++;
                Data.SmeltMinutes = Data.SmeltQueue > 0 ? 60 : 0;
            }
        }
        Refresh();
    }
}

/// <summary>A dropped item that pops out, then flies to the player when close (port of Unity PickUpItem).</summary>
public partial class Pickup : Node2D
{
    public string ItemId;
    public int Count;
    float _delay;
    Sprite2D _sprite;

    public Pickup() { }

    public Pickup(string id, int count, Vector2 from, float delay = 0.35f)
    {
        ItemId = id; Count = count; _delay = delay;
        Position = from;
        _sprite = new Sprite2D { Texture = Art.Icon(id), Scale = Vector2.One * 0.42f, Position = new Vector2(0, -6) };
        AddChild(_sprite);
    }

    public override void _Ready()
    {
        var land = Position + new Vector2((float)GD.RandRange(-12, 12), (float)GD.RandRange(-2, 10));
        var t = CreateTween().SetParallel();
        t.TweenProperty(this, "position", land, 0.35);
        var t2 = CreateTween();
        t2.TweenProperty(_sprite, "position", new Vector2(0, -16), 0.17).SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Quad);
        t2.TweenProperty(_sprite, "position", new Vector2(0, -6), 0.18).SetEase(Tween.EaseType.In).SetTrans(Tween.TransitionType.Quad);
    }

    public override void _Process(double delta)
    {
        _delay -= (float)delta;
        var player = Game.I?.Player;
        if (player == null || _delay > 0) return;
        float d = GlobalPosition.DistanceTo(player.GlobalPosition);
        if (d > 36) return;
        if (!Game.I.Inv.CanAdd(ItemId, 1)) return;
        GlobalPosition = GlobalPosition.MoveToward(player.GlobalPosition, (float)delta * 160f);
        if (d < 6) Collect();
    }

    public void Collect()
    {
        int left = Game.I.Inv.Add(ItemId, Count);
        int got = Count - left;
        if (got > 0)
        {
            Audio.I.Play("sfx_pickup", 0.15f);
            Game.I.Toast($"+{got} {Db.Item(ItemId).Name}", Art.Icon(ItemId));
        }
        Count = left;
        if (Count <= 0) QueueFree();
    }
}
