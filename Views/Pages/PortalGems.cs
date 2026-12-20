
using System;
using System.Collections.Generic;
using System.Linq;
using DoThingsBot.Accounts;
using VirindiViewService.Controls;

namespace DoThingsBot.Views.Pages
{
    class PortalGemsPage : IDisposable
    {
        private readonly HudList gemList;
        private readonly HudCombo gemChoice;
        private readonly HudTextBox command;
        private readonly HudTextBox heading;
        private readonly HudTextBox lowCount;
        private readonly HudButton add;
        private readonly HudButton refresh;
        private readonly HudButton saveLow;
        private readonly HudStaticText details;
        private readonly HudStaticText status;

        private readonly List<string> rowCommands =
            new List<string>();

        private readonly List<string> gemNames =
            new List<string>();

        private bool disposed;

        private bool AccountMode =>
            AccountProfileManager.Current
                ?.MultiCharacterEnabled == true;

        public PortalGemsPage(MainView mainView)
        {
            var view = mainView.view;

            gemList =
                (HudList)view["UIAccountGemList"];

            gemChoice =
                (HudCombo)view["UIAccountGemChoice"];

            command =
                (HudTextBox)view["UIAccountGemCommand"];

            heading =
                (HudTextBox)view["UIAccountGemHeading"];

            lowCount =
                (HudTextBox)view["UIAccountGemLowCount"];

            add =
                (HudButton)view["UIAccountGemAdd"];

            refresh =
                (HudButton)view["UIAccountGemRefresh"];

            saveLow =
                (HudButton)view["UIAccountGemSaveLow"];

            details =
                (HudStaticText)view["UIAccountGemDetails"];

            status =
                (HudStaticText)view["UIAccountGemStatus"];

            gemList.Click += GemList_Click;
            add.Hit += Add_Hit;
            refresh.Hit += Refresh_Hit;
            saveLow.Hit += SaveLow_Hit;
            AccountProfileManager.ComponentSnapshotUpdated += SnapshotUpdated;


            Refresh();
        }

        private void Refresh_Hit(
            object sender, EventArgs e)
        {
            Refresh();
        }

        public void Refresh()
        {
            if (disposed)
                return;

            gemList.ClearRows();
            rowCommands.Clear();

            var account = AccountProfileManager.Current;

            var commands =
                Config.Portals.PortalGemCommands();

            lowCount.Text =
                Config.Portals.ActivePortalGemLowCount()
                    .ToString();

            var names = AccountMode
                ? AccountPortalGemInventory
                    .GetKnownGemNames(account)
                : GetLocalGemNames();

            names.AddRange(
                commands.Values.Select(g => g.Name));

            gemNames.Clear();

            gemNames.AddRange(
                names.Distinct(
                    StringComparer.OrdinalIgnoreCase)
                    .OrderBy(n => n));

            gemChoice.Clear();

            foreach (string name in gemNames)
                gemChoice.AddItem(name, name);

            if (gemNames.Count > 0)
                gemChoice.Current = 0;

            foreach (var entry in commands.OrderBy(c => c.Key))
            {
                var gem = entry.Value;

                int total = AccountMode
                    ? AccountPortalGemInventory
                        .GetAccountCount(account, gem.Name)
                    : Util.GetItemCount(gem.Name);

                int available = AccountMode
                    ? AccountPortalGemInventory
                        .GetAvailableCount(account, gem.Name)
                    : total;

                var row = gemList.AddRow();

                ((HudStaticText)row[0]).Text =
                    entry.Key;

                ((HudStaticText)row[1]).Text =
                    gem.Name;

                ((HudStaticText)row[2]).Text =
                    gem.Heading.ToString();

                ((HudStaticText)row[3]).Text =
                    available + "/" + total;

                ((HudPictureBox)row[4]).Image =
                    4600 + 0x6000000;

                rowCommands.Add(entry.Key);
            }

            details.Text =
                "Stock: eligible / total. Based on last scans.";

            status.Text = AccountMode
                ? "Account-wide configuration"
                : "Standalone configuration";
        }

        private List<string> GetLocalGemNames()
        {
            var names = new List<string>();

            var inventory =
                Globals.Core.WorldFilter.GetInventory();

            try
            {
                foreach (var item in inventory)
                {
                    if (item == null ||
                        string.IsNullOrWhiteSpace(item.Name))
                        continue;

                    if (item.Name.IndexOf(
                        "Portal Gem",
                        StringComparison.OrdinalIgnoreCase) < 0)
                        continue;

                    if (string.Equals(
                        item.Name,
                        "Facility Hub Portal Gem",
                        StringComparison.OrdinalIgnoreCase))
                        continue;

                    names.Add(item.Name);
                }
            }
            finally
            {
                inventory.Dispose();
            }

            return names;
        }

