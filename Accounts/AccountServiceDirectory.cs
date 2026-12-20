
using System;
using System.Collections.Generic;
using System.Linq;

namespace DoThingsBot.Accounts
{
    public class AccountServiceDirectory
    {
        private readonly object sync = new object();

        private List<AccountServiceEntry> entries =
            new List<AccountServiceEntry>();

        public void Replace(
            IEnumerable<AccountServiceEntry> services)
        {
            lock (sync)
            {
                entries = services == null
                    ? new List<AccountServiceEntry>()
                    : services.ToList();
            }
        }

        public List<AccountServiceEntry> GetAll()
        {
            lock (sync)
            {
                return entries.ToList();
            }
        }

        public List<AccountServiceEntry> GetForCharacter(
            string characterName)
        {
            return GetAll()
                .Where(e => Matches(
                    e.CharacterName, characterName))
                .ToList();
        }

        public List<AccountServiceEntry> GetProviders(
            AccountServiceType service)
        {
            return GetAll()
                .Where(e => e.Service == service)
                .ToList();
        }

        public List<AccountServiceEntry> GetAvailablePortals()
        {
            return GetAll()
                .Where(e =>
                    e.CanAcceptJob &&
                    IsPortal(e.Service))
                .OrderBy(e => e.Destination)
                .ThenBy(e => e.CharacterName)
                .ToList();
        }

        public AccountServiceEntry Resolve(
    AccountJob job,
    string currentCharacter)
        {
            if (job == null)
                return null;

            var account = AccountProfileManager.Current;

            if (account == null)
                return null;

            if (job.Service == AccountServiceType.LostItems)
            {
                return AccountLostItems.Resolve(
                    job,
                    currentCharacter);
            }

            var candidates = GetAll()
                .Where(e =>
                    e.Service == job.Service &&
                    e.CanAcceptJob);

            if (!account.MultiCharacterEnabled)
            {
                candidates = candidates.Where(e =>
                    Matches(e.CharacterName, currentCharacter));
            }

            if (!string.IsNullOrWhiteSpace(
                job.AssignedCharacter))
            {
                candidates = candidates.Where(e =>
                    Matches(
                        e.CharacterName,
                        job.AssignedCharacter));
            }

            if (IsPortal(job.Service) ||
                job.Service == AccountServiceType.Stock)
            {
                string requested =
                    string.IsNullOrWhiteSpace(job.Argument)
                        ? job.Command
                        : job.Argument;

                if (!string.IsNullOrWhiteSpace(requested))
                {
                    candidates = candidates.Where(e =>
                        Matches(e.Command, requested) ||
                        Matches(e.Destination, requested) ||
                        Matches(e.ItemName, requested));
                }
            }

            return candidates
                .OrderByDescending(e =>
                    Matches(
                        e.CharacterName,
                        currentCharacter))
                .ThenByDescending(e => e.IsOnline)
                .ThenByDescending(e => e.Skill ?? 0)
                .ThenByDescending(e => e.Quantity ?? 0)
                .ThenBy(e => e.CharacterName)
                .FirstOrDefault();
        }

        public static bool IsPortal(
            AccountServiceType service)
        {
            return service ==
                       AccountServiceType.PrimaryPortal ||
                   service ==
                       AccountServiceType.SecondaryPortal ||
                   service ==
                       AccountServiceType.PortalGem;
        }

        private static bool Matches(string a, string b)
        {
            return !string.IsNullOrWhiteSpace(a) &&
                   !string.IsNullOrWhiteSpace(b) &&
                   string.Equals(
                       a.Trim(),
                       b.Trim(),
                       StringComparison.OrdinalIgnoreCase);
        }
    }
}
