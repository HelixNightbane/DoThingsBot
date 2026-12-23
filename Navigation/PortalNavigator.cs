using System;
using Decal.Adapter;
using Decal.Adapter.Wrappers;

namespace DoThingsBot.Navigation
{
    internal sealed class PortalNavigator : IDisposable
    {
        private int portalId;
        private string portalName;

        private LocalNavigator navigator;

        private bool useRequested;
        private bool enteredPortal;
        private bool exitedPortal;

        private DateTime startedAt;
        private DateTime arrivalReadyAt;

        public bool IsActive { get; private set; }

        public WorldPosition? LastDestination
        {
            get;
            private set;
        }

        public PortalNavigator()
        {
            CoreManager.Current.CharacterFilter.ChangePortalMode +=
                CharacterFilter_ChangePortalMode;
        }

        public bool TryStart(int id)
        {
            if (IsActive)
                return false;

            var core = CoreManager.Current;

            if (!core.Actions.IsValidObject(id))
                return false;

            var portal = core.WorldFilter[id];

            if (portal == null ||
                !string.Equals(
                    portal.ObjectClass.ToString(),
                    "Portal",
                    StringComparison.OrdinalIgnoreCase))
                return false;

            if (!WorldPosition.TryGetCurrent(out var current))
                return false;

            if (!WorldPosition.TryGetObject(id, out var target))
                return false;

            // Do not attempt to walk directly between
            // separate interiors or through dungeon boundaries.
            if (current.IsInterior != target.IsInterior)
                return false;

            if (current.IsInterior &&
                (current.Landcell >> 16) != (target.Landcell >> 16))
                return false;

            if (current.DistanceTo(target) > 100)
                return false;

            portalId = id;
            portalName = portal.Name;

            useRequested = false;
            enteredPortal = false;
            exitedPortal = false;

            LastDestination = null;
            startedAt = DateTime.UtcNow;

            navigator = new LocalNavigator(target, 3.0, 100);

            IsActive = true;

            Util.WriteToDebugLog(
                $"[PortalNav] Navigating to {portalName}");

            return true;
        }

        public void Update()
        {
            if (!IsActive)
                return;

            try
            {
                var now = DateTime.UtcNow;

                if ((now - startedAt).TotalSeconds >= 60)
                {
                    Finish(false, "Portal traversal timed out.");
                    return;
                }

                if (enteredPortal)
                {
                    navigator?.Cancel();

                    if (!exitedPortal || now < arrivalReadyAt)
                        return;

                    if (!WorldPosition.TryGetCurrent(out var arrival))
                        return;

                    LastDestination = arrival;

                    Finish(
                        true,
                        $"Arrived at 0x{arrival.Landcell:X8}");

                    return;
                }

                if (useRequested)
                    return;

                if (CoreManager.Current.Actions.ChatState)
                {
                    Cancel();
                    return;
                }

                if (!CoreManager.Current.Actions
                    .IsValidObject(portalId))
                {
                    Finish(false, "Portal no longer available.");
                    return;
                }

                var result = navigator.Update();

                if (result == NavigationResult.Running)
                    return;

                if (result != NavigationResult.Arrived)
                {
                    Finish(false, $"Approach failed: {result}");
                    return;
                }

                if (!WorldPosition.TryGetCurrent(out var current) ||
                    !WorldPosition.TryGetObject(portalId, out var target))
                {
                    Finish(false, "Unable to verify portal position.");
                    return;
                }

                if (current.DistanceTo(target) > 4 ||
                    Math.Abs(current.Z - target.Z) > 4)
                {
                    Finish(false, "Portal is out of reach.");
                    return;
                }

                if (CoreManager.Current.Actions.BusyState != 0)
                    return;

                if (!Util.EnsureCombatState(CombatState.Peace))
                    return;

                useRequested = true;

                Util.WriteToDebugLog(
                    $"[PortalNav] Using {portalName}");

                CoreManager.Current.Actions.UseItem(portalId, 0);
            }
            catch (Exception ex)
            {
                Util.LogException(ex);
                Finish(false, "Portal traversal failed.");
            }
        }

        private void CharacterFilter_ChangePortalMode(
            object sender,
            ChangePortalModeEventArgs e)
        {
            if (!IsActive)
                return;

            if (e.Type == PortalEventType.EnterPortal)
            {
                enteredPortal = true;

                Util.WriteToDebugLog(
                    "[PortalNav] Entered portal space.");
            }
            else if (e.Type == PortalEventType.ExitPortal &&
                     enteredPortal)
            {
                exitedPortal = true;

                arrivalReadyAt =
                    DateTime.UtcNow.AddMilliseconds(750);

                Util.WriteToDebugLog(
                    "[PortalNav] Exited portal space.");
            }
        }

        public void Cancel()
        {
            if (IsActive)
                Finish(false, "Cancelled.");
        }

        private void Finish(bool success, string message)
        {
            IsActive = false;

            navigator?.Cancel();
            navigator = null;

            MovementController.Stop();

            string result = success ? "Success" : "Failed";

            string log =
                $"[PortalNav] {portalName}: {result}. {message}";

            Util.WriteToDebugLog(log);
            Util.WriteToChat(log);
        }

        public void Dispose()
        {
            Cancel();

            CoreManager.Current.CharacterFilter.ChangePortalMode -=
                CharacterFilter_ChangePortalMode;
        }
    }
}