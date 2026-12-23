using System;
using DoThingsBot.Navigation;

namespace DoThingsBot.FSM.States
{
    class BotStickyState : IBotState
    {
        public string Name => "BotStickyState";

        private LocalNavigator navigator;
        private bool usingTravel;
        private bool travelStarted;

        public void Enter(Machine machine)
        {
            // Modern sticky point with full physical position.
            if (TryGetStickyPosition(out var target))
            {
                usingTravel = true;

                var location = new NavigationLocation
                {
                    Name = "Sticky Point",

                    DestinationPosition =
                        target.ToStoredString(),

                    Heading =
                        Config.Bot.DefaultHeading.Value,

                    TravelMethod =
                        Config.Bot.StickyRecallEnabled.Value
                            ? Config.Bot.StickyRecallMethod.Value
                            : "local"
                };

                travelStarted = TravelController.Start(
                    location,
                    TravelOwner.Bot);

                return;
            }

            // Legacy compatibility for older configurations.
            var legacyTarget =
                WorldPosition.FromMapCoordinates(
                    Config.Bot.StickySpotNS.Value,
                    Config.Bot.StickySpotEW.Value);

            navigator = new LocalNavigator(
                legacyTarget,
                Config.Bot.StickySpotMaxDistance.Value,
                100);
        }

        public void Think(Machine machine)
        {
            if (!Config.Bot.EnableStickySpot.Value)
            {
                machine.ChangeState(new BotIdleState());
                return;
            }

            if (usingTravel)
            {
                ThinkTravel(machine);
                return;
            }

            // Legacy navigation.
            var result = navigator.Update();

            if (result == NavigationResult.Running)
                return;

            if (result != NavigationResult.Arrived)
            {
                SetRetryCooldown(machine);

                Util.WriteToChat(
                    $"Sticky navigation ended: {result}");
            }

            machine.ChangeState(new BotIdleState());
        }

        private void ThinkTravel(Machine machine)
        {
            if (!travelStarted)
            {
                SetRetryCooldown(machine);

                machine.ChangeState(new BotIdleState());
                return;
            }

            if (TravelController.IsActive)
            {
                TravelController.Update();

                if (TravelController.IsActive)
                    return;
            }

            if (TravelController.State != TravelState.Arrived)
            {
                SetRetryCooldown(machine);

                Util.WriteToChat(
                    $"[Sticky] Travel ended: " +
                    $"{TravelController.State}");
            }
            else if (ShouldReturnToStickySpot())
            {
                // Prevent repeated navigation if mesh snapping
                // leaves us outside the configured tolerance.
                SetRetryCooldown(machine);

                Util.WriteToChat(
                    "[Sticky] Returned near sticky point, " +
                    "but outside configured tolerance.");
            }
            else
            {
                Util.WriteToDebugLog(
                    "[Sticky] Returned to sticky point.");
            }

            machine.ChangeState(new BotIdleState());
        }

        private static void SetRetryCooldown(Machine machine)
        {
            machine.SetValue(
                "stickyRetryAfterUtc",
                DateTime.UtcNow.AddSeconds(30));
        }

        public void Exit(Machine machine)
        {
            if (travelStarted &&
                TravelController.Owner == TravelOwner.Bot &&
                TravelController.IsActive)
            {
                TravelController.Cancel();
            }

            navigator?.Cancel();

            MovementController.Stop();
        }

        private static bool TryGetStickyPosition(
            out WorldPosition position)
        {
            return WorldPosition.TryParseStoredString(
                Config.Bot.StickySpotPosition.Value,
                out position);
        }

        public static bool ShouldReturnToStickySpot()
        {
            if (!Config.Bot.EnableStickySpot.Value)
                return false;

            if (!WorldPosition.TryGetCurrent(out var current))
                return false;

            double tolerance = Math.Max(
                0.5,
                Config.Bot.StickySpotMaxDistance.Value);

            // New physical-position configuration.
            if (TryGetStickyPosition(out var target))
            {
                double distance = current.DistanceTo(target);

                bool canNavigateLocally =
                    TravelController.CanNavigateLocally(
                        current,
                        target);

                // Remote recovery requires explicit permission.
                if (!canNavigateLocally)
                    return Config.Bot.StickyRecallEnabled.Value;

                bool differentEnvironment =
                    current.IsInterior != target.IsInterior;

                bool differentElevation =
                    Math.Abs(current.Z - target.Z) > 1.5;

                return distance > tolerance ||
                       differentEnvironment ||
                       differentElevation;
            }

            // Older configurations retain their original
            // local-only behavior.
            var legacyTarget =
                WorldPosition.FromMapCoordinates(
                    Config.Bot.StickySpotNS.Value,
                    Config.Bot.StickySpotEW.Value);

            double legacyDistance =
                current.DistanceTo(legacyTarget);

            return legacyDistance > tolerance &&
                   legacyDistance < 100;
        }

        public static float GetDistanceToStickySpot()
        {
            if (!WorldPosition.TryGetCurrent(out var current))
                return float.PositiveInfinity;

            if (TryGetStickyPosition(out var target))
                return (float)current.DistanceTo(target);

            var legacyTarget =
                WorldPosition.FromMapCoordinates(
                    Config.Bot.StickySpotNS.Value,
                    Config.Bot.StickySpotEW.Value);

            return (float)current.DistanceTo(legacyTarget);
        }

        public ItemBundle GetItemBundle()
        {
            return null;
        }
    }
}