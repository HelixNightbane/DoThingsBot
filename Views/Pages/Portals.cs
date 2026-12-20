
using System;
using System.Collections.Generic;
using System.Linq;
using DoThingsBot.Accounts;
using VirindiViewService.Controls;

namespace DoThingsBot.Views.Pages
{
    class PortalsPage : IDisposable
    {
        private readonly MainView mainView;

        private readonly HudStaticText selectedName;
        private readonly HudStaticText status;
        private readonly HudButton save;

        private readonly HudTextBox primaryLocation;
        private readonly HudTextBox primaryCommand;
        private readonly HudTextBox primaryHeading;
        private readonly HudTextBox primaryDescription;

        private readonly HudTextBox secondaryLocation;
        private readonly HudTextBox secondaryCommand;
        private readonly HudTextBox secondaryHeading;
        private readonly HudTextBox secondaryDescription;
        private readonly HudList roster;

        private readonly List<string> rowNames =
            new List<string>();

        private string editingCharacter;
        private Guid? editingAccountId;
        private bool editingAccountMode;
        private bool disposed;

        private readonly List<string> gemRows =
            new List<string>();

        public PortalsPage(MainView mainView)
        {
            this.mainView = mainView;

            var view = mainView.view;

            selectedName = GetControl<HudStaticText>(
    "UIPortalSelectedCharacter");

            status = GetControl<HudStaticText>(
                "UIPortalStatus");

            save = GetControl<HudButton>(
                "UIPortalSave");

            primaryLocation = GetControl<HudTextBox>(
                "UIPrimaryPortalLocation");

            primaryCommand = GetControl<HudTextBox>(
                "UIPrimaryPortalExtraCommand");

            primaryHeading = GetControl<HudTextBox>(
                "UIPrimaryPortalHeading");

            primaryDescription = GetControl<HudTextBox>(
                "UIPrimaryPortalDescription");

            secondaryLocation = GetControl<HudTextBox>(
                "UISecondaryPortalLocation");

            secondaryCommand = GetControl<HudTextBox>(
                "UISecondaryPortalExtraCommand");

            secondaryHeading = GetControl<HudTextBox>(
                "UISecondaryPortalHeading");

            secondaryDescription = GetControl<HudTextBox>(
                "UISecondaryPortalDescription");

            roster = GetControl<HudList>(
      "UIPortalRosterList");

            roster.Click += Roster_Click;
            save.Hit += Save_Hit;

            mainView.charactersPage.SelectedCharacterChanged
                += CharacterChanged;

            Refresh();
        }

        private bool AccountMode =>
            AccountProfileManager.Current
                ?.MultiCharacterEnabled == true;

        private string CurrentCharacter =>
            Globals.Core.CharacterFilter.Name;

        private bool IsCurrentCharacter =>
            string.Equals(
                editingCharacter,
                CurrentCharacter,
                StringComparison.OrdinalIgnoreCase);

        private void CharacterChanged(string characterName)
        {
            editingCharacter = characterName;
            Refresh();
        }

        public void Refresh()
        {
            if (disposed)
                return;

            var account = AccountProfileManager.Current;

            editingAccountMode = AccountMode;
            editingAccountId = account?.AccountId;

            if (!AccountMode)
            {
                editingCharacter = CurrentCharacter;
            }
            else if (string.IsNullOrWhiteSpace(editingCharacter) ||
                !account.Characters.Any(c =>
                    c.IsPresent &&
                    string.Equals(
                        c.Name,
                        editingCharacter,
                        StringComparison.OrdinalIgnoreCase)))
            {
                editingCharacter = CurrentCharacter;
            }

            RefreshRoster();

            selectedName.Text =
                "Portals: " + editingCharacter;

            CharacterPortalConfiguration configuration = null;

            if (AccountMode)
            {
                var character = account.Characters
                    .FirstOrDefault(c =>
                        c.IsPresent &&
                        string.Equals(
                            c.Name,
                            editingCharacter,
                            StringComparison.OrdinalIgnoreCase));

                configuration =
                    character?.PortalConfiguration;
            }
            else
            {
                configuration =
                    CharacterPortalConfiguration.FromLocalConfig();
            }

            bool available = configuration != null;

            save.Visible = available;

            primaryLocation.Text =
                configuration?.PrimaryPortalLocation ?? "";

            primaryCommand.Text =
                configuration?.PrimaryPortalCommand ?? "";

            primaryHeading.Text =
                configuration?.PrimaryPortalHeading.ToString()
                    ?? "";

            primaryDescription.Text =
                configuration?.PrimaryPortalDescription ?? "";

            secondaryLocation.Text =
                configuration?.SecondaryPortalLocation ?? "";

            secondaryCommand.Text =
                configuration?.SecondaryPortalCommand ?? "";

            secondaryHeading.Text =
                configuration?.SecondaryPortalHeading.ToString()
                    ?? "";

            secondaryDescription.Text =
                configuration?.SecondaryPortalDescription ?? "";

            primaryDescription.Visible = AccountMode;
            secondaryDescription.Visible = AccountMode;

            status.Text = available
                ? ""
                : "Log into this character once to migrate settings.";

        }

