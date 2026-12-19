using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using BetterJunkerQoL;
using HarmonyLib;
using Pack = MaterialCompactorHelper;

var game = Environment.GetEnvironmentVariable("PROBABLY_STOLEN_DIR")!;
var managed = Path.Join(game, "Probably Stolen_Data", "Managed");
var folder = Path.Join(game, "Mods", "BetterJunkerQoL");
AssemblyLoadContext.Default.Resolving += (context, name) =>
{
    var path = Path.Join(name.Name == "BetterJunkerQoL" ? folder : managed, name.Name + ".dll");
    return File.Exists(path) ? context.LoadFromAssemblyPath(path) : null;
};
Checks.Run(folder);

// Exercise the installed game's loader checks and packing code in a separate process.
static class Checks
{
    private static void Check(bool ok, string message)
    {
        if (!ok) throw new Exception(message);
        Console.WriteLine("PASS  " + message);
    }

    public static void Run(string folder)
    {
        var manifest = ModLoader.ParseManifestForTools(folder, out string issue);
        Check(manifest?.ID == "better_junker_qol" && !ModGameVersion.NeedsWarning(manifest.GameVersions),
            $"Manifest on {ModGameVersion.Current} {issue}");
        var dll = Path.Join(folder, manifest.Assemblies.Single());
        // The scene normally supplies the managed assembly names in ModLoader.Awake.
        var managed = Path.GetDirectoryName(typeof(ModLoader).Assembly.Location)!;
        var references = System.IO.Directory.EnumerateFiles(managed, "*.dll", SearchOption.AllDirectories)
            .Select(Path.GetFileNameWithoutExtension);
        var scan = ModScanner.Scan(new[] { dll }, references, folder, localFolder: true);
        Check(!scan.Refused && scan.MethodsScanned > 0 && scan.Capabilities.Count == 0 &&
              scan.Pending.Count == 0 && manifest.Capabilities.Count == 0,
              $"Scanner checked {scan.MethodsScanned} methods, no capabilities or flags {scan.Error} {scan.FormatFindings()}");
        var assembly = typeof(ModEntry).Assembly;
        Check(assembly.Location == dll, "Loaded the scanned binary");
        Check(assembly.GetTypes().Count(t => typeof(IMod).IsAssignableFrom(t)) == 1, "One mod entry");
        var targets = new HashSet<MethodInfo>();
        var harmony = new Harmony("better_junker_qol.tests");
        foreach (var patch in assembly.GetTypes().SelectMany(t => t.GetMethods(BindingFlags.NonPublic | BindingFlags.Static)))
        foreach (var attr in patch.GetCustomAttributes<HarmonyPatch>())
        {
            var target = attr.info.declaringType.GetMethods(BindingFlags.Public | BindingFlags.NonPublic |
                BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly).Single(m => m.Name == attr.info.methodName);
            foreach (var p in patch.GetParameters())
            {
                var expected = p.Name switch
                {
                    "__instance" => target.DeclaringType,
                    "__result" => target.ReturnType,
                    string n when n.StartsWith("___") => target.DeclaringType!.GetField(n[3..],
                        BindingFlags.NonPublic | BindingFlags.Instance)!.FieldType,
                    _ => target.GetParameters().Single(x => x.Name == p.Name).ParameterType
                };
                if ((p.ParameterType.GetElementType() ?? p.ParameterType) != expected)
                    throw new Exception($"Binding mismatch at {target.Name} {p.Name}");
            }
            targets.Add(target);
            // Only managed methods can execute outside the player. Unity engine calls require a scene.
            if ((target.DeclaringType == typeof(Pack) && target.Name == "SetCount") ||
                target.DeclaringType == typeof(DeconstructorHelper) || target.DeclaringType == typeof(RecyclerHelper) ||
                target.DeclaringType == typeof(GeneralHelper) && target.Name == nameof(GeneralHelper.SetItemOwned))
            {
                var method = new HarmonyMethod(patch);
                if (patch.IsDefined(typeof(HarmonyPrefix))) harmony.Patch(target, prefix: method);
                else harmony.Patch(target, postfix: method);
            }
        }
        Check(targets.Count > 0, $"Resolved {targets.Count} game methods and patch bindings");
        Check(harmony.GetPatchedMethods().Count() == 4, "Applied count, ownership, deconstructor and recycler patches");

        // Skip Unity's file paths and JSON while exercising the real settings and callbacks.
        var unity = new Harmony("better_junker_qol.tests.unity");
        foreach (string method in new[] { "Load", "Save" })
            unity.Patch(AccessTools.Method(typeof(ModConfig), method), transpiler: new HarmonyMethod(typeof(Checks), nameof(SkipConfigIO)));
        unity.Patch(AccessTools.Method(typeof(UnityEngine.Debug), "Log", new[] { typeof(object) }),
            prefix: new HarmonyMethod(typeof(Checks), nameof(NoOp)));
        var mod = new ModEntry();
        mod.Init(manifest);
        mod.OnEnable();
        var config = ModConfig.Find(manifest.ID);
        Check(config.Entries.Count == 4 && config.Sections.Single() == "Features" &&
            config.Entries.All(e => e is ConfigEntry<bool> { Value: true } && !e.RequiresRestart),
            "Four enabled feature switches in one Mods menu list");
        UISettings.current = (UISettings)RuntimeHelpers.GetUninitializedObject(typeof(UISettings));
        UISettings.current.gridSize = 16;
        var directory = (Materials)RuntimeHelpers.GetUninitializedObject(typeof(Materials));
        directory.Register();
        CheckFeatures();
        CheckToolbox();
        CheckPurchases();
        CheckSales();
        CheckHookedBag(harmony);
        CheckDiscardedTool();
        foreach (var id in Materials.Ids)
        {
            var kind = Pack.KindOfMaterial(id);
            var shop = Shop();
            var loose = new Item(id) { unitValue = 37 };
            shop.invElement.UncheckedAccept(loose);
            RunStore(shop);
            Check(!loose.Destroyed, id + " stays loose without the matching tool");
            var tool = Tool(shop, kind);
            RunStore(shop);
            var block = tool.Grid.childItems.Single();
            Check(loose.Destroyed && block.unitValue == 37 && Pack.GetCount(block) == 1 &&
                block.identifier == kind.compactedId, id + " packs with its tool alone");
            var producer = new Packing(shop, false);
            for (int i = 1; i < Pack.MAX_STACK; i++)
                if (!producer.TryProduce(kind, 2)) throw new Exception("Producer rejected unit");
            Check(block.parentInventory == shop.invElement && Pack.GetCount(block) == 20 &&
                block.unitValue == 75 && tool.Grid.childItems.Count == 0, id + " fills and moves intact");
        }

        var wire = Pack.KindOfMaterial("wire");
        var store = Shop();
        var spooler = Tool(store, wire);
        var pack = new Packing(store, false);
        var first = Materials.Block(wire, 19);
        spooler.Grid.UncheckedAccept(first);
        store.invElement.SetShape(2, 6);
        pack.TryProduce(wire, 4);
        Check(first.parentInventory == store.backInvinvElement, "No 3x3 storage slot, use counter");
        var second = Materials.Block(wire, 20);
        spooler.Grid.UncheckedAccept(second);
        RunStore(store);
        Check(second.parentInventory == spooler.Grid, "Both full, leave block in tool");
        store.invElement.SetShape(5, 3);
        ((Grid)store.invElement).Reject = true;
        RunStore(store);
        Check(second.parentInventory == spooler.Grid, "Restore source after rejected placement");
        ((Grid)store.invElement).Reject = false;
        RunStore(store);
        Check(second.parentInventory == store.invElement, "Retry after space opens");
        var protectedUnit = new Item("wire");
        store.invElement.UncheckedAccept(protectedUnit);
        pack.Run(null, new() { protectedUnit }, new());
        Check(!protectedUnit.Destroyed, "Manual withdrawal stays loose");
        protectedUnit.EnableTag("STOLEN_TAG");
        RunStore(store);
        Check(!protectedUnit.Destroyed, "Stolen material stays loose");
        var other = new Item("junk");
        store.invElement.UncheckedAccept(other);
        RunStore(store);
        Check(!other.Destroyed, "Wrong tool cannot pack junk");
        GeneralHelper.SetItemOwned(spooler, false);
        var unit = new Item("wire");
        store.invElement.UncheckedAccept(unit);
        RunStore(store);
        Check(!unit.Destroyed, "Unowned tool cannot pack wire");

        var crowded = Shop();
        var closed = Tool(crowded, wire);
        closed.Grid.SetShape(3, 3);
        var blocked = Materials.Block(wire, 20);
        closed.Grid.UncheckedAccept(blocked);
        crowded.invElement.SetShape(2, 5);
        crowded.backInvinvElement.SetShape(2, 5);
        var extra = new Item("wire") { unitValue = 41 };
        crowded.invElement.UncheckedAccept(extra);
        RunStore(crowded);
        Check(!extra.Destroyed && extra.parentInventory == crowded.invElement && extra.unitValue == 41 &&
            blocked.parentInventory == closed.Grid, "Blocked tool leaves extra material in place");
        var spare = Tool(crowded, wire);
        RunStore(crowded);
        Check(extra.Destroyed && spare.Grid.childItems.Single().unitValue == 41, "Use another matching tool with space");

        var nested = Shop();
        var bag = new Item("bag") { Grid = Grid.New(4, 4) };
        bag.Grid.AddParent(bag);
        nested.invElement.UncheckedAccept(bag);
        var inside = Tool(nested, wire);
        nested.invElement.Expel(inside);
        bag.Grid.UncheckedAccept(inside);
        var looseWire = new Item("wire");
        nested.invElement.UncheckedAccept(looseWire);
        GeneralHelper.SetItemOwned(bag, false);
        RunStore(nested);
        Check(!looseWire.Destroyed, "Ignore a tool inside someone else's bag");
        GeneralHelper.SetItemOwned(bag);
        RunStore(nested);
        Check(looseWire.Destroyed && inside.Grid.childItems.Count == 1, "Find a tool inside an owned bag");

        var trip = Shop();
        var carried = Tool(trip, wire);
        trip.afterhourWindow = Window(trip.invElement);
        var full = Materials.Block(wire, 20);
        carried.Grid.UncheckedAccept(full);
        new Packing(trip, true).Run(null, new(), new());
        Check(full.parentInventory == carried.Grid, "No equipped backpack, keep the full block in the tool");
        RunStore(trip);
        Check(full.parentInventory == trip.invElement, "Back at the store, unload carried blocks");

        CheckBackpack();

        var machineShop = Shop();
        var machineTool = Tool(machineShop, wire);
        typeof(EmporiumEntry).GetProperty("Instance")!.SetValue(null, machineShop);
        var entry = assembly.GetTypes().Single(t => typeof(IMod).IsAssignableFrom(t));
        const BindingFlags hidden = BindingFlags.Static | BindingFlags.NonPublic;
        entry.GetMethod("StartRun", hidden)!.Invoke(null, null);
        var output = Grid.New(6, 3);
        var make = typeof(DeconstructorHelper).GetMethod("TryPack", hidden)!;
        make.Invoke(null, new object[] { output, wire, 54L });
        var recycle = typeof(RecyclerHelper).GetMethod("PlaceMade", hidden)!;
        ModEntry.AutoPack.Set(false);
        var looseOutput = new Item("wire");
        recycle.Invoke(null, new object[] { output, looseOutput });
        make.Invoke(null, new object[] { output, wire, 11L });
        Check(looseOutput.parentInventory == output && output.childItems.Count == 2 &&
            Pack.GetCount(machineTool.Grid.childItems.Single()) == 1, "Both machines use normal output with auto-pack off");
        foreach (var item in output.childItems.ToArray()) output.Expel(item);
        ModEntry.AutoPack.Set(true);
        var produced = new Item("wire") { unitValue = 11 };
        recycle.Invoke(null, new object[] { output, produced });
        var saved = machineTool.Grid.childItems.Single();
        Check(produced.Destroyed && saved.unitValue == 65 && Pack.GetCount(saved) == 2 &&
            output.childItems.Count == 0, "Live machine patches route both products to the same tool");
        var unmatched = new Item("junk");
        recycle.Invoke(null, new object[] { output, unmatched });
        Check(unmatched.parentInventory == output && !unmatched.Destroyed, "Unmatched recycler output follows the game");
        output.Expel(unmatched);
        var copy = SaveManager.EncodeNodes(saved);
        copy.Single().OnBeforeSerialize();
        mod.OnDisable();
        harmony.UnpatchAll(harmony.Id);
        Check(!harmony.GetPatchedMethods().Any(), "Removed gameplay patches");
        copy.Single().OnAfterDeserialize();
        var restored = SaveManager.DecodeNodes(copy);
        Check(restored.unitValue == 65 && Pack.GetCount(restored) == 2, "Game reloads a saved pack after unpatching");
        make.Invoke(null, new object[] { output, wire, 54L });
        Check(output.childItems.Count == 1 && Pack.GetCount(saved) == 2, "Unpatched machine uses its original output");
    }

