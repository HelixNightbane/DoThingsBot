using System.Linq;
using DoThingsBot.Lib;
using DoThingsBot.Chat;
using System;
using Decal.Adapter;

namespace DoThingsBot.Accounts
{
    public static class AccountDispatcher
    {
        public static AccountDispatchPlan PlanNext()
        {
            var account = AccountProfileManager.Current;

            if (account == null)
            {
                return new AccountDispatchPlan
                {
                    Reason = "No account profile loaded."
                };
            }

            var cf = CoreManager.Current.CharacterFilter;

            if (cf.LoginStatus != 3)
            {
                return new AccountDispatchPlan
                {
                    Reason = "Character not fully logged in."
                };
            }

            var active = AccountRuntime.Jobs.GetActive();

            if (active != null)
            {
                return new AccountDispatchPlan
                {
                    Job = active,
                    Reason = "An active job already exists."
                };
            }

            var job = GetNextDispatchableJob();

            if (job == null)
            {
                return new AccountDispatchPlan
                {
                    Reason = "Queue is empty."
                };
            }

            var provider = AccountRuntime.Services.Resolve(
                job,
                cf.Name);

            if (provider == null)
            {
                return new AccountDispatchPlan
                {
                    Job = job,
                    Reason = "No eligible provider."
                };
            }

            bool requiresSwitch = !string.Equals(
                provider.CharacterName,
                cf.Name,
                StringComparison.OrdinalIgnoreCase);

            return new AccountDispatchPlan
            {
                Job = job,
                Provider = provider,
                RequiresSwitch = requiresSwitch,
                Reason = requiresSwitch
                    ? "Character switch required."
                    : "Provider currently logged in."
            };
        }

        public static bool ClaimNext()
        {
            var plan = PlanNext();

            if (!plan.CanDispatch)
            {
                Util.WriteToDebugLog(
                    "[AccountDispatcher] " + plan.Reason);

                return false;
            }

            if (!AccountRuntime.Jobs.TryClaim(
                plan.Job.Id,
                plan.Provider.CharacterName))
            {
                return false;
            }

            AccountRuntime.Jobs.UpdateStatus(
                plan.Job.Id,
                AccountJobStatus.WaitingForCharacter,
                plan.RequiresSwitch
                    ? "Waiting for " +
                        plan.Provider.CharacterName
                    : "Waiting for manual execution.");

            Util.WriteToDebugLog(
                $"[AccountDispatcher] Claimed " +
                $"{plan.Job.Service} for " +
                $"{plan.Job.Customer}. " +
                $"Provider: {plan.Provider.CharacterName}. " +
                $"Switch required: {plan.RequiresSwitch}");

            return true;
        }

        private static DateTime nextDispatchAtUtc =
            DateTime.MinValue;

        private static bool IsSupportedService(
    AccountServiceType service)
        {
            switch (service)
            {
                case AccountServiceType.Tinkering:
                case AccountServiceType.Alchemy:
                case AccountServiceType.Cooking:
                case AccountServiceType.Fletching:
                case AccountServiceType.Brilliance:
                case AccountServiceType.Buffing:
                case AccountServiceType.Stock:
                case AccountServiceType.PrimaryPortal:
                case AccountServiceType.SecondaryPortal:
                case AccountServiceType.PortalGem:
                case AccountServiceType.LostItems:
                    return true;

                default:
                    return false;
            }
        }

        public static void Think(
            bool safeToDispatch,
            bool safeToSwitch,
            Action<AccountJob> executeJob)
        {
            if (!ServiceSettings.BotEnabled)
                return;

            var account = AccountProfileManager.Current;

            if (account == null)
                return;

            safeToSwitch =
                safeToSwitch && account.MultiCharacterEnabled;

            if (DateTime.UtcNow < nextDispatchAtUtc)
                return;

            nextDispatchAtUtc =
                DateTime.UtcNow.AddMilliseconds(500);

            var cf = CoreManager.Current.CharacterFilter;

            if (cf.LoginStatus != 3 ||
                LoginManager.HasPendingLogin() ||
                !safeToDispatch)
            {
                return;
            }

            var active = AccountRuntime.Jobs.GetActive();

            if (active != null)
            {
                Util.WriteToDebugLog(
                    $"[DispatchTrace] Active={active.Service} | " +
                    $"Status={active.Status} | " +
                    $"Assigned={active.AssignedCharacter} | " +
                    $"Current={cf.Name}");
            }

            if (active != null)
            {
                ProcessActiveJob(
                    active,
                    safeToSwitch,
                    executeJob);
                return;
            }

            var next = GetNextDispatchableJob();

            if (next != null)
            {
                // Do not bypass unsupported jobs.
                if (!IsSupportedService(next.Service))
                {
                    if (AccountRuntime.Jobs.TryClaim(
                        next.Id,
                        cf.Name))
                    {
                        FailJob(
                            next,
                            "This service does not support automatic execution yet.");
                    }

                    return;
                }

                ClaimNext();
                return;
            }

            if (safeToSwitch)
                ReturnToReceptionist();
        }

