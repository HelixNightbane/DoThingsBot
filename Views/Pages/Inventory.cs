
using System;
using System.Collections.Generic;
using System.Linq;
using DoThingsBot.Accounts;
using VirindiViewService.Controls;

namespace DoThingsBot.Views.Pages
{
    class InventoryPage : IDisposable
    {
        private readonly HudList roster;
        private readonly HudList components;

        private readonly HudButton scanCurrent;

        private readonly HudStaticText selectedName;
        private readonly HudStaticText lastScan;

        private readonly List<string> rowNames =
            new List<string>();

        private string selectedCharacter;
        private bool refreshing;
        private bool disposed;
        private readonly HudCombo category;

        private readonly HudStaticText itemHeader;
        private readonly HudStaticText warningHeader;

        public InventoryPage(MainView mainView)
        {
            var view = mainView.view;

            roster = (HudList)view["UIInventoryRosterList"];

            components =
                (HudList)view["UIInventoryComponentsList"];

            scanCurrent =
                (HudButton)view["UIInventoryScanCurrent"];

            selectedName =
                (HudStaticText)view["UIInventorySelectedCharacter"];

            lastScan =
                (HudStaticText)view["UIInventoryLastScan"];
            category = (HudCombo)view["UIInventoryCategory"];

            itemHeader =
                (HudStaticText)view["UIInventoryComponentLabel"];

            warningHeader =
                (HudStaticText)view["UIInventoryWarningLabel"];

            category.AddItem("Components", "Components");
            category.AddItem("Portal Gems", "PortalGems");
            category.AddItem("Rares", "Rares");
            category.AddItem("Stock", "Stock");
            category.AddItem("Other Supplies", "Other");

            category.Current = 0;

            category.Change += Category_Change;

            roster.Click += Roster_Click;

            scanCurrent.Hit += ScanCurrent_Hit;

            Refresh();

            AccountProfileManager.ComponentSnapshotUpdated
                += Refresh;
        }

        public void Refresh()
        {
            if (disposed || refreshing)
                return;

            refreshing = true;

            try
            {
                var scroll = roster.ScrollPosition;

                roster.ClearRows();
                components.ClearRows();
                rowNames.Clear();

                var account = AccountProfileManager.Current;

                if (account == null)
                {
                    selectedName.Text = "Account unavailable";
                    lastScan.Text = "No inventory data available.";
                    scanCurrent.Visible = false;
                    return;
                }

                scanCurrent.Visible = true;

                string currentCharacter =
                    Globals.Core.CharacterFilter.Name;

                var characters = account.Characters
                    .OrderByDescending(c => c.IsPresent)
                    .ThenBy(c => c.Name)
                    .ToList();

                if (!characters.Any(c =>
                    SameName(c.Name, selectedCharacter)))
                {
                    var initial = characters.FirstOrDefault(c =>
                        SameName(c.Name, currentCharacter))
                        ?? characters.FirstOrDefault();

                    selectedCharacter = initial?.Name;
                }

                foreach (var character in characters)
                {
                    var row = roster.AddRow();

                    ((HudStaticText)row[0]).Text =
                        SameName(character.Name, selectedCharacter)
                            ? ">" : "";

                    ((HudStaticText)row[1]).Text =
                        character.Name;

                    ((HudStaticText)row[2]).Text =
                        !character.IsPresent ? "Missing" :
                        SameName(character.Name, currentCharacter)
                            ? "Current" : "Offline";

                    rowNames.Add(character.Name);
                }

                roster.ScrollPosition =
                    Math.Min(scroll, roster.MaxScroll);

                var selected = characters.FirstOrDefault(c =>
                    SameName(c.Name, selectedCharacter));

                if (selected == null)
                {
                    selectedName.Text = "Select a character";
                    lastScan.Text = "No character selected.";
                    return;
                }

                selectedName.Text = selected.Name;

                bool showingComponents = category.Current <= 0;

                itemHeader.Text = showingComponents
                    ? "Component"
                    : "Item";

                warningHeader.Text = showingComponents
                    ? "Warn At"
                    : "Command";

                if (!showingComponents)
                {
                    ShowSupplySnapshot(selected);
                    return;
                }

                var snapshot = selected.ComponentSnapshot;

                if (snapshot == null ||
                    snapshot.Components == null)
                {
                    lastScan.Text = "Never scanned";
                    return;
                }

                lastScan.Text =
                    "Last scan: " +
                    snapshot.CapturedAtUtc
                        .ToLocalTime()
                        .ToString("g");

                foreach (var component in snapshot.Components)
                {
                    var row = components.AddRow();

                    ((HudStaticText)row[0]).Text =
                        component.Name;

                    ((HudStaticText)row[1]).Text =
                        component.Count.ToString("N0");

                    ((HudStaticText)row[2]).Text =
                        component.LowWarning > 0
                            ? component.LowWarning.ToString()
                            : "Off";

                    ((HudStaticText)row[3]).Text =
                        GetComponentStatus(component);
                }
            }
            catch (Exception ex)
            {
                Util.LogException(ex);
            }
            finally
            {
                refreshing = false;
            }
        }