    private static bool NoOp() => false;
    private static IEnumerable<CodeInstruction> SkipConfigIO(IEnumerable<CodeInstruction> instructions) =>
        new[] { new CodeInstruction(System.Reflection.Emit.OpCodes.Ret) };

    // A player can keep manual packing, automatic unloading, or both independently.
    private static void CheckFeatures()
    {
        var shop = Shop();
        var wire = Pack.KindOfMaterial("wire");
        var tool = Tool(shop, wire);
        var block = Materials.Block(wire, 19);
        tool.Grid.UncheckedAccept(block);
        var loose = new Item("wire");
        shop.invElement.UncheckedAccept(loose);
        ModEntry.UnloadFull.Set(false);
        RunStore(shop);
        Check(loose.Destroyed && Pack.GetCount(block) == 20 && block.parentInventory == tool.Grid,
            "Auto-pack still fills a pack when unloading is off");
        ModEntry.AutoPack.Set(false);
        var spare = new Item("wire");
        shop.invElement.UncheckedAccept(spare);
        RunStore(shop);
        Check(!spare.Destroyed && block.parentInventory == tool.Grid, "Both automation switches off leave items alone");
        ModEntry.UnloadFull.Set(true);
        RunStore(shop);
        Check(!spare.Destroyed && block.parentInventory == shop.invElement, "Unload at 20 works without auto-pack");
        ModEntry.AutoPack.Set(true);
        ModEntry.ShowCounts.Set(false);
        var element = (GameItemElement)RuntimeHelpers.GetUninitializedObject(typeof(GameItemElement));
        element.identifier = block.identifier;
        element.modifiedState = block.modifiedState;
        AccessTools.Method(typeof(Badges), "Refresh").Invoke(null, new object[] { element });
        AccessTools.Method(typeof(Badges), "Visibility").Invoke(null, new object[] { element, true });
        var badges = (System.Collections.IDictionary)AccessTools.Field(typeof(Badges), "active").GetValue(null);
        Check(badges.Contains(element) && badges[element] == null, "Hidden counts track packs without drawing a badge after a drag");
        AccessTools.Method(typeof(Badges), "Forget").Invoke(null, new object[] { element });
        ModEntry.SlotShortcut.Set(false);
        AccessTools.Method(typeof(ModEntry), "StartRun").Invoke(null, null);
        Check((bool)AccessTools.Method(typeof(ModEntry), "OpenToolboxSlot").Invoke(null, new object[] { 0 }),
            "Disabled shortcut passes the slot key through to the game");
        RunStore(shop);
        Check(spare.Destroyed && !ModEntry.ShowCounts.Value, "Packing works with badges and shortcuts off");
        ModEntry.ShowCounts.Set(true);
        ModEntry.SlotShortcut.Set(true);
    }

