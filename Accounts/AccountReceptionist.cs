
using Decal.Adapter;
using DoThingsBot.Chat;
using System;
using System.Collections.Generic;
using System.Linq;

namespace DoThingsBot.Accounts
{
    public static class AccountReceptionist
    {
        public static bool IsEnabled
        {
            get
            {
                var account = AccountProfileManager.Current;

                if (account == null ||
                    !ServiceSettings.BotEnabled)
                {
                    return false;
                }

                var cf = CoreManager.Current.CharacterFilter;

                if (cf.LoginStatus != 3)
                    return false;

                return account.Characters.Any(c =>
                    c.Enabled &&
                    c.IsPresent &&
                    Matches(c.Name, cf.Name));
            }
        }

        public static bool TryHandle(
            string customer,
            string command,
            string arguments)
        {
            if (!IsEnabled ||
                string.IsNullOrWhiteSpace(customer))
            {
                return false;
            }

            command = (command ?? "")
                .Trim().ToLowerInvariant();

            arguments = (arguments ?? "").Trim();

            switch (command)
            {
                case "lostitems":
                    AccountLostItems.QueueRecovery(customer);
                    return true;

                case "help":
                    if (!string.IsNullOrWhiteSpace(arguments))
                        return false;

                    ShowServices(customer);
                    return true;

                case "services":
                    ShowServices(customer);
                    return true;

                case "where to":
                case "whereto":
                    ShowPortals(customer, arguments);
                    return true;

                case "queue":
                case "position":
                    ShowQueue(customer);
                    return true;

                case "remove":
                case "canceljob":
                    CancelJobs(customer);
                    return true;

                case "trinket":
                case "tinker":
                    QueueService(
                        customer,
                        AccountServiceType.Tinkering,
                        command,
                        arguments);
                    return true;

                case "brill":
                case "brilliance":
                    QueueService(
                        customer,
                        AccountServiceType.Brilliance,
                        command,
                        arguments);
                    return true;

                case "buff":
                    QueueService(
                        customer,
                        AccountServiceType.Buffing,
                        command,
                        arguments);
                    return true;

                case "alchemy":
                    QueueService(
                        customer,
                        AccountServiceType.Alchemy,
                        command,
                        arguments);
                    return true;

                case "cooking":
                    QueueService(
                        customer,
                        AccountServiceType.Cooking,
                        command,
                        arguments);
                    return true;

                case "fletching":
                    QueueService(
                        customer,
                        AccountServiceType.Fletching,
                        command,
                        arguments);
                    return true;

                case "stock":
                    if (string.IsNullOrWhiteSpace(arguments))
                    {
                        ShowStock(customer);
                    }
                    else
                    {
                        QueueService(
                            customer,
                            AccountServiceType.Stock,
                            command,
                            arguments);
                    }

                    return true;

                case "portal":
                    if (string.IsNullOrWhiteSpace(arguments))
                    {
                        ShowPortals(customer, "");
                    }
                    else
                    {
                        QueuePortal(customer, arguments);
                    }

                    return true;
            }

            var buffProfiles = Buffs.Buffs.GetAllProfileCommands();

            if (buffProfiles.Contains(command))
            {
                QueueService(
                    customer,
                    AccountServiceType.Buffing,
                    command,
                    arguments);

                return true;
            }

            // Configured portal aliases.
            string requestedPortal = string.IsNullOrWhiteSpace(arguments)
                ? command
                : command + " " + arguments;

            var portalMatches = AccountRuntime.Services
                .GetAvailablePortals()
                .Where(p =>
                    Matches(p.Command, requestedPortal) ||
                    Matches(p.Destination, requestedPortal))
                .ToList();

            if (portalMatches.Count > 0)
            {
                QueuePortal(customer, requestedPortal);
                return true;
            }

            return false;
        }

        private static void ShowServices(string customer)
        {
            var services = AccountRuntime.Services.GetAll()
                .Where(s =>
                    s.CanAcceptJob &&
                    s.Service != AccountServiceType.Receptionist)
                .Select(s => s.Service)
                .Distinct()
                .ToList();

            var available = new List<string>();
            var commands = new List<string>();

            if (services.Contains(AccountServiceType.Tinkering))
            {
                available.Add("Tinkering");
                commands.Add("tinker");
                commands.Add("trinket");
            }

            if (services.Contains(AccountServiceType.Alchemy))
            {
                available.Add("Alchemy");
                commands.Add("alchemy");
            }

            if (services.Contains(AccountServiceType.Cooking))
            {
                available.Add("Cooking");
                commands.Add("cooking");
            }

            if (services.Contains(AccountServiceType.Fletching))
            {
                available.Add("Fletching");
                commands.Add("fletching");
            }

            if (services.Contains(AccountServiceType.Buffing))
            {
                available.Add("Buffing");
                commands.Add("buff");
            }

            if (services.Contains(AccountServiceType.Brilliance))
            {
                available.Add("Brilliance");
                commands.Add("brill");
            }

            if (services.Contains(AccountServiceType.Stock))
            {
                available.Add("Stock");
                commands.Add("stock");
            }

            bool hasPortals = services.Any(s =>
                AccountServiceDirectory.IsPortal(s));

            if (hasPortals)
            {
                available.Add("Portals");
                commands.Add("whereto");
            }

            ChatManager.Tell(
                customer,
                available.Count > 0
                    ? "Available services: " +
                        string.Join(", ", available) + "."
                    : "No services are currently available.");

            if (commands.Count > 0)
            {
                ChatManager.Tell(
                    customer,
                    "Service commands: " +
                    string.Join(", ", commands) + ".");
            }

            ChatManager.Tell(
                customer,
                "General commands: help, services, queue, " +
                "canceljob, lostitems, message, about, version.");

            if (hasPortals)
            {
                ChatManager.Tell(
                    customer,
                    "Request portals by their destination or " +
                    "command in tells or open chat.");
            }

            ChatManager.Tell(
                customer,
                "Use 'help [command]' for more information. Thanks for using DoThingsBot!");
        }

