using System;
using Decal.Adapter;

namespace DoThingsBot.Navigation
{
    internal static class MovementController
    {
        public static bool IsMoving { get; private set; }

        public static bool StartForward()
        {
            if (CoreManager.Current.CharacterFilter.LoginStatus != 3)
                return false;

            if (CoreManager.Current.Actions.ChatState)
                return false;

            if (IsMoving)
                return true;

            CoreManager.Current.Actions.SetAutorun(true);
            IsMoving = true;

            Util.WriteToDebugLog("[Navigation] Movement started.");
            return true;
        }

        public static void Stop()
        {
            if (!IsMoving)
                return;

            IsMoving = false;

            if (CoreManager.Current.CharacterFilter.LoginStatus == 3)
                CoreManager.Current.Actions.SetAutorun(false);

            Util.WriteToDebugLog("[Navigation] Movement stopped.");
        }

        public static void FaceHeading(double heading)
        {
            heading = ((heading % 360) + 360) % 360;

            CoreManager.Current.Actions.FaceHeading(heading, true);
        }
    }
}