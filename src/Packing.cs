using System.Collections.Generic;
using Pack = MaterialCompactorHelper;

namespace BetterJunkerQoL;

// Take a snapshot after each inventory change so moves never modify a live enumeration.
internal sealed class Packing
{
    private readonly List<GameItem> tools = new();
    private readonly GameGridInventory storage;
    private readonly GameGridInventory counter;
    private readonly GameGridInventory frontCounter;
    private readonly GameGridInventory backpack;

    // Only the equipped bag is a destination. The other after-hours grids include the ground.
    private static GameGridInventory BackpackGrid(EmporiumEntry shop) =>
        shop.afterhourPocketSlotInvBackpack?.childItem?.contentWindow?.childElement as GameGridInventory;

    // Removing any item from a destination can open space for a waiting block.
    internal static bool IsDestination(EmporiumEntry shop, GameGridInventory grid) =>
        grid == shop.invElement || grid == shop.backInvinvElement || grid == BackpackGrid(shop);

    // Only the tools carried on the trip are available away from the shop.
    internal Packing(EmporiumEntry shop, bool outside)
    {
        if (outside)
        {
            backpack = BackpackGrid(shop);
            FindTools(shop.afterhourWindow);
            return;
        }

        storage = shop.invElement;
        counter = shop.backInvinvElement;
        frontCounter = shop.frontInvinvElement;
        FindTools(storage);
        FindTools(counter);
        FindTools(shop.showcaseElement);
        FindTools(frontCounter);
        // A desk toolbox can be in reach without occupying any of the four store grids.
        if (WindowsHandler.current != null) FindTools(ToolboxHelper.FindToolboxInReach());
    }

    // Include tools inside owned toolboxes and bags, even when their windows are closed.
    private void FindTools(GraphNodeStorage root)
    {
        if (root == null) return;
        foreach (var tool in GraphUtils.FindAllChildrenType<GameItem>(root, IsOwnedTool))
            if (!tools.Contains(tool)) tools.Add(tool);
    }

    private static bool IsOwnedTool(GameItem item) => Pack.KindOfTool(item) != null &&
        !GeneralHelper.IsDisplayOnly(item) && GeneralHelper.IsItemEffectivelyOwned(item);

    // Use the same ordered slots as the game's equip shortcut, including empty positions.
    internal static GameItem ToolInSlot(GameItem toolbox, int slotIndex)
    {
        if (toolbox == null || slotIndex < 0 || slotIndex >= ToolboxHelper.GetUnlockedSlots(toolbox))
            return null;
        var slots = ToolboxHelper.GetToolboxSlots(toolbox);
        var tool = slotIndex < slots.Count ? slots[slotIndex].childItem : null;
        return IsOwnedTool(tool) ? tool : null;
    }

    // Newly created items belong to the producer until absorption succeeds.
    internal bool TryPackNew(GameItem item)
    {
        if (!TryProduce(Pack.KindOfMaterial(item.identifier), item.unitValue)) return false;
        item.Destroy();
        return true;
    }

    // A new machine output has no source slot. The producer handles it normally on failure.
    internal bool TryProduce(Pack.Kind kind, long value)
    {
        foreach (var tool in tools)
        {
            if (tool.identifier == kind.toolId && Pack.TryPackUnit(tool, kind, value))
            {
                Unload(tool);
                return true;
            }
        }
        return false;
    }

    // Leave customer offers and machine inputs alone. A manual withdrawal stays loose until moved.
    internal void Run(GameGridInventory ground, HashSet<GameItem> withdrawn)
    {
        if (tools.Count == 0) return;
        foreach (var tool in tools) Unload(tool);
        PackLoose(storage ?? ground, withdrawn);
        PackLoose(counter, withdrawn);
        // Bulk purchases can leave owned materials on the front counter when the back is full.
        PackLoose(frontCounter, withdrawn);
        foreach (var tool in tools) PackLoose(Pack.GetGrid(tool), withdrawn);
        foreach (var tool in tools) Unload(tool);
    }

    // TryAbsorb destroys the source only after the game has accepted its value and unit.
    private void PackLoose(GameGridInventory grid, HashSet<GameItem> withdrawn)
    {
        if (grid == null) return;
        foreach (var item in grid.childItems)
        {
            var kind = Pack.KindOfMaterial(item.identifier);
            if (kind == null || withdrawn.Contains(item) || !Pack.IsPackable(kind, item)
                || !CanMove(item)) continue;

            foreach (var tool in tools)
            {
                if (tool.identifier != kind.toolId || !Pack.TryAbsorb(tool, item)) continue;
                Unload(tool);
                break;
            }
        }
    }

    // Compacted materials store their count in a tag, separate from the ordinary item stack.
    private static bool CanMove(GameItem item) =>
        item.unitCount == 1 && !ItemPinHelper.IsPinned(item) && item.MayRemove() && item.MaxNumRemove() > 0;

    // On a trip the backpack is the only destination. In the shop the counter takes overflow.
    private void Unload(GameItem tool)
    {
        var destination = backpack ?? storage;
        if (destination == null) return;
        var source = Pack.GetGrid(tool);
        if (source == null) return;
        foreach (var block in source.childItems)
        {
            if (Pack.KindOfCompacted(block)?.toolId != tool.identifier ||
                Pack.GetCount(block) < Pack.MAX_STACK || !GeneralHelper.IsItemEffectivelyOwned(block)
                || !CanMove(block)) continue;

            if (!Move(block, destination) && counter != null) Move(block, counter);
        }
    }

    // Accept a whole block in a vacant slot only. Never merge tagged blocks or use spill routing.
    private static bool Move(GameItem block, GameGridInventory destination)
    {
        var slot = destination?.TryFindOneValidInventorySlot(block, keepOrientation: true);
        if (slot == null || slot.inventory != destination || slot.targetItem != null || !slot.IsValid())
            return false;

        var original = block.GetIncompleteSlotInInventory();
        if (slot.TryAcceptOnce() == 1) return true;
        // TryAcceptOnce can detach before an inventory rejects the insert.
        if (block.parentInventory == null) original.AcceptUnchecked();
        return false;
    }
}
