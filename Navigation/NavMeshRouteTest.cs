using System.Collections.Generic;
using DotRecast.Core.Numerics;
using DotRecast.Detour;

namespace DoThingsBot.Navigation
{
    public static class NavMeshRouteTest
    {
        public static void Run(DtNavMesh mesh, RcVec3f? startOverride = null)
        {
            var query = new DtNavMeshQuery(mesh);
            var filter = new DtQueryDefaultFilter();

            // Center of our original test room.
            var start = startOverride ?? new RcVec3f(70f, 0f, -80f);
            var extents = new RcVec3f(2f, 2f, 2f);

            var status = query.FindNearestPoly(
                start,
                extents,
                filter,
                out long startRef,
                out RcVec3f startPosition,
                out _);

            if (!status.Succeeded() || startRef == 0)
            {
                Util.WriteToChat(
                    "[NavMesh] No starting polygon found.");
                return;
            }

            Util.WriteToChat(
                $"[NavMesh] Start: {startPosition}");

            long bestRef = 0;
            float bestDistance = -1f;
            int reachable = 0;
            int total = 0;

            RcVec3f bestPosition = startPosition;
            List<long> bestPath = null;

            for (int t = 0; t < mesh.GetMaxTiles(); t++)
            {
                var tile = mesh.GetTile(t);

                if (tile == null || tile.data == null)
                    continue;

                long baseRef = mesh.GetPolyRefBase(tile);

                for (int i = 0; i < tile.data.header.polyCount; i++)
                {
                    total++;

                    long targetRef = baseRef | (long)i;

                    var targetPosition =
                        mesh.GetPolyCenter(targetRef);

                    var path = new List<long>();

                    var pathStatus = query.FindPath(
                        startRef,
                        targetRef,
                        startPosition,
                        targetPosition,
                        filter,
                        ref path,
                        DtFindPathOption.NoOption);

                    // Reject partial paths.
                    if (!pathStatus.Succeeded() ||
                        path.Count == 0 ||
                        path[path.Count - 1] != targetRef)
                    {
                        continue;
                    }

                    reachable++;

                    float dx = targetPosition.X - startPosition.X;
                    float dy = targetPosition.Y - startPosition.Y;
                    float dz = targetPosition.Z - startPosition.Z;

                    float distance =
                        dx * dx + dy * dy + dz * dz;

                    if (distance <= bestDistance)
                        continue;

                    bestDistance = distance;
                    bestRef = targetRef;
                    bestPosition = targetPosition;
                    bestPath = path;
                }
            }

            Util.WriteToChat(
                $"[NavMesh] Reachable polygons: {reachable}/{total}");

            if (bestRef == 0 || bestPath == null)
            {
                Util.WriteToChat("[NavMesh] No complete route found.");
                return;
            }

            var straightPath = new List<DtStraightPath>();

            var straightStatus = query.FindStraightPath(
                startPosition,
                bestPosition,
                bestPath,
                ref straightPath,
                256,
                0);

            if (!straightStatus.Succeeded())
            {
                Util.WriteToChat(
                    "[NavMesh] Straight path generation failed.");
                return;
            }

            Util.WriteToChat(
                $"[NavMesh] Destination: {bestPosition}");

            Util.WriteToChat(
                $"[NavMesh] Route polygons: {bestPath.Count}");

            Util.WriteToChat(
                $"[NavMesh] Route waypoints: {straightPath.Count}");

            foreach (var point in straightPath)
            {
                // Convert back to AC's Z-up coordinates.
                Util.WriteToChat(
                    $"[Waypoint] X={point.pos.X:F2}, " +
                    $"Y={point.pos.Z:F2}, " +
                    $"Z={point.pos.Y:F2}");
            }
        }
    }
}