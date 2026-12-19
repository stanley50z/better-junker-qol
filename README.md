# Better Junker QoL

Junker tools in [Probably Stolen](https://store.steampowered.com/app/4348910/) automatically pack materials and unload full packs at 20 units.

[Subscribe on Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3856495532), enable **Better Junker QoL** in the Mods menu and restart the game. Built against game version 1.0.1.6.

The mod's source code is available under the [MIT License](LICENSE). Game code and assets belong to their respective owners.

## Feature switches

Open **Mods → Better Junker QoL → gear → Features**. Choose the switches you want and press **Apply**. All four start on and apply across saves.

| Switch | When off |
| --- | --- |
| Auto-pack materials | Loose items stay loose. Machines and scavenging use their normal output rules. |
| Unload full packs at 20 | Full packs stay in the tool. You can still pack automatically. |
| Show pack counts | The mod hides its count badges. |
| Open tools with Shift + slot | The game handles toolbox keys as usual. |

You can turn off auto-packing and still unload packs you fill by hand. Turning off a switch leaves items where they are. The game stores the switches in `ModConfigs/better_junker_qol.json` under the diagnostics folder below.

## What changes

Each tool works independently. You can leave it inside a toolbox in your backpack.

| Tool | Materials |
| --- | --- |
| Scrap Compactor | Scrap metal and junk |
| Parts Organizer | Common electronics and metal screws |
| Wire Spooler | Wire and printer filament |

The mod packs eligible loose materials in your inventory, inside the tools and on both sides of the counter. **While selling, your counter items stay loose.** If the customer also sells materials, the tools pack what you buy and leave your offer in place. Normal counter packing resumes on the next inventory change after trading ends.

Bulk purchases and loose materials from dismantling ruined machines go into the matching tools. The mod also handles new recycler and deconstructor output and scavenged materials. Without a matching tool or space in it, machines use their normal output rules. The mod leaves machine inputs, pinned items and stolen loose materials alone. A unit taken out by hand stays loose until you move it or reload.

In the store, a full pack of 20 goes to main storage first, then your side of the counter. **Check the counter before using Sell All.** If neither grid has a free 3×3 space, the pack stays in the tool until you clear space.

While scavenging, each carried tool moves its full packs into your equipped backpack. If you have no backpack or the pack won't fit, the tool keeps it. The mod retries when you equip a backpack or clear a 3×3 space. Any blocks still in your tools follow the store rules when you return.

In the store, hold **Shift** and press a toolbox slot key to open or close that tool’s inventory. For example, put the Scrap Compactor in slot 1 and press **Shift+1** to open its 6×3 grid. The toolbox can stay closed. Pressing **1** alone still equips the tool. The shortcut follows your toolbox key bindings.

The lower-right badge shows the current count in gray and turns green at 20. It follows the design of [Compacted Stack Badge](https://steamcommunity.com/sharedfiles/filedetails/?id=3856169318).

## Compatibility

With [Store QoL Upgrade Suite](https://steamcommunity.com/sharedfiles/filedetails/?id=3832013611), leave your backpack on the wall hook and your tools in the toolbox inside it. They still pack bulk purchases and materials from dismantling ruined machines in the shop. Only tools you take with you work while scavenging.

Turn off **Show pack counts** if another mod draws badges. [Junker Tool Auto Packing](https://steamcommunity.com/sharedfiles/filedetails/?id=3853825805) also routes machine output, and [Auto-Eject Compacted Blocks](https://steamcommunity.com/sharedfiles/filedetails/?id=3854715195) also moves full packs. Turn off the corresponding switch here to let the other mod handle that job.

## Saves and removal

The game saves ordinary packed items, counts, values and locations. Disabling the mod stops automation and removes the shortcuts and badges. It leaves previously packed items where they are. No custom save fields or extra permissions are needed. Disable the mod and restart before removing its folder.

## Build and check

Set `PROBABLY_STOLEN_DIR` to the folder containing the game executable. From this folder, run the following with the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0), which builds the mod and runs the checks.

```sh
dotnet build -c Release
dotnet run --project tests -c Release
```

The build installs only the DLL and manifest into `Mods/BetterJunkerQoL`. Pass `-p:InstallMod=false` to build without installing. The tests inspect the installed copy, so build with installation before testing.

The checks use the game's manifest parser, scanner, grid search, compaction and save routines in a separate process with stand-ins for rendering. The tests use [Harmony 2.4.2 for .NET](https://www.nuget.org/packages/Lib.Harmony/2.4.2) to run the count and machine patches. The mod uses the game's own copy. The tests check all patch signatures, reload an in-memory save after removing the test patches and leave player saves alone.

For a live check, use a disposable save. Put a Scrap Compactor in toolbox slot 1 and close the toolbox. Check that **1** equips it and **Shift+1** opens its inventory. Buy scrap from the counter and check that the count increases only after purchase. Add a 20th unit and check the green badge and destination. Repeat with storage blocked, then both grids blocked. Clear a 3×3 space and confirm the same block moves. Save, disable, restart and reload the copy to verify the pack remains usable.

## Diagnostics

On Windows, open `%USERPROFILE%/AppData/LocalLow/Questing Goose Studio/Probably Stolen/`. Search `Player.log` and `Player-prev.log` for `[Better Junker QoL]` and exception stacks. Inventory processing errors go through the game's mod logger with their stack traces. The loader records its decision in `mod-audit.log`. Preserve these logs before another restart. No separate native dump directory was found on the tested install.
