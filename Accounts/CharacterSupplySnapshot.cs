using DoThingsBot.Accounts;
using System;
using System.Collections.Generic;
using System.Linq;
using Decal.Adapter;
using Decal.Adapter.Wrappers;
using DoThingsBot.Lib;

namespace DoThingsBot.Accounts
{
    public enum SupplyCategory
    {
        PortalGems = 1,
        Rares = 2,
        Stock = 3,
        Other = 4
    }

    public class SupplyInventoryEntry
    {
        public SupplyCategory Category { get; set; }

        public string Name { get; set; }

        public int Count { get; set; }

        public string Command { get; set; }

        public bool Configured { get; set; }

        public int? Heading { get; set; }

        public int StackSize { get; set; } = 1;
    }

    public class CharacterSupplySnapshot
    {
        public DateTime CapturedAtUtc { get; set; }

        public List<SupplyInventoryEntry> Items { get; set; }
            = new List<SupplyInventoryEntry>();

        private static Dictionary<string, int> NewCounts()
        {
            return new Dictionary<string, int>(
                StringComparer.OrdinalIgnoreCase);
        }

        private static void AddCount(
            Dictionary<string, int> counts,
            string name,
            int count)
        {
            counts.TryGetValue(name, out int existing);

            counts[name] = existing + count;
        }

        private static int GetCount(
            Dictionary<string, int> counts,
            string name)
        {
            return counts.TryGetValue(name, out int count)
                ? count
                : 0;
        }

        public static CharacterSupplySnapshot Capture()
        {
            var snapshot = new CharacterSupplySnapshot();

            var gemCommands =
                Config.Portals.PortalGemCommands();

            var stockCommands =
                Config.Stock.RestockCommands();

            var configuredGemNames = new HashSet<string>(
                gemCommands.Values.Select(g => g.Name),
                StringComparer.OrdinalIgnoreCase);

            var configuredStockNames = new HashSet<string>(
                stockCommands.Values.Select(s => s.Name),
                StringComparer.OrdinalIgnoreCase);

            var rawCounts = NewCounts();
            var stockCounts = NewCounts();
            var rareCounts = NewCounts();
            var otherCounts = NewCounts();

            var configuredOtherNames = new HashSet<string>(
                StringComparer.OrdinalIgnoreCase);

            // Always show whether a Focusing Stone is present.
            int focusId = Config.Equipment.BrillianceFocusItemId.Value;

            bool configuredFocusSeen = false;

            if (focusId == 0)
            {
                otherCounts["Focusing Stone"] = 0;
            }

            var inventory =
                CoreManager.Current.WorldFilter.GetInventory();

            int objectsScanned = 0;

            try
            {
                foreach (var item in inventory)
                {
                    if (item == null ||
                        item.Id == 0 ||
                        string.IsNullOrEmpty(item.Name))
                    {
                        continue;
                    }

                    objectsScanned++;

                    string name = item.Name;

                    int count = item.Values(
                        LongValueKey.StackCount, 1);

                    AddCount(rawCounts, name, count);

                    // Rares are tracked, never authorized for use.
                    if (Util.IsRare(item))
                    {
                        AddCount(rareCounts, name, count);
                    }

                    // Stock commands use material-aware names.
                    if (configuredStockNames.Count > 0)
                    {
                        string stockName =
                            Util.GetObjectName(item.Id);

                        if (configuredStockNames.Contains(stockName))
                        {
                            AddCount(stockCounts, stockName, count);
                        }
                    }

                    bool isAssignedFocus = focusId != 0 && item.Id == focusId;

                    if (isAssignedFocus)
                    {
                        configuredFocusSeen = true;
                    }

                    bool isFocusingStone = isAssignedFocus || BrillianceFocus.IsLegacyFocus(item);

                    bool isInfinite =
                        name.StartsWith(
                            "Infinite ",
                            StringComparison.OrdinalIgnoreCase) ||
                        (name.StartsWith(
                            "Perennial ",
                            StringComparison.OrdinalIgnoreCase) &&
                         name.EndsWith(
                            " Dye",
                            StringComparison.OrdinalIgnoreCase));

                    if (isFocusingStone || isInfinite)
                    {
                        AddCount(otherCounts, name, count);

                        bool configured = isFocusingStone
                            ? BrillianceFocus.Matches(item) &&
                              Config.Equipment.BrillEquipmentIds.Value.Contains(item.Id)
                            : Config.Bot.InfiniteItemIds.Value.Contains(item.Id);

                        if (configured)
                        {
                            configuredOtherNames.Add(name);
                        }
                    }
                }
            }
            finally
            {
                inventory.Dispose();
            }

            if (objectsScanned == 0)
            {
                throw new InvalidOperationException(
                    "Inventory is empty or not loaded.");
            }

            // Configured portal gem commands.
            // Retain entries even when the count reaches zero.
            foreach (var command in gemCommands)
            {
                if (IsExcludedPortalGem(command.Value.Name))
                    continue;
                snapshot.Items.Add(new SupplyInventoryEntry
                {
                    Category = SupplyCategory.PortalGems,
                    Name = command.Value.Name,
                    Command = command.Key,
                    Heading = command.Value.Heading,
                    Count = GetCount(
                        rawCounts, command.Value.Name),
                    Configured = true
                });
            }

            // Discover possible unconfigured portal gems.
            // These are candidates only, never usable commands.
            foreach (var item in rawCounts)
            {
                if (IsExcludedPortalGem(item.Key))
                    continue;

                if (configuredGemNames.Contains(item.Key))
                    continue;

                if (item.Key.IndexOf(
                    "Portal Gem",
                    StringComparison.OrdinalIgnoreCase) < 0)
                {
                    continue;
                }

                snapshot.Items.Add(new SupplyInventoryEntry
                {
                    Category = SupplyCategory.PortalGems,
                    Name = item.Key,
                    Count = item.Value,
                    Configured = false
                });
            }

            // Personal rare inventory.
            foreach (var item in rareCounts)
            {
                snapshot.Items.Add(new SupplyInventoryEntry
                {
                    Category = SupplyCategory.Rares,
                    Name = item.Key,
                    Count = item.Value,
                    Configured = false
                });
            }

            // Only explicitly configured stock commands.
            foreach (var command in stockCommands)
            {
                snapshot.Items.Add(new SupplyInventoryEntry
                {
                    Category = SupplyCategory.Stock,
                    Name = command.Value.Name,
                    Count = GetCount(
                        stockCounts, command.Value.Name),
                    Command = command.Key,
                    StackSize = command.Value.StackSize,
                    Configured = true
                });
            }

            if (focusId != 0 && !configuredFocusSeen)
            {
                otherCounts["Configured Brilliance orb (missing)"] = 0;
            }

            // Focusing Stones and infinite supply items.
            foreach (var item in otherCounts)
            {
                snapshot.Items.Add(new SupplyInventoryEntry
                {
                    Category = SupplyCategory.Other,
                    Name = item.Key,
                    Count = item.Value,
                    Configured =
                        configuredOtherNames.Contains(item.Key)
                });
            }

            snapshot.CapturedAtUtc = DateTime.UtcNow;

            Util.WriteToDebugLog(
                $"[AccountSupplies] Captured " +
                $"{snapshot.Items.Count} supply entries.");

            return snapshot;
        }
        private static bool IsExcludedPortalGem(string name)
        {
            return string.Equals(
                name,
                "Facility Hub Portal Gem",
                StringComparison.OrdinalIgnoreCase);
        }
    }
}
