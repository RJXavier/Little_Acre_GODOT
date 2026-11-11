using Godot;

namespace LittleAcre;

/// <summary>
/// The farmer. Port of Unity CharacterController2D + ToolsCharacterController + CharacterInteractController:
/// WASD movement, mouse/keyboard tile targeting, tool use with energy cost, and interaction.
/// </summary>
public partial class Player : CharacterBody2D
{
    public const float Reach = 26f;
    const float Speed = 82f, TiredSpeed = 50f;
    // spriteshadowless.png rows
    static readonly string[] Dirs = { "down", "left", "right", "up" };

    AnimatedSprite2D _sprite;
    Sprite2D _marker;
    Camera2D _camera;
    public Vector2 Facing = Vector2.Down;
    float _actTimer;
    public bool Busy => _actTimer > 0;
    public Vector2I TargetCell { get; private set; }
    bool _usingMouse = true;
    Vector2 _lastMouse;

    public override void _Ready()
    {
        var sf = new SpriteFrames();
        for (int r = 0; r < 4; r++)
        {
            string walk = "walk_" + Dirs[r], idle = "idle_" + Dirs[r], act = "act_" + Dirs[r];
            sf.AddAnimation(walk); sf.SetAnimationSpeed(walk, 8);
            sf.AddAnimation(idle);
            sf.AddAnimation(act); sf.SetAnimationSpeed(act, 14); sf.SetAnimationLoop(act, false);
            sf.AddFrame(idle, Art.PlayerFrame(r, 0));
            foreach (int c in new[] { 1, 0, 2, 0 }) sf.AddFrame(walk, Art.PlayerFrame(r, c));
            for (int c = 3; c < 6; c++) sf.AddFrame(act, Art.PlayerFrame(r, c));
        }
        _sprite = new AnimatedSprite2D { SpriteFrames = sf, Scale = new Vector2(0.6f, 0.6f), Position = new Vector2(0, -12.5f) };
        AddChild(_sprite);
        _sprite.Play("idle_down");

        AddChild(new CollisionShape2D { Shape = new RectangleShape2D { Size = new Vector2(9, 5) }, Position = new Vector2(0, -2.5f) });
        MotionMode = MotionModeEnum.Floating;

        _marker = new Sprite2D { Texture = Art.Sheet("target"), Centered = false, ZIndex = 5, Modulate = new Color(1, 1, 1, 0.85f) };
        _camera = new Camera2D { Zoom = new Vector2(3, 3), PositionSmoothingEnabled = true, PositionSmoothingSpeed = 9f, Position = new Vector2(0, -8) };
        AddChild(_camera);
    }

    public void AttachToMap(WorldMap map)
    {
        _marker.GetParent()?.RemoveChild(_marker);
        map.AddChild(_marker);
        _camera.LimitLeft = 0; _camera.LimitTop = 0;
        _camera.LimitRight = map.W * WorldMap.Tile; _camera.LimitBottom = map.H * WorldMap.Tile;
        _camera.ResetSmoothing();
    }

    public void SnapCamera() { _camera.ForceUpdateScroll(); _camera.ResetSmoothing(); }

    string DirName()
    {
        if (Mathf.Abs(Facing.X) > Mathf.Abs(Facing.Y)) return Facing.X < 0 ? "left" : "right";
        return Facing.Y < 0 ? "up" : "down";
    }

    public override void _PhysicsProcess(double delta)
    {
        var game = Game.I;
        if (game.UI.IsModal || game.Transitioning)
        {
            Velocity = Vector2.Zero;
            if (!Busy) _sprite.Play("idle_" + DirName());
            _marker.Visible = false;
            return;
        }

        if (_actTimer > 0) { _actTimer -= (float)delta; Velocity = Vector2.Zero; UpdateTarget(); return; }

        var input = Input.GetVector("move_left", "move_right", "move_up", "move_down");
        float speed = game.S.Energy <= 0 ? TiredSpeed : Speed;
        Velocity = input * speed;
        MoveAndSlide();
        if (input != Vector2.Zero)
        {
            Facing = input;
            _sprite.Play("walk_" + DirName());
            _usingMouse = false;
        }
        else _sprite.Play("idle_" + DirName());

        UpdateTarget();
        game.CheckWarps(GlobalPosition);
    }

