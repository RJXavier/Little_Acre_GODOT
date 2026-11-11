using System;
using System.Collections.Generic;
using Godot;

namespace LittleAcre;

/// <summary>Item tooltip that follows the mouse.</summary>
public partial class Tooltip : PanelContainer
{
    Label _name, _desc, _price;
    public Tooltip()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 2);
        _name = UiKit.Label("", 20); _desc = UiKit.Label("", 16, UiKit.InkSoft); _price = UiKit.Label("", 16, UiKit.Gold);
        _desc.AutowrapMode = TextServer.AutowrapMode.WordSmart; _desc.CustomMinimumSize = new Vector2(260, 0);
        v.AddChild(_name); v.AddChild(_desc); v.AddChild(_price);
        AddChild(v);
        Visible = false;
        ZIndex = 100;
    }

    public void ShowFor(ItemStack s)
    {
        if (s?.Def == null) { HideTip(); return; }
        var d = s.Def;
        _name.Text = d.Name;
        _desc.Text = d.Description;
        _price.Text = d.SellPrice > 0 ? $"Sells for {d.SellPrice}g" + (s.Count > 1 ? $" ({d.SellPrice * s.Count}g for {s.Count})" : "") : "";
        _price.Visible = d.SellPrice > 0;
        Visible = true;
        Size = Vector2.Zero;
    }

    public void HideTip() => Visible = false;

    public override void _Process(double delta)
    {
        if (!Visible) return;
        var m = GetViewport().GetMousePosition();
        var vp = GetViewportRect().Size;
        var p = m + new Vector2(18, 18);
        if (p.X + Size.X > vp.X) p.X = m.X - Size.X - 8;
        if (p.Y + Size.Y > vp.Y) p.Y = m.Y - Size.Y - 8;
        Position = p;
    }
}

/// <summary>Typewriter dialogue box with portrait and name (port of the Unity DialogueSystem).</summary>
public partial class DialogueBox : PanelContainer
{
    TextureRect _portrait;
    Label _name, _text, _more;
    string[] _lines;
    int _index;
    float _visible;
    Action _onDone;
    const float CharsPerSecond = 45f;

    public DialogueBox()
    {
        var h = new HBoxContainer();
        h.AddThemeConstantOverride("separation", 16);
        var pf = UiKit.Panel(_portrait = UiKit.Icon(null, 112), UiKit.Box(UiKit.PaperDark, UiKit.Wood, 3, 6));
        pf.SizeFlagsVertical = SizeFlags.ShrinkBegin;
        h.AddChild(pf);
        var v = new VBoxContainer();
        v.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _name = UiKit.Label("", 26, UiKit.Wood, true);
        _text = UiKit.Label("", 22);
        _text.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _text.CustomMinimumSize = new Vector2(700, 90);
        _more = UiKit.Label("Click / E to continue", 15, UiKit.InkSoft);
        _more.HorizontalAlignment = HorizontalAlignment.Right;
        v.AddChild(_name); v.AddChild(_text); v.AddChild(_more);
        h.AddChild(v);
        AddChild(h);
        UiKit.Anchor(this, LayoutPreset.CenterBottom, -450, -230, 900, 190);
        GrowVertical = GrowDirection.Begin;
        Visible = false;
    }

    public void Show(string name, Texture2D portrait, string[] lines, Action onDone)
    {
        _name.Text = name; _portrait.Texture = portrait; _lines = lines; _onDone = onDone; _index = 0;
        Visible = true;
        StartLine();
    }

    void StartLine()
    {
        _text.Text = _lines[_index];
        _visible = 0;
        _text.VisibleCharacters = 0;
        _more.Text = _index < _lines.Length - 1 ? "Click / E to continue" : "Click / E to close";
    }

    public override void _Process(double delta)
    {
        if (!Visible || _text.VisibleCharacters < 0) return;
        _visible += (float)delta * CharsPerSecond;
        _text.VisibleCharacters = (int)_visible;
        if (_visible >= _text.Text.Length) _text.VisibleCharacters = -1;
    }

    /// <summary>First press finishes the typewriter effect, the next goes to the next line (same as the original).</summary>
    public void Advance()
    {
        if (_text.VisibleCharacters >= 0) { _text.VisibleCharacters = -1; return; }
        _index++;
        if (_index < _lines.Length) { StartLine(); return; }
        Visible = false;
        var cb = _onDone; _onDone = null;
        cb?.Invoke();
    }

    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseButton mb && mb.Pressed) { Advance(); AcceptEvent(); }
    }
}

/// <summary>Yes / No question.</summary>
public partial class ConfirmBox : ModalPanel
{
    public ConfirmBox(string title, string question, string yes, Action onYes) : base(title)
    {
        var q = UiKit.Label(question, 22);
        q.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        q.CustomMinimumSize = new Vector2(460, 0);
        Body.AddChild(q);
        var row = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        row.AddChild(UiKit.Button(yes, () => { Game.I.UI.CloseModal(); onYes(); }));
        row.AddChild(UiKit.Button("Not yet", () => Game.I.UI.CloseModal()));
        Body.AddChild(row);
    }
}

