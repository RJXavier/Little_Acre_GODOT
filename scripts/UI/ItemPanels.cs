using System.Linq;
using Godot;

namespace LittleAcre;

/// <summary>Base for modal windows: a centred parchment panel with a title.</summary>
public partial class ModalPanel : PanelContainer
{
    protected VBoxContainer Body;
    protected Label TitleLabel;

    public ModalPanel() { }
    public ModalPanel(string title)
    {
        Body = new VBoxContainer();
        Body.AddThemeConstantOverride("separation", 10);
        var head = new HBoxContainer();
        TitleLabel = UiKit.Label(title, 26, UiKit.Ink, true);
        TitleLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        head.AddChild(TitleLabel);
        head.AddChild(UiKit.Button("X", () => Game.I.UI.CloseModal(), 18));
        Body.AddChild(head);
        AddChild(Body);
        UiKit.Center(this);
    }

    public virtual void Refresh() { }
}

/// <summary>Inventory + crafting (Tab / I).</summary>
public partial class InventoryScreen : ModalPanel
{
    InventoryGrid _grid;
    Control _invPage, _craftPage;
    VBoxContainer _recipes;
    Label _stats;
    Button _tabInv, _tabCraft;

    public InventoryScreen() : base("Inventory")
    {
        var tabs = new HBoxContainer();
        _tabInv = UiKit.Button("Inventory", () => ShowTab(false));
        _tabCraft = UiKit.Button("Crafting", () => ShowTab(true));
        tabs.AddChild(_tabInv); tabs.AddChild(_tabCraft);
        Body.AddChild(tabs);

        var inv = new VBoxContainer();
        inv.AddChild(UiKit.Label("Top row = toolbar (keys 1-0, -, = or mouse wheel)", 16, UiKit.InkSoft));
        _grid = new InventoryGrid(Game.I.Inv, 12);
        _grid.SlotClicked += (g, i, b, s) => Game.I.UI.GridClick(g.Inv, i, b, s, null);
        inv.AddChild(_grid);
        _stats = UiKit.Label("", 18, UiKit.InkSoft);
        inv.AddChild(_stats);
        inv.AddChild(UiKit.Label("Click: pick up / place   Right-click: split stack   Click outside the window: drop item", 16, UiKit.InkSoft));
        _invPage = inv;
        Body.AddChild(inv);

        var craft = new VBoxContainer();
        craft.AddChild(UiKit.Label("Craft items from wood and stone you gather on the farm.", 18, UiKit.InkSoft));
        _recipes = new VBoxContainer();
        craft.AddChild(_recipes);
        _craftPage = craft;
        Body.AddChild(craft);
        ShowTab(false);
    }

    public void ShowTab(bool crafting)
    {
        _invPage.Visible = !crafting; _craftPage.Visible = crafting;
        _tabInv.Disabled = !crafting; _tabCraft.Disabled = crafting;
        TitleLabel.Text = crafting ? "Crafting" : "Inventory";
        Refresh();
    }

    public override void Refresh()
    {
        _grid.Refresh();
        var s = Game.I.S;
        _stats.Text = $"Energy {Mathf.RoundToInt(s.Energy)}/{s.MaxEnergy}    Water {s.Water}/{s.MaxWater}    Crops harvested {s.CropsHarvested}    Total earned {s.TotalEarned:N0}g";
        if (!_craftPage.Visible) return;
        foreach (var c in _recipes.GetChildren()) c.QueueFree();
        foreach (var r in Db.Recipes)
        {
            var outDef = Db.Item(r.OutputId);
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 12);
            row.AddChild(UiKit.Icon(outDef.Icon, 44));
            var info = new VBoxContainer();
            info.AddThemeConstantOverride("separation", 0);
            info.CustomMinimumSize = new Vector2(420, 0);
            info.AddChild(UiKit.Label(outDef.Name, 22));
            info.AddChild(UiKit.Label(outDef.Description, 16, UiKit.InkSoft));
            var ing = new HBoxContainer();
            bool can = true;
            foreach (var (id, n) in r.Inputs)
            {
                int have = Game.I.Inv.CountOf(id);
                can &= have >= n;
                ing.AddChild(UiKit.Icon(Db.Item(id).Icon, 22));
                ing.AddChild(UiKit.Label($"{Db.Item(id).Name} {have}/{n}", 17, have >= n ? UiKit.Good : UiKit.Bad));
            }
            info.AddChild(ing);
            row.AddChild(info);
            var btn = UiKit.Button("Craft", () => Craft(r));
            btn.Disabled = !can;
            btn.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            row.AddChild(btn);
            _recipes.AddChild(UiKit.Panel(row, UiKit.Box(UiKit.PaperDark, new Color("b08850"), 2, 8)));
        }
    }

    void Craft(RecipeDef r)
    {
        var inv = Game.I.Inv;
        if (r.Inputs.Any(i => inv.CountOf(i.Id) < i.Count)) return;
        if (!inv.CanAdd(r.OutputId, r.OutputCount)) { Game.I.Toast("No room in your inventory."); return; }
        foreach (var (id, n) in r.Inputs) inv.Remove(id, n);
        inv.Add(r.OutputId, r.OutputCount);
        Audio.I.Play("sfx_chest");
        Game.I.Toast($"Crafted {Db.Item(r.OutputId).Name}!", Db.Item(r.OutputId).Icon);
        Refresh();
    }
}

