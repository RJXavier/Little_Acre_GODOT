# Little Acre

**A cozy top-down farming game demo built with Godot 4 and C#.**
Till the soil, plant seasonal crops, water them every day, chop trees, mine ore, craft, and sell your harvest in town, then go to bed and do it all again.

![Gameplay: walking to the field, tilling, planting and watering](docs/gameplay.gif)

> Little Acre started as an unfinished Unity prototype. It was ported to **Godot 4.3 (.NET)**, the prototype's bugs were fixed, and the full farming loop was added: calendar, seasons, weather, sleeping, watering, an economy with a shop and shipping bin, saving, and menus.

---

## Contents

- [Play the demo](#play-the-demo)
- [Features](#features)
- [Controls](#controls)
- [How the game works](#how-the-game-works)
- [Screenshots](#screenshots)
- [Tools & tech](#tools--tech)
- [Project structure](#project-structure)
- [Building from source](#building-from-source)
- [Automated tests & screenshots](#automated-tests--screenshots)
- [Extending the game](#extending-the-game)
- [Origins: from the Unity prototype](#origins-from-the-unity-prototype)
- [Credits & licenses](#credits--licenses)
- [Roadmap](#roadmap)

---

## Play the demo

1. Download **`LittleAcre-v0.1.0-windows-x64.zip`** from the [Releases](../../releases) page.
2. Unzip it anywhere and run **`LittleAcre.exe`**. Keep the `data_LittleAcre_windows_x86_64` folder next to the exe; it contains the bundled .NET runtime, so nothing else needs to be installed.
3. Windows SmartScreen may warn about an unsigned app. Click **More info → Run anyway**.

Requirements: Windows 10/11 64-bit and any GPU with OpenGL 3.3 (the game uses Godot's *Compatibility* renderer, so it also runs on older laptops).

Save file location: `%APPDATA%\Godot\app_userdata\Little Acre\savegame.json`

---

## Features

### Farming
- **Till → plant → water → harvest.** Use the Hoe on the brown field, plant seeds, water them, and harvest when they're ripe.
- **Crops grow only on days they were watered.** Dry soil and watered soil look different, so you can see what still needs water.
- **6 crops across 3 seasons**, each with 5 growth sprites (planted mound → sprouts → mature). Peppers regrow after harvest.
- **Seasons matter.** You can only plant in-season seeds, and crops wither when the season changes.
- **Rain** waters every crop for you.
- Harvests have a 20% chance of a bonus item.

### World & resources
- **Two hand-built areas.** *Little Acre Farm* (farmhouse, field, pond, quarry corner) and *Willow Town* (town square, fountain, general store), joined by a road with fade transitions.
- **Trees** take 4 axe hits and drop 4–6 Wood. They leave a **stump that regrows** one stage per day, using the original growth sprites.
- **Rocks and iron ore** break with the Pickaxe. Broken rocks have a 30% chance to respawn each night.
- **Pond.** Refill the Watering Can (40 uses).

### Economy
- **Shipping bin** by the farmhouse. Drop items in and they're sold overnight, with an end-of-day report.
- **Willow General Store** (Theo). Buy seeds that are in season, or sell anything directly.
- Start with 500g. Money, total earnings and crops harvested are tracked.

### Crafting & machines
- **Crafting menu** with live "have / need" counts: Chest (10 Wood), Stone Pile (5 Stone), Smelter (15 Stone + 5 Wood).
- **Placeable objects** go on your farm. Hit one with the Pickaxe or Axe to pick it up again.
- **Chest.** 18 slots of storage. Shift-click moves whole stacks.
- **Smelter.** Turns Iron Ore into Iron Ingots (1 in-game hour each, queue up to 10, animated while working, keeps running overnight and while you're in town).

### Time, energy & days
- **Clock** runs from 6:00 am to 2:00 am; 10 in-game minutes pass every 7 real seconds. Time pauses while menus are open.
- **Day/night lighting** fades through dusk into night, and rainy days are greyer.
- **Calendar.** 4 seasons × 28 days, with weekdays and years.
- **Energy.** Each tool use costs 2. At 0 you walk slowly and can't use tools. **Eat crops** (F) to recover energy.
- **Sleep** at the farmhouse door to end the day and save. Stay up past 2:00 am and you pass out, losing 10% of your money (max 200g) and starting the next day with half energy.

### Characters & dialogue
- **Aria the bard** wanders the town square. Her lines change with the season, the weather and how many crops you've harvested.
- **Theo the shopkeeper** greets you and opens the shop.
- Typewriter-style dialogue box with portraits. The first click finishes the line, the next click advances.

### UI & quality of life
- Inventory (36 slots) with a 12-slot toolbar, **drag & drop**, stack splitting, item tooltips with sell prices, and dropping items on the ground.
- HUD: date, time, weather, money, energy bar, water meter on the watering can, toast notifications, and context prompts ("[E] Talk to Aria").
- Mouse **or** keyboard targeting. The highlighted tile follows the mouse when it's within reach, otherwise the tile you're facing.
- Title screen, pause menu, controls screen, **save / continue**, mute toggle.

---

## Controls

| Key | Action |
|---|---|
| **WASD** / Arrow keys | Move |
| **Left click** / **Space** | Use the selected tool or seed on the highlighted tile |
| **Right click** / **E** | Interact: harvest, talk, open chest, shop, shipping bin, sleep |
| **1–9, 0, -, =** / Mouse wheel | Select toolbar slot |
| **F** | Eat the selected crop |
| **Tab** / **I** | Inventory & crafting |
| **Esc** | Pause menu (save, controls, quit) / close window |
| **M** | Mute / unmute |

---

## How the game works

### The daily loop
```
 wake up 6:00 am ──► water crops ──► harvest ripe crops ──► ship / sell them
        ▲                                                         │
        │            chop trees, mine rocks, craft, smelt ◄────────┘
        │                                                         │
   overnight:  sell shipping bin · crops grow · trees regrow · weather rolls · autosave
        ▲                                                         │
        └──────────────────────── go to bed ◄─────────────────────┘
```

### Crops

| Crop | Season | Days to grow | Seed price | Sell price | Energy when eaten |
|---|---|---|---|---|---|
| Potato | Spring | 4 | 20g | 60g | +25 |
| Carrot | Spring | 3 | 15g | 45g | +20 |
| Beet | Spring, Fall | 5 | 25g | 90g | +30 |
| Pepper | Summer | 5 (regrows every 2) | 40g | 50g | +15 |
| Melon | Summer | 8 | 80g | 250g | +45 |
| Pumpkin | Fall | 8 | 100g | 320g | +50 |

A crop's growth counter goes up by one for each night it went to bed **watered**. The sprite stage is `days × 3 / daysToGrow`, plus a "just planted" mound for day 0 and a mature sprite once `days ≥ daysToGrow`. When the season changes, any crop that can't grow in the new season withers. Clear it with the Hoe, or harvest it to remove it.

### Overnight processing (`Game.EndDay`)
1. If you passed out, apply the money penalty.
2. Sell everything in the shipping bin, add it to your money and build the day report.
3. Run smelters forward 8 hours.
4. Advance the calendar (and the season/year if needed). Today's weather becomes yesterday's forecast; each new day has a 22% chance of rain (never in winter).
5. Grow watered crops, wither out-of-season crops, dry all soil (or water it if it's raining).
6. Trees regrow one stage; broken rocks have a 30% respawn chance.
7. Restore energy and autosave.

### Saving
The entire world state lives in one plain C# object graph (`SaveData`): calendar, money, inventory, shipping bin, plus per-map lists of soil tiles, trees/rocks and placed objects (including chest contents and smelter progress). It's written as human-readable JSON with `System.Text.Json`. Maps are rebuilt from this data whenever you enter them, so nothing on the farm is lost while you're in town.

---

## Screenshots

| | |
|---|---|
| ![Title screen](docs/screenshots/01_title.png) | ![The farm in spring](docs/screenshots/02_farm.png) |
| **Title screen** over the live farm | **Spring farm**: watered vs dry soil, crops at every stage, chest, smelter, shipping bin |
| ![Chopping a tree](docs/screenshots/03_chopping.png) | ![Inventory](docs/screenshots/04_inventory.png) |
| **Chopping a tree** leaves a stump that regrows | **Inventory** with toolbar row and stats |
| ![Crafting](docs/screenshots/05_crafting.png) | ![Chest](docs/screenshots/06_chest.png) |
| **Crafting** with have/need counts | **Chest storage** |
| ![Willow Town](docs/screenshots/07_town.png) | ![Dialogue with Aria](docs/screenshots/08_dialogue.png) |
| **Willow Town** square with the general store | **Dialogue** with Aria the bard |
| ![Shop](docs/screenshots/09_shop.png) | ![Evening](docs/screenshots/10_evening.png) |
| **Shop**: buy seasonal seeds, sell anything | **Evening** lighting |
| ![Rain](docs/screenshots/11_rain.png) | ![Day summary](docs/screenshots/12_day_summary.png) |
| **Rainy day**: crops water themselves | **End of day**: shipping report |

---

## Tools & tech

| Area | Used |
|---|---|
| Engine | **Godot 4.3** (.NET edition), *GL Compatibility* renderer |
| Language | **C# 12 on .NET 8** (~3,600 lines across 19 files) |
| Game architecture | Code-built scenes (one `Main.tscn`), `TileMapLayer` tile maps, y-sorted entities, `CharacterBody2D` physics, `Tween`s for juice, `CPUParticles2D` rain, `CanvasModulate` day/night |
| UI | Godot `Control` nodes built in code with a custom `Theme` (parchment & wood style) |
| Saving | `System.Text.Json` → `user://savegame.json` |
| Testing | Headless self-test that plays the core loop (`--selftest`), plus a scripted screenshot/GIF director (`--screenshots`) |
| Art pipeline | **Python + Pillow** (`tools/build_assets.py`) cuts icons, seed packets and soil tiles from the original sprite sheets |
| Audio pipeline | **Python + NumPy + FFmpeg** (`tools/make_audio.py`) synthesises the chiptune music loop and extra SFX |
| Original prototype | Unity 2022.3 (URP 2D, Cinemachine, TextMeshPro); tile maps and sprite slicing were extracted from its scene and `.meta` YAML |

---

## Project structure

```
LittleAcre/
├── project.godot            Godot project settings (1280x720, pixel-art filtering)
├── LittleAcre.csproj / .sln C# project (Godot.NET.Sdk 4.3, net8.0)
├── export_presets.cfg       Windows Desktop export preset
├── scenes/Main.tscn         The only scene: a Node running Game.cs
├── scripts/
│   ├── Core/
│   │   ├── Game.cs          Game root: input map, clock, day cycle, weather, map loading, save
│   │   ├── Database.cs      All items, crops, recipes and shop stock (data-driven)
│   │   ├── Inventory.cs     Slot container with stacking (used by player + chests)
│   │   ├── SaveData.cs      Serializable world state + JSON save/load
│   │   ├── Art.cs           Sprite-sheet regions (tiles, props, characters, crops)
│   │   └── Audio.cs         Pooled SFX + looping music with fade
│   ├── World/
│   │   ├── MapBuilder.cs    Builds the Farm and Town (tiles, props, collisions, NPCs, warps) + dialogue
│   │   ├── WorldMap.cs      A map: tile layers, y-sorted entities, cell lookups
│   │   ├── FarmLand.cs      Tilled soil and crops on the farm
│   │   ├── Player.cs        Movement, animation, targeting, tools, interaction, eating
│   │   ├── Entities.cs      Trees/rocks (ResourceNode), chests/smelters (PlacedObject), pickups
│   │   └── Npc.cs           Wandering, talking villagers
│   ├── UI/                  HUD, inventory/crafting, chest, shipping bin, shop, dialogue, menus
│   └── Dev/                 SelfTest.cs and DemoDirector.cs (automation)
├── assets/
│   ├── sprites/  icons/     Pixel art (sheets from the original project + generated icons)
│   ├── audio/               Music + SFX
│   └── fonts/               Pixelify Sans, Silkscreen (SIL OFL)
├── tools/                   Python asset scripts
└── docs/                    README screenshots and GIF
```

---

## Building from source

**You need:** [Godot 4.3 – .NET edition](https://godotengine.org/download/archive/4.3-stable/) and the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0).

1. Clone the repo and open `project.godot` in Godot 4.3 .NET.
2. Press **Build** (the hammer icon, top-right) once, then **Play** (F5).
3. To make the Windows build: **Project → Export…**, install the export templates if Godot asks, choose **Windows Desktop** and click **Export Project**. The preset writes to `build/windows/LittleAcre.exe`. Zip the exe together with its `data_LittleAcre_windows_x86_64` folder and attach the zip to a GitHub Release.

Command line equivalent:
```bash
godot --headless --import --quit
godot --headless --export-release "Windows Desktop" build/windows/LittleAcre.exe
```

---

## Automated tests & screenshots

```bash
# Plays the core loop headlessly with the real game systems and exits 0 if all 29 checks pass
godot --headless -- --selftest

# Re-captures every screenshot in docs/ plus the GIF frames (needs a display/GPU)
godot -- --screenshots /path/to/output
```

The self-test covers inventory stacking rules, tilling limits, season-locked planting, watered-day growth, harvesting, overnight shipping payouts, crafting, smelter timing, tree regrowth, season change and withering, save/load round-trips, and walking between maps. It passes on Linux and with the exported Windows `.exe` (tested under Wine).

---

## Extending the game

Everything content-related lives in `scripts/Core/Database.cs`.

**Add a crop**: one line in `Db`'s constructor:
```csharp
//      id        name        sheetX days regrow seed sell energy seasons
AddCrop("corn", "Corn", 960, 7, 3, 60, 75, 30, Season.Summer, Season.Fall);
```
This creates the seed item, the produce item and the crop definition. `sheetX` is the column of the crop in `assets/sprites/crops.png`. Add icons named `corn.png` and `corn_seeds.png` to `assets/icons/` (or rerun `tools/build_assets.py`). The shop stocks the seeds automatically in the right seasons.

**Add a crafting recipe**:
```csharp
Recipes.Add(new RecipeDef { OutputId = "chest", Inputs = new[] { ("wood", 10), ("iron_ingot", 1) } });
```

**Edit the maps** in `scripts/World/MapBuilder.cs`. Layouts are plain code (`DirtRect`, `StoneRect`, `AddProp`, tree/rock coordinate lists). Change the game's name in `project.godot` and `UI/Dialogs.cs` (title screen).

---

## Origins: from the Unity prototype

The original project was a Unity 2022.3 prototype with movement, a single test crop, inventory, chests, a smelter and one line of NPC dialogue, but no calendar, economy, saving or menus. During the port to Godot these issues were fixed:

- **Build-breaking `using UnityEditor` lines** in runtime scripts. These don't exist in Godot; all systems were rewritten.
- **Empty stacks never cleared** (`count < 0` instead of `<= 0`) in the inventory and smelter.
- **Smelter lost ore taken from the toolbar.** It always copied from the drag slot.
- **Re-seeding a planted tile** replaced the crop and wasted a seed.
- **Every crop died after ~12 in-game hours** because of an unfinished "damage" timer. Replaced by watering + seasons.
- **Items vanished** when picked up with a full inventory, and dropped items expired after 10 seconds.
- **Debug keys** (1–4 damaged/healed the player) and a reversed "max/current" status bar.
- **The only crop yielded Seeds.** Every crop now has its own produce item.
- Sprite slicing, animation frames, the dirt autotile and item data were **extracted from the Unity `.meta`/scene YAML** so the port keeps the original look. The original scenes were small test areas, so the Farm and Town were redrawn with the same tileset.

---

## Credits & licenses

- **Code:** written for this project. Choose a license (e.g. MIT) before publishing.
- **Pixel art:** sprite sheets come from the original Unity project. The tileset, characters and objects appear to be ArMM1998's *Zelda-like tilesets and sprites* (OpenGameArt). The farmer, bard, crop, ore and furnace sheets come from other free asset packs used in the prototype. **Check each pack's license and credit its author before publishing.**
- **Sound effects:** axe, chest, mining, hoe and seed sounds come from the original project; verify their licenses. The coin, pickup, water, UI, sleep and error sounds were synthesised for this demo.
- **Music:** "music_farm.ogg" is an original chiptune loop generated by `tools/make_audio.py`.
- **Fonts:** [Pixelify Sans](https://fonts.google.com/specimen/Pixelify+Sans) and [Silkscreen](https://fonts.google.com/specimen/Silkscreen), SIL Open Font License (license files in `assets/fonts/`).
- Built with the [Godot Engine](https://godotengine.org) (MIT).

---

## Roadmap

- Farmhouse interior and furniture
- More villagers with schedules, gifts and friendship
- Tool upgrades (using Iron Ingots), sprinklers, fertiliser
- Animals and a barn, fishing at the pond
- Winter activities, festivals
- Gamepad support, settings menu (volume, window mode), more save slots
