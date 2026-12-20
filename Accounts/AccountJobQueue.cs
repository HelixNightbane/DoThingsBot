
using System;
using System.Collections.Generic;
using System.Linq;

namespace DoThingsBot.Accounts
{
    public class AccountJobQueue
    {
        private readonly object sync = new object();

        private readonly List<AccountJob> jobs =
            new List<AccountJob>();

        public event Action Changed;

        public List<AccountJob> GetAll()
        {
            lock (sync)
            {
                return jobs.ToList();
            }
        }

        public List<AccountJob> GetPending()
        {
            lock (sync)
            {
                return jobs
                    .Where(j => !j.IsTerminal)
                    .OrderByDescending(j => j.Priority)
                    .ThenBy(j => j.CreatedAtUtc)
                    .ToList();
            }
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

            AccountJob job;

            lock (sync)
            {
                var existing = jobs.FirstOrDefault(j =>
                    !j.IsTerminal &&
                    j.Service == service &&
                    Matches(j.Customer, customer) &&
                    Matches(j.Command, command) &&
                    Matches(j.Argument, argument));

                if (existing != null)
                    return existing;

                job = new AccountJob
                {
                    Service = service,
                    Customer = customer,
                    Command = command,
                    Argument = argument,
                    Priority = priority
                };

                jobs.Add(job);
            }

            Changed?.Invoke();

            return job;
        }

        public AccountJob GetNext()
        {
            lock (sync)
            {
                return jobs
                    .Where(j =>
                        j.Status == AccountJobStatus.Queued)
                    .OrderByDescending(j => j.Priority)
                    .ThenBy(j => j.CreatedAtUtc)
                    .FirstOrDefault();
            }
        }

        public AccountJob GetActive()
        {
            lock (sync)
            {
                return jobs.FirstOrDefault(j =>
                    !j.IsTerminal &&
                    j.Status != AccountJobStatus.Queued);
            }
        }

        public bool TryClaim(
            string jobId,
            string characterName)
        {
            lock (sync)
            {
                if (jobs.Any(j =>
                    !j.IsTerminal &&
                    j.Status != AccountJobStatus.Queued))
                {
                    return false;
                }

                var job = jobs.FirstOrDefault(j =>
                    j.Id == jobId);

                if (job == null ||
                    job.Status != AccountJobStatus.Queued)
                {
                    return false;
                }

                job.AssignedCharacter = characterName;
                job.Status = AccountJobStatus.Resolving;
                job.UpdatedAtUtc = DateTime.UtcNow;
                job.Attempts++;
            }

            Changed?.Invoke();

            return true;
        }

        public bool UpdateStatus(
            string jobId,
            AccountJobStatus status,
            string message = null)
        {
            lock (sync)
            {
                var job = jobs.FirstOrDefault(j =>
                    j.Id == jobId);

                if (job == null || job.IsTerminal)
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
            }

            Changed?.Invoke();

            return true;
        }

        public bool CancelQueued(string jobId)
        {
            lock (sync)
            {
                var job = jobs.FirstOrDefault(j =>
                    j.Id == jobId);

                if (job == null ||
                    job.Status != AccountJobStatus.Queued)
                {
                    return false;
                }

                job.Status = AccountJobStatus.Cancelled;
                job.StatusMessage = "Cancelled.";
                job.UpdatedAtUtc = DateTime.UtcNow;
                job.CompletedAtUtc = DateTime.UtcNow;
            }

            Changed?.Invoke();

            return true;
        }

        public void Restore(
            IEnumerable<AccountJob> savedJobs)
        {
            lock (sync)
            {
                jobs.Clear();

                if (savedJobs != null)
                {
                    foreach (var job in savedJobs)
                    {
                        if (!job.IsTerminal &&
                            job.Status != AccountJobStatus.Queued)
                        {
                            job.Status =
                                AccountJobStatus.WaitingForCharacter;

                            job.StatusMessage =
                                "Interrupted job requires recovery.";
                        }

                        jobs.Add(job);
                    }
                }
            }

            Changed?.Invoke();
        }

        public void ClearHistory()
        {
            lock (sync)
            {
                jobs.RemoveAll(j => j.IsTerminal);
            }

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
