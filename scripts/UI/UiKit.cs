using System;
using Godot;

namespace LittleAcre;

/// <summary>Theme + small widget helpers. All UI is built in code with this parchment-and-wood style.</summary>
public static class UiKit
{
    public static readonly Color Ink = new("3b2414");
    public static readonly Color InkSoft = new("6b4a2e");
    public static readonly Color Paper = new("f3e2bf");
    public static readonly Color PaperDark = new("e2c48f");
    public static readonly Color Wood = new("5a3b22");
    public static readonly Color Good = new("2f7d32");
    public static readonly Color Bad = new("b3261e");
    public static readonly Color Gold = new("b8860b");

    static Theme _theme;
    public static FontFile Font;
    public static FontFile TitleFont;

    public static Theme Theme
    {
        get
        {
            if (_theme != null) return _theme;
            Font = GD.Load<FontFile>("res://assets/fonts/PixelifySans.ttf");
            TitleFont = GD.Load<FontFile>("res://assets/fonts/Silkscreen.ttf");
            TitleFont.Antialiasing = TextServer.FontAntialiasing.None;
            Font.Antialiasing = TextServer.FontAntialiasing.Gray;
            Font.Hinting = TextServer.Hinting.Light;
            var t = new Theme { DefaultFont = Font, DefaultFontSize = 20 };
            t.SetColor("font_color", "Label", Ink);
            t.SetStylebox("panel", "PanelContainer", Box(Paper, Wood, 4, 12));
            t.SetStylebox("panel", "Panel", Box(Paper, Wood, 4, 0));
            t.SetStylebox("normal", "Button", Box(new Color("e8bf7a"), Wood, 3, 6));
            t.SetStylebox("hover", "Button", Box(new Color("f7d494"), Wood, 3, 6));
            t.SetStylebox("pressed", "Button", Box(new Color("c9964f"), Wood, 3, 6));
            t.SetStylebox("disabled", "Button", Box(new Color("d8c9a8"), new Color("a08a6a"), 3, 6));
            t.SetStylebox("focus", "Button", new StyleBoxEmpty());
            foreach (var c in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_focus_color" }) t.SetColor(c, "Button", Ink);
            t.SetColor("font_disabled_color", "Button", new Color("8c7a5e"));
            t.SetStylebox("panel", "TooltipPanel", Box(Paper, Wood, 3, 6));
            t.SetConstant("separation", "VBoxContainer", 6);
            t.SetConstant("separation", "HBoxContainer", 6);
            t.SetStylebox("scroll", "VScrollBar", Box(PaperDark, PaperDark, 0, 0));
            t.SetStylebox("grabber", "VScrollBar", Box(InkSoft, InkSoft, 0, 0));
            _theme = t;
            return t;
        }
    }

    public static StyleBoxFlat Box(Color bg, Color border, int borderW, int pad, int radius = 4)
    {
        var s = new StyleBoxFlat { BgColor = bg, BorderColor = border };
        s.SetBorderWidthAll(borderW);
        s.SetCornerRadiusAll(radius);
        s.SetContentMarginAll(pad);
        return s;
    }

    public static Label Label(string text, int size = 20, Color? color = null, bool title = false)
    {
        var l = new Label { Text = text, MouseFilter = Control.MouseFilterEnum.Ignore };
        l.AddThemeFontSizeOverride("font_size", size);
        if (color is Color c) l.AddThemeColorOverride("font_color", c);
        if (title) l.AddThemeFontOverride("font", TitleFont);
        return l;
    }

    public static Button Button(string text, Action onClick, int size = 20)
    {
        var b = new Button { Text = text, FocusMode = Control.FocusModeEnum.None };
        b.AddThemeFontSizeOverride("font_size", size);
        b.Pressed += () => { Audio.I?.Play("sfx_ui", 0); onClick?.Invoke(); };
        return b;
    }

    public static TextureRect Icon(Texture2D tex, int size)
    {
        return new TextureRect
        {
            Texture = tex, CustomMinimumSize = new Vector2(size, size), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = Control.MouseFilterEnum.Ignore,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
        };
    }

    public static PanelContainer Panel(Control content, StyleBox style = null)
    {
        var p = new PanelContainer();
        if (style != null) p.AddThemeStyleboxOverride("panel", style);
        p.AddChild(content);
        return p;
    }

    /// <summary>Anchor a control to a preset and place it with offsets relative to that anchor.</summary>
    public static void Anchor(Control c, Control.LayoutPreset preset, float x, float y, float w, float h)
    {
        c.SetAnchorsPreset(preset);
        c.OffsetLeft = x; c.OffsetTop = y; c.OffsetRight = x + w; c.OffsetBottom = y + h;
    }

    public static void Center(Control c)
    {
        c.SetAnchorsPreset(Control.LayoutPreset.Center);
        c.GrowHorizontal = Control.GrowDirection.Both;
        c.GrowVertical = Control.GrowDirection.Both;
    }
}

/// <summary>One inventory slot button: icon, stack count, selection outline and an optional meter.</summary>
public partial class SlotView : Panel
{
    public int Index;
    public event Action<SlotView, MouseButton, bool> Clicked;
    public event Action<SlotView> Hovered;
    TextureRect _icon;
    Label _count, _key;
    ColorRect _meter, _meterBg;
    static readonly StyleBoxFlat Normal = UiKit.Box(new Color("ecd3a0"), new Color("9a6b3c"), 2, 0, 3);
    static readonly StyleBoxFlat Selected = UiKit.Box(new Color("fbe6b8"), new Color("c0392b"), 3, 0, 3);