    // Model the owned-item list supplied by Store QoL without loading another mod in the test process.
    private static GameSlotInventory rack;
    private static void IncludeRack(List<GameItem> __result) =>
        __result.AddRange(GraphUtils.FindAllChildrenType<GameItem>(rack, GeneralHelper.IsItemOwned));

    // Recreate a batch purchase, followed by loose yields from dismantling on the counter.
    private static void CheckHookedBag(Harmony harmony)
    {
        var shop = Shop();
        var bag = new Item("backpack_small") { Grid = Grid.New(6, 6) };
        bag.Grid.AddParent(bag);
        ContainerHelper.InitBackpackItem(bag.Grid, bag);
        var box = new Item("toolbox");
        box.EnableTag(ToolboxHelper.TOOLBOX_TAG);
        bag.Grid.UncheckedAccept(box);
        var materials = new[] { "common_electronic", "scrap_metal", "wire" };
        var tools = materials.Select(id => Tool(shop, Pack.KindOfMaterial(id))).ToArray();
        for (int i = 0; i < tools.Length; i++)
        {
            shop.invElement.Expel(tools[i]);
            Slot(box, i, tools[i]);
        }
        rack = OccupiedSlot(bag);
        var owned = typeof(EmporiumEntry).GetMethod(nameof(EmporiumEntry.GetAllOwnedItems))!;
        harmony.Patch(owned, postfix: new HarmonyMethod(typeof(Checks), nameof(IncludeRack)));
        try
        {
            Check(tools.All(shop.GetAllOwnedItems().Contains), "The shop reports all three hooked tools as owned");
            var batch = materials.Select(id => new Item(id) { unitValue = 12 }).ToArray();
            foreach (var item in batch)
            {
                GeneralHelper.SetItemOwned(item, false);
                shop.invElement.UncheckedAccept(item);
            }
            RunStore(shop);
            Check(batch.All(i => !i.Destroyed), "Seller keeps the batch until purchase");
            foreach (var item in batch) GeneralHelper.SetItemOwned(item);
            RunStore(shop);
            Check(batch.All(i => i.Destroyed) && tools.All(t => Pack.GetCount(t.Grid.childItems.Single()) == 1),
                "Purchased batch reaches all three tools inside the hooked bag");
            var giveYield = typeof(RuinedMachineHelper).GetMethod("GiveYield", BindingFlags.Static | BindingFlags.NonPublic)!;
            foreach (var id in new[] { "scrap_metal", "common_electronic" })
                giveYield.Invoke(null, new object[] { new Item("welder"), shop.backInvinvElement, id });
            var spill = shop.backInvinvElement.childItems.Cast<Item>().ToArray();
            Check(spill.Length == 2, "Ruined-machine output reached the counter");
            RunStore(shop);
            Check(spill.All(i => i.Destroyed) && tools.Select(t => Pack.GetCount(t.Grid.childItems.Single()))
                .SequenceEqual(new[] { 2, 2, 1 }), "Dismantling spill reaches the organizer and compactor once");
            var wire = Pack.KindOfMaterial("wire");
            Check(new Packing(shop, false).TryProduce(wire, 16) &&
                Pack.GetCount(tools[2].Grid.childItems.Single()) == 2, "Machine output finds the hooked toolbox too");
            Check(!new Packing(shop, true).TryProduce(wire, 12),
                "A toolbox left on the wall is unavailable during a trip");
            bag.RemoveParent(rack);
            rack = null;
            shop.invElement.UncheckedAccept(bag);
            Check(new Packing(shop, false).TryProduce(wire, 16) &&
                Pack.GetCount(tools[2].Grid.childItems.Single()) == 3, "The same nested toolbox works in inventory");
        }
        finally
        {
            harmony.Unpatch(owned, HarmonyPatchType.Postfix, harmony.Id);
            rack = null;
        }
    }

