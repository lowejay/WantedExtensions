using System;
using WantedExtensions.Core;

namespace WantedExtensions
{
    internal static class InventoryApi
    {
        private static OptionalMethod remove = null!, add = null!, canAdd = null!, clone = null!;
        internal static string? Problem { get; private set; } = "Payment API has not been checked.";

        internal static void Check()
        {
            try
            {
                var inventory = typeof(Inventory); var item = typeof(ItemDrop.ItemData);
                remove = OptionalMethod.Bind(inventory, "RemoveItem", typeof(bool), item, typeof(int));
                add = OptionalMethod.Bind(inventory, "AddItem", typeof(bool), item);
                canAdd = OptionalMethod.Bind(inventory, "CanAddItem", typeof(bool), item, typeof(int));
                clone = OptionalMethod.Bind(item, "Clone", item);
                Problem = null;
            }
            catch (Exception e) { Problem = "Payment/refund API is unsupported: " + e.Message; }
        }
        internal static bool Remove(Inventory inv, ItemDrop.ItemData item, int count) => (bool)remove.Invoke(inv, item, count)!;
        internal static bool Add(Inventory inv, ItemDrop.ItemData item) => (bool)add.Invoke(inv, item)!;
        internal static bool CanAdd(Inventory inv, ItemDrop.ItemData item, int count) => (bool)canAdd.Invoke(inv, item, count)!;
        internal static ItemDrop.ItemData Clone(ItemDrop.ItemData item) => (ItemDrop.ItemData)clone.Invoke(item)!;
    }
}