/// <summary>End-of-day report: what was shipped and how much it earned.</summary>
public partial class DaySummary : ModalPanel
{
    public DaySummary(string heading, List<string> lines, Action onContinue) : base(heading)
    {
        foreach (var l in lines) Body.AddChild(UiKit.Label(l, 20));
        var b = UiKit.Button("Continue", () => { Game.I.UI.CloseModal(); onContinue(); });
        b.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
        Body.AddChild(b);
        CustomMinimumSize = new Vector2(520, 0);
    }
}

public partial class ControlsPanel : ModalPanel
{
    public static readonly (string Key, string Action)[] Rows =
    {
        ("WASD / Arrow keys", "Move"),
        ("Left click / Space", "Use the selected tool or seed on the highlighted tile"),
        ("Right click / E", "Interact: talk, open, harvest, sleep, shop"),
        ("1-9, 0, -, = / Mouse wheel", "Select toolbar slot"),
        ("F", "Eat the selected crop (restores energy)"),
        ("Tab / I", "Inventory & crafting"),
        ("Esc", "Pause menu (save, controls, quit)"),
        ("M", "Mute / unmute sound"),
    };

    public ControlsPanel(Action back) : base("Controls")
    {
        var grid = new GridContainer { Columns = 2 };
        grid.AddThemeConstantOverride("h_separation", 24);
        foreach (var (k, a) in Rows)
        {
            grid.AddChild(UiKit.Label(k, 20, UiKit.Wood));
            grid.AddChild(UiKit.Label(a, 20));
        }
        Body.AddChild(grid);
        var b = UiKit.Button("Back", back);
        b.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
        Body.AddChild(b);
    }
}

public partial class PauseMenu : ModalPanel
{
    public PauseMenu() : base("Paused")
    {
        CustomMinimumSize = new Vector2(360, 0);
        foreach (var (text, act) in new (string, Action)[]
        {
            ("Resume", () => Game.I.UI.CloseModal()),
            ("Save game", () => { Game.I.SaveGame(); Game.I.Toast("Game saved."); Game.I.UI.CloseModal(); }),
            ("Controls", () => Game.I.UI.ShowModal(new ControlsPanel(() => Game.I.UI.ShowModal(new PauseMenu())))),
            ("Save & quit to title", () => { Game.I.SaveGame(); Game.I.UI.CloseModal(); Game.I.ShowTitle(); }),
            ("Quit game", () => { Game.I.SaveGame(); Game.I.GetTree().Quit(); }),
        })
        {
            var b = UiKit.Button(text, act, 22);
            b.CustomMinimumSize = new Vector2(300, 46);
            Body.AddChild(b);
        }
    }
}

/// <summary>Title screen shown over a slowly panning view of the farm.</summary>
public partial class TitleScreen : Control
{
    public TitleScreen()
    {
        SetAnchorsPreset(LayoutPreset.FullRect);
        var shade = new ColorRect { Color = new Color(0.08f, 0.05f, 0.03f, 0.35f), MouseFilter = MouseFilterEnum.Stop };
        shade.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(shade);
        var v = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        v.AddThemeConstantOverride("separation", 12);
        var title = UiKit.Label("Little Acre", 84, new Color("fff1c9"), true);
        title.AddThemeColorOverride("font_outline_color", UiKit.Ink);
        title.AddThemeConstantOverride("outline_size", 18);
        title.HorizontalAlignment = HorizontalAlignment.Center;
        var sub = UiKit.Label("a farming game demo  -  Godot 4 + C#", 24, Colors.White);
        sub.AddThemeColorOverride("font_outline_color", UiKit.Ink);
        sub.AddThemeConstantOverride("outline_size", 8);
        sub.HorizontalAlignment = HorizontalAlignment.Center;
        v.AddChild(title); v.AddChild(sub);
        v.AddChild(new Control { CustomMinimumSize = new Vector2(0, 24) });
        bool hasSave = SaveSystem.HasSave();
        var cont = UiKit.Button("Continue", () => Game.I.ContinueGame(), 26);
        cont.Disabled = !hasSave;
        var buttons = new (Button, bool)[]
        {
            (cont, true),
            (UiKit.Button("New game", () =>
            {
                if (hasSave) Game.I.UI.ShowModal(new ConfirmBox("New game", "Start a new farm? Your current save will be overwritten.", "Start new farm", Game.I.NewGame));
                else Game.I.NewGame();
            }, 26), true),
            (UiKit.Button("Controls", () => Game.I.UI.ShowModal(new ControlsPanel(() => Game.I.UI.CloseModal())), 26), true),
            (UiKit.Button("Quit", () => Game.I.GetTree().Quit(), 26), true),
        };
        foreach (var (b, _) in buttons)
        {
            b.CustomMinimumSize = new Vector2(320, 54);
            b.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
            v.AddChild(b);
        }
        v.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(v);
        var credit = UiKit.Label("Art from the original Unity project  |  Music & extra SFX made for this demo  |  Fonts: Pixelify Sans, Silkscreen (OFL)", 15, new Color(1, 1, 1, 0.85f));
        credit.AddThemeColorOverride("font_outline_color", UiKit.Ink);
        credit.AddThemeConstantOverride("outline_size", 6);
        credit.HorizontalAlignment = HorizontalAlignment.Center;
        UiKit.Anchor(credit, LayoutPreset.CenterBottom, -600, -40, 1200, 30);
        AddChild(credit);
    }
}