    // The game still reports an owned tool after the player discards it.
    private static void CheckDiscardedTool()
    {
        var shop = Shop();
        var trash = new Item("trashcan") { Grid = Grid.New(6, 6) };
        trash.Grid.AddParent(trash);
        var trashSlot = OccupiedSlot(trash);
        typeof(EmporiumEntry).GetProperty(nameof(shop.trashInvElement))!.SetValue(shop, trashSlot);
        var tool = Tool(shop, Pack.KindOfMaterial("wire"));
        shop.invElement.Expel(tool);
        trash.Grid.UncheckedAccept(tool);
        var wire = new Item("wire");
        shop.invElement.UncheckedAccept(wire);
        RunStore(shop);
        Check(shop.GetAllOwnedItems().Contains(tool) && !wire.Destroyed && tool.Grid.childItems.Count == 0,
            "Keep materials out of discarded tools");
    }

    // Build the game's single-item slot without its scene components.
    private static GameSlotInventory OccupiedSlot(Item item)
    {
        var slot = (GameSlotInventory)RuntimeHelpers.GetUninitializedObject(typeof(GameSlotInventory));
        typeof(TagSystem).GetProperty(nameof(slot.dict))!.SetValue(slot, new TagSystem().dict);
        typeof(GameSlotInventory).GetField("currentItem", BindingFlags.NonPublic | BindingFlags.Instance)!
            .SetValue(slot, item);
        item?.AddParent(slot);
        return slot;
    }

