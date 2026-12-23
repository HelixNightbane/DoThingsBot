using System;
using Decal.Adapter;

namespace DoThingsBot.Navigation
{
    internal enum NavigationResult
    {
        Running,
        Arrived,
        Cancelled,
        Stuck,
        TimedOut,
        Failed
    }

    internal sealed class LocalNavigator
    {
        private readonly WorldPosition target;
        private readonly double arrivalDistance;
        private readonly double maxDistance;

        private readonly DateTime startedAt;
        private DateTime lastProgress;
        private DateTime lastHeadingUpdate;

        private double bestDistance = double.MaxValue;
        private readonly double maxVerticalDifference;

        public NavigationResult Result { get; private set; }

        public LocalNavigator(
            WorldPosition target,
            double arrivalDistance = 1.0,
            double maxDistance = 100.0,
            double maxVerticalDifference = double.PositiveInfinity)
        {
            this.target = target;
            this.arrivalDistance = Math.Max(0.15, arrivalDistance);
            this.maxDistance = maxDistance;
            this.maxVerticalDifference = maxVerticalDifference;

            startedAt = DateTime.UtcNow;
            lastProgress = startedAt;

            Result = NavigationResult.Running;

            Util.WriteToDebugLog(
                $"[Navigation] Target: " +
                $"{target.NorthSouth:F5}, " +
                $"{target.EastWest:F5}");
        }

        public NavigationResult Update()
        {
            if (Result != NavigationResult.Running)
                return Result;

            try
            {
                var now = DateTime.UtcNow;

                if (CoreManager.Current.Actions.ChatState)
                    return Finish(NavigationResult.Cancelled);

                if (!WorldPosition.TryGetCurrent(out var current))
                    return Finish(NavigationResult.Failed);

                double distance = current.DistanceTo(target);

                if (distance <= arrivalDistance)
                {
                    double verticalDifference =
                        Math.Abs(current.Z - target.Z);

                    if (verticalDifference <= maxVerticalDifference)
                        return Finish(NavigationResult.Arrived);

                    Util.WriteToChat(
                        $"[Nav] Elevation mismatch: " +
                        $"Current={current.Z:F2}, " +
                        $"Target={target.Z:F2}, " +
                        $"Difference={verticalDifference:F2}");

                    return Finish(NavigationResult.Failed);
                }

                if (distance > maxDistance)
                    return Finish(NavigationResult.Failed);

                if ((now - startedAt).TotalSeconds >= 30)
                    return Finish(NavigationResult.TimedOut);

                // Check whether we are making progress.
                if (distance < bestDistance - 0.1)
                {
                    bestDistance = distance;
                    lastProgress = now;
                }

                if ((now - lastProgress).TotalSeconds >= 4)
                    return Finish(NavigationResult.Stuck);

                double wantedHeading = current.HeadingTo(target);

                double currentHeading =
                    CoreManager.Current.Actions.Heading;

                double headingDifference = Math.Abs(
                    ((wantedHeading - currentHeading + 540)
                    % 360) - 180);

                // Turn before moving.
                if (headingDifference > 5)
                {
                    MovementController.Stop();

                    if ((now - lastHeadingUpdate)
                        .TotalMilliseconds >= 500)
                    {
                        MovementController.FaceHeading(wantedHeading);
                        lastHeadingUpdate = now;
                    }

                    return NavigationResult.Running;
                }

                if (!MovementController.StartForward())
                    return Finish(NavigationResult.Failed);

                return NavigationResult.Running;
            }
            catch (Exception ex)
            {
                Util.LogException(ex);
                return Finish(NavigationResult.Failed);
            }
        }

        public void Cancel()
        {
            if (Result == NavigationResult.Running)
                Finish(NavigationResult.Cancelled);
        }

        private NavigationResult Finish(NavigationResult result)
        {
            Result = result;

            MovementController.Stop();

            Util.WriteToDebugLog(
                $"[Navigation] Finished: {result}");

            return Result;
        }
    }
}