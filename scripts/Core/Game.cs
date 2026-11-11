using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace LittleAcre;

/// <summary>
/// Root of the game (attached to scenes/Main.tscn). Replaces the Unity GameManager + DayTimeController +
/// GameSceneManager: owns the save state, the current map, the clock, the day cycle and weather.
/// </summary>
public partial class Game : Node
{
    public static Game I { get; private set; }

    public SaveData S;
    public Inventory Inv = new(36);
    public WorldMap Map;
    public Player Player;
    public UiRoot UI;
    public bool Transitioning;

    Node2D _world;
    CanvasModulate _light;
    CpuParticles2D _rain;
    CanvasLayer _rainLayer;
    Camera2D _titleCam;
    float _clockAccum;
    bool _inGame;

    /// <summary>Real seconds per 10 in-game minutes (Stardew Valley uses 7).</summary>
    public const float SecondsPer10Min = 7f;
    public const int DayStart = 6 * 60, PassOutTime = 26 * 60;
    public static readonly Vector2 FarmBed = new(8 * WorldMap.Tile, 13 * WorldMap.Tile + 12);

    public ItemDef SelectedItem => Inv.Slots[S?.SelectedSlot ?? 0]?.Def;

    public override void _Ready()
    {
        I = this;
        SetupInput();
        AddChild(new Audio());
        _world = new Node2D { Name = "World" };
        AddChild(_world);
        _light = new CanvasModulate { Color = Colors.White };
        AddChild(_light);
        BuildRain();
        UI = new UiRoot();
        AddChild(UI);

        var args = OS.GetCmdlineUserArgs();
        if (args.Contains("--selftest")) { _ = new SelfTest().Run(); return; }
        if (args.Contains("--screenshots")) { _ = new DemoDirector().Run(args); return; }
        ShowTitle();
    }

    // ------------------------------------------------------------------ input
    static void SetupInput()
    {
        void Act(string name, params InputEvent[] evs)
        {
            if (!InputMap.HasAction(name)) InputMap.AddAction(name);
            foreach (var e in evs) InputMap.ActionAddEvent(name, e);
        }
        InputEventKey K(Key k) => new() { PhysicalKeycode = k };
        Act("move_up", K(Key.W), K(Key.Up));
        Act("move_down", K(Key.S), K(Key.Down));
        Act("move_left", K(Key.A), K(Key.Left));
        Act("move_right", K(Key.D), K(Key.Right));
        Act("use_tool", new InputEventMouseButton { ButtonIndex = MouseButton.Left }, K(Key.Space));
        Act("interact", new InputEventMouseButton { ButtonIndex = MouseButton.Right }, K(Key.E));
        Act("eat", K(Key.F));
        Act("inventory", K(Key.Tab), K(Key.I));
        Act("pause", K(Key.Escape));
        Act("mute", K(Key.M));
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (!_inGame) return;
        if (UI.Dialogue.Visible)
        {
            if (e.IsActionPressed("interact") || e.IsActionPressed("use_tool") || (e is InputEventKey { Pressed: true, Keycode: Key.Enter }))
            { UI.Dialogue.Advance(); GetViewport().SetInputAsHandled(); }
            return;
        }
        if (e.IsActionPressed("pause"))
        {
            if (UI.HasWindow) UI.CloseModal(); else if (!Transitioning) UI.ShowPause();
            GetViewport().SetInputAsHandled(); return;
        }
        if (e.IsActionPressed("inventory"))
        {
            if (UI.CurrentModal is InventoryScreen) UI.CloseModal();
            else if (!UI.HasWindow && !Transitioning) UI.OpenInventory();
            GetViewport().SetInputAsHandled(); return;
        }
        if (e.IsActionPressed("mute")) { Audio.I.ToggleMute(); Toast(Audio.I.Muted ? "Sound off" : "Sound on"); return; }
        if (UI.IsModal) return;

        if (e is InputEventKey { Pressed: true, Echo: false } k)
        {
            int slot = k.PhysicalKeycode switch
            {
                >= Key.Key1 and <= Key.Key9 => (int)(k.PhysicalKeycode - Key.Key1),
                Key.Key0 => 9, Key.Minus => 10, Key.Equal => 11, _ => -1,
            };
            if (slot >= 0) { SelectSlot(slot); GetViewport().SetInputAsHandled(); }
        }
        if (e is InputEventMouseButton { Pressed: true } mb && (mb.ButtonIndex == MouseButton.WheelUp || mb.ButtonIndex == MouseButton.WheelDown))
        {
            int dir = mb.ButtonIndex == MouseButton.WheelDown ? 1 : -1;
            SelectSlot((S.SelectedSlot + dir + Hud.ToolbarSize) % Hud.ToolbarSize);
        }
    }

