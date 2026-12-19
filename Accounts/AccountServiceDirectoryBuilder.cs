
using System;
using System.Collections.Generic;
using System.Linq;

namespace DoThingsBot.Accounts
{
    public static class AccountServiceDirectoryBuilder
    {
        public static List<AccountServiceEntry> Build(
            AccountProfile account,
            string currentCharacter)
        {
            var entries = new List<AccountServiceEntry>();

            if (account == null)
                return entries;

            foreach (var character in account.Characters)
            {
                bool online = string.Equals(
                    character.Name,
                    currentCharacter,
                    StringComparison.OrdinalIgnoreCase);

                if (!character.IsPresent)
                    continue;

                if (!account.MultiCharacterEnabled && !online)
                    continue;

                AddSimple(
                    entries, character, online,
                    BotService.Receptionist,
                    AccountServiceType.Receptionist);

                AddSkillService(
                    entries, character, online,
                    BotService.Tinkering,
                    AccountServiceType.Tinkering,
                    "ArmorTinkering",
                    "WeaponTinkering",
                    "MagicItemTinkering",
                    "ItemTinkering");

                AddSkillService(
                    entries, character, online,
                    BotService.Alchemy,
                    AccountServiceType.Alchemy,
                    "Alchemy");

                AddSkillService(
                    entries, character, online,
                    BotService.Cooking,
                    AccountServiceType.Cooking,
                    "Cooking");

                AddSkillService(
                    entries, character, online,
                    BotService.Fletching,
                    AccountServiceType.Fletching,
                    "Fletching");

                AddSkillService(
                    entries, character, online,
                    BotService.Buffing,
                    AccountServiceType.Buffing,
                    "CreatureEnchantment",
                    "ItemEnchantment",
                    "LifeMagic");

                AddBrilliance(entries, character, online);

                AddPortals(entries, character, online, account);

                AddStock(entries, character, online);
            }

            return entries;
        }

        private static AccountServiceEntry Create(
            CharacterProfile character,
            bool online,
            AccountServiceType service)
        {
            return new AccountServiceEntry
            {
                CharacterName = character.Name,
                Service = service,
                IsOnline = online,

                Availability = !character.Enabled
                    ? ServiceAvailability.Disabled
                    : online
                        ? ServiceAvailability.Available
                        : ServiceAvailability.RequiresSwitch,

                Reason = !character.Enabled
                    ? "Character disabled."
                    : online
                        ? "Current character."
                        : "Requires character switch."
            };
        }

        private static void SetUnavailable(
            AccountServiceEntry entry,
            ServiceAvailability availability,
            string reason)
        {
            if (entry.Availability ==
                ServiceAvailability.Disabled)
            {
                return;
            }

            entry.Availability = availability;
            entry.Reason = reason;
        }

        private static void AddSimple(
            List<AccountServiceEntry> entries,
            CharacterProfile character,
            bool online,
            BotService flag,
            AccountServiceType service)
        {
            if (!character.HasService(flag))
                return;

            entries.Add(Create(character, online, service));
        }

