# Better Junker QoL / 废料客工具优化

![Workshop cover showing the three Junker tools and their full packs of 20.](preview.png)

- **Auto-pack materials.** Each Junker tool you own packs matching materials from your inventory and the counter. While selling, your counter items stay loose. Materials you buy still pack automatically.\
  **自动打包。**废料客工具会自动打包物品栏和柜台上的对应材料。出售时，柜台上待售的材料不会被打包，买下的材料仍会自动打包。

  ![Three pieces of scrap metal on the counter and three in inventory become one block of six in the Scrap Compactor.](01-auto-pack.png)

- **Unload at 20.** Full packs go to storage first, then your counter. While scavenging, they go to your backpack. If there’s no room, they stay in the tool.\
  **满 20 自动移出。**店里先放主物品栏，放不下再放到己方柜台。拾荒时放进背包。没地方放就留在工具里。

  ![An arrow leads from the emptied Wire Spooler to the full spool in storage. The labels explain the counter fallback and backpack destination.](02-unload.png)

- **See the count.** The number on each pack updates as you use it and turns green at 20.\
  **实时数量角标。**每个压块右下角显示当前数量，满 20 时由灰色变绿。

  ![One more wire changes the gray 19 to a green 20.](03-count.png)

- **Shift + slot number.** In the shop, press **Shift+1** to open the tool in toolbox slot 1. It works with the toolbox closed, too.\
  **Shift + 槽位数字。**店内按 **Shift+1** 即可打开工具箱 1 号槽里工具的储物格。无需先打开工具箱。

  ![Shift+1 opens the Scrap Compactor’s six-by-three grid from toolbox slot 1.](04-shift.png)

## Settings / 功能设置

In the Mods menu, select Better Junker QoL and click the gear. Switch auto-packing, unloading at 20, pack counts and Shift + slot shortcuts on or off independently. Click Apply to save your choices across all saves.\
在模组菜单中选中 Better Junker QoL，点击齿轮，即可分别开关自动打包、满 20 自动移出、数量角标和 Shift + 槽位快捷键。点击「应用」后，设置对所有存档生效。

![Better Junker QoL settings for auto-packing, unloading, count badges and toolbox shortcuts.](05-junker-settings.png)

## Compatibility / 兼容性

With [Store QoL Upgrade Suite](https://steamcommunity.com/sharedfiles/filedetails/?id=3832013611), leave your backpack on the wall hook and your tools in the toolbox inside it. They still pack bulk purchases and materials from dismantling ruined machines in the shop.

使用[店铺便捷升级](https://steamcommunity.com/sharedfiles/filedetails/?id=3832013611)时，可以把工具箱放进背包，再把背包挂到墙上。店里批量买下的材料和拆解废旧机器掉落的材料，仍会自动打包到对应的工具里。

[GitHub (MIT)](https://github.com/stanley50z/better-junker-qol) · Badge design / 角标设计参考 [Compacted Stack Badge](https://steamcommunity.com/sharedfiles/filedetails/?id=3856169318) by Liquid Bear

## My other mods / 我的其他模组

- [Cross-Tab Hoppers / 跨页料斗](https://steamcommunity.com/sharedfiles/filedetails/?id=3854637658)\
  Move items across all tabs in a container. / 让料斗跨页取放物品。
- [Better Phonebook / 电话簿优化](https://steamcommunity.com/sharedfiles/filedetails/?id=3856703445)\
  Skip the ringing and set up automatic orders. / 跳过响铃，按需开启自动订货。
- [Drag Batteries from Chargers / 直接从充能器拖出电池](https://steamcommunity.com/sharedfiles/filedetails/?id=3858062919)\
  Take one battery without opening the charger. / 无需打开充能器就能取出一节电池。
- [Better Counter / 卖货优化](https://steamcommunity.com/sharedfiles/filedetails/?id=3858717094)\
  Fill the counter for a buyer in one click. / 一键为顾客上架。

---

<details>
<summary>Author notes for the published Workshop item</summary>

Update [Better Junker QoL on the Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3856495532) using app ID `4348910` and published file ID `3856495532`. The 1280×720 [cover](preview.png) and four annotated images use screenshots from a disposable run on 1.0.1.5 with the Simplified Chinese interface. Game content in the screenshots belongs to its owners and is outside the mod’s MIT license.

Steam hosts five numbered PNGs in the Workshop gallery. The [description](description.bbcode) uses the first four under the feature bullets and the fifth under Settings. The settings screenshot shows the in-game Mods menu on version 1.0.4. After replacing an image, verify its URL in the description and check the signed-out page.

Suggested tags are `Mod`, `Quality of Life`, `Gameplay`, `Automation` and `Storage`.

### Version 1.0.4 change note

1.0.4 - Added separate switches for auto-packing, unloading at 20, pack counts and Shift + slot shortcuts. 新增独立开关，可分别控制自动打包、满 20 自动移出、数量角标和 Shift + 槽位快捷键。

### Release checks

- Stage only `BetterJunkerQoL.dll` and [manifest.xml](../../manifest.xml). Check `mod-scan better_junker_qol` for a matching game version and no flags or capabilities.
- From the mods library root, use `python tools/workshop.py 3856495532` for [Better Junker QoL](https://steamcommunity.com/sharedfiles/filedetails/?id=3856495532). Pass the staged folder to `--content` and the release summary to `--note`. Review the preview before adding `--submit`. Run again with only the ID and `--verify <folder>` to check the download.
- The in-game title remains **Better Junker QoL**. The five inline images are separate from the Workshop cover.

</details>
