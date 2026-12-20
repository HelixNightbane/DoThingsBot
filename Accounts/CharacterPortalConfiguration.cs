using System;
using System.Collections.Generic;

namespace DoThingsBot.Accounts
{
    public sealed class CharacterPortalConfiguration
    {
        public string PrimaryPortalLocation { get; set; }
            = "Somewhere";

        public string PrimaryPortalCommand { get; set; }
            = "";

        public int PrimaryPortalHeading { get; set; }
            = 315;

        public string PrimaryPortalDescription { get; set; }
            = "";

        public string SecondaryPortalLocation { get; set; }
            = "Somewhere else";

        public string SecondaryPortalCommand { get; set; }
            = "";

        public int SecondaryPortalHeading { get; set; }
            = 45;

        public string SecondaryPortalDescription { get; set; }
            = "";

        public List<string> PortalGems { get; set; }
            = new List<string>();

        public int PortalGemLowCount { get; set; } = 5;

        public static CharacterPortalConfiguration
            FromLocalConfig()
        {
            return new CharacterPortalConfiguration
            {
                PrimaryPortalLocation =
                    Config.Portals.PrimaryPortalTieLocation.Value,

                PrimaryPortalCommand =
                    Config.Portals.PrimaryPortalExtraCommand.Value,

                PrimaryPortalHeading =
                    Config.Portals.PrimaryPortalHeading.Value,

                SecondaryPortalLocation =
                    Config.Portals.SecondaryPortalTieLocation.Value,

                SecondaryPortalCommand =
                    Config.Portals.SecondaryPortalExtraCommand.Value,

                SecondaryPortalHeading =
                    Config.Portals.SecondaryPortalHeading.Value,

                PortalGems = new List<string>(
                    Config.Portals.PortalGems.Value),

                PortalGemLowCount =
                    Config.Portals.ActivePortalGemLowCount()
            };
        }
        public static CharacterPortalConfiguration Active
        {
            get
            {
                var account = AccountProfileManager.Current;

                if (account != null &&
                    account.MultiCharacterEnabled)
                {
                    string characterName =
                        Decal.Adapter.CoreManager.Current
                            .CharacterFilter.Name;

                    var configuration =
                        AccountProfileManager.GetPortalConfiguration(
                            characterName);

                    if (configuration != null)
                        return configuration;
                }

                return FromLocalConfig();
            }
        }
    }
}