        private static void ProcessActiveJob(
            AccountJob job,
            bool safeToSwitch,
            Action<AccountJob> executeJob)
        { 
            if (!IsSupportedService(job.Service))
            {
                if (job.Status == AccountJobStatus.Resolving ||
                    job.Status == AccountJobStatus.WaitingForCharacter)
                {
                    FailJob(
                        job,
                        "This service does not support automatic execution yet.");
                }

                return;
            }

            // Never automatically repeat a running job.
            if (job.Status == AccountJobStatus.Running)
                return;

            if (job.Status != AccountJobStatus.Resolving &&
                job.Status != AccountJobStatus.WaitingForCharacter &&
                job.Status != AccountJobStatus.SwitchingCharacter)
            {
                return;
            }

            string currentCharacter =
                CoreManager.Current.CharacterFilter.Name;

            var account = AccountProfileManager.Current;

            if (account == null)
                return;

            if (!account.MultiCharacterEnabled &&
                !string.Equals(
                    currentCharacter,
                    job.AssignedCharacter,
                    StringComparison.OrdinalIgnoreCase))
            {
                AccountRuntime.Jobs.TryRequeueUnstarted(job.Id);
                return;
            }

            var provider = AccountRuntime.Services.Resolve(
                job,
                currentCharacter);

            if (provider == null)
            {
                FailJob(job, "Assigned provider unavailable.");
                return;
            }

            bool correctCharacter = string.Equals(
                currentCharacter,
                job.AssignedCharacter,
                StringComparison.OrdinalIgnoreCase);

            if (!correctCharacter)
            {
                if (!safeToSwitch) return;
                // A previous switch was requested but did
                // not reach the intended character.
                if (job.Status ==
                    AccountJobStatus.SwitchingCharacter)
                {
                    FailJob(job,
                        "Character switch did not complete.");

                    return;
                }

                try
                {
                    AccountRuntime.Jobs.UpdateStatus(
                        job.Id,
                        AccountJobStatus.SwitchingCharacter,
                        "Switching to " +
                        job.AssignedCharacter);

                    Util.WriteToDebugLog(
                        $"[AccountDispatcher] Switching to " +
                        $"{job.AssignedCharacter} " +
                        $"for job {job.Id}");

                    LoginManager.SwitchCharacter(
                        job.AssignedCharacter,
                        0,
                        job.Id);
                }
                catch (Exception ex)
                {
                    Util.LogException(ex);

                    FailJob(job,
                        "Unable to switch characters: " +
                        ex.Message);
                }

                return;
            }

            Util.WriteToDebugLog(
                $"[DispatchTrace] Executing {job.Service} " +
                $"on {currentCharacter}");

            executeJob(job);
        }

        private static void ReturnToReceptionist()
        {
            var account = AccountProfileManager.Current;

            if (account == null || !account.MultiCharacterEnabled)
            {
                return;
            }

            var receptionist = account.Characters
                .FirstOrDefault(c =>
                    c.CanProvideService(
                        BotService.Receptionist));

            if (receptionist == null)
                return;

            string currentCharacter =
                CoreManager.Current.CharacterFilter.Name;

            if (string.Equals(
                currentCharacter,
                receptionist.Name,
                StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            try
            {
                Util.WriteToDebugLog(
                    $"[AccountDispatcher] Queue empty. " +
                    $"Returning to {receptionist.Name}");

                LoginManager.SwitchCharacter(
                    receptionist.Name);
            }
            catch (Exception ex)
            {
                Util.LogException(ex);

                nextDispatchAtUtc =
                    DateTime.UtcNow.AddSeconds(30);
            }
        }

        public static void FailJob(
            AccountJob job,
            string reason)
        {
            AccountRuntime.Jobs.UpdateStatus(
                job.Id,
                AccountJobStatus.Failed,
                reason);

            ChatManager.Tell(
                job.Customer,
                "Unable to complete your request: " +
                reason);

            Util.WriteToDebugLog(
                $"[AccountDispatcher] Failed " +
                $"{job.Id}: {reason}");
        }
        
        private static AccountJob GetNextDispatchableJob()
        {
            var account = AccountProfileManager.Current;

            if (account == null)
                return null;

            if (account.MultiCharacterEnabled)
                return AccountRuntime.Jobs.GetNext();

            string currentCharacter =
                CoreManager.Current.CharacterFilter.Name;

            return AccountRuntime.Jobs.GetPending()
                .FirstOrDefault(j =>
                    j.Status == AccountJobStatus.Queued &&
                    AccountRuntime.Services.Resolve(
                        j,
                        currentCharacter) != null);
        }
    }
}
