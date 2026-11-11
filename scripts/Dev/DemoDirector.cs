using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace LittleAcre;

/// <summary>
/// Stages scenes and captures the README screenshots + a gameplay GIF (frames):
/// `godot -- --screenshots &lt;output dir&gt;` (needs a display; not headless).
/// The GIF part drives the real player with simulated key presses.
/// </summary>
public class DemoDirector
{
    string _dir;
    Game G => Game.I;
    bool _recording;
    readonly List<Image> _frames = new();

    async Task Wait(double s) => await G.ToSignal(G.GetTree().CreateTimer(s), SceneTreeTimer.SignalName.Timeout);
    async Task Frames(int n)
    {
        for (int i = 0; i < n; i++) await G.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
    }

    async Task Shot(string name)
    {
        await Frames(3);
        G.GetViewport().GetTexture().GetImage().SavePng($"{_dir}/{name}.png");
        GD.Print("saved " + name);
    }

    async Task RecordLoop()
    {
        int f = 0;
        while (_recording)
        {
            await Frames(1);
            if (++f % 3 != 0) continue;
            var img = G.GetViewport().GetTexture().GetImage();
            img.Resize(800, 450, Image.Interpolation.Bilinear);
            _frames.Add(img);
        }
    }

    void Place(Vector2 pos, Vector2 facing)
    {
        G.Player.GlobalPosition = pos;
        G.Player.Facing = facing;
        G.Player.SnapCamera();
    }

    void WarpMouse(Vector2 worldPos) => G.GetViewport().WarpMouse(G.GetViewport().GetCanvasTransform() * worldPos);

    static void Tap(string action)
    {
        Input.ParseInputEvent(new InputEventAction { Action = action, Pressed = true });
        Input.ParseInputEvent(new InputEventAction { Action = action, Pressed = false });
    }

    async Task Walk(string action, double seconds)
    {
        Input.ActionPress(action);
        await Wait(seconds);
        Input.ActionRelease(action);
        await Wait(0.05);
    }

    public async Task Run(string[] args)
    {
        try { await RunInner(args); }
        catch (System.Exception e) { GD.PrintErr("DEMO CRASHED: " + e); Game.I.GetTree().Quit(2); }
    }

