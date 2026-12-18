using System;
using Decal.Adapter;
using DoThingsBot.Chat;
using DoThingsBot.Lib;

namespace DoThingsBot.FSM.States
{
    public class BotRelogJobState : IBotState
    {
        public string Name => "BotRelogJobState";

        private readonly ItemBundle itemBundle;
        private readonly JobSuspensionManager.SuspendedJob job;
        private readonly int delaySeconds;

        private DateTime enteredAt;
        private DateTime logoutRequestedAt;

        private bool logoutRequested;
        private bool didFail;

        public BotRelogJobState(
            ItemBundle bundle,
            JobSuspensionManager.SuspendedJob suspendedJob,
            int delay)
        {
            itemBundle = bundle;
            job = suspendedJob;
            delaySeconds = delay;
        }

        public void Enter(Machine machine)
        {
            enteredAt = DateTime.UtcNow;

            ChatManager.Tell(
                job.Owner,
                $"I need to relog for {delaySeconds} seconds " +
                "before using your next rare. Your items " +
                "have been saved. I will resume automatically.");

            Util.WriteToDebugLog(
                $"[JobSuspension] Preparing relog " +
                $"for job {job.JobId}");
        }

        public void Think(Machine machine)
        {
            if (didFail)
                return;

            if (!logoutRequested)
            {
                // Give ChatManager time to send the notification.
                if (DateTime.UtcNow - enteredAt <
                    TimeSpan.FromSeconds(3))
                {
                    return;
                }

                if (CoreManager.Current.Actions.BusyState != 0)
                    return;

                try
                {
                    if (Globals.DoThingsBot.HasTradeOpen())
                        throw new InvalidOperationException(
                            "A trade is open.");

                    if (!JobSuspensionManager.OwnsAllItems(
                            job.ItemIds))
                        throw new InvalidOperationException(
                            "Customer inventory changed.");

                    logoutRequested = true;
                    logoutRequestedAt = DateTime.UtcNow;

                    LoginManager.Relog(
                        delaySeconds,
                        job.JobId);

                    Util.WriteToDebugLog(
                        $"[JobSuspension] Relog requested " +
                        $"for {job.JobId}");
                }
                catch (Exception ex)
                {
                    Fail(ex.Message);
                }

                return;
            }

            // If we're still logged in after 70 seconds,
            // something went wrong.
            if (DateTime.UtcNow - logoutRequestedAt >
                TimeSpan.FromSeconds(70))
            {
                Fail("Logout timed out.");
            }
        }

        private void Fail(string reason)
        {
            didFail = true;

            Util.WriteToChat(
                "[JobSuspension] Relog failed: " + reason);

            Util.WriteToDebugLog(
                "[JobSuspension] Relog failed: " + reason);

            ChatManager.Tell(
                job.Owner,
                "Automatic relog failed. Your items are safe, " +
                "but this job requires operator attention.");
        }

        public void Exit(Machine machine)
        {
        }

        public ItemBundle GetItemBundle()
        {
            return itemBundle;
        }
    }
}