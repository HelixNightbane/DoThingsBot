
using System;
using System.Linq;
using DoThingsBot.Accounts;
using VirindiViewService.Controls;

namespace DoThingsBot.Views.Pages
{
    internal sealed class AccountDashboardPage : IDisposable
    {
        private readonly HudList services;
        private readonly HudList jobs;

        private readonly HudButton refreshServices;
        private readonly HudButton refreshJobs;
        private readonly HudButton planNext;
        private readonly HudButton claimNext;
        private readonly HudButton clearHistory;

        private readonly HudStaticText status;
        private readonly HudButton autoDispatch;
        private readonly HudButton cancelActive;

        public AccountDashboardPage(MainView mainView)
        {
            services = (HudList)
                mainView.view["UIAccountServicesList"];

            jobs = (HudList)
                mainView.view["UIAccountJobsList"];

            refreshServices = (HudButton)
                mainView.view["UIAccountServicesRefresh"];

            refreshJobs = (HudButton)
                mainView.view["UIAccountJobsRefresh"];

            planNext = (HudButton)
                mainView.view["UIAccountJobsPlan"];

            claimNext = (HudButton)
                mainView.view["UIAccountJobsClaim"];

            clearHistory = (HudButton)
                mainView.view["UIAccountJobsClear"];

            status = (HudStaticText)
                mainView.view["UIAccountJobsStatus"];
            autoDispatch = (HudButton) 
                mainView.view["UIAccountJobsAuto"];
            cancelActive = (HudButton)
                mainView.view["UIAccountJobsCancel"];

            cancelActive.Hit += CancelActive_Hit;

            autoDispatch.Hit += AutoDispatch_Hit;

            refreshServices.Hit += RefreshServices_Hit;
            refreshJobs.Hit += RefreshJobs_Hit;
            planNext.Hit += PlanNext_Hit;
            claimNext.Hit += ClaimNext_Hit;
            clearHistory.Hit += ClearHistory_Hit;

            AccountRuntime.ServicesChanged += RefreshServices;
            AccountRuntime.Jobs.Changed += RefreshJobs;

            RefreshServices();
            RefreshJobs();
        }
        private void AutoDispatch_Hit(
            object sender,
            EventArgs e)
        {
            if (AccountProfileManager.Current == null)
                return;

            AccountRuntime.AutomaticDispatchEnabled =
                !AccountRuntime.AutomaticDispatchEnabled;

            RefreshAutoDispatch();

            Util.WriteToDebugLog(
                "[AccountDispatcher] Automatic dispatch: " +
                AccountRuntime.AutomaticDispatchEnabled);
        }
        private void CancelActive_Hit(
            object sender,
            EventArgs e)
        {
            try
            {
                string reason;

                Globals.DoThingsBot
                    .TryCancelActiveAccountJob(out reason);

                RefreshJobs();

                status.Text = reason;
            }
            catch (Exception ex)
            {
                Util.LogException(ex);

                status.Text = "Unable to cancel active job.";
            }
        }
        private void RefreshServices_Hit(
            object sender, EventArgs e)
        {
            AccountRuntime.RefreshServices();
        }

        private void RefreshJobs_Hit(
            object sender, EventArgs e)
        {
            RefreshJobs();
        }

        private void PlanNext_Hit(
            object sender, EventArgs e)
        {
            try
            {
                var plan = AccountDispatcher.PlanNext();

                status.Text = plan.CanDispatch
                    ? $"{plan.Job.Service}: " +
                      $"{plan.Provider.CharacterName} | " +
                      plan.Reason
                    : plan.Reason;
            }
            catch (Exception ex)
            {
                Util.LogException(ex);
            }
        }

        private void ClaimNext_Hit(
            object sender, EventArgs e)
        {
            try
            {
                AccountDispatcher.ClaimNext();

                RefreshJobs();
            }
            catch (Exception ex)
            {
                Util.LogException(ex);
            }
        }

        private void ClearHistory_Hit(
            object sender, EventArgs e)
        {
            try
            {
                AccountRuntime.Jobs.ClearHistory();

                RefreshJobs();
            }
            catch (Exception ex)
            {
                Util.LogException(ex);
            }
        }

        public void RefreshServices()
        {
            RefreshAutoDispatch();

            services.ClearRows();

            var entries = AccountRuntime.Services.GetAll()
                .OrderBy(s => s.CharacterName)
                .ThenBy(s => s.Service)
                .ThenBy(s => s.Destination);

            foreach (var entry in entries)
            {
                var row = services.AddRow();

                ((HudStaticText)row[0]).Text =
                    entry.CharacterName;

                ((HudStaticText)row[1]).Text =
                    entry.Service.ToString();

                ((HudStaticText)row[2]).Text =
                    entry.Destination ??
                    entry.ItemName ?? "-";

                ((HudStaticText)row[3]).Text =
                    entry.Availability.ToString();
            }
        }

        public void RefreshJobs()
        {
            try
            {
                jobs.ClearRows();

                var all = AccountRuntime.Jobs.GetAll()
                    .OrderBy(j => j.IsTerminal)
                    .ThenByDescending(j => j.Priority)
                    .ThenBy(j => j.CreatedAtUtc)
                    .ToList();

                foreach (var job in all)
                {
                    var row = jobs.AddRow();

                    ((HudStaticText)row[0]).Text =
                        job.Customer;

                    ((HudStaticText)row[1]).Text =
                        job.Service.ToString();

                    ((HudStaticText)row[2]).Text =
                        job.AssignedCharacter ??
                        job.Argument ?? "-";

                    ((HudStaticText)row[3]).Text =
                        job.Status.ToString();
                }

                var active = all.FirstOrDefault(j =>
                    !j.IsTerminal &&
                    j.Status != AccountJobStatus.Queued);

                status.Text = active == null
                    ? $"Pending jobs: " +
                      all.Count(j => !j.IsTerminal)
                    : $"Active: {active.Service} | " +
                      active.AssignedCharacter;
            }
            catch (Exception ex)
            {
                Util.LogException(ex);
            }
        }
        private void RefreshAutoDispatch()
        {
            autoDispatch.Text =
                AccountRuntime.AutomaticDispatchEnabled
                    ? "Auto Dispatch: ON"
                    : "Auto Dispatch: OFF";
        }

        public void Dispose()
        {
            AccountRuntime.ServicesChanged -= RefreshServices;
            AccountRuntime.Jobs.Changed -= RefreshJobs;

            cancelActive.Hit -= CancelActive_Hit;
            refreshServices.Hit -= RefreshServices_Hit;
            refreshJobs.Hit -= RefreshJobs_Hit;
            planNext.Hit -= PlanNext_Hit;
            claimNext.Hit -= ClaimNext_Hit;
            clearHistory.Hit -= ClearHistory_Hit;
            autoDispatch.Hit -= AutoDispatch_Hit;
        }
    }
}