    void UpdateTarget()
    {
        var mouse = GetGlobalMousePosition();
        // switch to mouse targeting only when the mouse itself moves (not when the camera scrolls)
        var screenMouse = GetViewport().GetMousePosition();
        if (screenMouse.DistanceTo(_lastMouse) > 2) { _usingMouse = true; _lastMouse = screenMouse; }
        var feet = GlobalPosition + new Vector2(0, -4);
        // mouse tile if it's within reach, otherwise the tile in front of the player
        if (_usingMouse && mouse.DistanceTo(feet) <= Reach + 8)
            TargetCell = WorldMap.CellOf(mouse);
        else
            TargetCell = WorldMap.CellOf(feet + FacingCardinal() * 12f);

        var item = Game.I.SelectedItem;
        bool show = item != null && item.Kind is ItemKind.Tool or ItemKind.Seed or ItemKind.Placeable;
        _marker.Visible = show;
        _marker.Position = new Vector2(TargetCell.X * WorldMap.Tile, TargetCell.Y * WorldMap.Tile);
    }

    Vector2 FacingCardinal()
    {
        if (Mathf.Abs(Facing.X) > Mathf.Abs(Facing.Y)) return new Vector2(Mathf.Sign(Facing.X), 0);
        return new Vector2(0, Facing.Y < 0 ? -1 : 1);
    }

    void FaceTowards(Vector2 worldPoint)
    {
        var d = worldPoint - (GlobalPosition + new Vector2(0, -4));
        if (d.LengthSquared() > 4) Facing = d;
    }

    public override void _UnhandledInput(InputEvent e)
    {
        var game = Game.I;
        if (game.UI.IsModal || game.Transitioning || Busy) return;
        if (e.IsActionPressed("use_tool")) { UseSelected(); GetViewport().SetInputAsHandled(); }
        else if (e.IsActionPressed("interact")) { Interact(); GetViewport().SetInputAsHandled(); }
        else if (e.IsActionPressed("eat")) { Eat(); GetViewport().SetInputAsHandled(); }
    }

    void PlayAct(float time = 0.32f)
    {
        _actTimer = time;
        _sprite.Play("act_" + DirName());
    }

    /// <summary>Left click / Space: use the selected toolbar item on the target tile.</summary>
    public void UseSelected()
    {
        var game = Game.I;
        var map = game.Map;
        var item = game.SelectedItem;
        var cell = TargetCell;
        FaceTowards(WorldMap.CellCenter(cell));

        if (item == null || item.Kind is ItemKind.Produce or ItemKind.Resource)
        {
            // empty hand: harvest / interact with what's there
            if (map.Farm != null && map.Farm.SoilAt(cell)?.Crop != null) { if (map.Farm.Harvest(cell)) PlayAct(0.2f); }
            else Interact();
            return;
        }

        switch (item.Kind)
        {
            case ItemKind.Tool: UseTool(item.Tool, cell); break;
            case ItemKind.Seed:
                if (map.Farm != null && map.Farm.IsReady(cell)) { map.Farm.Harvest(cell); PlayAct(0.2f); break; }
                if (map.Farm == null) { game.Toast("Seeds can only be planted on your farm."); break; }
                if (map.Farm.Plant(cell, item.Id)) { game.Inv.RemoveFromSlot(game.S.SelectedSlot); PlayAct(0.2f); }
                break;
            case ItemKind.Placeable:
                if (map.Id != "farm") { game.Toast("You can only place objects on your farm."); break; }
                if (!map.IsFree(cell) || map.Farm.SoilAt(cell) != null || cell == WorldMap.CellOf(GlobalPosition)) { game.Toast("You can't place that here."); Audio.I.Play("sfx_error"); break; }
                var data = new PlacedData { Item = item.Id, X = cell.X, Y = cell.Y };
                game.S.MapStateFor(map.Id).Placed.Add(data);
                MapBuilder.AddPlaced(map, data);
                game.Inv.RemoveFromSlot(game.S.SelectedSlot);
                Audio.I.Play("sfx_chest");
                break;
        }
    }

