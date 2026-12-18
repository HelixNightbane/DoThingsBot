namespace DoThingsBot.Accounts
{
    public sealed class AccountDispatchPlan
    {
        public AccountJob Job { get; set; }

        public AccountServiceEntry Provider { get; set; }

        public bool RequiresSwitch { get; set; }

        public string Reason { get; set; }

        public bool CanDispatch =>
            Job != null && Provider != null;
    }
}