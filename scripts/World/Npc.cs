using System;
using Godot;

namespace LittleAcre;

/// <summary>
/// A villager who wanders inside an area and talks (port of the Unity TalkInteract + DialogueSystem data).
/// </summary>
public partial class Npc : Interactable
{
    public string NpcName;
    public Func<string[]> Lines;
    public Action AfterTalk;
    public Texture2D Portrait;
    Rect2 _wander;
    AnimatedSprite2D _sprite;
    Vector2 _target;
    float _wait;
    bool _talking;
    readonly bool _canWalk;
    readonly float _speed = 22f;

    public override string Prompt => $"Talk to {NpcName}";
    public override Vector2 InteractPoint => GlobalPosition + new Vector2(0, -8);

    public Npc() { }

    /// <param name="frame">(row, col) -> texture for this character's sheet</param>
    /// <param name="rows">rows for down, up, left, right</param>
    public Npc(string name, Func<int, int, AtlasTexture> frame, int[] rows, int frames, float scale, Vector2 pos, Rect2 wander, bool canWalk)
    {
        NpcName = name;
        Position = pos; _wander = wander; _canWalk = canWalk; _target = pos;
        var sf = new SpriteFrames();
        string[] dirs = { "down", "up", "left", "right" };
        for (int d = 0; d < 4; d++)
        {
            string idle = "idle_" + dirs[d], walk = "walk_" + dirs[d];
            sf.AddAnimation(idle); sf.AddFrame(idle, frame(rows[d], 0));
            sf.AddAnimation(walk); sf.SetAnimationSpeed(walk, 7);
            for (int f = 0; f < frames; f++) sf.AddFrame(walk, frame(rows[d], f));
        }
        var tex0 = frame(rows[0], 0);
        _sprite = new AnimatedSprite2D { SpriteFrames = sf, Scale = Vector2.One * scale, Centered = true };
        _sprite.Position = new Vector2(0, -tex0.GetHeight() * scale / 2f + 1);
        _sprite.Play("idle_down");
        AddChild(_sprite);
        var body = new StaticBody2D();
        body.AddChild(new CollisionShape2D { Shape = new RectangleShape2D { Size = new Vector2(10, 6) }, Position = new Vector2(0, -3) });
        AddChild(body);
        Portrait = tex0;
        _wait = (float)GD.RandRange(0.5, 2.5);
    }

    public override void _Process(double delta)
    {
        if (!_canWalk || _talking || Game.I.UI.IsModal) { if (_sprite.Animation.ToString().StartsWith("walk")) _sprite.Play("idle_" + _sprite.Animation.ToString()[5..]); return; }
        if (_wait > 0) { _wait -= (float)delta; return; }
        var to = _target - Position;
        if (to.Length() < 1.5f)
        {
            _target = new Vector2((float)GD.RandRange(_wander.Position.X, _wander.End.X), (float)GD.RandRange(_wander.Position.Y, _wander.End.Y));
            _wait = (float)GD.RandRange(1.5, 4.0);
            _sprite.Play("idle_" + DirName(to));
            return;
        }
        var step = to.Normalized() * _speed * (float)delta;
        // don't walk into the player
        var p = Game.I.Player;
        if (p != null && (Position + step).DistanceTo(p.GlobalPosition) < 12) { _target = Position; return; }
        Position += step;
        _sprite.Play("walk_" + DirName(to));
    }

    static string DirName(Vector2 v) =>
        Mathf.Abs(v.X) > Mathf.Abs(v.Y) ? (v.X < 0 ? "left" : "right") : (v.Y < 0 ? "up" : "down");

    public override void Interact()
    {
        _talking = true;
        var p = Game.I.Player;
        if (p != null) _sprite.Play("idle_" + DirName(p.GlobalPosition - GlobalPosition));
        Game.I.UI.Dialogue.Show(NpcName, Portrait, Lines(), () => { _talking = false; AfterTalk?.Invoke(); });
    }
}
