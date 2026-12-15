using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using Pack = MaterialCompactorHelper;

namespace BetterJunkerQoL;

// The loader applies these patches before Init. Wait for a playable run before moving anything.
[HarmonyPatch]
public sealed class ModEntry : IMod
{
    private static ModLog log;
    private static readonly HashSet<GameItem> withdrawn = new();
    private static Packing production;
    private static bool ready, pending, takingOne;
    private static bool Outside => MapUIManager.Instance != null && MapUIManager.Instance.isOutside;

    public void Init(ModManifest manifest) => log = new ModLog(manifest);

    public void OnEnable()
    {
        ModHook.OnGameLoadedInit += ResetRun;
        ModHook.OnGameLoadedLate += StartRun;
        ModHook.OnNewGameStarted += NewRun;
        ModHook.OnReturningStoreLate += Schedule;
        ModHook.OnAfterhourArriveLate += Arrived;
        log.Log($"Enabled on {ModHelper.GetGameVersion()}");
    }

    public void OnDisable()
    {
        ModHook.OnGameLoadedInit -= ResetRun;
        ModHook.OnGameLoadedLate -= StartRun;
        ModHook.OnNewGameStarted -= NewRun;
        ModHook.OnReturningStoreLate -= Schedule;
        ModHook.OnAfterhourArriveLate -= Arrived;
        ResetRun();
        Badges.Clear();
        log.Log("Disabled");
    }

    // Discard the last run's item references before a save starts restoring inventories.
    private static void ResetRun()
    {
        ready = pending = takingOne = false;
        production = null;
        withdrawn.Clear();
    }

    private static void NewRun(string _) => StartRun();
    private static void Arrived(string _) => Schedule();
    private static void StartRun()
    {
        ResetRun();
        ready = pending = true;
    }

    // A hand-packed block can fill up without being added to a grid.
    [HarmonyPostfix, HarmonyPatch(typeof(Pack), "SetCount")]
    private static void Schedule() => pending = true;

    // Let players take individual units out for recipes without packing them straight back up.
    [HarmonyPrefix, HarmonyPatch(typeof(Pack), nameof(Pack.TakeOneOut))]
    private static void BeforeTake() => takingOne = true;

    [HarmonyFinalizer, HarmonyPatch(typeof(Pack), nameof(Pack.TakeOneOut))]
    private static void AfterTake() => takingOne = false;

    // Finish the game's transfer first. One pass handles the whole batch, including purchases.
    [HarmonyPostfix, HarmonyPatch(typeof(GameGridInventory), nameof(GameGridInventory.UncheckedAccept))]
    private static void Added(GameItem item, bool __result)
    {
        if (!ready || !__result) return;
        if (item.contentWindow != null) production = null;
        var loose = Pack.KindOfMaterial(item.identifier) != null;
        if (takingOne && loose) withdrawn.Add(item);
        if (item.contentWindow != null || loose || Pack.KindOfCompacted(item) != null) Schedule();
    }

    // A free slot may let a previously blocked pack leave the tool.
    [HarmonyPostfix, HarmonyPatch(typeof(GameGridInventory), nameof(GameGridInventory.Expel))]
    private static void Removed(GameGridInventory __instance, GameItem item, bool __result)
    {
        if (!ready || !__result) return;
        withdrawn.Remove(item);
        if (item.contentWindow != null) production = null;
        var shop = EmporiumEntry.Instance;
        if (shop != null && (Packing.IsDestination(shop, __instance) || Pack.KindOfCompacted(item) != null))
            Schedule();
    }

    // A whole toolbox can change hands between units of machine output.
    [HarmonyPostfix, HarmonyPatch(typeof(GameSlotInventory), nameof(GameSlotInventory.UncheckedAccept))]
    private static void Slotted(GameItem item, bool __result)
    {
        if (ready && __result && item.contentWindow != null) ToolsChanged();
    }

