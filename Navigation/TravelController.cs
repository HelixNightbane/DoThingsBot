using System;
using Decal.Adapter;

namespace DoThingsBot.Navigation
{
    internal enum TravelOwner
    {
        Manual,
        Bot
    }
    internal enum TravelState
    {
        Idle,
        Recalling,
        Walking,
        Arrived,
        Failed,
        Cancelled
    }

    internal static class TravelController
    {
        private static NavigationLocation location;
        private static WorldPosition destination;
        private static WorldPosition expectedArrival;

        private static int characterId;

        public static TravelState State { get; private set; }

        public static TravelOwner Owner { get; private set; }
    = TravelOwner.Manual;

        public static bool IsActive =>
            State == TravelState.Recalling ||
            State == TravelState.Walking;

        public static bool Start(
            string locationName,
            TravelOwner owner = TravelOwner.Manual)
        {
            if (IsActive || NavMeshNavigation.IsActive)
                return false;

            return Start(
                NavigationLocationStore.Get(locationName),
                owner);
        }

        public static bool Start(
            NavigationLocation targetLocation,
            TravelOwner owner = TravelOwner.Manual)
        {
            if (IsActive || NavMeshNavigation.IsActive)
                return false;

            Owner = owner;

            if (!WorldPosition.TryGetCurrent(out var current))
                return false;

            location = targetLocation;

            if (location == null)
                return Fail("Location not found.");

            if (!WorldPosition.TryParseStoredString(
                location.DestinationPosition,
                out destination))
            {
                return Fail("Destination is not configured.");
            }

            characterId =
                CoreManager.Current.CharacterFilter.Id;

            var recall = RecallManager.Current;

            if (recall != null && recall.IsActive)
                return Fail("Another recall is already active.");

            Util.WriteToChat(
                $"[Travel] Destination: {location.Name}");

            // If already nearby, attempt local navigation first.
            if (CanNavigateLocally(current, destination))
            {
                if (StartWalking())
                    return true;
            }

            // Otherwise, use the configured travel method.
            if (string.Equals(
                location.TravelMethod,
                "local",
                StringComparison.OrdinalIgnoreCase))
            {
                return Fail("Location cannot be reached locally.");
            }

            if (recall == null)
                return Fail("Recall manager unavailable.");

            MovementController.Stop();

            if (!recall.TryStart(location.TravelMethod))
                return Fail("Unable to initiate configured recall.");

            State = TravelState.Recalling;

            Util.WriteToChat(
                $"[Travel] Recalling via {location.TravelMethod}");

            return true;
        }

        internal static bool CanNavigateLocally(
            WorldPosition current,
            WorldPosition target)
        {
            if (current.DistanceTo(target) > 100)
                return false;

            if ((current.IsInterior || target.IsInterior) &&
                (current.Landcell & 0xFFFF0000u) !=
                (target.Landcell & 0xFFFF0000u))
            {
                return false;
            }

            return true;
        }

        private static bool StartWalking()
        {
            if (!NavMeshNavigation.TryStart(destination))
                return false;

            State = TravelState.Walking;

            Util.WriteToChat(
                $"[Travel] Navigating to {location.Name}");

            return true;
        }

        public static void Update()
        {
            if (!IsActive)
                return;

            try
            {
                if (CoreManager.Current.CharacterFilter.LoginStatus != 3 ||
                    CoreManager.Current.CharacterFilter.Id != characterId)
                {
                    Cancel();
                    return;
                }

                switch (State)
                {
                    case TravelState.Recalling:
                        UpdateRecall();
                        break;

                    case TravelState.Walking:
                        UpdateWalking();
                        break;
                }
            }
            catch (Exception ex)
            {
                Util.LogException(ex);
                Fail("Travel exception.");
            }
        }

        private static void UpdateRecall()
        {
            var recall = RecallManager.Current;

            if (recall == null)
            {
                Fail("Recall manager unavailable.");
                return;
            }

            if (recall.IsActive)
            {
                recall.Update();

                if (recall.IsActive)
                    return;
            }

            if (!recall.LastDestination.HasValue)
            {
                Fail("Recall unsuccessful.");
                return;
            }

            if (!WorldPosition.TryGetCurrent(out var arrival))
            {
                Fail("Unable to read position after recall.");
                return;
            }

            Util.WriteToChat(
                $"[Travel] Recall completed at " +
                $"{arrival.NorthSouth:F5}, " +
                $"{arrival.EastWest:F5} " +
                $"(0x{arrival.Landcell:X8})");

            if (!CanNavigateLocally(arrival, destination))
            {
                Fail("Recall landed outside navigation range.");
                return;
            }

            if (!StartWalking())
            {
                Fail("Unable to calculate route after recall.");
            }
        }

        private static void UpdateWalking()
        {
            if (NavMeshNavigation.IsActive)
                NavMeshNavigation.Update();

            if (NavMeshNavigation.IsActive)
                return;

            if (NavMeshNavigation.LastResult !=
                NavigationResult.Arrived)
            {
                Fail(
                    $"Navigation ended: " +
                    $"{NavMeshNavigation.LastResult}");

                return;
            }

            MovementController.FaceHeading(location.Heading);

            State = TravelState.Arrived;

            Util.WriteToChat(
                $"[Travel] Arrived at {location.Name}.");
        }

        private static bool Fail(string reason)
        {
            if (State == TravelState.Recalling)
                RecallManager.Current?.Cancel();

            if (State == TravelState.Walking)
                NavMeshNavigation.Stop();

            MovementController.Stop();

            State = TravelState.Failed;

            Util.WriteToChat($"[Travel] Failed: {reason}");

            return false;
        }

        public static void Cancel()
        {
            if (!IsActive)
                return;

            if (State == TravelState.Recalling)
                RecallManager.Current?.Cancel();

            if (State == TravelState.Walking)
                NavMeshNavigation.Stop();

            MovementController.Stop();

            State = TravelState.Cancelled;

            Util.WriteToChat("[Travel] Cancelled.");
        }
    }
}