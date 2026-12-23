using System;
using System.Collections.Generic;
using System.Numerics;
using DatReaderWriter;
using DatReaderWriter.DBObjs;
using DatReaderWriter.Types;
using DatReaderWriter.Enums;

namespace DoThingsBot.Navigation
{
    public sealed class StaticObjectGeometry
    {
        private readonly PortalDatabase _portals;

        private readonly Dictionary<uint, GfxObj> _gfxCache =
            new Dictionary<uint, GfxObj>();

        private readonly Dictionary<uint, Setup> _setupCache =
            new Dictionary<uint, Setup>();

        public int ModelsLoaded { get; private set; }
        public int TrianglesAdded { get; private set; }
        public int PrimitiveModels { get; private set; }
        public int SkippedModels { get; private set; }

        public StaticObjectGeometry(PortalDatabase portals)
        {
            _portals = portals;
        }

        public void AppendModel(
            uint modelId,
            Frame worldFrame,
            List<float> vertices,
            List<int> faces)
        {
            uint type = modelId & 0xFF000000u;

            switch (type)
            {
                case 0x01000000u:
                    AppendGfx(
                        modelId,
                        worldFrame,
                        null,
                        Vector3.One,
                        vertices,
                        faces);
                    break;

                case 0x02000000u:
                    AppendSetup(
                        modelId,
                        worldFrame,
                        vertices,
                        faces);
                    break;

                default:
                    SkippedModels++;
                    break;
            }
        }

        private void AppendSetup(
            uint modelId,
            Frame worldFrame,
            List<float> vertices,
            List<int> faces)
        {
            if (!_setupCache.TryGetValue(modelId, out var setup))
            {
                setup = _portals.Get<Setup>(modelId);
                _setupCache[modelId] = setup;
            }

            if (setup == null)
            {
                SkippedModels++;
                return;
            }

            // Track primitive collision shapes for future support.
            if (setup.CylSpheres.Count > 0 ||
                setup.Spheres.Count > 0)
            {
                PrimitiveModels++;
            }

            setup.PlacementFrames.TryGetValue(
                Placement.Default, out var placement);

            int trianglesBeforeParts = TrianglesAdded;

            for (int i = 0; i < setup.Parts.Count; i++)
            {
                Frame partFrame = null;

                if (placement != null &&
                    i < placement.Frames.Count)
                {
                    partFrame = placement.Frames[i];
                }
                else if (setup.Parts.Count > 1)
                {
                    SkippedModels++;
                    continue;
                }

                Vector3 scale =
                    i < setup.DefaultScale.Count
                        ? setup.DefaultScale[i]
                        : Vector3.One;

                AppendGfx(
                    setup.Parts[i].DataId,
                    worldFrame,
                    partFrame,
                    scale,
                    vertices,
                    faces);
            }
            bool hasPhysicsPolygons = TrianglesAdded > trianglesBeforeParts;

            // Include cylinder collision primitives.
            foreach (var cylinder in setup.CylSpheres)
            {
                AppendCylinder(
                    cylinder.Origin,
                    cylinder.Radius,
                    cylinder.Height,
                    worldFrame,
                    vertices,
                    faces);
            }

            // Use conservative collision bounds for spheres
            // when detailed collision geometry is unavailable.
            if (!hasPhysicsPolygons)
            {
                foreach (var sphere in setup.Spheres)
                {
                    AppendCylinder(
                        sphere.Origin - new Vector3(0, 0, sphere.Radius),
                        sphere.Radius,
                        sphere.Radius * 2f,
                        worldFrame,
                        vertices,
                        faces);
                }
            }
        }

        private void AppendGfx(
            uint modelId,
            Frame worldFrame,
            Frame partFrame,
            Vector3 scale,
            List<float> vertices,
            List<int> faces)
        {
            if (!_gfxCache.TryGetValue(modelId, out var gfx))
            {
                gfx = _portals.Get<GfxObj>(modelId);
                _gfxCache[modelId] = gfx;
            }

            if (gfx == null)
            {
                SkippedModels++;
                return;
            }

            if (gfx.PhysicsPolygons.Count == 0)
                return;

            ModelsLoaded++;

            foreach (var polygon in gfx.PhysicsPolygons.Values)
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
                        gfx.VertexArray.Vertices[vertexId].Origin;

                    position *= scale;

                    // Transform the setup part.
                    if (partFrame != null)
                    {
                        position = Vector3.Transform(
                            position, partFrame.Orientation);

                        position += partFrame.Origin;
                    }

                    // Transform the placed world object.
                    position = Vector3.Transform(
                        position, worldFrame.Orientation);

                    position += worldFrame.Origin;

                    // AC Z-up to Recast Y-up.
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

                    TrianglesAdded++;
                }
            }
        }
        private void AppendCylinder(
    Vector3 origin,
    float radius,
    float height,
    Frame frame,
    List<float> vertices,
    List<int> faces)
        {
            if (radius <= 0 || height <= 0)
                return;

            const int sides = 12;

            // Slightly enlarge the polygon so it encloses
            // the actual circular collision boundary.
            radius /= (float)Math.Cos(Math.PI / sides);

            Vector3 top = origin + new Vector3(0, 0, height);

            for (int i = 0; i < sides; i++)
            {
                double a = i * Math.PI * 2 / sides;
                double b = (i + 1) * Math.PI * 2 / sides;

                var offsetA = new Vector3(
                    (float)Math.Cos(a) * radius,
                    (float)Math.Sin(a) * radius,
                    0);

                var offsetB = new Vector3(
                    (float)Math.Cos(b) * radius,
                    (float)Math.Sin(b) * radius,
                    0);

                Vector3 bottomA = origin + offsetA;
                Vector3 bottomB = origin + offsetB;
                Vector3 topA = top + offsetA;
                Vector3 topB = top + offsetB;

                // Cylinder walls.
                AppendPrimitiveTriangle(
                    bottomA, bottomB, topB,
                    frame, vertices, faces);

                AppendPrimitiveTriangle(
                    bottomA, topB, topA,
                    frame, vertices, faces);

                // Top and bottom caps.
                AppendPrimitiveTriangle(
                    top, topA, topB,
                    frame, vertices, faces);

                AppendPrimitiveTriangle(
                    origin, bottomB, bottomA,
                    frame, vertices, faces);
            }
        }

        private void AppendPrimitiveTriangle(
            Vector3 a,
            Vector3 b,
            Vector3 c,
            Frame frame,
            List<float> vertices,
            List<int> faces)
        {
            int first = vertices.Count / 3;

            AppendPrimitiveVertex(a, frame, vertices);
            AppendPrimitiveVertex(c, frame, vertices);
            AppendPrimitiveVertex(b, frame, vertices);

            faces.Add(first);
            faces.Add(first + 1);
            faces.Add(first + 2);

            TrianglesAdded++;
        }

        private void AppendPrimitiveVertex(
            Vector3 position,
            Frame frame,
            List<float> vertices)
        {
            position = Vector3.Transform(
                position, frame.Orientation);

            position += frame.Origin;

            vertices.Add(position.X);
            vertices.Add(position.Z);
            vertices.Add(position.Y);
        }
    }
}