    public void SelectSlot(int i)
    {
        if (S == null) return;
        S.SelectedSlot = i;
        UI.Hud.ShowItemName(Inv.Slots[i]?.Def?.Name);
    }

    // ------------------------------------------------------------------ game flow
    public void ShowTitle()
    {
        _inGame = false;
        ClearWorld();
        S = new SaveData();
        Inv.FromList(null);
        Map = MapBuilder.Build("farm", S);
        _world.AddChild(Map);
        _titleCam = new Camera2D { Zoom = new Vector2(2.2f, 2.2f), Position = new Vector2(330, 260) };
        Map.AddChild(_titleCam);
        _titleCam.MakeCurrent();
        ApplyLighting(); UpdateRain();
        UI.ShowTitle();
        UI.SetFade(1); _ = UI.Fade(false, 0.8);
        Audio.I.PlayMusic("music_farm");
    }

    public override void _Process(double delta)
    {
        if (_titleCam != null && IsInstanceValid(_titleCam))
            _titleCam.Position = new Vector2(330 + Mathf.Sin(Time.GetTicksMsec() / 9000f) * 60, 270);
        if (!_inGame || S == null || Transitioning || UI.IsModal) return;

        _clockAccum += (float)delta;
        if (_clockAccum >= SecondsPer10Min)
        {
            _clockAccum -= SecondsPer10Min;
            AdvanceClock(10);
        }
        ApplyLighting();
    }

    public void AdvanceClock(int minutes)
    {
        S.Minutes += minutes;
        foreach (var p in Map.Placed.Values) p.AdvanceMinutes(minutes);
        // smelters on maps that aren't loaded keep working too
        foreach (var kv in S.Maps.Where(m => m.Key != Map.Id))
            foreach (var pd in kv.Value.Placed) AdvanceSmelterData(pd, minutes);
        if (S.Minutes == 22 * 60) Toast("It's getting late. Head to bed soon!");
        if (S.Minutes >= PassOutTime) Sleep(true);
    }

    static void AdvanceSmelterData(PlacedData d, int minutes)
    {
        if (d.Item != "smelter") return;
        while (minutes > 0 && d.SmeltQueue > 0)
        {
            if (d.SmeltMinutes <= 0) d.SmeltMinutes = 60;
            int step = Mathf.Min(minutes, d.SmeltMinutes);
            d.SmeltMinutes -= step; minutes -= step;
            if (d.SmeltMinutes <= 0) { d.SmeltQueue--; d.SmeltDone++; d.SmeltMinutes = d.SmeltQueue > 0 ? 60 : 0; }
        }
    }

    public void NewGame()
    {
        SaveSystem.Delete();
        S = new SaveData();
        Inv.FromList(null);
        foreach (var (id, n) in new (string, int)[] { ("hoe", 1), ("watering_can", 1), ("axe", 1), ("pickaxe", 1), ("potato_seeds", 12), ("carrot_seeds", 8) })
            Inv.Add(id, n);
        StartPlaying("farm", "bed");
        Toast("Welcome to Little Acre! Till the field, plant seeds and water them.");
    }

    public void ContinueGame()
    {
        var data = SaveSystem.Load();
        if (data == null) { NewGame(); return; }
        S = data;
        Inv.FromList(S.Inventory);
        StartPlaying(S.Map, null, new Vector2(S.PlayerX, S.PlayerY));
    }

    void StartPlaying(string map, string spawn, Vector2? pos = null)
    {
        UI.HideTitle();
        _inGame = true;
        _titleCam?.QueueFree(); _titleCam = null;
        ClearWorld();
        Player = new Player { Name = "Player" };
        LoadMap(map, spawn, pos);
        UI.SetFade(1); _ = UI.Fade(false, 0.6);
        UI.Hud.ShowLocation(Map.DisplayName);
    }

    void ClearWorld()
    {
        if (Player != null && IsInstanceValid(Player)) { Player.GetParent()?.RemoveChild(Player); Player.QueueFree(); }
        Player = null;
        foreach (var c in _world.GetChildren()) { _world.RemoveChild(c); c.QueueFree(); }
        Map = null;
    }