    // Number a slot as the game does so toolbox lookup uses its real ordering.
    private static void Slot(Item box, int i, Item tool)
    {
        var slot = OccupiedSlot(tool);
        slot.identifier = ToolboxHelper.TOOLBOX_SLOT_ID_PREFIX + i;
        slot.EnableTag(ToolboxHelper.TOOLBOX_SLOT_TAG);
        slot.AddParent(box);
        box.Slots.Add(slot);
    }

    // The slot number selects a tool even when earlier slots are empty or the toolbox is closed.
    private static void CheckToolbox()
    {
        var box = new Item("toolbox");
        box.EnableTag(ToolboxHelper.TOOLBOX_TAG);
        var press = new Item(Pack.SCRAP_COMPACTOR_ID);
        press.EnableTag(Pack.TOOL_TAG);
        var spooler = new Item(Pack.WIRE_SPOOLER_ID);
        spooler.EnableTag(Pack.TOOL_TAG);
        Slot(box, 2, new Item("screwdriver"));
        Slot(box, 1, null);
        Slot(box, 0, press);
        Slot(box, 3, spooler);
        Check(Packing.ToolInSlot(box, 0) == press, "Slot 1 finds the scrap compactor without equipping it");
        Check(Packing.ToolInSlot(box, 1) == null && Packing.ToolInSlot(box, 2) == null,
            "Empty and ordinary slots keep the game's shortcut");
        Check(Packing.ToolInSlot(box, 3) == null, "Locked slots cannot open");
        box.ModifyTag(ToolboxHelper.TOOLBOX_UNLOCKED_SLOTS_INT, t => t.Enable().SetInt(4));
        Check(Packing.ToolInSlot(box, 3) == spooler, "An unlocked fourth slot finds its own tool");
        GeneralHelper.SetItemOwned(box, false);
        Check(Packing.ToolInSlot(box, 0) == null, "A customer's toolbox cannot open");
    }

