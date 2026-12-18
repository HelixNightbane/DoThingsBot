
using System;
using Decal.Adapter;

namespace DoThingsBot.Accounts
{
    public static class AccountRuntime
    {
        public static AccountServiceDirectory Services
        {
            get;
        } = new AccountServiceDirectory();

        public static PersistentAccountJobQueue Jobs
        {
            get;
        } = new PersistentAccountJobQueue();
        public static bool AutomaticDispatchEnabled
        {
            get
            {
                return AccountProfileManager.Current
                    ?.AutomaticDispatchEnabled ?? false;
            }
            set
            {
                AccountProfileManager
                    .SetAutomaticDispatchEnabled(value);
            }
        }
        public static event Action ServicesChanged;

        public static void RefreshServices()
        {
            var account = AccountProfileManager.Current;

            if (account == null)
            {
                Services.Replace(null);
                ServicesChanged?.Invoke();
                return;
            }

            var cf = CoreManager.Current.CharacterFilter;

            string currentCharacter =
                cf.LoginStatus == 3
                    ? cf.Name
                    : null;

            Services.Replace(
                AccountServiceDirectoryBuilder.Build(
                    account,
                    currentCharacter));

            foreach (var service in Services.GetAll())
            {
                Util.WriteToDebugLog(
                    $"[AccountDirectory] " +
                    $"{service.CharacterName} | " +
                    $"{service.Service} | " +
                    $"{service.Destination ?? service.ItemName ?? "-"} | " +
                    $"{service.Availability} | " +
                    $"{service.Reason}");
            }

            ServicesChanged?.Invoke();
        }

        public static void ClearServices()
        {
            Services.Replace(null);
            ServicesChanged?.Invoke();
        }
    }
}
