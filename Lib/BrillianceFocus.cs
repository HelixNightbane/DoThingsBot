
using System;
using Decal.Adapter;
using Decal.Adapter.Wrappers;

namespace DoThingsBot.Lib
{
    public static class BrillianceFocus
    {
        public static bool IsLegacyFocus(WorldObject item)
        {
            return item != null &&
                   item.Id != 0 &&
                   string.Equals(
                       item.Name,
                       "Focusing Stone",
                       StringComparison.OrdinalIgnoreCase);
        }

        public static bool Matches(WorldObject item)
        {
            if (item == null || item.Id == 0)
                return false;

            int configuredId =
                Config.Equipment.BrillianceFocusItemId.Value;

            if (configuredId != 0)
                return item.Id == configuredId;

            return IsLegacyFocus(item);
        }

        public static bool IsInInventory(int itemId)
        {
            if (itemId == 0)
                return false;

            var inventory =
                CoreManager.Current.WorldFilter.GetInventory();

            try
            {
                foreach (var item in inventory)
                {
                    if (item != null && item.Id == itemId)
                        return true;
                }

                return false;
            }
            finally
            {
                inventory.Dispose();
            }
        }

        public static bool TryGetEquipped(out int itemId)
        {
            itemId = 0;

            int configuredId =
                Config.Equipment.BrillianceFocusItemId.Value;

            var equipment =
                Config.Equipment.BrillEquipmentIds.Value;

            var inventory =
                CoreManager.Current.WorldFilter.GetInventory();

            try
            {
                foreach (var item in inventory)
                {
                    if (!Matches(item))
                        continue;

                    if (!equipment.Contains(item.Id))
                        continue;

                    if (configuredId != 0 &&
                        item.ObjectClass != ObjectClass.WandStaffOrb)
                    {
                        continue;
                    }

                    if (item.Values(
                        LongValueKey.EquippedSlots, 0) == 0)
                    {
                        continue;
                    }

                    itemId = item.Id;
                    return true;
                }

                return false;
            }
            finally
            {
                inventory.Dispose();
            }
        }
    }
}
