namespace DoThingsBot.Accounts
{
    public static class ServiceRules
    {
        public static bool IsExclusive(BotService service)
        {
            switch (service)
            {
                case BotService.Receptionist:
                case BotService.Tinkering:
                case BotService.Alchemy:
                case BotService.Cooking:
                case BotService.Fletching:
                    return true;

                default:
                    return false;
            }
        }
    }
}