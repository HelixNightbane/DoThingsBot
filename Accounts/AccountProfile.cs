using System;
using System.Collections.Generic;

namespace DoThingsBot.Accounts
{
    public sealed class AccountProfile
    {
        public Guid AccountId { get; set; } =
            Guid.NewGuid();

        public string Server { get; set; }

        public string DisplayName { get; set; }

        public bool MultiCharacterEnabled { get; set; }

        public DateTime CreatedAtUtc { get; set; } =
            DateTime.UtcNow;

        public DateTime LastRosterSeenUtc { get; set; }

        public List<CharacterProfile> Characters
        { get; set; } =
                new List<CharacterProfile>();
        public List<AccountJob> Jobs { get; set; } = new List<AccountJob>();
        public bool AutomaticDispatchEnabled { get; set; }
        public List<string> PortalGems { get; set; }
    = new List<string>();

        public int PortalGemLowCount { get; set; } = 5;

        public List<string> PortalGemMigratedCharacters
        { get; set; } = new List<string>();
    }
}