        private static void ShowPortals(
            string customer,
            string search)
        {
            var portals = AccountRuntime.Services
                .GetAvailablePortals()
                .Where(p =>
                    string.IsNullOrWhiteSpace(search) ||
                    Contains(p.Destination, search) ||
                    Contains(p.Command, search))
                .GroupBy(
                    p => p.Destination,
                    StringComparer.OrdinalIgnoreCase)
                .OrderBy(g => g.Key)
                .ToList();

            if (portals.Count == 0)
            {
                ChatManager.Tell(
                    customer,
                    "No matching portal destinations are available.");

                return;
            }

            ChatManager.Tell(
                customer,
                "Available account portal destinations:");

            foreach (var group in portals)
            {
                var commands = group
                    .Select(p => p.Command)
                    .Where(c => !string.IsNullOrWhiteSpace(c))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();

                string commandText = commands.Count > 0
                    ? string.Join(", ", commands)
                    : group.Key;

                ChatManager.Tell(
                    customer,
                    $"{group.Key} - {commandText}");
            }
        }

        private static void ShowStock(string customer)
        {
            var stock = AccountRuntime.Services
                .GetProviders(AccountServiceType.Stock)
                .Where(s => s.CanAcceptJob)
                .OrderBy(s => s.ItemName)
                .ToList();

            if (stock.Count == 0)
            {
                ChatManager.Tell(
                    customer,
                    "No stock items are currently available.");

                return;
            }

            foreach (var item in stock)
            {
                ChatManager.Tell(
                    customer,
                    $"{item.ItemName} ({item.Quantity} available) " +
                    $"- request 'stock {item.Command}'");
            }
        }

        private static void QueuePortal(
            string customer,
            string destination)
        {
            var matches = AccountRuntime.Services
                .GetAvailablePortals()
                .Where(p =>
                    Matches(p.Destination, destination) ||
                    Matches(p.Command, destination) ||
                    Matches(p.ItemName, destination))
                .ToList();

            if (matches.Count == 0)
            {
                ChatManager.Tell(
                    customer,
                    $"No available portal matches '{destination}'.");

                return;
            }

            var destinations = matches
                .Select(p => p.Destination)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (destinations.Count > 1)
            {
                ChatManager.Tell(
                    customer,
                    "Multiple destinations match: " +
                    string.Join(", ", destinations) +
                    ". Please request a specific destination.");

                return;
            }

            var selected = matches
                .OrderByDescending(p => p.IsOnline)
                .ThenBy(p =>
                    p.Service == AccountServiceType.PortalGem ? 1 : 0)
                .ThenByDescending(p => p.Quantity ?? 0)
                .First();

            QueueService(
                customer,
                selected.Service,
                selected.Command,
                selected.Destination);
        }

        private static void QueueService(
            string customer,
            AccountServiceType service,
            string command,
            string argument)
        {
            var request = new AccountJob
            {
                Customer = customer,
                Service = service,
                Command = command,
                Argument = argument
            };

            var provider = AccountRuntime.Services.Resolve(
                request,
                CoreManager.Current.CharacterFilter.Name);

            if (provider == null)
            {
                ChatManager.Tell(
                    customer,
                    $"No eligible provider for {service}.");

                return;
            }

            var job = AccountRuntime.Jobs.Enqueue(
                service,
                customer,
                command,
                argument);

            ChatManager.Tell(
                customer,
                $"{service} request recorded. " +
                $"Expected provider: {provider.CharacterName}. " +
                "Your request has been queued.");

            ShowQueue(customer);
        }

        private static void ShowQueue(string customer)
        {
            var pending = AccountRuntime.Jobs.GetPending();

            var queued = pending
                .Where(j =>
                    j.Status == AccountJobStatus.Queued)
                .ToList();

            var active = pending.FirstOrDefault(j =>
                j.Status != AccountJobStatus.Queued);

            bool found = false;

            if (active != null &&
                Matches(active.Customer, customer))
            {
                found = true;

                ChatManager.Tell(
                    customer,
                    $"{active.Service}: {active.Status}.");
            }

            for (int i = 0; i < queued.Count; i++)
            {
                var job = queued[i];

                if (!Matches(job.Customer, customer))
                    continue;

                found = true;

                int ahead = i + (active != null ? 1 : 0);

                ChatManager.Tell(
                    customer,
                    $"{job.Service}: queue position {ahead + 1}.");
            }

            if (!found)
            {
                ChatManager.Tell(
                    customer,
                    "You have no pending account requests.");
            }
        }

        private static void CancelJobs(string customer)
        {
            var jobs = AccountRuntime.Jobs.GetPending()
                .Where(j =>
                    Matches(j.Customer, customer) &&
                    j.Status == AccountJobStatus.Queued)
                .ToList();

            int cancelled = 0;

            foreach (var job in jobs)
            {
                if (AccountRuntime.Jobs.CancelQueued(job.Id))
                    cancelled++;
            }

            ChatManager.Tell(
                customer,
                cancelled > 0
                    ? $"Cancelled {cancelled} queued request(s)."
                    : "You have no queued requests to cancel.");
        }

        private static bool Matches(string a, string b)
        {
            return string.Equals(
                (a ?? "").Trim(),
                (b ?? "").Trim(),
                StringComparison.OrdinalIgnoreCase);
        }

        private static bool Contains(string value, string search)
        {
            return !string.IsNullOrWhiteSpace(value) &&
                value.IndexOf(
                    search ?? "",
                    StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