        private static void AddSkillService(
            List<AccountServiceEntry> entries,
            CharacterProfile character,
            bool online,
            BotService flag,
            AccountServiceType service,
            params string[] skillKeys)
        {
            if (!character.HasService(flag))
                return;

            var entry = Create(character, online, service);

            var snapshot = character.SkillSnapshot;

            if (snapshot == null)
            {
                SetUnavailable(
                    entry,
                    ServiceAvailability.NeedsScan,
                    "No skill snapshot.");

                entries.Add(entry);
                return;
            }

            entry.LastScanUtc = snapshot.CapturedAtUtc;

            var relevantSkills = snapshot.Skills
                .Where(s => skillKeys.Contains(
                    s.SkillKey,
                    StringComparer.OrdinalIgnoreCase))
                .ToList();

            var trained = relevantSkills
                .Where(s =>
                    s.Known &&
                    (string.Equals(
                        s.Training, "Trained",
                        StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(
                        s.Training, "Specialized",
                        StringComparison.OrdinalIgnoreCase)))
                .ToList();

            if (trained.Count > 0)
            {
                entry.Skill = trained.Max(s => s.BaseSkill);
            }
            else if (relevantSkills.Count < skillKeys.Length ||
                     relevantSkills.Any(s => !s.Known))
            {
                SetUnavailable(
                    entry,
                    ServiceAvailability.NeedsScan,
                    "Required skill information unavailable.");
            }
            else
            {
                SetUnavailable(
                    entry,
                    ServiceAvailability.InsufficientSkill,
                    "No relevant trained skills.");
            }

            entries.Add(entry);
        }

        private static void AddBrilliance(
            List<AccountServiceEntry> entries,
            CharacterProfile character,
            bool online)
        {
            if (!character.HasService(BotService.Brilliance))
                return;

            var entry = Create(
                character, online,
                AccountServiceType.Brilliance);

            var snapshot = character.ServiceSnapshot;

            if (snapshot == null)
            {
                SetUnavailable(
                    entry,
                    ServiceAvailability.NeedsScan,
                    "Brilliance configuration not scanned.");
            }
            else
            {
                entry.LastScanUtc = snapshot.CapturedAtUtc;
                entry.ItemName = snapshot.BrillianceFocusName;

                if (!snapshot.HasBrillianceFocus)
                {
                    SetUnavailable(
                        entry,
                        ServiceAvailability.NotConfigured,
                        "Brilliance caster unavailable.");
                }
            }

            entries.Add(entry);
        }

        private static void AddPortals(
            List<AccountServiceEntry> entries,
            CharacterProfile character,
            bool online,
            AccountProfile account)
        {
            bool multiCharacterEnabled = account.MultiCharacterEnabled;

            if (!character.HasService(BotService.Portals))
                return;

            var snapshot = character.ServiceSnapshot;

            var configuration = multiCharacterEnabled
                ? character.PortalConfiguration
                : online
                    ? CharacterPortalConfiguration.FromLocalConfig()
                    : null;

            AddPortalTie(
                entries, character, online,
                AccountServiceType.PrimaryPortal,
                snapshot,
                configuration?.PrimaryPortalLocation
                    ?? snapshot?.PrimaryPortalLocation,
                configuration?.PrimaryPortalCommand
                    ?? snapshot?.PrimaryPortalCommand,
                configuration?.PrimaryPortalHeading
                    ?? snapshot?.PrimaryPortalHeading);

            AddPortalTie(
                entries, character, online,
                AccountServiceType.SecondaryPortal,
                snapshot,
                configuration?.SecondaryPortalLocation
                    ?? snapshot?.SecondaryPortalLocation,
                configuration?.SecondaryPortalCommand
                    ?? snapshot?.SecondaryPortalCommand,
                configuration?.SecondaryPortalHeading
                    ?? snapshot?.SecondaryPortalHeading);

            AddPortalGemServices(
                entries, character, online, account);
        }

        private static void AddPortalTie(
            List<AccountServiceEntry> entries,
            CharacterProfile character,
            bool online,
            AccountServiceType service,
            CharacterServiceSnapshot snapshot,
            string destination,
            string command,
            int? heading)
        {
            var entry = Create(character, online, service);

            entry.Destination = destination;
            entry.Heading = heading;

            entry.Command = string.IsNullOrWhiteSpace(command)
                ? service == AccountServiceType.PrimaryPortal
                    ? "primary"
                    : "secondary"
                : command;

            if (snapshot == null)
            {
                SetUnavailable(
                    entry,
                    ServiceAvailability.NeedsScan,
                    "Portal configuration not scanned.");
            }
            else
            {
                entry.LastScanUtc = snapshot.CapturedAtUtc;

                if (string.IsNullOrWhiteSpace(destination) ||
                    string.Equals(
                        destination, "Somewhere",
                        StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(
                        destination, "Somewhere else",
                        StringComparison.OrdinalIgnoreCase))
                {
                    SetUnavailable(
                        entry,
                        ServiceAvailability.NotConfigured,
                        "Portal destination not configured.");
                }
            }

            entries.Add(entry);
        }

        private static void AddStock(
            List<AccountServiceEntry> entries,
            CharacterProfile character,
            bool online)
        {
            if (!character.HasService(BotService.Stock))
                return;

            AddSupplyServices(
                entries, character, online,
                SupplyCategory.Stock,
                AccountServiceType.Stock);
        }

        private static void AddSupplyServices(
            List<AccountServiceEntry> entries,
            CharacterProfile character,
            bool online,
            SupplyCategory category,
            AccountServiceType service)
        {
            var snapshot = character.SupplySnapshot;

            if (snapshot == null)
            {
                var missing = Create(
                    character, online, service);

                SetUnavailable(
                    missing,
                    ServiceAvailability.NeedsScan,
                    "Supply inventory not scanned.");

                entries.Add(missing);
                return;
            }

            var supplies = snapshot.Items
                .Where(i =>
                    i.Category == category &&
                    i.Configured &&
                    !string.IsNullOrWhiteSpace(i.Command))
                .Where(i =>
                    category != SupplyCategory.PortalGems ||
                    !string.Equals(
                        i.Name,
                        "Facility Hub Portal Gem",
                        StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (supplies.Count == 0)
            {
                var missing = Create(
                    character, online, service);

                SetUnavailable(
                    missing,
                    ServiceAvailability.NotConfigured,
                    "No configured commands.");

                entries.Add(missing);
                return;
            }

            foreach (var item in supplies)
            {
                var entry = Create(
                    character, online, service);

                entry.Command = item.Command;
                entry.ItemName = item.Name;
                entry.Quantity = item.Count;
                entry.Heading = item.Heading;
                entry.LastScanUtc = snapshot.CapturedAtUtc;

                if (category == SupplyCategory.PortalGems)
                {
                    entry.Destination = item.Name;
                }

                int required = category == SupplyCategory.Stock
                    ? Math.Max(1, item.StackSize)
                    : 1;

                if (item.Count < required)
                {
                    SetUnavailable(
                        entry,
                        ServiceAvailability.MissingSupplies,
                        "Insufficient inventory.");
                }

                entries.Add(entry);
            }
        }

        private static void AddPortalGemServices(
            List<AccountServiceEntry> entries,
            CharacterProfile character,
            bool online,
            AccountProfile account)
        {
            var commands = account.MultiCharacterEnabled
                ? Config.Portals.ParsePortalGemCommands(
                    account.PortalGems)
                : Config.Portals.PortalGemCommands();

            if (commands.Count == 0)
            {
                var missing = Create(
                    character,
                    online,
                    AccountServiceType.PortalGem);

                SetUnavailable(
                    missing,
                    ServiceAvailability.NotConfigured,
                    "No configured portal gem commands.");

                entries.Add(missing);
                return;
            }

            foreach (var command in commands)
            {
                var gem = command.Value;

                var entry = Create(
                    character,
                    online,
                    AccountServiceType.PortalGem);

                entry.Command = command.Key;
                entry.ItemName = gem.Name;
                entry.Destination = gem.Name;
                entry.Heading = gem.Heading;

                var snapshot = character.SupplySnapshot;

                if (snapshot == null)
                {
                    SetUnavailable(
                        entry,
                        ServiceAvailability.NeedsScan,
                        "Portal gem inventory not scanned.");
                }
                else
                {
                    entry.LastScanUtc = snapshot.CapturedAtUtc;

                    entry.Quantity =
                        AccountPortalGemInventory.GetCount(
                            character,
                            gem.Name);

                    if (entry.Quantity < 1)
                    {
                        SetUnavailable(
                            entry,
                            ServiceAvailability.MissingSupplies,
                            "No portal gems in last inventory scan.");
                    }
                }

                entries.Add(entry);
            }
        }

    }
}
