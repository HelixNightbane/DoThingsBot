using System;
using System.Collections.Generic;
using System.Linq;
using Decal.Adapter;
using DoThingsBot.Filter;
using Decal.Adapter.Wrappers;
using DoThingsBot.Lib;

namespace DoThingsBot.Accounts
{
    public static class AccountProfileManager
    {
        public static AccountProfile Current { get; private set; }
        public static event Action ComponentSnapshotUpdated;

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

                var loggedInCharacter = FindCharacter(profile, currentCharacter);

                if (loggedInCharacter.PortalConfiguration == null)
                {
                    loggedInCharacter.PortalConfiguration =
                        CharacterPortalConfiguration.FromLocalConfig();

                    Util.WriteToDebugLog(
                        "[AccountPortals] Migrated portal configuration for " +
                        currentCharacter);
                }

                MigratePortalGems(
                    profile,
                    currentCharacter,
                    Config.Portals.PortalGems.Value,
                    Config.Portals.ActivePortalGemLowCount());

                AccountProfileStore.Save(profile);

                return profile;
            });

            AccountRuntime.RefreshServices();

            return Current;
        }

        public static void Clear()
        {
            Current = null;

            AccountRuntime.ClearServices();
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

            AccountRuntime.RefreshServices();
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

        public static CharacterComponentSnapshot CaptureCurrentComponents()
        {
            var account = Current;

            if (account == null)
            {
                throw new InvalidOperationException(
                    "No account profile available.");
            }

            var cf = CoreManager.Current.CharacterFilter;

            if (cf.LoginStatus != 3)
            {
                throw new InvalidOperationException(
                    "Character is not fully logged in.");
            }

            string characterName = cf.Name;
            string server = cf.Server;

            if (!string.Equals(
                account.Server,
                server,
                StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    "Account server does not match current server.");
            }

            if (!account.Characters.Any(c =>
                c.IsPresent &&
                string.Equals(
                    c.Name,
                    characterName,
                    StringComparison.OrdinalIgnoreCase)))
            {
                throw new InvalidOperationException(
                    "Current character is not in the account roster.");
            }

            var snapshot = new CharacterComponentSnapshot();

            var components = ComponentManager.trackedComponents
                .ToDictionary(
                    c => c.Name,
                    c => new ComponentInventoryEntry
                    {
                        Name = c.Name,
                        Count = 0,
                        LowWarning = c.LowWarningAmount()
                    },
                    StringComparer.OrdinalIgnoreCase);

            // Scan the inventory once for all tracked components.
            var inventory = CoreManager.Current.WorldFilter.GetInventory();

            int objectsScanned = 0;

            try
            {
                foreach (var item in inventory)
                {
                    if (item == null || item.Id == 0)
                        continue;

                    objectsScanned++;

                    if (string.IsNullOrEmpty(item.Name))
                        continue;

                    if (components.TryGetValue(
                        item.Name,
                        out var component))
                    {
                        component.Count +=
                            item.Values(LongValueKey.StackCount, 1);
                    }
                }
            }
            finally
            {
                inventory.Dispose();
            }

            // Avoid overwriting a valid snapshot with an
            // apparently empty or unloaded inventory.
            if (objectsScanned == 0)
            {
                throw new InvalidOperationException(
                    "Inventory is empty or not loaded.");
            }

            snapshot.Components =
                ComponentManager.trackedComponents
                    .Select(c => components[c.Name])
                    .ToList();

            snapshot.CapturedAtUtc = DateTime.UtcNow;

            CharacterSkillSnapshot skillSnapshot = null;

            try
            {
                skillSnapshot = ReadCurrentSkills();
            }
            catch (Exception ex)
            {
                Util.WriteToDebugLog(
                    "[AccountSkills] Scan failed: " + ex.Message);
            }

            CharacterSupplySnapshot supplySnapshot = null;

            try
            {
                supplySnapshot = CharacterSupplySnapshot.Capture();
            }
            catch (Exception ex)
            {
                Util.WriteToDebugLog(
                    "[AccountSupplies] Scan failed: " + ex.Message);
            }

            CharacterServiceSnapshot serviceSnapshot = null;

            try
            {
                serviceSnapshot = CharacterServiceSnapshot.Capture();
            }
            catch (Exception ex)
            {
                Util.WriteToDebugLog(
                    "[AccountServices] Scan failed: " + ex.Message);
            }

            Update(profile =>
            {
                if (profile.AccountId != account.AccountId ||
                    !string.Equals(
                        profile.Server,
                        server,
                        StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException(
                        "Account changed during component scan.");
                }

                var character = profile.Characters
                    .FirstOrDefault(c =>
                        c.IsPresent &&
                        string.Equals(
                            c.Name,
                            characterName,
                            StringComparison.OrdinalIgnoreCase));

                if (character == null)
                {
                    throw new InvalidOperationException(
                        "Unable to find current character profile.");
                }

                character.ComponentSnapshot = snapshot;

                if (skillSnapshot != null)
                {
                    character.SkillSnapshot = skillSnapshot;
                }

                if (supplySnapshot != null)
                {
                    character.SupplySnapshot = supplySnapshot;
                }

                if (serviceSnapshot != null)
                {
                    character.ServiceSnapshot = serviceSnapshot;
                }
            });

            Util.WriteToDebugLog(
                $"[AccountInventory] Scanned {characterName}. " +
                $"Objects scanned: {objectsScanned}");

            try
            {
                ComponentSnapshotUpdated?.Invoke();
            }
            catch (Exception ex)
            {
                Util.WriteToDebugLog(
                    "[AccountInventory] UI refresh failed: " +
                    ex.Message);
            }

            return snapshot;
        }


        private static CharacterSkillSnapshot ReadCurrentSkills()
        {
            var cf = CoreManager.Current.CharacterFilter;

            var snapshot = new CharacterSkillSnapshot();

            try
            {
                snapshot.CraftsmanRanks = cf.GetCharProperty(
                    (int)Augmentations.AuraCraftsman);
            }
            catch (Exception ex)
            {
                Util.WriteToDebugLog(
                    "[AccountSkills] Craftsman unavailable: " +
                    ex.Message);
            }

            try
            {
                snapshot.HasCharmedSmith = cf.GetCharProperty(
                    (int)Augmentations.CharmedSmith) == 1;
            }
            catch (Exception ex)
            {
                Util.WriteToDebugLog(
                    "[AccountSkills] Charmed Smith unavailable: " +
                    ex.Message);
            }

            var trackedSkills = new[]
            {
                CharFilterSkillType.ArmorTinkering,
                CharFilterSkillType.WeaponTinkering,
                CharFilterSkillType.MagicItemTinkering,
                CharFilterSkillType.ItemTinkering,

                CharFilterSkillType.Alchemy,
                CharFilterSkillType.Cooking,
                CharFilterSkillType.Fletching,
                CharFilterSkillType.Salvaging,

                CharFilterSkillType.CreatureEnchantment,
                CharFilterSkillType.ItemEnchantment,
                CharFilterSkillType.LifeMagic,
                CharFilterSkillType.WarMagic,
                CharFilterSkillType.VoidMagic,
                CharFilterSkillType.ManaConversion,
                CharFilterSkillType.ArcaneLore
            };

            int successful = 0;

            foreach (var type in trackedSkills)
            {
                var entry = new CharacterSkillEntry
                {
                    SkillKey = type.ToString(),
                    Name = type.ToString(),
                    Training = "Unknown",
                    Known = false
                };

                try
                {
                    var skill = cf.Skills[type];

                    if (skill != null && skill.Known)
                    {
                        entry.Name = skill.Name;
                        entry.Training = skill.Training.ToString();

                        entry.BaseSkill =
                            Convert.ToInt32(skill.Base);

                        entry.EffectiveSkill =
                            cf.EffectiveSkill[type];

                        entry.Known = true;

                        successful++;
                    }
                }
                catch (Exception ex)
                {
                    entry.Known = false;
                    entry.Training = "Unknown";

                    Util.WriteToDebugLog(
                        $"[AccountSkills] {type} unavailable: " +
                        ex.Message);
                }

                snapshot.Skills.Add(entry);
            }

            if (successful == 0)
            {
                throw new InvalidOperationException(
                    "No skill values could be read.");
            }

            snapshot.CapturedAtUtc = DateTime.UtcNow;

            Util.WriteToDebugLog(
                $"[AccountSkills] Read {successful}/" +
                $"{trackedSkills.Length} skills successfully.");

            return snapshot;
        }
        public static void SetAutomaticDispatchEnabled(bool enabled)
        {
            Update(account =>
            {
                account.AutomaticDispatchEnabled = enabled;
            });
        }
        public static CharacterPortalConfiguration GetPortalConfiguration(string characterName)
        {
            if (Current == null)
                return null;

            return FindCharacter(Current, characterName)
                .PortalConfiguration;
        }

        public static void UpdatePortalConfiguration(
            string characterName,
            Action<CharacterPortalConfiguration> update)
        {
            if (update == null)
                throw new ArgumentNullException(nameof(update));

            Update(profile =>
            {
                var character = FindCharacter(
                    profile, characterName);

                if (!character.IsPresent)
                {
                    throw new InvalidOperationException(
                        "Character is missing from the account.");
                }

                if (character.PortalConfiguration == null)
                {
                    throw new InvalidOperationException(
                        "Character portal configuration has " +
                        "not been migrated.");
                }

                update(character.PortalConfiguration);
            });
        }

        private static void MigratePortalGems(
            AccountProfile profile,
            string characterName,
            IEnumerable<string> entries,
            int lowCount)
        {
            if (profile.PortalGems == null)
                profile.PortalGems = new List<string>();

            if (profile.PortalGemMigratedCharacters == null)
                profile.PortalGemMigratedCharacters =
                    new List<string>();

            if (profile.PortalGemMigratedCharacters.Any(n =>
                string.Equals(
                    n,
                    characterName,
                    StringComparison.OrdinalIgnoreCase)))
                return;

            if (profile.PortalGemMigratedCharacters.Count == 0)
                profile.PortalGemLowCount = Math.Max(0, lowCount);

            bool conflict = false;

            foreach (string entry in
                entries ?? Enumerable.Empty<string>())
            {
                if (string.IsNullOrWhiteSpace(entry))
                    continue;

                var parts = entry.Split('|');

                if (parts.Length != 4 ||
                    string.IsNullOrWhiteSpace(parts[0]) ||
                    string.IsNullOrWhiteSpace(parts[1]))
                    continue;

                if (parts[1].IndexOf(
                    "Facility Hub",
                    StringComparison.OrdinalIgnoreCase) >= 0)
                    continue;

                if (!int.TryParse(parts[2], out int heading) ||
                    heading < 0 || heading > 360 ||
                    !int.TryParse(parts[3], out int icon))
                    continue;

                string command =
                    parts[0].Trim().ToLowerInvariant();

                if (command.Any(char.IsWhiteSpace))
                    continue;

                var existing = profile.PortalGems
                    .FirstOrDefault(x =>
                        string.Equals(
                            x.Split('|')[0],
                            command,
                            StringComparison.OrdinalIgnoreCase));

                string normalized = string.Format(
                    "{0}|{1}|{2}|{3}",
                    command,
                    parts[1].Trim(),
                    heading % 360,
                    icon);

                if (existing == null)
                {
                    profile.PortalGems.Add(normalized);

                    Util.WriteToDebugLog(
                        "[AccountGems] Migrated " +
                        command + " from " + characterName);
                }
                else if (!string.Equals(
                    existing,
                    normalized,
                    StringComparison.OrdinalIgnoreCase))
                {
                    conflict = true;

                    Util.WriteToDebugLog(
                        "[AccountGems] Conflicting command '" +
                        command + "' on " + characterName +
                        ". Existing configuration retained.");
                }
            }

            if (!conflict)
            {
                profile.PortalGemMigratedCharacters.Add(
                    characterName);
            }
        }
        public static void UpdatePortalGems(
    Action<AccountProfile> update)
        {
            if (update == null)
                throw new ArgumentNullException(nameof(update));

            Update(profile =>
            {
                if (profile.PortalGems == null)
                    profile.PortalGems = new List<string>();

                update(profile);
            });
        }

        public static CharacterLostItemsSnapshot CaptureCurrentLostItems()
        {
            if (Current == null)
                return null;

            var cf = Decal.Adapter.CoreManager.Current
                .CharacterFilter;

            if (cf.LoginStatus != 3)
                return null;

            string characterName = cf.Name;

            var snapshot =
                CustomerPropertyScanner.Capture();

            Update(profile =>
            {
                var character =
                    FindCharacter(profile, characterName);

                if (!character.IsPresent)
                {
                    throw new InvalidOperationException(
                        "Character not present on account.");
                }

                character.LostItemsSnapshot = snapshot;
            });

            Util.WriteToDebugLog(
                $"[AccountLostItems] {characterName}: " +
                $"{snapshot.Items.Count} outstanding items " +
                $"from {snapshot.Items.Select(i => i.Customer).Distinct(StringComparer.OrdinalIgnoreCase).Count()} customers.");

            return snapshot;
        }

    }
}