        private static string GetComponentStatus(
            ComponentInventoryEntry component)
        {
            if (component.LowWarning <= 0)
                return "Off";

            if (component.Count == 0)
                return "EMPTY";

            if (component.IsLow())
                return "LOW";

            return "OK";
        }

        private static bool SameName(string a, string b)
        {
            return string.Equals(
                a, b,
                StringComparison.OrdinalIgnoreCase);
        }

        private void Roster_Click(
            object sender,
            int row,
            int col)
        {
            if (refreshing ||
                row < 0 ||
                row >= rowNames.Count)
            {
                return;
            }

            selectedCharacter = rowNames[row];

            Refresh();
        }

        private void ScanCurrent_Hit(
            object sender,
            EventArgs e)
        {
            try
            {
                var bot = Globals.DoThingsBot;

                if (Globals.Core.Actions.BusyState != 0 ||
                    (bot != null &&
                        (bot.HasTradeOpen() ||
                        (bot.isRunning &&
                            (bot._machine == null ||
                            !bot._machine.IsStrictlyIdle())))))
                {
                    Util.WriteToChat(
                        "[DTB] Please wait until the bot is idle.");

                    return;
                }

                selectedCharacter =
                    Globals.Core.CharacterFilter.Name;

                AccountProfileManager.CaptureCurrentComponents();

                Util.WriteToChat(
                    "[DTB] Component snapshot refreshed.");
            }
            catch (Exception ex)
            {
                Util.LogException(ex);
            }
        }

        private void Category_Change(
            object sender,
            EventArgs e)
        {
            components.ScrollPosition = 0;

            Refresh();
        }

        private void ShowSupplySnapshot(CharacterProfile character)
        {
            var snapshot = character.SupplySnapshot;

            if (snapshot == null)
            {
                lastScan.Text = "Supplies not yet scanned.";
                return;
            }

            lastScan.Text =
                "Last scan: " +
                snapshot.CapturedAtUtc
                    .ToLocalTime()
                    .ToString("g");

            var selectedCategory =
                (SupplyCategory)category.Current;

            var items = snapshot.Items
                .Where(i => i.Category == selectedCategory)
                .OrderBy(i => i.Name)
                .ThenBy(i => i.Command)
                .ToList();

            foreach (var item in items)
            {
                var row = components.AddRow();

                ((HudStaticText)row[0]).Text =
                    item.Name;

                ((HudStaticText)row[1]).Text =
                    item.Count.ToString("N0");

                ((HudStaticText)row[2]).Text =
                    string.IsNullOrEmpty(item.Command)
                        ? "-"
                        : item.Command;

                ((HudStaticText)row[3]).Text =
                    GetSupplyStatus(item);
            }

            if (items.Count == 0)
            {
                lastScan.Text += " | None found";
            }
        }

        private static string GetSupplyStatus(
            SupplyInventoryEntry item)
        {
            if (item.Category == SupplyCategory.Rares)
                return "Protected";

            if (item.Category == SupplyCategory.PortalGems &&
                !item.Configured)
            {
                return "Candidate";
            }

            if (item.Count == 0)
                return "EMPTY";

            return item.Configured
                ? "Config."
                : "Present";
        }


        public void Dispose()
        {
            if (disposed)
                return;

            disposed = true;

            roster.Click -= Roster_Click;

            scanCurrent.Hit -= ScanCurrent_Hit;
            category.Change -= Category_Change;

            AccountProfileManager.ComponentSnapshotUpdated
                -= Refresh;
        }
    }
}
