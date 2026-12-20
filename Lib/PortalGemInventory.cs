
using System;
using System.Collections.Generic;
using Decal.Adapter;
using Decal.Adapter.Wrappers;

namespace DoThingsBot.Lib
{
    public static class PortalGemInventory
    {
        public static bool IsExcluded(string name)
        {
            return string.IsNullOrWhiteSpace(name) ||
                string.Equals(
                    name,
                    "Facility Hub Portal Gem",
                    StringComparison.OrdinalIgnoreCase);
        }

        public static int GetCount(string name)
        {
            return Scan(name, out int itemId);
        }

        public static bool TryFind(
            string name,
            out int itemId)
        {
            return Scan(name, out itemId) > 0 &&
                itemId != 0;
        }

        private static int Scan(
            string name,
            out int itemId)
        {
            itemId = 0;

            if (IsExcluded(name))
                return 0;

            int total = 0;
            int largestStack = 0;

            var inventory =
                CoreManager.Current.WorldFilter.GetInventory();

            try
            {
                foreach (var item in inventory)
                {
                    if (item == null ||
                        item.Id == 0 ||
                        !string.Equals(
                            item.Name,
                            name,
                            StringComparison.OrdinalIgnoreCase))
                        continue;

                    // Never automatically consume rares.
                    if (Util.IsRare(item))
                        continue;

                    int count = item.Values(
                        LongValueKey.StackCount, 1);

                    if (count <= 0)
                        continue;

                    total += count;

                    if (count > largestStack)
                    {
                        largestStack = count;
                        itemId = item.Id;
                    }
                }
            }
            finally
            {
                inventory.Dispose();
            }

            return total;
        }
    }
}