        private void Add_Hit(
            object sender, EventArgs e)
        {
            try
            {
                int index = gemChoice.Current;

                if (index < 0 || index >= gemNames.Count)
                {
                    status.Text = "Select a portal gem.";
                    return;
                }

                string name = gemNames[index];

                string alias =
                    command.Text.Trim().ToLowerInvariant();

                if (string.IsNullOrWhiteSpace(alias) ||
                    alias.Any(char.IsWhiteSpace) ||
                    alias.Contains("|"))
                {
                    status.Text = "Invalid command.";
                    return;
                }

                if (!int.TryParse(
                    heading.Text, out int direction) ||
                    direction < 0 || direction > 359)
                {
                    status.Text = "Invalid heading (0-359).";
                    return;
                }

                var existingCommands =
                    Config.Portals.PortalGemCommands();

                int icon = existingCommands.Values
                    .Where(g => string.Equals(
                        g.Name,
                        name,
                        StringComparison.OrdinalIgnoreCase))
                    .Select(g => g.Icon)
                    .FirstOrDefault();

                string entry = string.Format(
                    "{0}|{1}|{2}|{3}",
                    alias, name, direction, icon);

                UpdateEntries(entries =>
                {
                    entries.RemoveAll(x =>
                        MatchesCommand(x, alias));

                    entries.Add(entry);
                });

                Refresh();

                status.Text = "Saved command: " + alias;

                Globals.DoThingsBot
                    ?.RequestComponentSnapshot();
            }
            catch (Exception ex)
            {
                status.Text = ex.Message;
                Util.LogException(ex);
            }
        }

        private static bool MatchesCommand(
            string entry, string alias)
        {
            return !string.IsNullOrWhiteSpace(entry) &&
                string.Equals(
                    entry.Split('|')[0],
                    alias,
                    StringComparison.OrdinalIgnoreCase);
        }

        private void UpdateEntries(
            Action<List<string>> update)
        {
            if (AccountMode)
            {
                AccountProfileManager.UpdatePortalGems(
                    profile => update(profile.PortalGems));
            }
            else
            {
                var entries = new List<string>(
                    Config.Portals.PortalGems.Value);

                update(entries);

                Config.Portals.PortalGems.Value = entries;
            }
        }

        private void SaveLow_Hit(
            object sender, EventArgs e)
        {
            try
            {
                if (!int.TryParse(
                    lowCount.Text, out int value) ||
                    value < 0)
                {
                    status.Text = "Invalid low count.";
                    return;
                }

                if (AccountMode)
                {
                    AccountProfileManager.UpdatePortalGems(
                        profile =>
                            profile.PortalGemLowCount = value);
                }
                else
                {
                    Config.Portals.PortalGemLowCount.Value =
                        value;
                }

                status.Text = "Low count saved.";
            }
            catch (Exception ex)
            {
                status.Text = ex.Message;
                Util.LogException(ex);
            }
        }

        private void GemList_Click(
            object sender, int row, int col)
        {
            try
            {
                if (row < 0 || row >= rowCommands.Count)
                    return;

                string alias = rowCommands[row];

                if (col == 4)
                {
                    UpdateEntries(entries =>
                        entries.RemoveAll(x =>
                            MatchesCommand(x, alias)));

                    Refresh();

                    status.Text = "Removed command: " + alias;
                    return;
                }

                var commands =
                    Config.Portals.PortalGemCommands();

                if (!commands.TryGetValue(alias, out var gem))
                    return;

                command.Text = alias;
                heading.Text = gem.Heading.ToString();

                int index = gemNames.FindIndex(n =>
                    string.Equals(
                        n,
                        gem.Name,
                        StringComparison.OrdinalIgnoreCase));

                if (index >= 0)
                    gemChoice.Current = index;

                if (!AccountMode)
                {
                    details.Text =
                        gem.Name + ": " +
                        Util.GetItemCount(gem.Name);

                    return;
                }

                var account = AccountProfileManager.Current;

                details.Text = string.Join(" | ",
                    account.Characters
                        .Where(c => c.IsPresent)
                        .Select(c =>
                            c.Name + ": " +
                            (c.SupplySnapshot == null
                                ? "Unscanned"
                                : AccountPortalGemInventory
                                    .GetCount(c, gem.Name)
                                    .ToString())));
            }
            catch (Exception ex)
            {
                status.Text = ex.Message;
                Util.LogException(ex);
            }
        }
        private void SnapshotUpdated()
        {
            Refresh();
        }

        public void Dispose()
        {
            if (disposed)
                return;

            disposed = true;

            gemList.Click -= GemList_Click;
            add.Hit -= Add_Hit;
            refresh.Hit -= Refresh_Hit;
            saveLow.Hit -= SaveLow_Hit;
            AccountProfileManager.ComponentSnapshotUpdated -= SnapshotUpdated;
        }
    }
}
