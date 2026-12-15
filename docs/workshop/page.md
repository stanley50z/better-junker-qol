# Better Junker QoL / 废料客工具优化

![Workshop cover showing the three Junker tools and their full packs of 20.](preview.png)

- **Auto-pack materials.** Each Junker tool you own packs matching materials from your inventory and the counter. A seller’s items stay loose until you buy them.\
  **自动打包。**废料客工具会自动打包物品栏和柜台上的对应材料。卖家的材料买下后才会打包。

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

[GitHub (MIT)](https://github.com/stanley50z/better-junker-qol) · Badge design / 角标设计参考 [Compacted Stack Badge](https://steamcommunity.com/sharedfiles/filedetails/?id=3856169318) by Liquid Bear

---

<details>
<summary>Author notes for the published Workshop item</summary>

Update [Better Junker QoL on the Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3856495532) using app ID `4348910` and published file ID `3856495532`. The 1280×720 [cover](preview.png) and four annotated images use screenshots from a disposable run on 1.0.1.5 with the Simplified Chinese interface. Game content in the screenshots belongs to its owners and is outside the mod’s MIT license.

Steam hosts the four numbered PNGs in the Workshop gallery. The [description](description.bbcode) uses those same images under the four bullets. After replacing an image, verify its URL in the description and check the signed-out page.

Suggested tags are `Mod`, `Quality of Life`, `Gameplay`, `Automation` and `Storage`.

### Version 1.0.2 change note

Press Shift plus the toolbox slot key to open a Junker tool in the shop. Purchased materials now pack on either side of the counter.

在店内按 Shift 加工具箱槽位键即可打开废料客工具的储物格。买下的材料在柜台两侧都能自动打包。

### Release checks

- Stage only `BetterJunkerQoL.dll` and [manifest.xml](../../manifest.xml). Check `mod-scan better_junker_qol` for a matching game version and no flags or capabilities.
- Keep visibility `0` for updates to the public item. Verify the downloaded copy against the staged files. See [Steam’s Workshop implementation guide](https://partner.steamgames.com/doc/features/workshop/implementation) for upload fields.
- The in-game title remains **Better Junker QoL**. The four inline images are separate from the Workshop cover.

</details>
