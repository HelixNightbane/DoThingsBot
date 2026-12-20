
using System;

namespace DoThingsBot.Accounts
{
    public enum ServiceAvailability
    {
        Available,
        RequiresSwitch,
        NeedsScan,
        MissingSupplies,
        NotConfigured,
        InsufficientSkill,
        Disabled,
        Busy
    }

    public class AccountServiceEntry
    {
        public string CharacterName { get; set; }

        public AccountServiceType Service { get; set; }

        public ServiceAvailability Availability { get; set; }

        public string Reason { get; set; }

        public string Command { get; set; }

        public string Destination { get; set; }

        public string ItemName { get; set; }

        public int? Heading { get; set; }

        public int? Quantity { get; set; }

        public int? Skill { get; set; }

        public bool IsOnline { get; set; }

        public DateTime? LastScanUtc { get; set; }

        public bool CanAcceptJob
        {
            get
            {
                return Availability ==
                           ServiceAvailability.Available ||
                       Availability ==
                           ServiceAvailability.RequiresSwitch;
            }
        }
    }
}