    void LoadMap(string id, string spawn, Vector2? pos = null)
    {
        if (Map != null)
        {
            foreach (var p in Map.Entities.GetChildren().OfType<Pickup>().ToList()) p.Collect();
            Player.GetParent()?.RemoveChild(Player);
            _world.RemoveChild(Map);
            Map.QueueFree();
        }
        Map = MapBuilder.Build(id, S);
        _world.AddChild(Map);
        Map.AddEntity(Player);
        Player.GlobalPosition = pos ?? (spawn != null && Map.Spawns.TryGetValue(spawn, out var sp) ? sp : Map.PixelBounds.GetCenter());
        Player.AttachToMap(Map);
        Player.SnapCamera();
        S.Map = id;
        ApplyLighting(); UpdateRain();
    }

    public void CheckWarps(Vector2 pos)
    {
        if (Transitioning) return;
        foreach (var (area, target, spawn) in Map.Warps)
            if (area.HasPoint(pos)) { _ = ChangeMap(target, spawn); return; }
    }

    async Task ChangeMap(string target, string spawn)
    {
        Transitioning = true;
        await UI.Fade(true, 0.3);
        LoadMap(target, spawn);
        await UI.Fade(false, 0.3);
        UI.Hud.ShowLocation(Map.DisplayName);
        Transitioning = false;
    }

    // ------------------------------------------------------------------ day cycle
    public void Sleep(bool passedOut) => _ = SleepAsync(passedOut);

    async Task SleepAsync(bool passedOut)
    {
        if (Transitioning) return;
        Transitioning = true;
        UI.CloseModal();
        Audio.I.Play("sfx_sleep", 0);
        await UI.Fade(true, 0.8);
        var report = EndDay(passedOut);
        if (Map.Id != "farm") LoadMap("farm", "bed");
        else { LoadMap("farm", "bed"); }
        Transitioning = false;
        var tcs = new TaskCompletionSource();
        UI.ShowModal(new DaySummary(report.heading, report.lines, () => tcs.TrySetResult()));
        UI.SetFade(0.0f);
        await tcs.Task;
        UI.Hud.ShowLocation($"{S.Season} {S.Day}, Year {S.Year}");
        Toast(S.Raining ? "It's raining today - your crops are watered!" : "Good morning! It's a sunny day.");
    }

    /// <summary>Overnight processing: sell the shipping bin, grow crops, regrow trees/rocks, roll the weather.</summary>
    public (string heading, List<string> lines) EndDay(bool passedOut)
    {
        var lines = new List<string>();
        string heading = $"{S.Season} {S.Day} - Day complete";
        if (passedOut)
        {
            int lost = Mathf.Min(S.Money / 10, 200);
            S.Money -= lost;
            lines.Add($"You passed out from exhaustion at 2am! (lost {lost}g)");
        }

        // 1. shipping bin
        int earned = 0;
        foreach (var g in S.ShippingBin.GroupBy(s => s.Id))
        {
            int n = g.Sum(s => s.Count), v = n * Db.Item(g.Key).SellPrice;
            earned += v;
            lines.Add($"  {n} x {Db.Item(g.Key).Name}  ...  {v}g");
        }
        if (earned > 0) lines.Insert(passedOut ? 1 : 0, "Shipped:");
        else lines.Add("Nothing was shipped today.");
        S.Money += earned; S.TotalEarned += earned;
        S.ShippingBin.Clear();
        lines.Add($"Earnings: {earned}g    Money: {S.Money:N0}g");

        // 2. machines finish overnight
        foreach (var m in S.Maps.Values) foreach (var p in m.Placed) AdvanceSmelterData(p, 8 * 60);

        // 3. calendar & weather
        bool seasonChanged = false;
        S.Day++;
        if (S.Day > Db.DaysPerSeason) { S.Day = 1; S.SeasonIndex = (S.SeasonIndex + 1) % 4; seasonChanged = true; if (S.SeasonIndex == 0) S.Year++; }
        S.Raining = S.RainTomorrow;
        S.RainTomorrow = S.Season != Season.Winter && GD.Randf() < 0.22f;
        if (seasonChanged) lines.Add($"A new season begins: {S.Season}! Out-of-season crops have withered.");

        // 4. crops, trees, rocks
        foreach (var (mapId, st) in S.Maps)
        {
            foreach (var soil in st.Soil)
            {
                var crop = Db.Crop(soil.Crop);
                if (crop != null && !soil.Dead)
                {
                    if (soil.Watered) soil.Days = Mathf.Min(soil.Days + 1, crop.DaysToGrow);
                    if (seasonChanged && !crop.Seasons.Contains(S.Season)) soil.Dead = true;
                }
                soil.Watered = S.Raining;
            }
            var placedCells = st.Placed.Select(p => (p.X, p.Y)).ToHashSet();
            foreach (var n in st.Nodes)
            {
                if (n.Kind == "tree" && n.Stage < Art.TreeMaxStage) { n.Stage++; n.Hp = ResourceNode.MaxHp(n); }
                else if (n.Gone && GD.Randf() < 0.3f && !placedCells.Contains((n.X, n.Y))) { n.Gone = false; n.Hp = ResourceNode.MaxHp(n); }
            }
        }

        // 5. rest
        S.Energy = passedOut ? S.MaxEnergy / 2f : S.MaxEnergy;
        S.Minutes = DayStart;
        S.Map = "farm";
        _clockAccum = 0;
        SaveGame();
        return (heading, lines);
    }

