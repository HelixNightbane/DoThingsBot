
using System;

namespace DoThingsBot.Accounts
{
    public enum AccountServiceType
    {
        Receptionist,
        Tinkering,
        Buffing,
        Brilliance,
        PrimaryPortal,
        SecondaryPortal,
        PortalGem,
        Alchemy,
        Cooking,
        Fletching,
        Stock,
        Recomp,
        LostItems
    }

    public enum AccountJobStatus
    {
        Queued,
        Resolving,
        WaitingForCharacter,
        SwitchingCharacter,
        Preparing,
        Running,
        WaitingForCustomer,
        Completed,
        Failed,
        Cancelled
    }

    public class AccountJob
    {
        public string Id { get; set; } =
            Guid.NewGuid().ToString("N");

        public AccountServiceType Service { get; set; }

        public AccountJobStatus Status { get; set; } =
            AccountJobStatus.Queued;

        public string Customer { get; set; }

        public string Command { get; set; }

        public string Argument { get; set; }

        public string AssignedCharacter { get; set; }

        public string StatusMessage { get; set; }

        public int Priority { get; set; }

        public int Attempts { get; set; }

        public DateTime CreatedAtUtc { get; set; } =
            DateTime.UtcNow;

        public DateTime UpdatedAtUtc { get; set; } =
            DateTime.UtcNow;

        public DateTime? StartedAtUtc { get; set; }

        public DateTime? CompletedAtUtc { get; set; }

        public bool IsTerminal
        {
            get
            {
                return Status == AccountJobStatus.Completed ||
                       Status == AccountJobStatus.Failed ||
                       Status == AccountJobStatus.Cancelled;
            }
        }
    }
}
