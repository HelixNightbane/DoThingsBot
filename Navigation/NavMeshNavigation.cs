using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Decal.Adapter;
using DatReaderWriter;
using DatReaderWriter.DBObjs;
using DatReaderWriter.Options;
using DotRecast.Core.Numerics;
using DotRecast.Recast.Toolset;
using DotRecast.Recast.Toolset.Builder;

namespace DoThingsBot.Navigation
{
    internal static class NavMeshNavigation
    {
        private static WorldPosition? markedPosition;
        private static int markedCharacter;

        private static readonly List<WorldPosition> waypoints =
            new List<WorldPosition>();

        private static int waypointIndex;
        private static LocalNavigator navigator;
        private static WorldPosition lastPosition;
        private static bool navigationInterior;
        private static uint navigationLandblock;
        private static bool navigationMixed;
        private static DateTime navigationStarted;

        public static bool IsActive { get; private set; }
        private static WorldPosition activeDestination;
        private static int activeCharacter;

        public static NavigationResult LastResult { get; private set; }
            = NavigationResult.Cancelled;
        public static void Mark()
        {
            if (!WorldPosition.TryGetCurrent(out var position))
            {
                Util.WriteToChat(
                    "[Nav] Unable to read current position.");

                return;
            }

            markedPosition = position;
            markedCharacter = CoreManager.Current.CharacterFilter.Id;

            Util.WriteToChat(
                $"[Nav] Destination marked: " +
                $"{position.NorthSouth:F5}, " +
                $"{position.EastWest:F5}");

            Util.WriteToDebugLog(
                $"[Nav] Mark: {position.ToStoredString()}");
        }

        public static void GoToMarked()
        {
            if (!markedPosition.HasValue)
            {
                Util.WriteToChat("[Nav] No destination marked.");
                return;
            }

            if (markedCharacter !=
                CoreManager.Current.CharacterFilter.Id)
            {
                Util.WriteToChat(
                    "[Nav] Mark belongs to another character.");

                return;
            }

            Start(markedPosition.Value);
        }

        private static void Start(WorldPosition destination)
        {
            Stop();

            LastResult = NavigationResult.Failed;

            activeDestination = destination;
            activeCharacter = CoreManager.Current.CharacterFilter.Id;

            try
            {
                if (!WorldPosition.TryGetCurrent(out var current))
                    return;

                navigationMixed = current.IsInterior != destination.IsInterior;

                if ((current.IsInterior || destination.IsInterior) &&
                    (current.Landcell & 0xFFFF0000u) !=
                    (destination.Landcell & 0xFFFF0000u))
                {
                    Util.WriteToChat("[Nav] Interior transitions must be within " +
                        "the same landblock.");

                    return;
                }

                navigationInterior = current.IsInterior;

                navigationLandblock =
                    current.Landcell & 0xFFFF0000u;

                if (current.DistanceTo(destination) > 100)
                {
                    Util.WriteToChat(
                        "[Nav] Test destination exceeds 100 meters.");

                    return;
                }

                int startX = (int)((current.Landcell >> 24) & 0xFF);
                int startY = (int)((current.Landcell >> 16) & 0xFF);

                int endX = (int)((destination.Landcell >> 24) & 0xFF);
                int endY = (int)((destination.Landcell >> 16) & 0xFF);

                int minX = Math.Min(startX, endX);
                int minY = Math.Min(startY, endY);

                int width = Math.Abs(startX - endX) + 1;
                int height = Math.Abs(startY - endY) + 1;

                uint originLandblock =
                    ((uint)minX << 24) |
                    ((uint)minY << 16);

                double originX = minX * 192.0;
                double originY = minY * 192.0;

                string directory = Path.GetDirectoryName(
                    Process.GetCurrentProcess().MainModule.FileName);

                Util.WriteToChat("[Nav] Building navigation mesh...");

                using (var cells = new CellDatabase(
                    Path.Combine(directory, "client_cell_1.dat"),
                    DatAccessType.Read))
                using (var portals = new PortalDatabase(
                    Path.Combine(directory, "client_portal.dat"),
                    DatAccessType.Read))
                {
                    var region = portals.Get<Region>(0x13000000u);

                    var geometry = navigationMixed
                        ? SurfaceNavigationGeometry.Build(
                            cells,
                            portals,
                            region,
                            current.IsInterior
                                ? current.Landcell
                                : destination.Landcell)
                        : navigationInterior
                            ? InteriorGeometry.BuildConnected(
                                cells,
                                portals,
                                current.Landcell,
                                256,
                                destination.Landcell)
                            : OutdoorAreaGeometry.Build(
                                cells,
                                portals,
                                region,
                                originLandblock,
                                width,
                                height);

                    var settings = new RcNavMeshBuildSettings
                    {
                        cellSize = (navigationInterior || navigationMixed) ? 0.2f : 0.5f,
                        cellHeight = (navigationInterior || navigationMixed) ? 0.1f : 0.2f,
                        agentHeight = 2.0f,
                        agentRadius = 0.4f,
                        agentMaxClimb = (navigationInterior || navigationMixed) ? 1.0f : 0.5f,
                        agentMaxSlope = 45f,
                        tiled = false
                    };

                    var result =
                        new SoloNavMeshBuilder().Build(
                            geometry, settings);

                    if (!result.Success)
                    {
                        Util.WriteToChat("[Nav] Mesh build failed.");
                        return;
                    }

                    var start = new RcVec3f(
                        (float)(current.X - originX),
                        (float)current.Z,
                        (float)(current.Y - originY));

                    var end = new RcVec3f(
                        (float)(destination.X - originX),
                        (float)destination.Z,
                        (float)(destination.Y - originY));

                    if (!NavMeshRoutePlanner.TryFindRoute(
                        result.NavMesh,
                        start,
                        end,
                        out var route,
                        out string error))
                    {
                        Util.WriteToChat($"[Nav] {error}");
                        return;
                    }

                    waypoints.Clear();

                    foreach (var point in route)
                    {
                        waypoints.Add(new WorldPosition(
                            point.X + originX,
                            point.Z + originY,
                            point.Y,
                            0));
                    }
                }

                if (waypoints.Count == 0)
                    return;

                waypointIndex = 0;
                lastPosition = current;
                navigationStarted = DateTime.UtcNow;
                IsActive = true;
                LastResult = NavigationResult.Running;

                Util.WriteToChat(
                    $"[Nav] Route ready: {waypoints.Count} waypoints.");

                StartNextWaypoint();
            }
            catch (Exception ex)
            {
                Stop();
                Util.LogException(ex);
            }
        }

