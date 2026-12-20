
using System;
using System.Collections.Generic;
using System.Linq;

namespace DoThingsBot.Accounts
{
    public static class AccountPortalGemInventory
    {
        public static int GetCount(
            CharacterProfile character,
            string gemName)
        {
            if (character?.SupplySnapshot?.Items == null ||
                string.IsNullOrWhiteSpace(gemName))
                return 0;

            return character.SupplySnapshot.Items
                .Where(i =>
                    i.Category == SupplyCategory.PortalGems &&
                    string.Equals(
                        i.Name,
                        gemName,
                        StringComparison.OrdinalIgnoreCase))
                .Select(i => Math.Max(0, i.Count))
                .DefaultIfEmpty(0)
                .Max();
        }

        public static int GetAccountCount(
            AccountProfile account,
            string gemName)
        {
            if (account?.Characters == null)
                return 0;

            return account.Characters
                .Where(c => c.IsPresent)
                .Sum(c => GetCount(c, gemName));
        }

        public static int GetAvailableCount(
            AccountProfile account,
            string gemName)
        {
            if (account?.Characters == null)
                return 0;

            return account.Characters
                .Where(c =>
                    c.IsPresent &&
                    c.Enabled &&
                    c.HasService(BotService.Portals))
                .Sum(c => GetCount(c, gemName));
        }

        public static List<string> GetKnownGemNames(
            AccountProfile account)
        {
            if (account?.Characters == null)
                return new List<string>();

            return account.Characters
                .Where(c =>
                    c.IsPresent &&
                    c.SupplySnapshot?.Items != null)
                .SelectMany(c => c.SupplySnapshot.Items)
                .Where(i =>
                    i.Category == SupplyCategory.PortalGems &&
                    !string.IsNullOrWhiteSpace(i.Name) &&
                    !string.Equals(
                        i.Name,
                        "Facility Hub Portal Gem",
                        StringComparison.OrdinalIgnoreCase))
                .Select(i => i.Name)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(n => n)
                .ToList();
        }
        public static int GetActiveCount(string gemName)
        {
            var account = AccountProfileManager.Current;

            if (account != null &&
                account.MultiCharacterEnabled)
            {
                return GetAvailableCount(account, gemName);
            }

            return Util.GetItemCount(gemName);
        }
    }
}