    void UseTool(ToolType tool, Vector2I cell)
    {
        var game = Game.I;
        var map = game.Map;
        if (game.S.Energy <= 0) { game.Toast("You're exhausted! Eat something [F] or go to bed."); Audio.I.Play("sfx_error"); return; }
        PlayAct();
        bool did = false;
        var node = map.NodeAt(cell);
        var placed = map.PlacedAt(cell);

        switch (tool)
        {
            case ToolType.Hoe:
                if (map.Farm != null && map.Farm.SoilAt(cell)?.Dead == true) { map.Farm.ClearCrop(cell); did = true; }
                else if (map.Farm != null) did = map.Farm.Till(cell);
                else game.Toast("You can only till soil on your farm.");
                break;
            case ToolType.WateringCan:
                if (map.Water.Contains(cell))
                {
                    game.S.Water = game.S.MaxWater;
                    Audio.I.Play("sfx_water");
                    game.Toast("Watering can refilled!", Art.Icon("watering_can"));
                    did = true; break;
                }
                if (map.Farm?.SoilAt(cell) == null) break;
                if (game.S.Water <= 0) { game.Toast("The watering can is empty. Refill it at the pond."); Audio.I.Play("sfx_error"); break; }
                if (map.Farm.Water(cell)) { game.S.Water--; Audio.I.Play("sfx_water"); did = true; }
                break;
            case ToolType.Axe:
            case ToolType.Pickaxe:
                if (node != null) did = node.Hit(tool);
                else if (placed != null) did = game.PickUpPlaced(placed);
                else if (tool == ToolType.Pickaxe && map.Farm != null) did = map.Farm.Untill(cell);
                break;
        }
        if (did) game.UseEnergy(2);
    }

    /// <summary>Right click / E: harvest a ready crop, otherwise interact with the nearest thing.</summary>
    public void Interact()
    {
        var game = Game.I;
        var map = game.Map;
        if (map.Farm != null && (map.Farm.IsReady(TargetCell) || map.Farm.SoilAt(TargetCell)?.Dead == true))
        {
            FaceTowards(WorldMap.CellCenter(TargetCell));
            map.Farm.Harvest(TargetCell);
            PlayAct(0.2f);
            return;
        }
        var target = FocusedInteractable();
        if (target != null)
        {
            FaceTowards(target.InteractPoint);
            target.Interact();
        }
    }

    public Interactable FocusedInteractable()
    {
        var map = Game.I.Map;
        var feet = GlobalPosition + new Vector2(0, -4);
        var near = map.NearestInteractable(WorldMap.CellCenter(TargetCell), 14f);
        if (near != null && near.InteractPoint.DistanceTo(feet) < Reach + 10) return near;
        near = map.NearestInteractable(feet + FacingCardinal() * 10f, 18f);
        return near;
    }

    void Eat()
    {
        var game = Game.I;
        var item = game.SelectedItem;
        if (item == null || item.Energy <= 0) { game.Toast("Select a crop in the toolbar to eat it."); return; }
        if (game.S.Energy >= game.S.MaxEnergy) { game.Toast("You're not hungry."); return; }
        game.Inv.RemoveFromSlot(game.S.SelectedSlot);
        game.S.Energy = Mathf.Min(game.S.MaxEnergy, game.S.Energy + item.Energy);
        Audio.I.Play("sfx_pickup");
        game.Toast($"Ate {item.Name}: +{item.Energy} energy", item.Icon);
    }
}
