namespace DoThingsBot.Accounts
{
    public static class AccountRuntime
    {
        public static AccountServiceDirectory Services
        {
            get;
        } = new AccountServiceDirectory();

        public static AccountJobQueue Jobs
        {
            get;
        } = new AccountJobQueue();
    }
}