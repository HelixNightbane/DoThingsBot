using System;
using Decal.Adapter;
using System.Globalization;

namespace DoThingsBot.Navigation
{
    internal struct WorldPosition
    {
        public const double LandblockSize = 192.0;
        public const double MetersPerCoordinate = 240.0;
        public const double CoordinateOffset = 101.95;

        public double X { get; }
        public double Y { get; }
        public double Z { get; }
        public uint Landcell { get; }

        public double NorthSouth =>
            Y / MetersPerCoordinate - CoordinateOffset;

        public double EastWest =>
            X / MetersPerCoordinate - CoordinateOffset;
        public bool IsInterior =>
            (Landcell & 0xFFFF) >= 0x0100;

        public WorldPosition(
            double x, double y, double z, uint landcell)
        {
            X = x;
            Y = y;
            Z = z;
            Landcell = landcell;
        }

        public static WorldPosition FromMapCoordinates(
            double ns, double ew)
        {
            return new WorldPosition(
                (ew + CoordinateOffset) * MetersPerCoordinate,
                (ns + CoordinateOffset) * MetersPerCoordinate,
                double.NaN,
                0);
        }

        public static bool TryGetCurrent(out WorldPosition position)
        {
            return TryGetObject(
                CoreManager.Current.CharacterFilter.Id,
                out position);
        }

        public static unsafe bool TryGetObject(
            int id,
            out WorldPosition position)
        {
            position = default(WorldPosition);

            var core = CoreManager.Current;

            if (core.CharacterFilter.LoginStatus != 3)
                return false;

            if (!core.Actions.IsValidObject(id))
                return false;

            var p = core.Actions.Underlying.GetPhysicsObjectPtr(id);

            if ((long)p == 0)
                return false;

            uint landcell = *(uint*)(p + 0x4C);

            if (landcell == 0)
                return false;

            double localX = *(float*)(p + 0x84);
            double localY = *(float*)(p + 0x88);
            double localZ = *(float*)(p + 0x8C);

            uint blockX = (landcell >> 24) & 0xFF;
            uint blockY = (landcell >> 16) & 0xFF;

            position = new WorldPosition(
                blockX * LandblockSize + localX,
                blockY * LandblockSize + localY,
                localZ,
                landcell);

            return true;
        }

        public double DistanceTo(WorldPosition target)
        {
            double dx = target.X - X;
            double dy = target.Y - Y;

            return Math.Sqrt(dx * dx + dy * dy);
        }

        public double HeadingTo(WorldPosition target)
        {
            double dx = target.X - X;
            double dy = target.Y - Y;

            double heading =
                Math.Atan2(dx, dy) * 180.0 / Math.PI;

            return (heading + 360.0) % 360.0;
        }
        public string ToStoredString()
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "{0:R}|{1:R}|{2:R}|{3:X8}",
                X, Y, Z, Landcell);
        }

        public static bool TryParseStoredString(
            string value,
            out WorldPosition position)
        {
            position = default(WorldPosition);

            if (string.IsNullOrWhiteSpace(value))
                return false;

            var parts = value.Split('|');

            if (parts.Length != 4)
                return false;

            var culture = CultureInfo.InvariantCulture;

            if (!double.TryParse(parts[0], NumberStyles.Float,
                culture, out double x))
                return false;

            if (!double.TryParse(parts[1], NumberStyles.Float,
                culture, out double y))
                return false;

            if (!double.TryParse(parts[2], NumberStyles.Float,
                culture, out double z))
                return false;

            if (!uint.TryParse(parts[3], NumberStyles.HexNumber,
                culture, out uint landcell))
                return false;

            if (landcell == 0 ||
                double.IsNaN(x) || double.IsInfinity(x) ||
                double.IsNaN(y) || double.IsInfinity(y) ||
                double.IsNaN(z) || double.IsInfinity(z))
                return false;

            position = new WorldPosition(x, y, z, landcell);

            return true;
        }
    }
}