using System.Collections.Generic;
using DatReaderWriter;
using DatReaderWriter.DBObjs;
using DotRecast.Recast.Toolset.Geom;

namespace DoThingsBot.Navigation
{
    public static class OutdoorCollisionGeometry
    {
        public static DemoInputGeomProvider Build(
            DemoInputGeomProvider terrain,
            LandBlockInfo info,
            PortalDatabase portals)
        {
            var vertices = new List<float>(terrain.vertices);
            var faces = new List<int>(terrain.faces);

            var objects = new StaticObjectGeometry(portals);

            Util.WriteToChat(
                $"[Collision] Buildings: {info.Buildings.Count}");

            Util.WriteToChat(
                $"[Collision] Static objects: {info.Objects.Count}");

            foreach (var building in info.Buildings)
            {
                objects.AppendModel(
                    building.ModelId,
                    building.Frame,
                    vertices,
                    faces);
            }

            foreach (var obj in info.Objects)
            {
                objects.AppendModel(
                    obj.Id,
                    obj.Frame,
                    vertices,
                    faces);
            }

            Util.WriteToChat(
                $"[Collision] Models loaded: {objects.ModelsLoaded}");

            Util.WriteToChat(
                $"[Collision] Triangles added: {objects.TrianglesAdded}");

            Util.WriteToChat(
                $"[Collision] Models with primitives: {objects.PrimitiveModels}");

            Util.WriteToChat(
                $"[Collision] Skipped models/parts: {objects.SkippedModels}");

            Util.WriteToChat(
                $"[Collision] Total triangles: {faces.Count / 3}");

            return new DemoInputGeomProvider(
                vertices.ToArray(),
                faces.ToArray());
        }
    }
}