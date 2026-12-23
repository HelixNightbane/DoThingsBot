using System;
using System.Collections.Generic;
using DatReaderWriter.DBObjs;
using DotRecast.Recast.Toolset.Geom;

namespace DoThingsBot.Navigation
{
    public static class OutdoorGeometry
    {
        private const int GridSize = 9;
        private const int CellsPerBlock = 8;
        private const float CellSize = 24f;

        public static DemoInputGeomProvider Build(
            uint landblockId,
            LandBlock landblock,
            Region region)
        {
            var vertices = new List<float>();
            var faces = new List<int>();

            uint blockX = (landblockId >> 24) & 0xFF;
            uint blockY = (landblockId >> 16) & 0xFF;

            var heightTable = region.LandDefs.LandHeightTable;

            // Construct the 9x9 terrain vertex grid.
            for (int x = 0; x < GridSize; x++)
            {
                for (int y = 0; y < GridSize; y++)
                {
                    int index = x * GridSize + y;

                    float height =
                        heightTable[landblock.Height[index]];

                    // Recast coordinates: X, Height, Y
                    vertices.Add(x * CellSize);
                    vertices.Add(height);
                    vertices.Add(y * CellSize);
                }
            }

            // Generate two triangles per terrain square.
            for (int x = 0; x < CellsPerBlock; x++)
            {
                for (int y = 0; y < CellsPerBlock; y++)
                {
                    int sw = x * GridSize + y;
                    int nw = sw + 1;
                    int se = sw + GridSize;
                    int ne = se + 1;

                    uint globalX =
                        blockX * 8u + (uint)x;

                    uint globalY =
                        blockY * 8u + (uint)y;

                    if (SplitSouthwestToNortheast(
                        globalX, globalY))
                    {
                        AddTriangle(faces, sw, ne, se);
                        AddTriangle(faces, sw, nw, ne);
                    }
                    else
                    {
                        AddTriangle(faces, sw, nw, se);
                        AddTriangle(faces, ne, se, nw);
                    }
                }
            }

            Util.WriteToChat(
                $"[Outdoor] Landblock: 0x{landblockId:X8}");

            Util.WriteToChat(
                $"[Outdoor] Vertices: {vertices.Count / 3}");

            Util.WriteToChat(
                $"[Outdoor] Triangles: {faces.Count / 3}");

            return new DemoInputGeomProvider(
                vertices.ToArray(),
                faces.ToArray());
        }

        private static void AddTriangle(
            List<int> faces,
            int a,
            int b,
            int c)
        {
            faces.Add(a);
            faces.Add(b);
            faces.Add(c);
        }

        private static bool SplitSouthwestToNortheast(
            uint x,
            uint y)
        {
            unchecked
            {
                uint split =
                    y * (x * 214614067u + 1813693831u)
                    - x * 1109124029u
                    - 1369149221u;

                return split >= 0x80000000u;
            }
        }
    }
}