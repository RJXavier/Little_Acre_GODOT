using System.Collections.Generic;
using Godot;

namespace LittleAcre;

/// <summary>Always-on HUD: clock & date, money, energy bar, toolbar, prompts and toast messages.</summary>
public partial class Hud : Control
{
    Label _date, _time, _weather, _money, _prompt, _itemName, _location;
    ColorRect _energyFill;
    Label _energyText;
    SlotView[] _toolbar;
    VBoxContainer _toasts;
    float _itemNameTimer;
    public const int ToolbarSize = 12;
    static readonly string[] Keys = { "1", "2", "3", "4", "5", "6", "7", "8", "9", "0", "-", "=" };
    static readonly string[] WeekDays = { "Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun" };

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;

        // --- clock panel (top-right)
        var info = new VBoxContainer();
        info.AddThemeConstantOverride("separation", 0);
        _date = UiKit.Label("", 22); _time = UiKit.Label("", 30); _weather = UiKit.Label("", 18, UiKit.InkSoft);
        foreach (var l in new[] { _date, _time, _weather }) { l.HorizontalAlignment = HorizontalAlignment.Center; info.AddChild(l); }
        var moneyRow = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        moneyRow.AddChild(UiKit.Icon(Art.Icon("coin"), 24));
        _money = UiKit.Label("", 22, UiKit.Gold);
        moneyRow.AddChild(_money);
        info.AddChild(moneyRow);
        var clock = UiKit.Panel(info);
        clock.CustomMinimumSize = new Vector2(190, 0);
        clock.MouseFilter = MouseFilterEnum.Ignore;
        UiKit.Anchor(clock, LayoutPreset.TopRight, -206, 14, 190, 10);
        clock.GrowHorizontal = GrowDirection.Begin;
        AddChild(clock);

        // --- energy bar (bottom-right)
        var eb = new Panel { CustomMinimumSize = new Vector2(34, 170), MouseFilter = MouseFilterEnum.Ignore };
        UiKit.Anchor(eb, LayoutPreset.BottomRight, -52, -200, 34, 172);
        var bg = new ColorRect { Color = new Color("3b2414"), Position = new Vector2(7, 7), Size = new Vector2(20, 132), MouseFilter = MouseFilterEnum.Ignore };
        _energyFill = new ColorRect { Color = new Color("5cc15a"), Position = new Vector2(7, 7), Size = new Vector2(20, 132), MouseFilter = MouseFilterEnum.Ignore };
        _energyText = UiKit.Label("E", 18); _energyText.Position = new Vector2(11, 142);
        eb.AddChild(bg); eb.AddChild(_energyFill); eb.AddChild(_energyText);
        AddChild(eb);

        // --- toolbar (bottom-centre)
        var bar = new HBoxContainer();
        bar.AddThemeConstantOverride("separation", 4);
        _toolbar = new SlotView[ToolbarSize];
        for (int i = 0; i < ToolbarSize; i++)
        {
            var s = new SlotView(i, 52, Keys[i]);
            s.Clicked += (v, b, shift) => Game.I.SelectSlot(v.Index);
            s.Hovered += v => Game.I.UI.Tooltip.ShowFor(Game.I.Inv.Slots[v.Index]);
            _toolbar[i] = s; bar.AddChild(s);
        }
        var barPanel = UiKit.Panel(bar, UiKit.Box(new Color("8a5a32"), UiKit.Wood, 4, 6));
        UiKit.Anchor(barPanel, LayoutPreset.CenterBottom, -344, -86, 688, 72);
        barPanel.GrowHorizontal = GrowDirection.Both; barPanel.GrowVertical = GrowDirection.Begin;
        AddChild(barPanel);

        _itemName = OutlinedLabel(22);
        UiKit.Anchor(_itemName, LayoutPreset.CenterBottom, -300, -122, 600, 30);
        AddChild(_itemName);

        _prompt = OutlinedLabel(20);
        UiKit.Anchor(_prompt, LayoutPreset.CenterBottom, -300, -150, 600, 30);
        _prompt.AddThemeColorOverride("font_color", new Color("ffe9a8"));
        AddChild(_prompt);

