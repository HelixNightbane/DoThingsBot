using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Newtonsoft.Json;

namespace DoThingsBot.Navigation
{
    internal sealed class RecallDestination
    {
        public string Command { get; set; }
        public double NorthSouth { get; set; }
        public double EastWest { get; set; }
        public double Z { get; set; }
        public uint Landcell { get; set; }
        public DateTime UpdatedUtc { get; set; }
        public int? SpellId { get; set; }
        [JsonIgnore]
        public bool IsInterior => (Landcell & 0xFFFF) >= 0x0100;
    }

    internal sealed class RecallDestinationCache
    {
        private readonly string path;

        private bool primaryValid;

        private Dictionary<string, RecallDestination> destinations =
            new Dictionary<string, RecallDestination>(
                StringComparer.OrdinalIgnoreCase);

        public RecallDestinationCache()
        {
            path = Path.Combine(
                Util.GetCharacterDataDirectory(),
                "recalls.json");

            Load();
        }

        public void Remember(
             string command,
             WorldPosition position,
             int? spellId = null)
        {
            destinations[command] = new RecallDestination
            {
                Command = command,
                NorthSouth = position.NorthSouth,
                EastWest = position.EastWest,
                Z = position.Z,
                Landcell = position.Landcell,
                UpdatedUtc = DateTime.UtcNow,
                SpellId = spellId
            };

            Save();
        }

        public IReadOnlyList<RecallDestination> GetAll()
        {
            return destinations.Values
                .OrderBy(x => x.Command)
                .ToArray();
        }

        public bool TryGet(
            string command,
            out RecallDestination destination)
        {
            return destinations.TryGetValue(
                command, out destination);
        }

        private bool TryLoad(string filename)
        {
            if (!File.Exists(filename))
                return false;

            try
            {
                var loaded = JsonConvert.DeserializeObject<
                    Dictionary<string, RecallDestination>>(
                        File.ReadAllText(filename));

                if (loaded == null)
                    return false;

                destinations =
                    new Dictionary<string, RecallDestination>(
                        loaded.Where(x => x.Value != null)
                              .ToDictionary(x => x.Key, x => x.Value),
                        StringComparer.OrdinalIgnoreCase);

                return true;
            }
            catch (Exception ex)
            {
                Util.LogException(ex);
                return false;
            }
        }

        private void Load()
        {
            primaryValid = TryLoad(path);

            if (primaryValid)
                return;

            if (TryLoad(path + ".bak"))
            {
                Util.WriteToDebugLog(
                    "[RecallCache] Restored backup.");
            }
        }

        private void Save()
        {
            string tempPath =
                path + "." + Guid.NewGuid().ToString("N") + ".tmp";

            try
            {
                Directory.CreateDirectory(
                    Path.GetDirectoryName(path));

                File.WriteAllText(
                    tempPath,
                    JsonConvert.SerializeObject(
                        destinations,
                        Formatting.Indented));

                if (File.Exists(path))
                {
                    File.Replace(
                        tempPath,
                        path,
                        primaryValid ? path + ".bak" : null);
                }
                else
                {
                    File.Move(tempPath, path);
                }

                primaryValid = true;

                Util.WriteToDebugLog(
                    "[RecallCache] Destinations saved.");
            }
            catch (Exception ex)
            {
                Util.LogException(ex);
            }
            finally
            {
                try
                {
                    if (File.Exists(tempPath))
                        File.Delete(tempPath);
                }
                catch (Exception ex)
                {
                    Util.LogException(ex);
                }
            }
        }
        public void Invalidate(string key)
        {
            if (!destinations.Remove(key))
                return;

            Save();

            Util.WriteToDebugLog(
                $"[RecallCache] Invalidated destination: {key}");
        }
    }
}