    // ------------------------------------------------------------------ lighting & weather
    void ApplyLighting()
    {
        if (S == null) return;
        float h = S.Minutes / 60f;
        Color day = Colors.White, dusk = new(1f, 0.82f, 0.66f), night = new(0.36f, 0.4f, 0.62f), late = new(0.26f, 0.28f, 0.48f);
        Color c = h < 17 ? day
            : h < 19 ? day.Lerp(dusk, (h - 17) / 2f)
            : h < 21 ? dusk.Lerp(night, (h - 19) / 2f)
            : night.Lerp(late, Mathf.Clamp((h - 21) / 4f, 0, 1));
        if (S.Raining) c *= new Color(0.78f, 0.8f, 0.88f);
        _light.Color = c;
    }

    void BuildRain()
    {
        _rainLayer = new CanvasLayer { Layer = 2 };
        AddChild(_rainLayer);
        var img = Image.CreateEmpty(2, 10, false, Image.Format.Rgba8);
        img.Fill(new Color(0.75f, 0.85f, 1f, 0.55f));
        _rain = new CpuParticles2D
        {
            Emitting = false, Amount = 420, Lifetime = 0.9, Texture = ImageTexture.CreateFromImage(img),
            EmissionShape = CpuParticles2D.EmissionShapeEnum.Rectangle, EmissionRectExtents = new Vector2(1100, 10),
            Direction = new Vector2(-0.25f, 1), Spread = 3, Gravity = Vector2.Zero,
            InitialVelocityMin = 750, InitialVelocityMax = 900, Position = new Vector2(760, -30), Rotation = 0.24f,
            Preprocess = 1.0,
        };
        _rainLayer.AddChild(_rain);
    }

    public void UpdateRain()
    {
        bool on = S != null && S.Raining;
        _rain.Emitting = on;
        _rain.Visible = on;
    }

    // ------------------------------------------------------------------ helpers used by gameplay code
    public void Toast(string text, Texture2D icon = null) => UI.Hud.Toast(text, icon);

    public void UseEnergy(float amount)
    {
        S.Energy = Mathf.Max(0, S.Energy - amount);
        if (S.Energy <= 0) Toast("You're exhausted! Eat a crop [F] or go to bed.");
    }

    public void SpawnPickups(Vector2 pos, string id, int count)
    {
        if (count <= 0) return;
        Map.AddEntity(new Pickup(id, count, pos));
    }

    public void DropFromPlayer(string id, int count)
    {
        if (Player == null || count <= 0) return;
        Map.AddEntity(new Pickup(id, count, Player.GlobalPosition + Player.Facing.Normalized() * 18f, 2.0f));
    }

    public bool PickUpPlaced(PlacedObject p)
    {
        if (p.Data.Item == "chest" && !p.Storage.IsEmpty()) { Toast("Empty the chest before picking it up."); return false; }
        if (p.Data.Item == "smelter" && (p.Data.SmeltQueue > 0 || p.Data.SmeltDone > 0)) { Toast("Wait until the smelter is finished."); return false; }
        if (!Inv.CanAdd(p.Data.Item)) { Toast("No room in your inventory."); return false; }
        S.MapStateFor(Map.Id).Placed.Remove(p.Data);
        Map.Placed.Remove(p.Cell);
        Map.Blocked.Remove(p.Cell);
        Map.Interactables.Remove(p);
        p.QueueFree();
        Inv.Add(p.Data.Item);
        Audio.I.Play("sfx_pickup");
        return true;
    }

    public void SaveGame()
    {
        if (S == null || Player == null) return;
        S.Inventory = Inv.ToList();
        // while sleeping / changing maps, save the bed position so Continue wakes you up at home
        var pos = Transitioning ? FarmBed : Player.GlobalPosition;
        S.PlayerX = pos.X; S.PlayerY = pos.Y;
        SaveSystem.Save(S);
    }
}
