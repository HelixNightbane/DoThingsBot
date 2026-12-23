using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

namespace DoThingsBot.Navigation
{
    internal static class NavigationLocationStore
    {
        private static string FilePath =>
            Path.Combine(
                Util.GetCharacterDataDirectory(),
                "navigation-locations.json");

        public static List<NavigationLocation> Load()
        {
            if (!File.Exists(FilePath))
                return new List<NavigationLocation>();

            var locations =
                JsonConvert.DeserializeObject<List<NavigationLocation>>(
                    File.ReadAllText(FilePath));

            if (locations == null)
            {
                throw new InvalidDataException(
                    "Invalid navigation location file.");
            }

            return locations;
        }

        public static NavigationLocation Get(string name)
        {
            return Load().FirstOrDefault(location =>
                string.Equals(
                    location.Name,
                    name,
                    StringComparison.OrdinalIgnoreCase));
        }

        public static void Save(NavigationLocation location)
        {
            var locations = Load();

            locations.RemoveAll(existing =>
                string.Equals(
                    existing.Name,
                    location.Name,
                    StringComparison.OrdinalIgnoreCase));

            locations.Add(location);

            SaveAll(locations);
        }

        public static bool Remove(string name)
        {
            var locations = Load();

            int removed = locations.RemoveAll(location =>
                string.Equals(
                    location.Name,
                    name,
                    StringComparison.OrdinalIgnoreCase));

            if (removed == 0)
                return false;

            SaveAll(locations);

            return true;
        }

        private static void SaveAll(
            List<NavigationLocation> locations)
        {
            string path = FilePath;

            Directory.CreateDirectory(
                Path.GetDirectoryName(path));

            string tempPath =
                path + "." + Guid.NewGuid().ToString("N") + ".tmp";

            try
            {
                File.WriteAllText(
                    tempPath,
                    JsonConvert.SerializeObject(
                        locations,
                        Formatting.Indented));

                if (File.Exists(path))
                    File.Replace(tempPath, path, null);
                else
                    File.Move(tempPath, path);
            }
            finally
            {
                if (File.Exists(tempPath))
                    File.Delete(tempPath);
            }
        }
    }
}