        private static void StartNextWaypoint()
        {
            if (waypointIndex >= waypoints.Count)
            {
                if (!WorldPosition.TryGetCurrent(out var current) ||
                    current.IsInterior != activeDestination.IsInterior ||
                    current.DistanceTo(activeDestination) > 2.5 ||
                    Math.Abs(current.Z - activeDestination.Z) > 1.5 ||
                    current.DistanceTo(waypoints[waypoints.Count - 1]) > 0.6)
                {
                    Stop(
                        "Destination tolerance not met.",
                        NavigationResult.Failed);

                    return;
                }

                Stop(
                    "Destination reached.",
                    NavigationResult.Arrived);

                return;
            }

            var target = waypoints[waypointIndex];

            Util.WriteToChat(
                $"[Nav] Waypoint {waypointIndex + 1}/{waypoints.Count} " +
                $"X={target.X:F2}, Y={target.Y:F2}, Z={target.Z:F2}");

            navigator = new LocalNavigator(
                        target,
                        arrivalDistance:
                            (navigationInterior || navigationMixed) ? 0.25 : 0.5, maxDistance: 100,
                        maxVerticalDifference:
                            (navigationInterior || navigationMixed)
                                ? 1.0
                                : double.PositiveInfinity);
        }
        public static bool TryStart(WorldPosition destination)
        {
            if (IsActive)
                return false;

            Start(destination);

            return IsActive;
        }
        public static void Update()
        {
            if (!IsActive)
                return;

            try
            {
                if (CoreManager.Current.CharacterFilter.Id != activeCharacter ||
                    !WorldPosition.TryGetCurrent(out var current) ||
                    (!navigationMixed &&
                     current.IsInterior != navigationInterior) ||
                    ((navigationInterior || navigationMixed) &&
                     (current.Landcell & 0xFFFF0000u) != navigationLandblock))
                {
                    Stop("Character or navigation environment changed.");
                    return;
                }

                if (current.DistanceTo(lastPosition) > 12 ||
                    Math.Abs(current.Z - lastPosition.Z) > 12)
                {
                    Stop("Unexpected position change.");
                    return;
                }

                lastPosition = current;

                if ((DateTime.UtcNow - navigationStarted)
                    .TotalSeconds > 90)
                {
                    Stop("Navigation timed out.");
                    return;
                }

                if (navigator == null)
                {
                    Stop("Navigator unavailable.");
                    return;
                }

                if (CoreManager.Current.Actions.ChatState)
                {
                    Stop("Navigation cancelled by chat input.");
                    return;
                }

                var doorResult = DoorNavigator.Update(
                    current,
                    waypoints[waypointIndex]);

                switch (doorResult)
                {
                    case DoorResult.Waiting:
                        return;

                    case DoorResult.Opened:
                        navigator.Cancel();
                        StartNextWaypoint();
                        return;

                    case DoorResult.Failed:
                        Stop("Door is blocking navigation.");
                        return;
                }

                var result = navigator.Update();

                switch (result)
                {
                    case NavigationResult.Running:
                        return;

                    case NavigationResult.Arrived:
                        waypointIndex++;
                        StartNextWaypoint();
                        break;

                    default:
                        Stop($"Waypoint failed: {result}", result);
                        break;
                }
            }
            catch (Exception ex)
            {
                Stop("Navigation error.");
                Util.LogException(ex);
            }
        }

        public static void Stop(
            string reason = null,
            NavigationResult result = NavigationResult.Cancelled)
        {
            DoorNavigator.Reset();

            if (!IsActive && navigator == null)
                return;

            navigator?.Cancel();
            navigator = null;

            LastResult = result;

            MovementController.Stop();

            IsActive = false;
            waypoints.Clear();
            waypointIndex = 0;

            if (!string.IsNullOrEmpty(reason))
                Util.WriteToChat($"[Nav] {reason}");
        }

        public static void Reset()
        {
            Stop();
            markedPosition = null;
            markedCharacter = 0;
        }

        public static void PrintStatus()
        {
            Util.WriteToChat(
                IsActive
                    ? $"[Nav] Waypoint {waypointIndex + 1}/{waypoints.Count}"
                    : "[Nav] Navigation inactive.");
        }
    }
}