using System;
using System.Collections.Generic;
using System.Numerics;
using DatReaderWriter;
using DatReaderWriter.DBObjs;
using DotRecast.Recast.Toolset.Geom;

using DatEnvironment = DatReaderWriter.DBObjs.Environment;

namespace DoThingsBot.Navigation
{
    public static class InteriorGeometry
    {
        public static DemoInputGeomProvider BuildConnected(
            CellDatabase cells,
            PortalDatabase portals,
            uint startingCellId,
            int maxCells = 32,
            uint destinationCellId = 0,
            HashSet<uint> loadedCellIds = null)
        {
            var vertices = new List<float>();
            var faces = new List<int>();

            var pending = new Queue<uint>();
            var visited = new HashSet<uint>();

            var staticGeometry = new StaticObjectGeometry(portals);

            int staticObjectCount = 0;

            pending.Enqueue(startingCellId);

            int loaded = 0;
            bool destinationLoaded = false;

            int hardLimit = Math.Max(maxCells, 1024);
            int requiredCells = maxCells;

            while (pending.Count > 0 &&
                   visited.Count < hardLimit &&
                   (visited.Count < requiredCells ||
                    (destinationCellId != 0 && !destinationLoaded)))
            {
                uint cellId = pending.Dequeue();

                if (!visited.Add(cellId))
                    continue;

                var cell = cells.Get<EnvCell>(cellId);

                if (cell == null)
                    continue;

                uint environmentId =
                    0x0D000000u | (uint)cell.EnvironmentId;

                var environment =
                    portals.Get<DatEnvironment>(environmentId);

                if (environment == null)
                    continue;

                AppendCell(
                    cell,
                    environment,
                    vertices,
                    faces);

                loadedCellIds?.Add(cellId);

                if (cellId == destinationCellId)
                {
                    destinationLoaded = true;

                    requiredCells = Math.Min(
                        hardLimit,
                        Math.Max(requiredCells, visited.Count + 32));
                }

                foreach (var obj in cell.StaticObjects)
                {
                    staticGeometry.AppendModel(
                        obj.Id,
                        obj.Frame,
                        vertices,
                        faces);

                    staticObjectCount++;
                }

                loaded++;

                // Discover directly connected interior cells.
                foreach (var portal in cell.CellPortals)
                {
                    uint other = portal.OtherCellId;

                    // Ignore outdoor cells and invalid IDs.
                    if (other < 0x0100 || other >= 0xFFFE)
                        continue;

                    uint nextCellId =
                        (cellId & 0xFFFF0000u) | other;

                    if (!visited.Contains(nextCellId))
                        pending.Enqueue(nextCellId);
                }
            }

            if (destinationCellId != 0 && !destinationLoaded)
            {
                throw new InvalidOperationException(
                    $"Destination cell 0x{destinationCellId:X8} " +
                    $"was not found after scanning {visited.Count} cells.");
            }

            if (destinationCellId != 0)
            {
                Util.WriteToChat(
                    $"[Geometry] Starting cell: 0x{startingCellId:X8}");

                Util.WriteToChat(
                    $"[Geometry] Destination cell: 0x{destinationCellId:X8}");

                Util.WriteToChat(
                    $"[Geometry] Destination cell loaded: {destinationLoaded}");
            }

            if (faces.Count == 0)
                throw new Exception("No collision geometry found.");

            Util.WriteToChat(
                $"[Interior] Static objects: {staticObjectCount}");

            Util.WriteToChat(
                $"[Interior] Static collision triangles: " +
                $"{staticGeometry.TrianglesAdded}");

            Util.WriteToChat(
                $"[Interior] Skipped models/parts: " +
                $"{staticGeometry.SkippedModels}");

            Util.WriteToChat(
                $"[Geometry] Loaded cells: {loaded}");

            Util.WriteToChat(
                $"[Geometry] Vertices: {vertices.Count / 3}");

            Util.WriteToChat(
                $"[Geometry] Triangles: {faces.Count / 3}");

            if (pending.Count > 0)
            {
                Util.WriteToChat(
                    "[Geometry] Cell traversal limit reached.");
            }

            return new DemoInputGeomProvider(
                vertices.ToArray(),
                faces.ToArray());
        }

        private static void AppendCell(
            EnvCell cell,
            DatEnvironment environment,
            List<float> vertices,
            List<int> faces)
        {
            if (!environment.Cells.TryGetValue(
                (uint)cell.CellStructure, out var structure))
            {
                return;
            }

            foreach (var polygon in structure.PhysicsPolygons.Values)
            {
                if (polygon.VertexIds.Count < 3)
                    continue;

                int first = vertices.Count / 3;

                for (int i = polygon.VertexIds.Count - 1;
                     i >= 0;
                     i--)
                {
                    ushort vertexId =
                        (ushort)polygon.VertexIds[i];

                    Vector3 position =
                        structure.VertexArray
                            .Vertices[vertexId].Origin;

                    position = Vector3.Transform(
                        position,
                        cell.Position.Orientation);

                    position += cell.Position.Origin;

                    // Convert AC Z-up to Recast Y-up.
                    vertices.Add(position.X);
                    vertices.Add(position.Z);
                    vertices.Add(position.Y);
                }

                for (int i = 1;
                     i < polygon.VertexIds.Count - 1;
                     i++)
                {
                    faces.Add(first);
                    faces.Add(first + i);
                    faces.Add(first + i + 1);
                }
            }
        }
    }
}