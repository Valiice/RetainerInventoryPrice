using Dalamud.Game.ClientState.Conditions;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace RetainerInventoryPrice;

internal readonly record struct ActiveRetainer(ulong Id, string Name, int ItemCount);

internal static unsafe class GameItems
{
    public static readonly InventoryType[] Bags =
        [InventoryType.Inventory1, InventoryType.Inventory2, InventoryType.Inventory3, InventoryType.Inventory4];

    public static readonly InventoryType[] Crystals = [InventoryType.Crystals];

    public static readonly InventoryType[] RetainerPages =
    [
        InventoryType.RetainerPage1, InventoryType.RetainerPage2, InventoryType.RetainerPage3, InventoryType.RetainerPage4,
        InventoryType.RetainerPage5, InventoryType.RetainerPage6, InventoryType.RetainerPage7,
    ];

    public static bool AtSummoningBell => Services.Condition[ConditionFlag.OccupiedSummoningBell];

    public static ActiveRetainer? Active()
    {
        var retainer = RetainerManager.Instance()->GetActiveRetainer();
        return retainer == null || retainer->RetainerId == 0
            ? null
            : new ActiveRetainer(retainer->RetainerId, retainer->NameString, retainer->ItemCount);
    }

    public static bool TryRead(InventoryType[] types, List<SavedItem> items)
    {
        items.Clear();
        var manager = InventoryManager.Instance();
        var first = manager->GetInventoryContainer(types[0]);
        if (first == null || !first->IsLoaded)
            return false;

        foreach (var type in types)
        {
            var container = manager->GetInventoryContainer(type);
            if (container == null || !container->IsLoaded)
                continue;

            for (var i = 0; i < container->Size; i++)
            {
                ref readonly var item = ref container->Items[i];
                if (item.ItemId != 0)
                    items.Add(new SavedItem { ItemId = item.ItemId, Quantity = item.Quantity, IsHq = item.Flags.HasFlag(InventoryItem.ItemFlags.HighQuality) });
            }
        }

        return true;
    }
}