    public SlotView() { }
    public SlotView(int index, int size = 48, string keyHint = null)
    {
        Index = index;
        CustomMinimumSize = new Vector2(size, size);
        AddThemeStyleboxOverride("panel", Normal);
        _icon = UiKit.Icon(null, size - 8);
        _icon.Position = new Vector2(4, 4);
        _icon.Size = new Vector2(size - 8, size - 8);
        AddChild(_icon);
        _count = UiKit.Label("", 16);
        _count.AddThemeColorOverride("font_color", Colors.White);
        _count.AddThemeColorOverride("font_outline_color", UiKit.Ink);
        _count.AddThemeConstantOverride("outline_size", 6);
        _count.HorizontalAlignment = HorizontalAlignment.Right;
        _count.Position = new Vector2(0, size - 22); _count.Size = new Vector2(size - 4, 20);
        AddChild(_count);
        if (keyHint != null)
        {
            _key = UiKit.Label(keyHint, 12, UiKit.InkSoft);
            _key.Position = new Vector2(4, 0);
            AddChild(_key);
        }
        _meterBg = new ColorRect { Color = new Color(0, 0, 0, 0.35f), Position = new Vector2(5, size - 9), Size = new Vector2(size - 10, 5), Visible = false, MouseFilter = MouseFilterEnum.Ignore };
        _meter = new ColorRect { Color = new Color("4aa3ff"), Position = new Vector2(5, size - 9), Size = new Vector2(size - 10, 5), Visible = false, MouseFilter = MouseFilterEnum.Ignore };
        AddChild(_meterBg); AddChild(_meter);
        MouseEntered += () => Hovered?.Invoke(this);
        MouseExited += () => Game.I?.UI?.Tooltip.HideTip();
    }

    public void Show(ItemStack s, bool selected = false, float meter = -1)
    {
        _icon.Texture = s?.Def?.Icon;
        _count.Text = s != null && s.Count > 1 ? s.Count.ToString() : "";
        AddThemeStyleboxOverride("panel", selected ? Selected : Normal);
        bool m = meter >= 0;
        _meter.Visible = _meterBg.Visible = m;
        if (m) _meter.Size = new Vector2((Size.X - 10) * Mathf.Clamp(meter, 0, 1), 5);
    }

    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseButton mb && mb.Pressed && (mb.ButtonIndex == MouseButton.Left || mb.ButtonIndex == MouseButton.Right))
        {
            Clicked?.Invoke(this, mb.ButtonIndex, mb.ShiftPressed);
            AcceptEvent();
        }
    }
}

/// <summary>A grid of SlotViews bound to an Inventory (or a slice of it).</summary>
public partial class InventoryGrid : GridContainer
{
    public Inventory Inv;
    public SlotView[] Slots;
    public event Action<InventoryGrid, int, MouseButton, bool> SlotClicked;
    readonly int _start;

    public InventoryGrid() { }
    public InventoryGrid(Inventory inv, int columns, int start = 0, int count = -1, int slotSize = 48)
    {
        Inv = inv; _start = start;
        Columns = columns;
        AddThemeConstantOverride("h_separation", 4);
        AddThemeConstantOverride("v_separation", 4);
        int n = count < 0 ? inv.Size - start : count;
        Slots = new SlotView[n];
        for (int i = 0; i < n; i++)
        {
            var s = new SlotView(start + i, slotSize);
            s.Clicked += (v, b, shift) => SlotClicked?.Invoke(this, v.Index, b, shift);
            s.Hovered += v => Game.I.UI.Tooltip.ShowFor(Inv.Slots[v.Index]);
            Slots[i] = s;
            AddChild(s);
        }
    }

    public void Refresh(Func<ItemStack, bool> dim = null)
    {
        foreach (var s in Slots)
        {
            var st = Inv.Slots[s.Index];
            s.Show(st);
            s.Modulate = dim != null && st != null && dim(st) ? new Color(1, 1, 1, 0.4f) : Colors.White;
        }
    }
}