/// <summary>Chest storage next to the player inventory. Shift-click moves whole stacks across.</summary>
public partial class ChestScreen : ModalPanel
{
    public PlacedObject Chest;
    InventoryGrid _chestGrid, _invGrid;

    public ChestScreen(PlacedObject chest) : base("Chest")
    {
        Chest = chest;
        _chestGrid = new InventoryGrid(chest.Storage, 9);
        _invGrid = new InventoryGrid(Game.I.Inv, 12);
        _chestGrid.SlotClicked += (g, i, b, s) => Game.I.UI.GridClick(g.Inv, i, b, s, Game.I.Inv);
        _invGrid.SlotClicked += (g, i, b, s) => Game.I.UI.GridClick(g.Inv, i, b, s, Chest.Storage);
        var c = new CenterContainer(); c.AddChild(_chestGrid);
        Body.AddChild(c);
        Body.AddChild(UiKit.Label("Your inventory", 20));
        Body.AddChild(_invGrid);
        Body.AddChild(UiKit.Label("Shift-click to move a whole stack between the chest and your inventory.", 16, UiKit.InkSoft));
    }

    public override void Refresh() { _chestGrid.Refresh(); _invGrid.Refresh(); }
}

/// <summary>Shipping bin: put items in, they're sold overnight (Stardew-style).</summary>
public partial class ShippingScreen : ModalPanel
{
    InventoryGrid _invGrid;
    HFlowContainer _bin;
    Label _value;

    public ShippingScreen() : base("Shipping Bin")
    {
        Body.AddChild(UiKit.Label("Items in the bin are sold overnight. Click to ship a stack, right-click to ship one.", 18, UiKit.InkSoft));
        _bin = new HFlowContainer { CustomMinimumSize = new Vector2(600, 50) };
        Body.AddChild(UiKit.Panel(_bin, UiKit.Box(UiKit.PaperDark, new Color("b08850"), 2, 6)));
        var row = new HBoxContainer();
        _value = UiKit.Label("", 20, UiKit.Gold);
        _value.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        row.AddChild(_value);
        row.AddChild(UiKit.Button("Take back last item", Undo, 18));
        Body.AddChild(row);
        _invGrid = new InventoryGrid(Game.I.Inv, 12);
        _invGrid.SlotClicked += (g, i, b, s) => Ship(i, b == MouseButton.Right);
        Body.AddChild(_invGrid);
    }

    void Ship(int slot, bool one)
    {
        var st = Game.I.Inv.Slots[slot];
        if (st == null) return;
        if (st.Def.SellPrice <= 0) { Game.I.Toast($"{st.Def.Name} can't be sold."); Audio.I.Play("sfx_error"); return; }
        int n = one ? 1 : st.Count;
        Game.I.Inv.RemoveFromSlot(slot, n);
        Game.I.S.ShippingBin.Add(new ItemStack(st.Id, n));
        Audio.I.Play("sfx_coin");
        Refresh();
    }

    void Undo()
    {
        var bin = Game.I.S.ShippingBin;
        if (bin.Count == 0) return;
        var last = bin[^1];
        int left = Game.I.Inv.Add(last.Id, last.Count);
        if (left == 0) bin.RemoveAt(bin.Count - 1); else last.Count = left;
        Refresh();
    }

    public override void Refresh()
    {
        _invGrid.Refresh(st => st.Def.SellPrice <= 0);
        foreach (var c in _bin.GetChildren()) c.QueueFree();
        int total = 0;
        foreach (var g in Game.I.S.ShippingBin.GroupBy(s => s.Id))
        {
            int n = g.Sum(s => s.Count);
            total += n * Db.Item(g.Key).SellPrice;
            var v = new SlotView(0, 44);
            v.Show(new ItemStack(g.Key, n));
            v.MouseFilter = MouseFilterEnum.Ignore;
            _bin.AddChild(v);
        }
        if (Game.I.S.ShippingBin.Count == 0) _bin.AddChild(UiKit.Label("(empty)", 18, UiKit.InkSoft));
        _value.Text = $"Tonight's earnings: {total:N0}g";
    }
}

