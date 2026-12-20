
using System;
using System.Collections.Generic;
using System.Linq;

namespace DoThingsBot.Accounts
{
    public static class AccountJobStore
    {
        public static List<AccountJob> Load(Guid accountId)
        {
            return AccountProfileStore.WithLock(() =>
            {
                var profile = FindAccount(accountId);

                return profile.Jobs ??
                    new List<AccountJob>();
            });
        }

        public static T Update<T>(
            Guid accountId,
            Func<List<AccountJob>, T> update)
        {
            return AccountProfileStore.WithLock(() =>
            {
                var profile = FindAccount(accountId);

                if (profile.Jobs == null)
                {
                    profile.Jobs =
                        new List<AccountJob>();
                }

                T result = update(profile.Jobs);

                AccountProfileStore.Save(profile);

                return result;
            });
        }

        private static AccountProfile FindAccount(
            Guid accountId)
        {
            var profile = AccountProfileStore.LoadAll()
                .SingleOrDefault(p =>
                    p.AccountId == accountId);

            if (profile == null)
            {
                throw new InvalidOperationException(
                    "Account profile unavailable.");
            }

            return profile;
        }
    }
}
