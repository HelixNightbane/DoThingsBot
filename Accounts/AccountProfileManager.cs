using System;
using System.Collections.Generic;
using System.Linq;
using Decal.Adapter;
using DoThingsBot.Filter;

namespace DoThingsBot.Accounts
{
    public static class AccountProfileManager
    {
        public static AccountProfile Current
        { get; private set; }

        public static AccountProfile Refresh()
        {
            Current = null;

            var roster = CharacterRosterStore.Load();

            if (roster == null ||
                roster.Characters == null ||
                roster.Characters.Length == 0)
            {
                throw new InvalidOperationException(
                    "Account roster is unavailable.");
            }

            string server =
                CoreManager.Current.CharacterFilter.Server;

            string currentCharacter =
                CoreManager.Current.CharacterFilter.Name;

            if (string.IsNullOrWhiteSpace(server))
            {
                throw new InvalidOperationException(
                    "Server information is unavailable.");
            }

            var names = new HashSet<string>(
                roster.Characters
                    .Where(n => !string.IsNullOrWhiteSpace(n))
                    .Select(n => n.Trim()),
                StringComparer.OrdinalIgnoreCase);

            if (!names.Contains(currentCharacter))
            {
                throw new InvalidOperationException(
                    "Current character is missing from the roster.");
            }

            Current = AccountProfileStore.WithLock(() =>
            {
                var profiles =
                    AccountProfileStore.LoadAll();

                var serverProfiles = profiles
                    .Where(p => string.Equals(
                        p.Server,
                        server,
                        StringComparison.OrdinalIgnoreCase))
                    .ToList();

                var matches = serverProfiles
                    .Where(p => p.Characters.Any(c =>
                        c.IsPresent && names.Contains(c.Name)))
                    .ToList();

                if (matches.Count > 1)
                {
                    throw new InvalidOperationException(
                        "Multiple account profiles match this roster. " +
                        "Manual resolution required.");
                }

                AccountProfile profile;

                if (matches.Count == 1)
                {
                    profile = matches[0];
                }
                else
                {
                    // Check historical characters before creating
                    // a new profile.
                    bool historicalMatch = serverProfiles.Any(p =>
                        p.Characters.Any(c =>
                            names.Contains(c.Name)));

                    if (historicalMatch)
                    {
                        throw new InvalidOperationException(
                            "Roster matches a historical character. " +
                            "Manual resolution required.");
                    }

                    profile = new AccountProfile
                    {
                        Server = server,
                        DisplayName = currentCharacter
                    };
                }

                foreach (var character in profile.Characters)
                {
                    character.IsPresent =
                        names.Contains(character.Name);
                }

                foreach (string name in names)
                {
                    var character = profile.Characters
                        .FirstOrDefault(c => string.Equals(
                            c.Name,
                            name,
                            StringComparison.OrdinalIgnoreCase));

                    if (character == null)
                    {
                        character = new CharacterProfile
                        {
                            Name = name,
                            Enabled = false
                        };

                        profile.Characters.Add(character);
                    }

                    character.IsPresent = true;
                    character.LastSeenUtc =
                        roster.CapturedAtUtc;
                }

                profile.LastRosterSeenUtc =
                    roster.CapturedAtUtc;

                AccountProfileStore.Save(profile);

                return profile;
            });

            return Current;
        }

        public static void Clear()
        {
            Current = null;
        }
        private static void Update(Action<AccountProfile> update)
        {
            if (Current == null)
            {
                throw new InvalidOperationException(
                    "No account profile loaded.");
            }

            Guid accountId = Current.AccountId;

            Current = AccountProfileStore.WithLock(() =>
            {
                var profile = AccountProfileStore.LoadAll()
                    .SingleOrDefault(p => p.AccountId == accountId);

                if (profile == null)
                {
                    throw new InvalidOperationException(
                        "Account profile could not be found.");
                }

                update(profile);

                AccountProfileStore.Save(profile);

                return profile;
            });
        }
        public static void SetCharacterEnabled(
    string characterName,
    bool enabled)
        {
            Update(profile =>
            {
                var character = FindCharacter(
                    profile,
                    characterName);

                if (enabled && !character.IsPresent)
                {
                    throw new InvalidOperationException(
                        "Cannot enable a missing character.");
                }

                character.Enabled = enabled;
            });
        }
        public static void SetCharacterService(
    string characterName,
    BotService service,
    bool enabled)
        {
            if (service == BotService.None ||
                !Enum.IsDefined(typeof(BotService), service))
            {
                throw new ArgumentException(
                    "Invalid service assignment.");
            }

            Update(profile =>
            {
                var character = FindCharacter(
                    profile,
                    characterName);

                if (enabled)
                {
                    if (!character.IsPresent)
                    {
                        throw new InvalidOperationException(
                            "Character is missing from the account.");
                    }

                    if (ServiceRules.IsExclusive(service))
                    {
                        var existing = profile.Characters
                            .FirstOrDefault(c =>
                                c != character &&
                                c.HasService(service));

                        if (existing != null)
                        {
                            throw new InvalidOperationException(
                                $"{service} is already assigned to " +
                                existing.Name);
                        }
                    }

                    character.Services |= service;
                }
                else
                {
                    character.Services &= ~service;
                }
            });
        }
        public static void SetMultiCharacterEnabled(bool enabled)
        {
            Update(profile =>
            {
                profile.MultiCharacterEnabled = enabled;
            });
        }
        private static CharacterProfile FindCharacter(
    AccountProfile profile,
    string characterName)
        {
            var character = profile.Characters
                .FirstOrDefault(c => string.Equals(
                    c.Name,
                    characterName,
                    StringComparison.OrdinalIgnoreCase));

            if (character == null)
            {
                throw new InvalidOperationException(
                    "Unknown character: " + characterName);
            }

            return character;
        }
    }
}