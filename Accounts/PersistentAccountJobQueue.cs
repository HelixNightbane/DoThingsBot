
using System;
using System.Collections.Generic;
using System.Linq;

namespace DoThingsBot.Accounts
{
    public sealed class PersistentAccountJobQueue
    {
        public event Action Changed;

        private Guid GetAccountId()
        {
            var account = AccountProfileManager.Current;

            if (account == null)
            {
                throw new InvalidOperationException(
                    "No account profile loaded.");
            }

            return account.AccountId;
        }

        public List<AccountJob> GetAll()
        {
            if (AccountProfileManager.Current == null)
                return new List<AccountJob>();

            return AccountJobStore.Load(GetAccountId());
        }

        public List<AccountJob> GetPending()
        {
            return GetAll()
                .Where(j => !j.IsTerminal)
                .OrderByDescending(j => j.Priority)
                .ThenBy(j => j.CreatedAtUtc)
                .ToList();
        }

        public AccountJob GetActive()
        {
            return GetAll().FirstOrDefault(j =>
                !j.IsTerminal &&
                j.Status != AccountJobStatus.Queued);
        }

        public AccountJob GetNext()
        {
            return GetPending().FirstOrDefault(j =>
                j.Status == AccountJobStatus.Queued);
        }

        public AccountJob Enqueue(
            AccountServiceType service,
            string customer,
            string command,
            string argument = null,
            int priority = 0)
        {
            if (string.IsNullOrWhiteSpace(customer))
                throw new ArgumentException(
                    "Customer is required.");

            var job = AccountJobStore.Update(
                GetAccountId(), jobs =>
                {
                    var existing = jobs.FirstOrDefault(j =>
                        !j.IsTerminal &&
                        j.Service == service &&
                        Matches(j.Customer, customer) &&
                        Matches(j.Command, command) &&
                        Matches(j.Argument, argument));

                    if (existing != null)
                        return existing;

                    var created = new AccountJob
                    {
                        Service = service,
                        Customer = customer,
                        Command = command,
                        Argument = argument,
                        Priority = priority
                    };

                    jobs.Add(created);

                    return created;
                });

            Changed?.Invoke();

            return job;
        }

        public bool TryClaim(
            string jobId,
            string characterName)
        {
            if (string.IsNullOrWhiteSpace(characterName))
                return false;

            bool claimed = AccountJobStore.Update(
                GetAccountId(), jobs =>
                {
                    if (jobs.Any(j =>
                        !j.IsTerminal &&
                        j.Status != AccountJobStatus.Queued))
                    {
                        return false;
                    }

                    var job = jobs.FirstOrDefault(j =>
                        j.Id == jobId &&
                        j.Status == AccountJobStatus.Queued);

                    if (job == null)
                        return false;

                    job.AssignedCharacter = characterName;
                    job.Status = AccountJobStatus.Resolving;
                    job.UpdatedAtUtc = DateTime.UtcNow;
                    job.Attempts++;

                    return true;
                });

            if (claimed)
                Changed?.Invoke();

            return claimed;
        }

        public bool UpdateStatus(
            string jobId,
            AccountJobStatus status,
            string message = null)
        {
            bool updated = AccountJobStore.Update(
                GetAccountId(), jobs =>
                {
                    var job = jobs.FirstOrDefault(j =>
                        j.Id == jobId);

                    if (job == null || job.IsTerminal)
                        return false;

                    // Queued jobs must be claimed before execution.
                    if (job.Status == AccountJobStatus.Queued)
                        return false;

                    job.Status = status;
                    job.StatusMessage = message;
                    job.UpdatedAtUtc = DateTime.UtcNow;

                    if (status == AccountJobStatus.Running &&
                        !job.StartedAtUtc.HasValue)
                    {
                        job.StartedAtUtc = DateTime.UtcNow;
                    }

                    if (job.IsTerminal)
                    {
                        job.CompletedAtUtc = DateTime.UtcNow;
                    }

                    return true;
                });

            if (updated)
                Changed?.Invoke();

            return updated;
        }
        public bool TryRequeueUnstarted(string jobId)
        {
            bool updated = AccountJobStore.Update(
                GetAccountId(), jobs =>
                {
                    var job = jobs.FirstOrDefault(j =>
                        j.Id == jobId);

                    if (job == null ||
                        job.IsTerminal ||
                        job.StartedAtUtc.HasValue)
                    {
                        return false;
                    }

                    if (job.Status != AccountJobStatus.Resolving &&
                        job.Status != AccountJobStatus.WaitingForCharacter &&
                        job.Status != AccountJobStatus.SwitchingCharacter)
                    {
                        return false;
                    }

                    job.Status = AccountJobStatus.Queued;
                    job.StatusMessage =
                        "Deferred until an eligible provider is available.";

                    job.UpdatedAtUtc = DateTime.UtcNow;

                    return true;
                });

            if (updated)
                Changed?.Invoke();

            return updated;
        }
        public bool CancelQueued(string jobId)
        {
            bool cancelled = AccountJobStore.Update(
                GetAccountId(), jobs =>
                {
                    var job = jobs.FirstOrDefault(j =>
                        j.Id == jobId &&
                        j.Status == AccountJobStatus.Queued);

                    if (job == null)
                        return false;

                    job.Status = AccountJobStatus.Cancelled;
                    job.StatusMessage = "Cancelled.";
                    job.UpdatedAtUtc = DateTime.UtcNow;
                    job.CompletedAtUtc = DateTime.UtcNow;

                    return true;
                });

            if (cancelled)
                Changed?.Invoke();

            return cancelled;
        }

        public void ClearHistory()
        {
            AccountJobStore.Update(
                GetAccountId(), jobs =>
                {
                    return jobs.RemoveAll(j => j.IsTerminal);
                });

            Changed?.Invoke();
        }

        private static bool Matches(string a, string b)
        {
            return string.Equals(
                (a ?? "").Trim(),
                (b ?? "").Trim(),
                StringComparison.OrdinalIgnoreCase);
        }
    }
}
