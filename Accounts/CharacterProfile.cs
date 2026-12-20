using System;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace DoThingsBot.Accounts
{
    public sealed class CharacterProfile
    {
        public string Name { get; set; }

        public bool Enabled { get; set; }

        [JsonConverter(typeof(StringEnumConverter))]
        public BotService Services { get; set; }

        public bool IsPresent { get; set; }

        public DateTime LastSeenUtc { get; set; }
        public CharacterComponentSnapshot ComponentSnapshot { get; set; }
        public CharacterSkillSnapshot SkillSnapshot { get; set; }
        public CharacterSupplySnapshot SupplySnapshot { get; set; }
        public CharacterServiceSnapshot ServiceSnapshot { get; set; }
        public CharacterPortalConfiguration PortalConfiguration { get; set; }
        public CharacterLostItemsSnapshot LostItemsSnapshot { get; set; }

        public bool HasService(BotService service)
        {
            return service != BotService.None &&
                   (Services & service) == service;
        }

        public bool CanProvideService(BotService service)
        {
            return Enabled &&
                   IsPresent &&
                   HasService(service);
        }
    }
}