    // Ownership can change without the item moving to a different grid.
    private static void CheckPurchases()
    {
        var shop = Shop();
        typeof(EmporiumEntry).GetProperty(nameof(shop.frontInvinvElement))!.SetValue(shop, Grid.New(3, 3));
        var press = Tool(shop, Pack.KindOfMaterial("scrap_metal"));
        foreach (var source in new[] { shop.invElement, shop.backInvinvElement, shop.frontInvinvElement })
        {
            var unit = new Item("scrap_metal") { unitValue = 12 };
            GeneralHelper.SetItemOwned(unit, false);
            source.UncheckedAccept(unit);
            RunStore(shop);
            Check(!unit.Destroyed && unit.parentInventory == source, "Unbought material stays in place");
            GeneralHelper.SetItemOwned(unit);
            RunStore(shop);
            Check(unit.Destroyed, "Purchased material packs without moving it by hand");
        }
        var block = press.Grid.childItems.Single();
        Check(Pack.GetCount(block) == 3 && block.unitValue == 36, "Storage and both counters contribute once");
    }

    // A player's offer stays on the counter even when another item triggers packing.
    private static void CheckSales()
    {
        var store = (PlayerStore)RuntimeHelpers.GetUninitializedObject(typeof(PlayerStore));
        AccessTools.Field(typeof(PlayerStore), "instance").SetValue(null, store);
        var buyer = new StoreClient { clientIntent = StoreClient.ClientIntent.BUY };
        buyer.clientBuyingIdList.Add("wire");
        store.currentClientInstance = (StoreClientInstance)RuntimeHelpers.GetUninitializedObject(typeof(StoreClientInstance));
        AccessTools.Field(typeof(StoreClientInstance), "storeClient").SetValue(store.currentClientInstance, buyer);
        var shop = Shop();
        // Unity treats a scene object without a native handle as null in Update.
        AccessTools.Field(typeof(UnityEngine.Object), "m_CachedPtr").SetValue(shop, (IntPtr)1);
        typeof(EmporiumEntry).GetProperty("Instance")!.SetValue(null, shop);
        typeof(EmporiumEntry).GetProperty(nameof(shop.frontInvinvElement))!.SetValue(shop, Grid.New(3, 3));
        var tool = Tool(shop, Pack.KindOfMaterial("wire"));
        var offer = new Item("wire");
        var front = new Item("wire");
        var stored = new Item("wire");
        shop.backInvinvElement.UncheckedAccept(offer);
        shop.frontInvinvElement.UncheckedAccept(front);
        shop.invElement.UncheckedAccept(stored);
        AccessTools.Method(typeof(ModEntry), "StartRun").Invoke(null, null);
        var update = AccessTools.Method(typeof(ModEntry), "Update");
        update.Invoke(null, null);
        Check(offer.parentInventory == shop.backInvinvElement && front.parentInventory == shop.frontInvinvElement,
            "Both sides of the counter stay loose while selling to a buyer");
        Check(stored.Destroyed && Pack.GetCount(tool.Grid.childItems.Single()) == 1,
            "Inventory still packs while selling");

        buyer.clientIntent = StoreClient.ClientIntent.SELLNBUY;
        var purchase = new Item("wire");
        GeneralHelper.SetItemOwned(purchase, false);
        shop.backInvinvElement.UncheckedAccept(purchase);
        GeneralHelper.SetItemOwned(offer);
        GeneralHelper.SetItemOwned(purchase);
        update.Invoke(null, null);
        Check(purchase.Destroyed && !offer.Destroyed && !front.Destroyed &&
            Pack.GetCount(tool.Grid.childItems.Single()) == 2,
            "A two-way trader's sale packs only the newly purchased wire");
        buyer.isBusinessComplete = true;
        RunStore(shop);
        Check(offer.Destroyed && front.Destroyed && Pack.GetCount(tool.Grid.childItems.Single()) == 4,
            "The next packing pass after trading ends includes both counters");
        store.currentClientInstance = null;
    }

