
using System;
using System.Linq;
using Decal.Adapter;

namespace DoThingsBot.Accounts
{
    public static class ServiceSettings
    {
        public static bool BotEnabled
        {
            get
            {
                return AccountProfileManager.Current
                    ?.BotEnabled ?? false;
            }

            set
            {
                AccountProfileManager.SetBotEnabled(value);
            }
        }

        public static CharacterProfile CurrentCharacter
        {
            get
            {
                var account = AccountProfileManager.Current;

                if (account == null)
                    return null;

                var cf = CoreManager.Current.CharacterFilter;

                if (cf.LoginStatus != 3)
                    return null;

                return account.Characters.FirstOrDefault(c =>
                    c.IsPresent &&
                    string.Equals(
                        c.Name,
                        cf.Name,
                        StringComparison.OrdinalIgnoreCase));
            }
        }

        public static bool CharacterEnabled =>
            CurrentCharacter?.Enabled ?? false;

        public static bool IsEnabled(BotService service)
        {
            var character = CurrentCharacter;

            return character != null &&
                character.CanProvideService(service);
        }

        public static bool TinkeringEnabled =>
            IsEnabled(BotService.Tinkering);

        public static bool PortalsEnabled =>
            IsEnabled(BotService.Portals);

        public static bool BuffingEnabled =>
            IsEnabled(BotService.Buffing);

        public static bool BrillianceEnabled =>
            IsEnabled(BotService.Brilliance);

        public static bool StockEnabled =>
            IsEnabled(BotService.Stock);

        public static bool AlchemyEnabled =>
            IsEnabled(BotService.Alchemy);

        public static bool CookingEnabled =>
            IsEnabled(BotService.Cooking);

        public static bool FletchingEnabled =>
            IsEnabled(BotService.Fletching);

        public static bool CraftingEnabled =>
            AlchemyEnabled ||
            CookingEnabled ||
            FletchingEnabled;
    }
}