    [HarmonyPostfix, HarmonyPatch(typeof(GameSlotInventory), nameof(GameSlotInventory.Expel))]
    private static void Unslotted(GameItem item, bool __result) => Slotted(item, __result);

    [HarmonyPostfix, HarmonyPatch(typeof(GeneralHelper), nameof(GeneralHelper.SetItemOwned))]
    private static void OwnershipChanged(GameItem item)
    {
        if (ready && item.parentInventory != null) ToolsChanged();
    }

    private static void ToolsChanged()
    {
        production = null;
        Schedule();
    }

    // Search nested containers once per burst of output, not once for each loose unit.
    private static Packing Production => production ??= new Packing(EmporiumEntry.Instance, false);

    // The deconstructor normally packs directly into its output grid. Preserve that fallback.
    [HarmonyPrefix, HarmonyPatch(typeof(DeconstructorHelper), "TryPack")]
    private static bool Deconstructed(Pack.Kind kind, long unitValue, ref bool __result)
    {
        if (!ready || Outside || !Production.TryProduce(kind, unitValue))
            return true;
        __result = true;
        return false;
    }

    // Recycler outputs are still loose here, before the normal output and hopper routing.
    [HarmonyPrefix, HarmonyPatch(typeof(RecyclerHelper), "PlaceMade")]
    private static bool Recycled(GameItem made)
    {
        if (!ready || Outside || !CanPackNew(made)) return true;
        return !Production.TryPackNew(made);
    }

    // Scavenging records the original finds here, just before placing them on the ground.
    [HarmonyPostfix, HarmonyPatch(typeof(RunStats), nameof(RunStats.OnScavengedItems))]
    private static void Scavenged(List<GameItem> items)
    {
        if (!ready || !Outside || items == null) return;
        var packing = new Packing(EmporiumEntry.Instance, true);
        items.RemoveAll(item => CanPackNew(item) && packing.TryPackNew(item));
    }

    private static bool CanPackNew(GameItem item) =>
        item != null && item.parentInventory == null && item.unitCount == 1 &&
        Pack.IsPackable(Pack.KindOfMaterial(item.identifier), item);

    // Wait until an in-flight drag ends before changing its source or target.
    [HarmonyPostfix, HarmonyPatch(typeof(StoreUIManager), "Update")]
    private static void Update()
    {
        production = null;
        if (!ready || !pending || EmporiumEntry.Instance == null ||
            (ItemMouseDragHandler.current != null && ItemMouseDragHandler.current.IsDraggingItem) ||
            (ItemMultiSelectHandler.current != null && ItemMultiSelectHandler.current.IsGroupDragging)) return;
        pending = false;
        try
        {
            var shop = EmporiumEntry.Instance;
            new Packing(shop, Outside).Run(shop.afterhourInventory, withdrawn);
        }
        catch (Exception error)
        {
            log.Error(error);
        }
    }

    // Run after toolbox selectors have established which box owns this slot (including Store QoL).
    [HarmonyPriority(Priority.Last)]
    [HarmonyPrefix, HarmonyPatch(typeof(ToolboxHelper), nameof(ToolboxHelper.TryToggleEquipSlot))]
    private static bool OpenToolboxSlot(int slotIndex)
    {
        if (!ready || Outside || PlayerStore.Instance.playerLocation != PlayerStore.PlayerLocation.IN_STORE ||
            (!Input.GetKey(KeyCode.LeftShift) && !Input.GetKey(KeyCode.RightShift))) return true;

        var tool = Packing.ToolInSlot(ToolboxHelper.FindToolboxInReach(), slotIndex);
        if (tool?.contentWindow == null) return true;
        ItemSelectHandler.current.EndSelect();
        if (tool.contentWindow.IsVisible()) tool.CloseContentWindow();
        else ItemMouseDoubleClickHandler.current.OpenContentAction(tool, Input.mousePosition);
        return false;
    }
}
