
using System;
using System.Linq;
using System.Collections.Generic;
using Decal.Adapter;
using DoThingsBot.Chat;

namespace DoThingsBot.Accounts
{
    public static class AccountLostItems
    {
        public const int RecoveryPriority = 100;

        public static List<CharacterProfile> GetHolders(
            string customer)
        {
            var account = AccountProfileManager.Current;

            if (account == null)
                return new List<CharacterProfile>();

            string current =
                CoreManager.Current.CharacterFilter.Name;

            return account.Characters
                .Where(c =>
                    c.IsPresent &&
                    (account.MultiCharacterEnabled ||
                        Matches(c.Name, current)) &&
                    c.LostItemsSnapshot != null &&
                    c.LostItemsSnapshot.GetCount(customer) > 0)
                .OrderByDescending(c =>
                    Matches(c.Name, current))
                .ThenBy(c => c.Name)
                .ToList();
        }

        public static AccountServiceEntry Resolve(
            AccountJob job,
            string currentCharacter)
        {
            string holder =
                string.IsNullOrWhiteSpace(job.AssignedCharacter)
                    ? job.Argument
                    : job.AssignedCharacter;

            var character = GetHolders(job.Customer)
                .FirstOrDefault(c =>
                    Matches(c.Name, holder));

            if (character == null)
                return null;

            bool online =
                Matches(character.Name, currentCharacter);

            return new AccountServiceEntry
            {
                CharacterName = character.Name,
                Service = AccountServiceType.LostItems,
                Command = "lostitems",
                Quantity = character.LostItemsSnapshot
                    .GetCount(job.Customer),
                IsOnline = online,
                Availability = online
                    ? ServiceAvailability.Available
                    : ServiceAvailability.RequiresSwitch
            };
        }

        public static void QueueRecovery(string customer)
        {
            var holders = GetHolders(customer);

            if (holders.Count == 0)
            {
                ChatManager.Tell(
                    customer,
                    "I have no outstanding items recorded " +
                    "for you on this account. If you think " +
                    "this is an error, leave me a message.");

                return;
            }

            foreach (var holder in holders)
            {
                int count = holder.LostItemsSnapshot
                    .GetCount(customer);

                AccountRuntime.Jobs.Enqueue(
                    AccountServiceType.LostItems,
                    customer,
                    "lostitems",
                    holder.Name,
                    RecoveryPriority);

                ChatManager.Tell(
                    customer,
                    $"{holder.Name} is holding " +
                    $"{count} of your items. " +
                    "Your recovery request has been queued.");
            }
        }

        private static bool Matches(string a, string b)
        {
            return string.Equals(
                a,
                b,
                StringComparison.OrdinalIgnoreCase);
        }
    }
}