    // Use the game's backpack slot and container rules without creating the rendering scene.
    private static void CheckBackpack()
    {
        var trip = Shop();
        var bag = new Item("satchel") { Grid = Grid.New(6, 3) };
        typeof(GameItem).GetProperty(nameof(bag.contentWindow))!.SetValue(bag, Window(bag.Grid));
        bag.Grid.AddParent(bag);
        ContainerHelper.InitBackpackItem(bag.Grid, bag);
        var slot = OccupiedSlot(bag);
        trip.afterhourPocketSlotInvBackpack = slot;
        trip.afterhourWindow = Window(slot);
        trip.afterhourInventory = Grid.New(6, 3);

        var wire = Pack.KindOfMaterial("wire");
        var tool = Tool(trip, wire);
        trip.invElement.Expel(tool);
        bag.Grid.UncheckedAccept(tool);
        var spool = Materials.Block(wire, 18);
        spool.unitValue = 180;
        tool.Grid.UncheckedAccept(spool);
        var packing = new Packing(trip, true);
        Check(packing.TryPackNew(new Item("wire") { unitValue = 10 }) &&
            Pack.GetCount(spool) == 19 && spool.parentInventory == tool.Grid, "Keep 19 units in the carried tool");
        Check(packing.TryPackNew(new Item("wire") { unitValue = 10 }) &&
            Pack.GetCount(spool) == 20 && spool.parentInventory == bag.Grid && spool.unitValue == 200 &&
            tool.Grid.childItems.Count == 0, "The 20th unit moves the same block into the equipped backpack");

        var next = Materials.Block(wire, 20);
        tool.Grid.UncheckedAccept(next);
        packing.Run(trip.afterhourInventory, new(), new());
        Check(next.parentInventory == tool.Grid && trip.invElement.childItems.Count == 0 &&
            trip.backInvinvElement.childItems.Count == 0 && trip.afterhourInventory.childItems.Count == 0,
            "Backpack lacks a 3x3 opening, keep the block without spilling to the ground or shop");
        bag.Grid.Expel(spool);
        var blocker = new Item("ordinary") { modifiedShape = new GridShapeBuilder(1, 1).SetDataFill(1).SetPosition(3, 1) };
        bag.Grid.UncheckedAccept(blocker);
        packing.Run(trip.afterhourInventory, new(), new());
        Check(next.parentInventory == tool.Grid, "Scattered empty cells cannot hold a block");

        bag.Grid.Expel(blocker);
        Check(Packing.IsDestination(trip, bag.Grid) && !Packing.IsDestination(trip, trip.afterhourInventory),
            "The retry check recognizes the equipped backpack and excludes the ground");
        packing.Run(trip.afterhourInventory, new(), new());
        Check(next.parentInventory == bag.Grid, "Retry a blocked pack after clearing backpack space");
    }

