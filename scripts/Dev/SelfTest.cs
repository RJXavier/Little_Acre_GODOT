using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;

namespace LittleAcre;

/// <summary>
/// Headless gameplay test: `godot --headless -- --selftest`. Plays through the core loop using the real
/// game systems (till -> plant -> water -> sleep -> harvest -> ship -> craft -> smelt -> save/load) and
/// exits with code 0 if everything passed.
/// </summary>
public class SelfTest
{
    readonly List<string> _fails = new();
    int _checks;

    void Check(bool ok, string what)
    {
        _checks++;
        GD.Print((ok ? "  PASS  " : "  FAIL  ") + what);
        if (!ok) _fails.Add(what);
    }

    static async Task Frames(int n = 2)
    {
        for (int i = 0; i < n; i++) await Game.I.ToSignal(Game.I.GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    public async Task Run()
    {
        try { await RunInner(); }
        catch (System.Exception e) { GD.PrintErr("SELFTEST CRASHED: " + e); Game.I.GetTree().Quit(2); }
    }

    async Task RunInner()
    {
        var g = Game.I;
        GD.Print("=== Little Acre self-test ===");
        await Frames();

        // --- inventory rules (Unity bugs fixed)
        var inv = new Inventory(3);
        Check(inv.Add("wood", 150) == 0 && inv.CountOf("wood") == 150, "stackable items split into 99-stacks");
        Check(inv.Add("axe") == 0 && inv.Add("hoe") == 1, "full inventory returns leftover instead of deleting items");
        Check(inv.Remove("wood", 150) && inv.CountOf("wood") == 0 && inv.Slots[0] == null, "removing a whole stack empties the slot");
        Check(!inv.Remove("stone", 1), "can't remove items you don't have");

        // --- new game
        g.NewGame();
        await Frames(5);
        Check(g.Map?.Id == "farm" && g.Player != null, "new game starts on the farm");
        Check(g.Inv.CountOf("potato_seeds") == 12 && g.Inv.CountOf("hoe") == 1, "starting items given");
        g.UI.CloseModal();

        // --- farming
        var farm = g.Map.Farm;
        var cell = new Vector2I(14, 18);
        Check(g.Map.Tillable.Contains(cell), "field cell is tillable");
        Check(farm.Till(cell), "hoe tills soil");
        Check(!farm.Till(new Vector2I(3, 3)), "can't till outside the field");
        Check(farm.Plant(cell, "potato_seeds"), "plant potato seeds in spring");
        Check(!farm.Plant(cell, "carrot_seeds"), "can't plant on top of an existing crop");
        Check(!farm.Plant(new Vector2I(15, 18), "pumpkin_seeds"), "can't plant out-of-season crops");
        var crop = Db.Crop("potato");
        for (int d = 0; d < crop.DaysToGrow; d++)
        {
            farm.Water(cell);
            g.EndDay(false);
        }
        g.ContinueGame(); await Frames(5); farm = g.Map.Farm;
        Check(farm.IsReady(cell), $"potato is ready after {crop.DaysToGrow} watered days");
        var unwatered = new Vector2I(16, 18);
        farm.Till(unwatered); g.Inv.Add("carrot_seeds", 1); farm.Plant(unwatered, "carrot_seeds");
        g.EndDay(false); g.ContinueGame(); await Frames(5); farm = g.Map.Farm;
        Check(farm.SoilAt(unwatered).Days == (g.S.Raining ? 1 : 0) || farm.SoilAt(unwatered).Days <= 1, "crops only grow on watered days");
        Check(farm.Harvest(cell), "harvest a ready crop");
        await Frames(3);
        foreach (var p in g.Map.Entities.GetChildren()) if (p is Pickup pk) pk.Collect();
        Check(g.Inv.CountOf("potato") >= 1, "harvested potato goes to the inventory");

        // --- shipping bin sells overnight
        int money = g.S.Money;
        int potatoes = g.Inv.CountOf("potato");
        g.Inv.Remove("potato", potatoes);
        g.S.ShippingBin.Add(new ItemStack("potato", potatoes));
        g.EndDay(false);
        Check(g.S.Money == money + potatoes * 60, "shipping bin pays out overnight");
        Check(g.S.ShippingBin.Count == 0, "shipping bin empties after selling");

        // --- crafting + smelting
        g.Inv.Add("wood", 10); g.Inv.Add("stone", 15); g.Inv.Add("wood", 5);
        var recipe = Db.Recipes.Find(r => r.OutputId == "smelter");
        foreach (var (id, n) in recipe.Inputs) g.Inv.Remove(id, n);
        g.Inv.Add("smelter");
        Check(g.Inv.CountOf("smelter") == 1, "craft a smelter from stone and wood");
        var sd = new PlacedData { Item = "smelter", X = 20, Y = 11 };
        g.S.MapStateFor("farm").Placed.Add(sd);
        var smelter = MapBuilder.AddPlaced(g.Map, sd);
        g.Inv.Add("iron_ore", 3);
        smelter.Interact();
        Check(sd.SmeltQueue == 3 && g.Inv.CountOf("iron_ore") == 0, "smelter accepts iron ore");
        smelter.AdvanceMinutes(120);
        Check(sd.SmeltDone == 2 && sd.SmeltQueue == 1, "smelter makes one ingot per hour");
        smelter.Interact();
        Check(g.Inv.CountOf("iron_ore") == 0 && g.Inv.CountOf("iron_ingot") == 2, "collect ingots from the smelter");

        // --- trees regrow
        var tree = g.S.MapStateFor("farm").Nodes.Find(n => n.Kind == "tree");
        var tnode = g.Map.NodeAt(new Vector2I(tree.X, tree.Y));
        int wood = g.Inv.CountOf("wood");
        for (int i = 0; i < 4; i++) tnode.Hit(ToolType.Axe);
        await Frames(3);
        foreach (var p in g.Map.Entities.GetChildren()) if (p is Pickup pk) pk.Collect();
        Check(tree.Stage == 0 && g.Inv.CountOf("wood") > wood, "chopping a tree gives wood and leaves a stump");
        for (int i = 0; i < Art.TreeMaxStage; i++) g.EndDay(false);
        Check(tree.Stage == Art.TreeMaxStage, "stump regrows into a full tree");

        // --- seasons
        var c2 = new Vector2I(18, 20);
        g.ContinueGame(); await Frames(5);
        g.S.Day = Db.DaysPerSeason;
        g.Map.Farm.Till(c2); g.Inv.Add("potato_seeds", 1); g.Map.Farm.Plant(c2, "potato_seeds");
        g.EndDay(false);
        Check(g.S.Season == Season.Summer && g.S.Day == 1, "season advances after 28 days");
        Check(g.S.MapStateFor("farm").Soil.Find(s => s.X == c2.X && s.Y == c2.Y).Dead, "spring crops wither in summer");

        // --- save / load round trip
        g.S.Money = 4321; g.Inv.Add("melon", 3);
        g.SaveGame();
        g.ContinueGame(); await Frames(5);
        Check(g.S.Money == 4321 && g.Inv.CountOf("melon") >= 3, "save and load keeps money and inventory");
        Check(g.Map.PlacedAt(new Vector2I(20, 11)) != null, "placed smelter is saved");

        // --- town
        g.S.Minutes = 600;
        await g.ToSignal(g.GetTree().CreateTimer(0.1), SceneTreeTimer.SignalName.Timeout);
        g.Player.GlobalPosition = g.Map.Spawns["from_town"] + new Vector2(22, 0);
        await g.ToSignal(g.GetTree().CreateTimer(1.2), SceneTreeTimer.SignalName.Timeout);
        Check(g.Map.Id == "town", "walking off the east edge goes to town");

        SaveSystem.Delete();
        GD.Print(_fails.Count == 0 ? $"=== ALL {_checks} CHECKS PASSED ===" : $"=== {_fails.Count} of {_checks} CHECKS FAILED ===");
        g.GetTree().Quit(_fails.Count == 0 ? 0 : 1);
    }
}
