using System;
using System.Collections.Generic;
using DatReaderWriter;
using DatReaderWriter.DBObjs;
using DotRecast.Recast.Toolset.Geom;

namespace DoThingsBot.Navigation
{
    internal static class SurfaceNavigationGeometry
    {
        public static DemoInputGeomProvider Build(
            CellDatabase cells,
            PortalDatabase portals,
            Region region,
            uint interiorCellId)
        {
            uint blockId =
                interiorCellId & 0xFFFF0000u;

            var info = cells.Get<LandBlockInfo>(
                blockId | 0xFFFEu);

            if (info == null)
                throw new Exception(
                    "Surface building information unavailable.");

            var loadedCells = new HashSet<uint>();

            var interior = InteriorGeometry.BuildConnected(
                cells,
                portals,
                interiorCellId,
                256,
                0,
                loadedCells);

            bool connectedToSurface = false;

            foreach (var building in info.Buildings)
            {
                foreach (var portal in building.Portals)
                {
                    uint entranceCell =
                        blockId | (uint)portal.OtherCellId;

                    if (loadedCells.Contains(entranceCell))
                    {
                        connectedToSurface = true;
                        break;
                    }
                }

                if (connectedToSurface)
                    break;
            }

            if (!connectedToSurface)
            {
                throw new Exception(
                    "No surface building entrance found " +
                    "in the loaded interior geometry.");
            }

            var outdoor = OutdoorAreaGeometry.Build(
                cells,
                portals,
                region,
                blockId,
                1,
                1);

            var vertices = new List<float>(outdoor.vertices);
            var faces = new List<int>(outdoor.faces);

            int vertexOffset = vertices.Count / 3;

            vertices.AddRange(interior.vertices);

            foreach (int face in interior.faces)
            {
                faces.Add(face + vertexOffset);
            }

            Util.WriteToChat(
                "[SurfaceNav] Surface entrance identified.");

            Util.WriteToChat(
                $"[SurfaceNav] Combined triangles: " +
                $"{faces.Count / 3}");

            return new DemoInputGeomProvider(
                vertices.ToArray(),
                faces.ToArray());
        }
    }
}