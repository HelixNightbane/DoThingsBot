using System;
using System.Collections.Generic;
using DatReaderWriter;
using DatReaderWriter.DBObjs;
using DotRecast.Recast.Toolset.Geom;

namespace DoThingsBot.Navigation
{
    public static class OutdoorAreaGeometry
    {
        private const float LandblockSize = 192f;

        public static DemoInputGeomProvider Build(
            CellDatabase cells,
            PortalDatabase portals,
            Region region,
            uint originLandblock,
            int width,
            int height)
        {
            if (width < 1 || width > 3 ||
                height < 1 || height > 3)
            {
                throw new ArgumentOutOfRangeException(
                    "Navigation area must be between 1x1 and 3x3.");
            }

            var vertices = new List<float>();
            var faces = new List<int>();

            int originX = (int)((originLandblock >> 24) & 0xFF);
            int originY = (int)((originLandblock >> 16) & 0xFF);

            int loaded = 0;

            for (int x = 0; x < width; x++)
            {
                for (int y = 0; y < height; y++)
                {
                    int blockX = originX + x;
                    int blockY = originY + y;

                    if (blockX > 255 || blockY > 255)
                        continue;

                    uint blockId =
                        ((uint)blockX << 24) |
                        ((uint)blockY << 16);

                    var terrain = cells.Get<LandBlock>(
                        blockId | 0xFFFFu);

                    if (terrain == null)
                    {
                        Util.WriteToChat(
                            $"[Area] Missing terrain: 0x{blockId:X8}");

                        continue;
                    }

                    var geometry = OutdoorGeometry.Build(
                        blockId,
                        terrain,
                        region);

                    var info = cells.Get<LandBlockInfo>(
                        blockId | 0xFFFEu);

                    if (info != null)
                    {
                        geometry = OutdoorCollisionGeometry.Build(
                            geometry,
                            info,
                            portals);
                    }

                    int vertexOffset = vertices.Count / 3;

                    float offsetX = x * LandblockSize;
                    float offsetY = y * LandblockSize;

                    // Move this landblock into the shared
                    // navigation coordinate system.
                    for (int i = 0;
                         i < geometry.vertices.Length;
                         i += 3)
                    {
                        vertices.Add(
                            geometry.vertices[i] + offsetX);

                        vertices.Add(
                            geometry.vertices[i + 1]);

                        vertices.Add(
                            geometry.vertices[i + 2] + offsetY);
                    }

                    foreach (int face in geometry.faces)
                    {
                        faces.Add(face + vertexOffset);
                    }

                    loaded++;
                }
            }

            if (faces.Count == 0)
                throw new Exception("No outdoor geometry loaded.");

            Util.WriteToChat(
                $"[Area] Landblocks loaded: {loaded}");

            Util.WriteToChat(
                $"[Area] Total vertices: {vertices.Count / 3}");

            Util.WriteToChat(
                $"[Area] Total triangles: {faces.Count / 3}");

            return new DemoInputGeomProvider(
                vertices.ToArray(),
                faces.ToArray());
        }
    }
}