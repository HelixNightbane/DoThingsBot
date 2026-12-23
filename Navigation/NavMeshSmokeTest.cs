using System;
using System.Collections.Generic;
using DotRecast.Core.Numerics;
using DotRecast.Detour;
using DotRecast.Recast.Toolset;
using DotRecast.Recast.Toolset.Builder;
using DotRecast.Recast.Toolset.Geom;
using DotRecast.Recast.Toolset.Tools;

namespace DoThingsBot.Navigation
{
    internal static class NavMeshSmokeTest
    {
        public static void Run()
        {
            var vertices = new List<float>();
            var faces = new List<int>();

            // Four floor sections surrounding an obstacle.
            AddFloor(vertices, faces, 0, 0, 8, 20);
            AddFloor(vertices, faces, 12, 0, 20, 20);
            AddFloor(vertices, faces, 8, 0, 12, 5);
            AddFloor(vertices, faces, 8, 15, 12, 20);

            var geometry = new DemoInputGeomProvider(
                vertices.ToArray(),
                faces.ToArray());

            var settings = new RcNavMeshBuildSettings
            {
                cellSize = 0.2f,
                cellHeight = 0.2f,
                agentHeight = 2.0f,
                agentRadius = 0.5f,
                agentMaxClimb = 0.5f,
                minRegionSize = 2,
                mergedRegionSize = 4
            };

            var builder = new SoloNavMeshBuilder();

            var result = builder.Build(geometry, settings);

            if (!result.Success || result.NavMesh == null)
            {
                Util.WriteToChat("[NavMesh] Build failed.");
                return;
            }

            Util.WriteToChat("[NavMesh] Mesh built successfully.");

            var query = new DtNavMeshQuery(result.NavMesh);
            var filter = new DtQueryDefaultFilter();

            var start = new RcVec3f(3, 0, 10);
            var end = new RcVec3f(17, 0, 10);

            var extents = new RcVec3f(2, 2, 2);

            var startStatus = query.FindNearestPoly(
                start,
                extents,
                filter,
                out long startRef,
                out var startPoint,
                out bool startOverPoly);

            var endStatus = query.FindNearestPoly(
                end,
                extents,
                filter,
                out long endRef,
                out var endPoint,
                out bool endOverPoly);

            if (!startStatus.Succeeded() ||
                !endStatus.Succeeded() ||
                startRef == 0 ||
                endRef == 0)
            {
                Util.WriteToChat(
                    "[NavMesh] Unable to locate endpoints.");

                return;
            }

            var polygons = new List<long>();
            var path = new List<DtStraightPath>();

            var tool = new RcTestNavMeshTool();

            var status = tool.FindStraightPath(
                query,
                startRef,
                endRef,
                startPoint,
                endPoint,
                filter,
                true,
                ref polygons,
                ref path,
                0);

            if (!status.Succeeded() ||
                polygons.Count == 0 ||
                polygons[polygons.Count - 1] != endRef ||
                path.Count == 0)
            {
                Util.WriteToChat("[NavMesh] No complete route found.");
                return;
            }

            Util.WriteToChat(
                $"[NavMesh] Route found: {path.Count} points.");

            foreach (var point in path)
            {
                Util.WriteToChat(
                    $"[NavMesh] X={point.pos.X:F2}, " +
                    $"Y={point.pos.Y:F2}, " +
                    $"Z={point.pos.Z:F2}");
            }
        }

        private static void AddFloor(
            List<float> vertices,
            List<int> faces,
            float x1, float z1,
            float x2, float z2)
        {
            int index = vertices.Count / 3;

            vertices.AddRange(new float[]
            {
                x1, 0, z1,
                x2, 0, z1,
                x2, 0, z2,
                x1, 0, z2
            });

            faces.AddRange(new int[]
            {
                index, index + 2, index + 1,
                index, index + 3, index + 2
            });
        }
    }
}