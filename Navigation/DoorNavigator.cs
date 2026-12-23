using System;
using Decal.Adapter;
using Decal.Adapter.Wrappers;

namespace DoThingsBot.Navigation
{
    internal enum DoorResult
    {
        Clear,
        Waiting,
        Opened,
        Failed
    }

    internal static class DoorNavigator
    {
        private const double UseDistance = 4.0;
        private const double CorridorWidth = 1.5;
        private const uint EtherealState = 0x4u;

        private static int activeDoorId;
        private static DateTime openDeadline;
        private static DateTime nextScan;

        private static unsafe bool TryGetPhysicsState(
            int id, out uint state)
        {
            state = 0;

            if (CoreManager.Current.CharacterFilter.LoginStatus != 3)
                return false;

            if (!CoreManager.Current.Actions.IsValidObject(id))
                return false;

            var p = CoreManager.Current.Actions
                .Underlying.GetPhysicsObjectPtr(id);

            if ((long)p == 0)
                return false;

            state = *(uint*)(p + 0xA8);

            return true;
        }

        public static DoorResult Update(
            WorldPosition current,
            WorldPosition target)
        {
            var now = DateTime.UtcNow;

            // Wait for a previously activated door.
            if (activeDoorId != 0)
            {
                if (!TryGetPhysicsState(activeDoorId, out uint state))
                {
                    Reset();
                    return DoorResult.Failed;
                }

                if ((state & EtherealState) != 0)
                {
                    Util.WriteToChat("[Door] Door is passable.");

                    Reset();
                    return DoorResult.Opened;
                }

                if (now >= openDeadline)
                {
                    Util.WriteToChat("[Door] Door did not open.");

                    Reset();
                    return DoorResult.Failed;
                }

                return DoorResult.Waiting;
            }

            if (now < nextScan)
                return DoorResult.Clear;

            nextScan = now.AddMilliseconds(250);

            double dx = target.X - current.X;
            double dy = target.Y - current.Y;

            double length = Math.Sqrt(dx * dx + dy * dy);

            if (length < 0.1)
                return DoorResult.Clear;

            int closestDoor = 0;
            string closestName = null;
            double closestDistance = double.MaxValue;

            foreach (var door in CoreManager.Current.WorldFilter
                .GetByObjectClass(ObjectClass.Door))
            {
                if (!WorldPosition.TryGetObject(
                    door.Id, out var position))
                    continue;

                double distance = current.DistanceTo(position);

                if (distance > UseDistance ||
                    Math.Abs(position.Z - current.Z) > 1.5)
                    continue;

                double doorX = position.X - current.X;
                double doorY = position.Y - current.Y;

                double forward =
                    (doorX * dx + doorY * dy) / length;

                double lateral = Math.Abs(
                    doorX * dy - doorY * dx) / length;

                // Ignore doors beside or behind the route.
                if (forward < -0.25 ||
                    forward > length + 0.5 ||
                    lateral > CorridorWidth)
                    continue;

                if (!TryGetPhysicsState(door.Id, out uint state))
                    continue;

                // Ignore doors that are already passable.
                if ((state & EtherealState) != 0)
                    continue;

                if (distance < closestDistance)
                {
                    closestDoor = door.Id;
                    closestName = door.Name;
                    closestDistance = distance;
                }
            }

            if (closestDoor == 0)
                return DoorResult.Clear;

            MovementController.Stop();

            activeDoorId = closestDoor;
            openDeadline = now.AddSeconds(4);

            Util.WriteToChat(
                $"[Door] Opening {closestName} " +
                $"({closestDistance:F1}m)");

            CoreManager.Current.Actions.UseItem(
                closestDoor, 0);

            return DoorResult.Waiting;
        }

        public static void Reset()
        {
            activeDoorId = 0;
            openDeadline = DateTime.MinValue;
            nextScan = DateTime.MinValue;
        }

        public static void Test()
        {
            if (!WorldPosition.TryGetCurrent(out var current))
                return;

            foreach (var door in CoreManager.Current.WorldFilter
                .GetByObjectClass(ObjectClass.Door))
            {
                if (!WorldPosition.TryGetObject(
                    door.Id, out var position))
                    continue;

                double distance = current.DistanceTo(position);

                if (distance > 10)
                    continue;

                if (!TryGetPhysicsState(door.Id, out uint state))
                    continue;

                Util.WriteToChat(
                    $"[DoorTest] {door.Name} " +
                    $"Distance={distance:F2}m " +
                    $"State=0x{state:X8} " +
                    $"Passable={(state & EtherealState) != 0}");
            }
        }
    }
}