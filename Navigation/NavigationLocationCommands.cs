using System;
using Decal.Adapter;

namespace DoThingsBot.Navigation
{
    internal static class NavigationLocationCommands
    {
        public static bool TryHandle(string text)
        {
            var parts = text.Split(
                new[] { ' ' },
                4,
                StringSplitOptions.RemoveEmptyEntries);

            if (parts.Length < 2 ||
                !parts[0].Equals(
                    "/dtb",
                    StringComparison.OrdinalIgnoreCase))
                return false;

            switch (parts[1].ToLowerInvariant())
            {
                case "navset":
                    if (parts.Length != 4)
                    {
                        Util.WriteToChat(
                            "Usage: /dtb navset <name> <travel method>");
                    }
                    else
                    {
                        SetLocation(parts[2], parts[3]);
                    }

                    return true;

                case "navlocations":
                    PrintLocations();
                    return true;

                case "navremove":
                    if (parts.Length >= 3)
                    {
                        bool removed =
                            NavigationLocationStore.Remove(parts[2]);

                        Util.WriteToChat(
                            removed
                                ? "[Nav] Location removed."
                                : "[Nav] Location not found.");
                    }

                    return true;

                default:
                    return false;
            }
        }

        private static void SetLocation(
            string name,
            string travelMethod)
        {
            if (!WorldPosition.TryGetCurrent(out var current))
            {
                Util.WriteToChat(
                    "[Nav] Unable to read current position.");

                return;
            }

            var location =
    NavigationLocationStore.Get(name) ??
    new NavigationLocation { Name = name };

            location.TravelMethod = travelMethod;

            location.DestinationPosition =
                current.ToStoredString();

            int heading = (int)Math.Round(
                CoreManager.Current.Actions.Heading);

            location.Heading = ((heading % 360) + 360) % 360;

            NavigationLocationStore.Save(location);

            Util.WriteToChat(
                $"[Nav] Location '{name}' saved.");

            Util.WriteToChat(
                $"[Nav] Travel: {location.TravelMethod}");

            Util.WriteToChat(
                $"[Nav] Heading: {location.Heading}");

            Util.WriteToChat(
                $"[Nav] Position: {current.NorthSouth:F5}, " +
                $"{current.EastWest:F5}");
        }


        private static void PrintLocations()
        {
            var locations = NavigationLocationStore.Load();

            Util.WriteToChat(
                $"[Nav] Saved locations: {locations.Count}");

            foreach (var location in locations)
            {
                bool destinationSet =
                    WorldPosition.TryParseStoredString(
                        location.DestinationPosition,
                        out var position);

                Util.WriteToChat(
                    $"[Nav] {location.Name} | " +
                    $"{location.TravelMethod} | " +
                    $"Heading: {location.Heading}");

                if (destinationSet)
                {
                    Util.WriteToChat(
                        $"[Nav]   Destination: " +
                        $"{position.NorthSouth:F5}, " +
                        $"{position.EastWest:F5}");
                }
                else
                {
                    Util.WriteToChat(
                        "[Nav]   Destination not configured.");
                }
            }
        }
    }
}