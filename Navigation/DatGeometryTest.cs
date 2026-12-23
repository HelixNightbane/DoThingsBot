using System;
using System.Diagnostics;
using System.IO;
using DatReaderWriter;
using DatReaderWriter.DBObjs;
using DatReaderWriter.Options;
using DotRecast.Recast.Toolset;
using DotRecast.Recast.Toolset.Builder;
using DotRecast.Core.Numerics;

namespace DoThingsBot.Navigation
{
    public static class DatGeometryTest
    {
        public static void Run()
        {
            try
            {
                string directory = Path.GetDirectoryName(
                    Process.GetCurrentProcess().MainModule.FileName);

                string cellPath = Path.Combine(
                    directory, "client_cell_1.dat");

                string portalPath = Path.Combine(
                    directory, "client_portal.dat");

                Util.WriteToChat($"[DAT] Game directory: {directory}");

                if (!File.Exists(cellPath) || !File.Exists(portalPath))
                {
                    Util.WriteToChat("[DAT] Required DAT files not found.");
                    return;
                }

                using (var cells = new CellDatabase(
                    cellPath, DatAccessType.Read))
                using (var portals = new PortalDatabase(
                    portalPath, DatAccessType.Read))
                {
                    Util.WriteToChat("[DAT] Databases opened.");

                    var region = portals.Get<Region>(0x13000000u);

                    Util.WriteToChat(
                        $"[DAT] Region loaded: {region != null}");

                    var landblock = cells.Get<LandBlock>(0xB7AEFFFFu);

                    if (landblock != null)
                    {
                        Util.WriteToChat(
                            $"[DAT] Terrain vertices: {landblock.Height.Length}");

                        Util.WriteToChat(
                            $"[DAT] Terrain entries: {landblock.Terrain.Length}");

                        var outdoorGeometry = OutdoorAreaGeometry.Build(cells,portals,region,0xB7AE0000u,2,1);

                        Util.WriteToChat(
                            $"[Outdoor] Min: {outdoorGeometry.GetMeshBoundsMin()}");

                        Util.WriteToChat(
                            $"[Outdoor] Max: {outdoorGeometry.GetMeshBoundsMax()}");

                        var outdoorSettings = new RcNavMeshBuildSettings
                        {
                            cellSize = 0.5f,
                            cellHeight = 0.2f,
                            agentHeight = 2.0f,
                            agentRadius = 0.4f,
                            agentMaxClimb = 0.5f,
                            agentMaxSlope = 45f,
                            tiled = false
                        };

                        var outdoorBuilder = new SoloNavMeshBuilder();

                        var outdoorResult = outdoorBuilder.Build(
                            outdoorGeometry,
                            outdoorSettings);

                        Util.WriteToChat(
                            $"[Outdoor] Mesh built: {outdoorResult.Success}");

                        if (outdoorResult.Success)
                        {
                            var outdoorTile = outdoorResult.NavMesh.GetTile(0);

                            Util.WriteToChat(
                                $"[Outdoor] Polygons: " +
                                $"{outdoorTile.data.header.polyCount}");

                            NavMeshRouteTest.Run(outdoorResult.NavMesh,new RcVec3f(77.16f, 110.005f, 74.69f));
                            
                            var startPoint = new RcVec3f(77.16f, 110.005f, 74.69f);

                            var destinationPoint = new RcVec3f(53.918f, 106.991f, 69.649f);

                            if (NavMeshRoutePlanner.TryFindRoute(
                                outdoorResult.NavMesh,
                                startPoint,
                                destinationPoint,
                                out var waypoints,
                                out string error))
                            {
                                Util.WriteToChat(
                                    $"[Route] Calculated {waypoints.Count} waypoints.");

                                foreach (var waypoint in waypoints)
                                {
                                    Util.WriteToChat(
                                        $"[Route] World X={waypoint.X + 35136:F3}, " +
                                        $"Y={waypoint.Z + 33408:F3}, " +
                                        $"Z={waypoint.Y:F3}");
                                }
                            }
                            else
                            {
                                Util.WriteToChat($"[Route] Failed: {error}");
                            }
                        }
                    }

                    var cell = cells.Get<EnvCell>(0x00070145u);

                    if (cell != null)
                    {
                        Util.WriteToChat(
                            $"[DAT] Interior cell loaded.");

                        Util.WriteToChat(
                            $"[DAT] Cell portals: {cell.CellPortals.Count}");

                        Util.WriteToChat(
                            $"[DAT] Static objects: {cell.StaticObjects.Count}");

                        uint environmentId =
                            0x0D000000u | (uint)cell.EnvironmentId;

                        var environment = portals.Get<
                            DatReaderWriter.DBObjs.Environment>(
                                environmentId);

                        if (environment != null)
                        {
                            var geometry = InteriorGeometry.BuildConnected(cells,portals,0x00070145u,32);

                            Util.WriteToChat(
                                $"[Geometry] Min: {geometry.GetMeshBoundsMin()}");

                            Util.WriteToChat(
                                $"[Geometry] Max: {geometry.GetMeshBoundsMax()}");

                            var settings = new RcNavMeshBuildSettings
                            {
                                cellSize = 0.2f,
                                cellHeight = 0.1f,
                                agentHeight = 2.0f,
                                agentRadius = 0.4f,
                                agentMaxClimb = 0.5f,
                                agentMaxSlope = 45f,
                                tiled = false
                            };

                            var builder = new SoloNavMeshBuilder();
                            var result = builder.Build(geometry, settings);

                            Util.WriteToChat(
                                $"[NavMesh] Real geometry build: {result.Success}");
                            
                            if (result.Success)
                            {
                                var tile = result.NavMesh.GetTile(0);

                                Util.WriteToChat(
                                    $"[NavMesh] Polygons: {tile.data.header.polyCount}");

                                NavMeshRouteTest.Run(result.NavMesh);
                            }
                        }
                    }
                }

                Util.WriteToChat("[DAT] Test finished.");
            }
            catch (Exception ex)
            {
                Util.WriteToChat($"[DAT] Error: {ex.Message}");
                Util.WriteToDebugLog(ex.ToString());
            }
        }
    }
}