/// <summary>Theo's general store: buy seasonal seeds, sell anything with a price.</summary>
public partial class ShopScreen : ModalPanel
{
    VBoxContainer _stock;
    InventoryGrid _invGrid;
    Label _money;

    public ShopScreen() : base("Willow General Store")
    {
        _money = UiKit.Label("", 22, UiKit.Gold);
        Body.AddChild(_money);
        var cols = new HBoxContainer();
        cols.AddThemeConstantOverride("separation", 18);
        var left = new VBoxContainer();
        left.AddChild(UiKit.Label($"Buy - {Game.I.S.Season} seeds (shift-click: x5)", 20));
        _stock = new VBoxContainer();
        var scroll = new ScrollContainer { CustomMinimumSize = new Vector2(400, 210), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        scroll.AddChild(_stock);
        _stock.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        left.AddChild(scroll);
        cols.AddChild(left);

        var right = new VBoxContainer();
        right.AddChild(UiKit.Label("Sell - click a stack (right-click sells one)", 20));
        _invGrid = new InventoryGrid(Game.I.Inv, 9, 0, -1, 44);
        _invGrid.SlotClicked += (g, i, b, s) => Sell(i, b == MouseButton.Right);
        right.AddChild(_invGrid);
        cols.AddChild(right);
        Body.AddChild(cols);
        BuildStock();
    }

    void BuildStock()
    {
        var items = Db.ShopStock(Game.I.S.Season);
        if (items.Count == 0) _stock.AddChild(UiKit.Label("No seeds in winter.", 18, UiKit.InkSoft));
        foreach (var def in items)
        {
            var row = new HBoxContainer();
            row.AddChild(UiKit.Icon(def.Icon, 40));
            var info = new VBoxContainer();
            info.AddThemeConstantOverride("separation", 0);
            info.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            info.AddChild(UiKit.Label(def.Name, 20));
            var crop = Db.Crop(def.CropId);
            info.AddChild(UiKit.Label($"{crop.DaysToGrow} days{(crop.RegrowDays > 0 ? ", regrows" : "")} - sells {Db.Item(crop.ProduceId).SellPrice}g", 15, UiKit.InkSoft));
            row.AddChild(info);
            var buy = new Button { Text = $"{def.BuyPrice}g", FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(80, 0) };
            buy.GuiInput += e =>
            {
                if (e is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left) Buy(def, mb.ShiftPressed ? 5 : 1);
            };
            row.AddChild(buy);
            _stock.AddChild(UiKit.Panel(row, UiKit.Box(UiKit.PaperDark, new Color("b08850"), 2, 6)));
        }
    }

    void Buy(ItemDef def, int n)
    {
        var s = Game.I.S;
        n = Mathf.Min(n, s.Money / def.BuyPrice);
        if (n <= 0) { Game.I.Toast("Not enough money."); Audio.I.Play("sfx_error"); return; }
        if (!Game.I.Inv.CanAdd(def.Id, n)) { Game.I.Toast("No room in your inventory."); Audio.I.Play("sfx_error"); return; }
        s.Money -= n * def.BuyPrice;
        Game.I.Inv.Add(def.Id, n);
        Audio.I.Play("sfx_coin");
        Game.I.Toast($"Bought {n} {def.Name}", def.Icon);
        Refresh();
    }

    void Sell(int slot, bool one)
    {
        var st = Game.I.Inv.Slots[slot];
        if (st == null) return;
        if (st.Def.SellPrice <= 0) { Game.I.Toast($"Theo doesn't buy {st.Def.Name}s."); Audio.I.Play("sfx_error"); return; }
        int n = one ? 1 : st.Count;
        int earned = n * st.Def.SellPrice;
        Game.I.Inv.RemoveFromSlot(slot, n);
        Game.I.S.Money += earned;
        Game.I.S.TotalEarned += earned;
        Audio.I.Play("sfx_coin");
        Game.I.Toast($"Sold {n} {st.Def.Name} for {earned}g", Art.Icon("coin"));
        Refresh();
    }

    public override void Refresh()
    {
        _invGrid.Refresh(st => st.Def.SellPrice <= 0);
        _money.Text = $"Your money: {Game.I.S.Money:N0}g";
    }
}