        private bool ValidateEditingContext()
        {
            if (editingAccountMode != AccountMode ||
                editingAccountId !=
                    AccountProfileManager.Current?.AccountId)
            {
                status.Text =
                    "Account changed. Refresh configuration.";

                return false;
            }

            if (!AccountMode && !IsCurrentCharacter)
            {
                status.Text =
                    "Character changed. Refresh configuration.";

                return false;
            }

            return true;
        }

        private static bool ValidHeading(
            string text,
            out int heading)
        {
            return int.TryParse(text, out heading)
                && heading >= 0
                && heading <= 359;
        }

        private static bool ValidCommand(string command)
        {
            return !command.Any(char.IsWhiteSpace)
                && !command.Contains("|");
        }

        private void Save_Hit(object sender, EventArgs e)
        {
            try
            {
                if (!ValidateEditingContext())
                    return;

                if (!ValidHeading(
                        primaryHeading.Text, out int pHeading) ||
                    !ValidHeading(
                        secondaryHeading.Text, out int sHeading))
                {
                    status.Text =
                        "Headings must be between 0 and 359.";

                    return;
                }

                string pCommand =
                    primaryCommand.Text.Trim().ToLowerInvariant();

                string sCommand =
                    secondaryCommand.Text.Trim().ToLowerInvariant();

                if (!ValidCommand(pCommand) ||
                    !ValidCommand(sCommand))
                {
                    status.Text =
                        "Commands cannot contain spaces or pipes.";

                    return;
                }

                if (!string.IsNullOrEmpty(pCommand) &&
                    pCommand == sCommand)
                {
                    status.Text =
                        "Primary and secondary commands must differ.";

                    return;
                }

                if (AccountMode)
                {
                    AccountProfileManager.UpdatePortalConfiguration(
                        editingCharacter,
                        config =>
                        {
                            config.PrimaryPortalLocation =
                                primaryLocation.Text.Trim();

                            config.PrimaryPortalCommand =
                                pCommand;

                            config.PrimaryPortalHeading =
                                pHeading;

                            config.PrimaryPortalDescription =
                                primaryDescription.Text.Trim();

                            config.SecondaryPortalLocation =
                                secondaryLocation.Text.Trim();

                            config.SecondaryPortalCommand =
                                sCommand;

                            config.SecondaryPortalHeading =
                                sHeading;

                            config.SecondaryPortalDescription =
                                secondaryDescription.Text.Trim();
                        });
                }
                else
                {
                    Config.Portals.PrimaryPortalTieLocation.Value =
                        primaryLocation.Text.Trim();

                    Config.Portals.PrimaryPortalExtraCommand.Value =
                        pCommand;

                    Config.Portals.PrimaryPortalHeading.Value =
                        pHeading;

                    Config.Portals.SecondaryPortalTieLocation.Value =
                        secondaryLocation.Text.Trim();

                    Config.Portals.SecondaryPortalExtraCommand.Value =
                        sCommand;

                    Config.Portals.SecondaryPortalHeading.Value =
                        sHeading;
                }

                status.Text =
                    "Saved portal configuration for " +
                    editingCharacter;

                Util.WriteToDebugLog(
                    "[AccountPortals] Saved settings for " +
                    editingCharacter);
            }
            catch (Exception ex)
            {
                status.Text = ex.Message;
                Util.LogException(ex);
            }
        }

        public void Dispose()
        {
            if (disposed)
                return;

            disposed = true;

            roster.Click -= Roster_Click;
            save.Hit -= Save_Hit;

            mainView.charactersPage.SelectedCharacterChanged
                -= CharacterChanged;
        }
        private T GetControl<T>(string name)
        {
            try
            {
                return (T)(object)mainView.view[name];
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException(
                    "[PortalsPage] Failed to load control: " + name,
                    ex);
            }
        }
        private void RefreshRoster()
        {
            roster.ClearRows();
            rowNames.Clear();

            var account = AccountProfileManager.Current;

            var names = AccountMode && account != null
                ? account.Characters
                    .Where(c => c.IsPresent)
                    .Select(c => c.Name)
                    .OrderBy(n => n)
                    .ToList()
                : new List<string> { CurrentCharacter };

            foreach (string name in names)
            {
                bool online = string.Equals(
                    name,
                    CurrentCharacter,
                    StringComparison.OrdinalIgnoreCase);

                bool selected = string.Equals(
                    name,
                    editingCharacter,
                    StringComparison.OrdinalIgnoreCase);

                var row = roster.AddRow();

                ((HudStaticText)row[0]).Text =
                    (selected ? ">" : "") +
                    (online ? "*" : "");

                ((HudStaticText)row[1]).Text = name;

                rowNames.Add(name);
            }
        }

        private void Roster_Click(
            object sender, int row, int col)
        {
            if (disposed ||
                row < 0 ||
                row >= rowNames.Count)
                return;

            editingCharacter = rowNames[row];

            Refresh();
        }
    }
}
