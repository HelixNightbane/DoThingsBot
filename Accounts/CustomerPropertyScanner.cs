
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Decal.Adapter;
using Newtonsoft.Json;

namespace DoThingsBot.Accounts
{
    public static class CustomerPropertyScanner
    {
        private static Dictionary<string, PlayerData>
            ReadPlayerRecords(bool includeActive)
        {
            var records =
                new Dictionary<string, PlayerData>(
                    StringComparer.OrdinalIgnoreCase);

            ReadDirectory(
                Util.GetPlayerDataDirectory(),
                records);

            if (includeActive)
            {
                ReadDirectory(
                    Util.GetResumablePlayersDataDirectory(),
                    records);
            }

            return records;
        }

        private static void ReadDirectory(
            string directory,
            Dictionary<string, PlayerData> records)
        {
            if (!Directory.Exists(directory))
                return;

            foreach (string path in
                Directory.GetFiles(directory, "*.json"))
            {
                string customer =
                    Path.GetFileNameWithoutExtension(path);

                var data =
                    JsonConvert.DeserializeObject<PlayerData>(
                        File.ReadAllText(path));

                if (data == null)
                {
                    throw new InvalidDataException(
                        "Unable to read customer record: " +
                        path);
                }

                records[customer] = data;
            }
        }

        private static HashSet<int> GetTrackedIds(
            PlayerData data)
        {
            var ids = new HashSet<int>();

            if (data.itemIds != null)
                ids.UnionWith(data.itemIds);

            if (data.stolenItemIds != null)
                ids.UnionWith(data.stolenItemIds);

            if (data.buffIds != null)
                ids.UnionWith(data.buffIds);

            ids.Remove(0);

            return ids;
        }

        public static HashSet<int> GetProtectedItemIds()
        {
            var protectedIds = new HashSet<int>();

            foreach (var record in ReadPlayerRecords(true))
            {
                protectedIds.UnionWith(
                    GetTrackedIds(record.Value));
            }

            return protectedIds;
        }

        public static CharacterLostItemsSnapshot Capture()
        {
            var snapshot =
                new CharacterLostItemsSnapshot();

            var inventoryNames =
                new Dictionary<int, string>();

            var inventory =
                CoreManager.Current.WorldFilter.GetInventory();

            try
            {
                foreach (var item in inventory)
                {
                    if (item == null || item.Id == 0)
                        continue;

                    inventoryNames[item.Id] = item.Name;
                }
            }
            finally
            {
                inventory.Dispose();
            }

            if (inventoryNames.Count == 0)
            {
                throw new InvalidOperationException(
                    "Inventory is not ready.");
            }

            // Only completed/inactive player records.
            var records = ReadPlayerRecords(false);

            // Active or suspended jobs are protected property,
            // but should not be advertised as lost items.
            string activeDirectory =
                Util.GetResumablePlayersDataDirectory();

            var activeCustomers =
                new HashSet<string>(
                    StringComparer.OrdinalIgnoreCase);

            if (Directory.Exists(activeDirectory))
            {
                foreach (string path in
                    Directory.GetFiles(activeDirectory, "*.json"))
                {
                    activeCustomers.Add(
                        Path.GetFileNameWithoutExtension(path));
                }
            }

            foreach (var record in records)
            {
                if (activeCustomers.Contains(record.Key))
                    continue;

                foreach (int id in GetTrackedIds(record.Value))
                {
                    if (!inventoryNames.TryGetValue(
                        id, out string name))
                        continue;

                    snapshot.Items.Add(new LostItemEntry
                    {
                        Customer = record.Key,
                        ItemId = id,
                        ItemName = name
                    });
                }
            }

            // Refuse ambiguous ownership.
            var duplicate = snapshot.Items
                .GroupBy(i => i.ItemId)
                .FirstOrDefault(g => g.Count() > 1);

            if (duplicate != null)
            {
                throw new InvalidDataException(
                    $"Conflicting customer ownership: " +
                    $"0x{duplicate.Key:X8}");
            }

            snapshot.CapturedAtUtc = DateTime.UtcNow;

            return snapshot;
        }
    }
}