    private static PixelWindow Window(PixelElement contents)
    {
        var window = (PixelWindow)RuntimeHelpers.GetUninitializedObject(typeof(PixelWindow));
        typeof(PixelWindow).GetProperty(nameof(window.childElement))!.SetValue(window, contents);
        return window;
    }

    private static EmporiumEntry Shop()
    {
        var shop = (EmporiumEntry)RuntimeHelpers.GetUninitializedObject(typeof(EmporiumEntry));
        shop.invElement = Grid.New(6, 3);
        typeof(EmporiumEntry).GetProperty(nameof(shop.backInvinvElement))!.SetValue(shop, Grid.New(3, 3));
        return shop;
    }

    private static void RunStore(EmporiumEntry shop) => new Packing(shop, false).Run(null, new(), new());

    private static Item Tool(EmporiumEntry shop, Pack.Kind kind)
    {
        var tool = new Item(kind.toolId) { Grid = Grid.New(6, 3) };
        tool.EnableTag(Pack.TOOL_TAG);
        tool.Grid.AddParent(tool);
        shop.invElement.UncheckedAccept(tool);
        return tool;
    }
}

// Register just the packed item factories without starting the game's rendering system.
sealed class Materials : Directory<GameItem>
{
    public static readonly string[] Ids = { "junk", "scrap_metal", "wire", "nuts_metal", "common_electronic", "printer_plastic" };
    public void Register()
    {
        factoryDictionary = new();
        DirectoryMaster.AddDirectory(this);
        InitDirectory();
    }
    protected override void InitDirectory()
    {
        foreach (var id in Ids)
        {
            var kind = Pack.KindOfMaterial(id);
            Add(id, () => new Item(id) { uniqueId = 1, unitValue = kind.materialValue });
            Add(kind.compactedId, () => Block(kind, 1));
        }
    }
    public override GameItem Empty() => new Item("empty");
    public static Item Block(Pack.Kind kind, int count)
    {
        var block = new Item(kind.compactedId, 3) { uniqueId = 1 };
        block.EnableTag(Pack.COMPACTED_TAG);
        block.ModifyTag(Pack.COMPACTED_COUNT_INT, t => t.Enable().SetInt(count));
        return block;
    }
}

// Keep real game tags, ownership, shapes and value changes. Skip Unity rendering.
sealed class Item : GameItem
{
    public readonly List<GraphNodeStorage> Slots = new();
    public Grid Grid;
    public bool Destroyed;
    public Item(string id, int size = 1) : base(id)
    {
        shape = new GridShapeBuilder(size, size).SetDataFill(1);
        modifiedShape = shape.Clone();
        GeneralHelper.SetItemOwned(this);
    }
    public override List<GraphNodeStorage> children => Grid == null ? Slots : new() { Grid };
    public override void Validate() { }
    public override void Destroy()
    {
        parentInventory?.Expel(this);
        Destroyed = true;
    }
}

// Bypass only scene construction and visual callbacks, keeping game slot search and transfers.
sealed class Grid : GameGridInventory
{
    private Grid() : base(1, 1) { }
    private List<GameItem> contents;
    public bool Reject;
    public static Grid New(int width, int height)
    {
        var grid = (Grid)RuntimeHelpers.GetUninitializedObject(typeof(Grid));
        grid.contents = new();
        typeof(GameGridInventory).GetField("items", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(grid, grid.contents);
        grid.SetShape(width, height);
        return grid;
    }
    public override void Validate() { }
    public override bool UncheckedAccept(GameItem item)
    {
        if (Reject || item.parentInventory != null) return false;
        contents.Add(item);
        return item.AddParent(this);
    }
    public override bool Expel(GameItem item) => contents.Remove(item) && item.RemoveParent(this);
}