        _location = OutlinedLabel(34, true);
        UiKit.Anchor(_location, LayoutPreset.CenterTop, -400, 40, 800, 50);
        _location.Modulate = new Color(1, 1, 1, 0);
        AddChild(_location);

        // --- toasts (bottom-left)
        _toasts = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.End, MouseFilter = MouseFilterEnum.Ignore };
        UiKit.Anchor(_toasts, LayoutPreset.BottomLeft, 16, -420, 460, 316);
        _toasts.GrowVertical = GrowDirection.Begin;
        AddChild(_toasts);
    }

    static Label OutlinedLabel(int size, bool title = false)
    {
        var l = UiKit.Label("", size, Colors.White, title);
        l.AddThemeColorOverride("font_outline_color", UiKit.Ink);
        l.AddThemeConstantOverride("outline_size", 8);
        l.HorizontalAlignment = HorizontalAlignment.Center;
        return l;
    }

    public static string TimeText(int minutes)
    {
        int h = (minutes / 60) % 24, m = (minutes % 60) / 10 * 10;
        string ampm = h < 12 ? "am" : "pm";
        int h12 = h % 12 == 0 ? 12 : h % 12;
        return $"{h12}:{m:00} {ampm}";
    }

    public override void _Process(double delta)
    {
        var g = Game.I;
        if (g?.S == null || g.Map == null) return;
        var s = g.S;
        _date.Text = $"{WeekDays[(s.Day - 1) % 7]}. {s.Day}  {s.Season}";
        _time.Text = TimeText(s.Minutes);
        _weather.Text = (s.Raining ? "Rainy" : "Sunny") + $"  -  Year {s.Year}";
        _money.Text = $"{s.Money:N0}g";

        float e = s.Energy / s.MaxEnergy;
        _energyFill.Size = new Vector2(20, 132 * e);
        _energyFill.Position = new Vector2(7, 7 + 132 * (1 - e));
        _energyFill.Color = e > 0.5f ? new Color("5cc15a") : e > 0.2f ? new Color("e0b43c") : new Color("d0453a");

        for (int i = 0; i < ToolbarSize; i++)
        {
            var st = g.Inv.Slots[i];
            float meter = st?.Id == "watering_can" ? (float)s.Water / s.MaxWater : -1;
            _toolbar[i].Show(st, i == s.SelectedSlot, meter);
        }

        _itemNameTimer -= (float)delta;
        _itemName.Modulate = new Color(1, 1, 1, Mathf.Clamp(_itemNameTimer, 0, 1));

        var focus = g.UI.IsModal ? null : g.Player?.FocusedInteractable();
        _prompt.Text = focus != null ? $"[E / Right-click]  {focus.Prompt}" : "";
    }

    public void ShowItemName(string name)
    {
        _itemName.Text = name ?? "";
        _itemNameTimer = 2.2f;
    }

    public void ShowLocation(string name)
    {
        _location.Text = name;
        var t = CreateTween();
        _location.Modulate = new Color(1, 1, 1, 0);
        t.TweenProperty(_location, "modulate:a", 1f, 0.4);
        t.TweenInterval(1.8);
        t.TweenProperty(_location, "modulate:a", 0f, 0.8);
    }

    readonly Queue<Control> _toastQueue = new();
    public void Toast(string text, Texture2D icon)
    {
        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        if (icon != null) row.AddChild(UiKit.Icon(icon, 26));
        row.AddChild(UiKit.Label(text, 18));
        var p = UiKit.Panel(row, UiKit.Box(new Color(0.95f, 0.89f, 0.75f, 0.94f), UiKit.Wood, 2, 5));
        p.MouseFilter = MouseFilterEnum.Ignore;
        p.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        _toasts.AddChild(p);
        _toastQueue.Enqueue(p);
        while (_toastQueue.Count > 6)
        {
            var old = _toastQueue.Dequeue();
            if (IsInstanceValid(old)) old.QueueFree();
        }
        var t = p.CreateTween();
        t.TweenInterval(2.6);
        t.TweenProperty(p, "modulate:a", 0f, 0.6);
        t.TweenCallback(Callable.From(() => { if (IsInstanceValid(p)) p.QueueFree(); }));
    }
}