    async Task RunInner(string[] args)
    {
        int i = System.Array.IndexOf(args, "--screenshots");
        _dir = i + 1 < args.Length ? args[i + 1] : "user://screenshots";
        DirAccess.MakeDirRecursiveAbsolute(_dir);
        DirAccess.MakeDirRecursiveAbsolute(_dir + "/gif");
        SaveSystem.Delete();
        await Wait(0.3);

        // 1. title screen
        G.ShowTitle();
        await Wait(1.6);
        await Shot("01_title");

        // 2. GIF: a real play session on day 1 - walk to the field, till, plant, water
        G.NewGame();
        await Wait(1.0);
        G.GetViewport().WarpMouse(new Vector2(5, 5));
        _recording = true;
        _ = RecordLoop();
        await Wait(0.6);
        await Walk("move_right", 0.88);
        await Walk("move_down", 0.42);
        for (int k = 0; k < 4; k++)
        {
            G.SelectSlot(0); await Wait(0.15); Tap("use_tool"); await Wait(0.45);   // hoe
            G.SelectSlot(4); await Wait(0.15); Tap("use_tool"); await Wait(0.35);   // potato seeds
            G.SelectSlot(1); await Wait(0.15); Tap("use_tool"); await Wait(0.45);   // watering can
            if (k < 3) { await Walk("move_right", 0.2); await Walk("move_down", 0.02); }
        }
        await Walk("move_up", 0.3);
        await Wait(0.6);
        _recording = false;
        await Frames(2);
        for (int f = 0; f < _frames.Count; f++) _frames[f].SavePng($"{_dir}/gif/{f:000}.png");
        GD.Print($"saved {_frames.Count} gif frames");

        // 3. a farm in the middle of spring
        var s = G.S;
        s.Day = 9; s.Money = 1840; s.Energy = 72; s.Water = 31; s.Minutes = 9 * 60 + 30; s.TotalEarned = 2310; s.CropsHarvested = 46;
        G.Inv.FromList(null);
        foreach (var (id, n) in new (string, int)[] { ("hoe", 1), ("watering_can", 1), ("axe", 1), ("pickaxe", 1), ("potato_seeds", 9), ("carrot_seeds", 14), ("beet_seeds", 6), ("potato", 7), ("wood", 38), ("stone", 21), ("iron_ingot", 2), ("chest", 1), ("carrot", 12), ("iron_ore", 4), ("beet", 3) })
            G.Inv.Add(id, n);
        var farm = G.Map.Farm;
        string[] rows = { "potato", "carrot", "beet", "potato", "carrot", "beet" };
        for (int y = 16; y <= 21; y++)
            for (int x = 11; x <= 22; x++)
            {
                var c = new Vector2I(x, y);
                farm.Till(c);
                var crop = rows[y - 16];
                farm.ClearCrop(c);
                farm.Plant(c, crop + "_seeds");
                var soil = farm.SoilAt(c);
                soil.Days = Mathf.Clamp((x - 11) / 2 - (y % 2), 0, Db.Crop(crop).DaysToGrow);
                soil.Watered = x < 17;
                farm.RefreshCell(c);
            }
        var chest = new PlacedData { Item = "chest", X = 12, Y = 12, Contents = new() { new ItemStack("wood", 40), new ItemStack("stone", 25), new ItemStack("melon_seeds", 5), new ItemStack("iron_ingot", 3) } };
        var smelter = new PlacedData { Item = "smelter", X = 15, Y = 12, SmeltQueue = 3, SmeltMinutes = 40 };
        s.MapStateFor("farm").Placed.Add(chest); s.MapStateFor("farm").Placed.Add(smelter);
        MapBuilder.AddPlaced(G.Map, chest); MapBuilder.AddPlaced(G.Map, smelter);
        s.ShippingBin.Add(new ItemStack("potato", 15)); s.ShippingBin.Add(new ItemStack("carrot", 20));
        s.SelectedSlot = 1;
        Place(new Vector2(23.5f * 16, 19.6f * 16), Vector2.Left);
        await Wait(0.3);
        WarpMouse(new Vector2(22.5f * 16, 19.5f * 16));
        await Wait(1.0);
        await Shot("02_farm");

        // 4. chopping a tree: wood pops out
        s.SelectedSlot = 2;
        Place(new Vector2(23.5f * 16, 11.3f * 16), Vector2.Up);
        await Wait(0.6);
        WarpMouse(new Vector2(23.5f * 16, 9.6f * 16));
        await Wait(0.3);
        for (int k = 0; k < 3; k++) { G.Player.UseSelected(); await Wait(0.4); }
        G.Player.UseSelected();
        await Wait(0.12);
        await Shot("03_chopping");
        await Wait(1.5);

        // 5. inventory + crafting + chest
        G.UI.OpenInventory();
        await Wait(0.3);
        await Shot("04_inventory");
        G.UI.CloseModal();
        G.UI.OpenInventory(true);
        await Wait(0.3);
        await Shot("05_crafting");
        G.UI.CloseModal();
        var chestObj = G.Map.PlacedAt(new Vector2I(12, 12));
        Place(new Vector2(12.5f * 16, 14.2f * 16), Vector2.Up);
        G.UI.OpenChest(chestObj);
        await Wait(0.3);
        await Shot("06_chest");
        G.UI.CloseModal();

        // 6. town, Aria and the shop
        Place(G.Map.Spawns["from_town"] + new Vector2(22, 0), Vector2.Right);
        await Wait(1.6);
        Place(new Vector2(20.5f * 16, 16.6f * 16), Vector2.Down);
        var aria = G.Map.Interactables.OfType<Npc>().First(n => n.NpcName == "Aria");
        aria.Position = new Vector2(20.5f * 16, 18.8f * 16);
        G.GetViewport().WarpMouse(new Vector2(5, 5));
        await Wait(0.8);
        await Shot("07_town");
        aria.Interact();
        await Wait(2.4);
        await Shot("08_dialogue");
        while (G.UI.Dialogue.Visible) G.UI.Dialogue.Advance();
        Place(new Vector2(18f * 16, 14.2f * 16), Vector2.Up);
        G.UI.OpenShop();
        await Wait(0.4);
        await Shot("09_shop");
        G.UI.CloseModal();

        // 7. evening on the farm
        Place(new Vector2(2, 13.5f * 16 + 8), Vector2.Left);
        await Wait(1.6);
        s.SelectedSlot = 0;
        Place(new Vector2(14 * 16, 15.2f * 16), Vector2.Down);
        s.Minutes = 20 * 60 + 20;
        G.GetViewport().WarpMouse(new Vector2(5, 5));
        await Wait(0.8);
        await Shot("10_evening");

        // 8. rainy day at the pond
        s.Minutes = 11 * 60; s.Raining = true;
        G.UpdateRain();
        Place(new Vector2(30 * 16, 12.5f * 16), Vector2.Right);
        await Wait(1.2);
        await Shot("11_rain");
        s.Raining = false;
        G.UpdateRain();

        // 9. end of day summary
        G.Sleep(false);
        await Wait(2.2);
        await Shot("12_day_summary");

        GD.Print("screenshots done");
        G.GetTree().Quit();
    }
}
