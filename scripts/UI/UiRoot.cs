using System;
using Godot;

namespace LittleAcre;

/// <summary>
/// Owns every UI element: HUD, modal windows, the held-item cursor (port of the Unity drag & drop
/// controller), tooltip, dialogue and the screen fade.
/// </summary>
public partial class UiRoot : CanvasLayer
{
    public Hud Hud;
    public Tooltip Tooltip;
    public DialogueBox Dialogue;
    public TitleScreen Title;
    public ItemStack Held;

    Control _root;
    ColorRect _dim, _fade;
    Control _modal;
    TextureRect _heldIcon;
    Label _heldCount;

    public bool IsModal => _modal != null || Dialogue.Visible || Title != null;
    public bool HasWindow => _modal != null;
    public Control CurrentModal => _modal;

    public override void _Ready()
    {
        Layer = 5;
        _root = new Control { Theme = UiKit.Theme, MouseFilter = Control.MouseFilterEnum.Ignore };
        _root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(_root);

        Hud = new Hud(); _root.AddChild(Hud);
        _dim = new ColorRect { Color = new Color(0.05f, 0.03f, 0.02f, 0.45f), Visible = false };
        _dim.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _dim.GuiInput += DimInput;
        _root.AddChild(_dim);
        Dialogue = new DialogueBox(); _root.AddChild(Dialogue);

        _heldIcon = UiKit.Icon(null, 40);
        _heldIcon.ZIndex = 90;
        _heldCount = UiKit.Label("", 16, Colors.White);
        _heldCount.AddThemeColorOverride("font_outline_color", UiKit.Ink);
        _heldCount.AddThemeConstantOverride("outline_size", 6);
        _heldCount.Position = new Vector2(24, 24);
        _heldIcon.AddChild(_heldCount);
        _root.AddChild(_heldIcon);

        Tooltip = new Tooltip(); _root.AddChild(Tooltip);
        _fade = new ColorRect { Color = Colors.Black, MouseFilter = Control.MouseFilterEnum.Ignore };
        _fade.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _root.AddChild(_fade);

        Game.I.Inv.Changed += RefreshModal;
    }

    public override void _Process(double delta)
    {
        _heldIcon.Visible = Held != null;
        if (Held != null)
        {
            _heldIcon.Texture = Held.Def.Icon;
            _heldCount.Text = Held.Count > 1 ? Held.Count.ToString() : "";
            _heldIcon.Position = _root.GetLocalMousePosition() - new Vector2(20, 20);
        }
        Hud.Visible = Title == null;
    }

    // ---------------------------------------------------------------- modal windows
    public void ShowModal(Control panel)
    {
        if (_modal != null) { ReturnHeld(); _modal.QueueFree(); }
        _modal = panel;
        _dim.Visible = true;
        _root.AddChild(panel);
        _root.MoveChild(panel, _dim.GetIndex() + 1);
        Tooltip.HideTip();
        (panel as ModalPanel)?.Refresh();
    }

    public void CloseModal()
    {
        ReturnHeld();
        if (_modal is ChestScreen cs) { cs.Chest.SetOpen(false); Audio.I.Play("sfx_chest"); }
        _modal?.QueueFree();
        _modal = null;
        _dim.Visible = false;
        Tooltip.HideTip();
    }

    void RefreshModal() => (_modal as ModalPanel)?.Refresh();

    public void OpenInventory(bool crafting = false)
    {
        var s = new InventoryScreen();
        ShowModal(s);
        if (crafting) s.ShowTab(true);
    }

    public void OpenChest(PlacedObject chest)
    {
        chest.SetOpen(true);
        ShowModal(new ChestScreen(chest));
    }

    public void OpenShipping() => ShowModal(new ShippingScreen());
    public void OpenShop() => ShowModal(new ShopScreen());
    public void ShowPause() => ShowModal(new PauseMenu());

    public void AskSleep()
    {
        string extra = Game.I.S.ShippingBin.Count > 0 ? " Items in the shipping bin will be sold overnight." : "";
        ShowModal(new ConfirmBox("Bedtime", $"Go to bed and end the day?{extra} The game saves when you sleep.", "Sleep", () => Game.I.Sleep(false)));
    }

    public void ShowTitle()
    {
        CloseModal();
        Title?.QueueFree();
        Title = new TitleScreen();
        _root.AddChild(Title);
        _root.MoveChild(Title, Hud.GetIndex() + 1);
    }

    public void HideTitle()
    {
        Title?.QueueFree();
        Title = null;
    }

    // ---------------------------------------------------------------- held stack (drag & drop)
    /// <summary>Click handling for any inventory grid. quickTarget = where shift-click sends a stack.</summary>
    public void GridClick(Inventory inv, int i, MouseButton button, bool shift, Inventory quickTarget)
    {
        var slot = inv.Slots[i];
        if (shift && quickTarget != null && Held == null && slot != null)
        {
            int left = quickTarget.Add(slot.Id, slot.Count);
            if (left == 0) inv.Slots[i] = null; else slot.Count = left;
            inv.NotifyChanged(); quickTarget.NotifyChanged();
            Audio.I.Play("sfx_ui", 0);
            return;
        }
        if (button == MouseButton.Left)
        {
            if (Held == null) { if (slot != null) { Held = slot; inv.Slots[i] = null; } }
            else if (slot == null) { inv.Slots[i] = Held; Held = null; }
            else if (slot.Id == Held.Id && slot.Def.Stackable)
            {
                int n = Math.Min(Held.Count, slot.Def.MaxStack - slot.Count);
                slot.Count += n; Held.Count -= n;
                if (Held.Count <= 0) Held = null;
            }
            else { inv.Slots[i] = Held; Held = slot; }
        }
        else
        {
            if (Held == null)
            {
                if (slot == null) return;
                if (slot.Count > 1) { int half = slot.Count / 2; Held = new ItemStack(slot.Id, half); slot.Count -= half; }
                else { Held = slot; inv.Slots[i] = null; }
            }
            else if (slot == null) { inv.Slots[i] = new ItemStack(Held.Id, 1); if (--Held.Count <= 0) Held = null; }
            else if (slot.Id == Held.Id && slot.Count < slot.Def.MaxStack) { slot.Count++; if (--Held.Count <= 0) Held = null; }
        }
        Audio.I.Play("sfx_ui", 0);
        inv.NotifyChanged();
        if (quickTarget != null) quickTarget.NotifyChanged();
    }

    void ReturnHeld()
    {
        if (Held == null) return;
        int left = Game.I.Inv.Add(Held.Id, Held.Count);
        if (left > 0) Game.I.DropFromPlayer(Held.Id, left);
        Held = null;
    }

    void DimInput(InputEvent e)
    {
        if (e is not InputEventMouseButton { Pressed: true } mb) return;
        if (Held != null && _modal is InventoryScreen)
        {
            Game.I.DropFromPlayer(Held.Id, Held.Count);
            Held = null;
        }
        else if (Held == null && mb.ButtonIndex == MouseButton.Left && _modal is not ConfirmBox and not DaySummary) CloseModal();
    }

    // ---------------------------------------------------------------- fade
    public SignalAwaiter Fade(bool toBlack, double time = 0.35)
    {
        var t = CreateTween();
        t.TweenProperty(_fade, "color:a", toBlack ? 1f : 0f, time);
        return ToSignal(t, Tween.SignalName.Finished);
    }

    public void SetFade(float a) => _fade.Color = new Color(0, 0, 0, a);
}
