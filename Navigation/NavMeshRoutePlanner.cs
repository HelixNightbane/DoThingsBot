using System;
using System.Collections.Generic;
using DotRecast.Core.Numerics;
using DotRecast.Detour;

namespace DoThingsBot.Navigation
{
    public static class NavMeshRoutePlanner
    {
        public static bool TryFindRoute(
            DtNavMesh mesh,
            RcVec3f start,
            RcVec3f destination,
            out List<RcVec3f> waypoints,
            out string error)
        {
            waypoints = new List<RcVec3f>();
            error = null;

            if (mesh == null)
            {
                error = "Navigation mesh unavailable.";
                return false;
            }

            var query = new DtNavMeshQuery(mesh);
            var filter = new DtQueryDefaultFilter();
            var extents = new RcVec3f(1.25f, 2f, 1.25f);

            var startStatus = query.FindNearestPoly(
                start,
                extents,
                filter,
                out long startRef,
                out RcVec3f startPoint,
                out _);

            if (!startStatus.Succeeded() ||
                startRef == 0 ||
                !AcceptableSnap(start, startPoint))
            {
                error = "Starting position is not navigable.";
                return false;
            }

            var destinationExtents = new RcVec3f(2.5f, 2f, 2.5f);

            var endStatus = query.FindNearestPoly(
                destination,
                destinationExtents,
                filter,
                out long endRef,
                out RcVec3f endPoint,
                out _);

            if (!endStatus.Succeeded() || endRef == 0)
            {
                error = $"No navigation polygon near destination: {destination}";
                return false;
            }

            if (!AcceptableSnap(destination, endPoint, 2.0f, 1.5f))
            {
                error = $"Destination snap too far. " +
                        $"Requested: {destination}, Nearest: {endPoint}";

                return false;
            }

            if (!endStatus.Succeeded() ||
                endRef == 0 ||
                !AcceptableSnap(destination, endPoint))
            {
                error = "Destination is not navigable.";
                return false;
            }

            var corridor = new List<long>();

            var pathStatus = query.FindPath(
                startRef,
                endRef,
                startPoint,
                endPoint,
                filter,
                ref corridor,
                DtFindPathOption.NoOption);

            // Never accept an incomplete route.
            if (!pathStatus.Succeeded() ||
                corridor.Count == 0 ||
                corridor[corridor.Count - 1] != endRef)
            {
                error = "No complete route to destination.";
                return false;
            }

            var straightPath = new List<DtStraightPath>();

            var straightStatus = query.FindStraightPath(
                startPoint,
                endPoint,
                corridor,
                ref straightPath,
                512,
                0);

            if (!straightStatus.Succeeded() ||
                straightPath.Count == 0)
            {
                error = "Could not generate waypoints.";
                return false;
            }

            if (!AcceptableSnap(
                endPoint,
                straightPath[straightPath.Count - 1].pos,
                0.1f,
                0.1f))
            {
                error = "Waypoint route is incomplete.";
                return false;
            }

            foreach (var point in straightPath)
            {
                waypoints.Add(point.pos);
            }

            return true;
        }

        private static bool AcceptableSnap(
            RcVec3f requested,
            RcVec3f snapped,
            float maxHorizontal = 1f,
            float maxVertical = 1.5f)
        {
            float dx = requested.X - snapped.X;
            float dz = requested.Z - snapped.Z;
            float dy = requested.Y - snapped.Y;

            return dx * dx + dz * dz <=
                   maxHorizontal * maxHorizontal &&
                   Math.Abs(dy) <= maxVertical;
        }
    }
}