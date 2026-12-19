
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

        private readonly HudTextBox gemLowCount;
        private readonly HudTextBox gemCommand;
        private readonly HudTextBox gemHeading;
        private readonly HudButton addGem;
        private readonly HudList gemList;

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

            gemLowCount = GetControl<HudTextBox>(
                "UIPortalGemLowCount");

            gemCommand = GetControl<HudTextBox>(
                "UIPortalGemAddCommandText");

            gemHeading = GetControl<HudTextBox>(
                "UIPortalGemAddHeadingText");

            addGem = GetControl<HudButton>(
                "UIPortalGemAddSelected");

            gemList = GetControl<HudList>(
                "UIPortalGemCommands");

            save.Hit += Save_Hit;
            addGem.Hit += AddGem_Hit;
            gemList.Click += GemList_Click;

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
            Refresh();
        }

        public void Refresh()
        {
            if (disposed)
                return;

            var account = AccountProfileManager.Current;

            editingAccountMode = AccountMode;
            editingAccountId = account?.AccountId;

            editingCharacter = AccountMode
                ? mainView.charactersPage.SelectedCharacterName
                    ?? CurrentCharacter
                : CurrentCharacter;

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

            RefreshGems();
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

                int lowCount = 0;

                if (IsCurrentCharacter &&
                    (!int.TryParse(
                        gemLowCount.Text, out lowCount)
                        || lowCount < 0))
                {
                    status.Text = "Invalid gem low count.";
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

                if (IsCurrentCharacter)
                {
                    Config.Portals.PortalGemLowCount.Value =
                        lowCount;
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

        private void RefreshGems()
        {
            gemList.ClearRows();
            gemRows.Clear();

            bool local = IsCurrentCharacter;

            addGem.Visible = local;
            gemCommand.Visible = local;
            gemHeading.Visible = local;
            gemLowCount.Visible = local;

            if (!local)
                return;

            gemLowCount.Text =
                Config.Portals.PortalGemLowCount.Value.ToString();

            foreach (var entry in Config.Portals.PortalGemCommands())
            {
                var row = gemList.AddRow();

                ((HudStaticText)row[0]).Text =
                    entry.Key;

                ((HudPictureBox)row[1]).Image =
                    entry.Value.Icon + 0x6000000;

                ((HudStaticText)row[2]).Text =
                    entry.Value.Name;

                ((HudStaticText)row[3]).Text =
                    entry.Value.Heading.ToString();

                ((HudPictureBox)row[4]).Image =
                    4600 + 0x6000000;

                gemRows.Add(entry.Key);
            }
        }

        private void AddGem_Hit(object sender, EventArgs e)
        {
            try
            {
                if (!ValidateEditingContext() ||
                    !IsCurrentCharacter)
                    return;

                string command =
                    gemCommand.Text.Trim().ToLowerInvariant();

                if (string.IsNullOrEmpty(command) ||
                    !ValidCommand(command))
                {
                    status.Text = "Invalid gem command.";
                    return;
                }

                if (!ValidHeading(
                    gemHeading.Text, out int heading))
                {
                    status.Text = "Invalid gem heading.";
                    return;
                }

                int selectedId =
                    Globals.Core.Actions.CurrentSelection;

                var inventory =
                    Globals.Core.WorldFilter.GetInventory();

                string entry = null;

                try
                {
                    foreach (var item in inventory)
                    {
                        if (item == null ||
                            item.Id != selectedId)
                            continue;

                        if (item.Name.IndexOf(
                            "Portal Gem",
                            StringComparison.OrdinalIgnoreCase) < 0 ||
                            item.Name.IndexOf(
                            "Facility Hub",
                            StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            status.Text =
                                "Select an eligible portal gem.";

                            return;
                        }

                        entry = string.Format(
                            "{0}|{1}|{2}|{3}",
                            command,
                            item.Name,
                            heading,
                            item.Icon);

                        break;
                    }
                }
                finally
                {
                    inventory.Dispose();
                }

                if (entry == null)
                {
                    status.Text =
                        "Select a portal gem in your inventory.";

                    return;
                }

                var entries = new List<string>(
                    Config.Portals.PortalGems.Value);

                entries.RemoveAll(x =>
                    string.Equals(
                        x.Split('|')[0],
                        command,
                        StringComparison.OrdinalIgnoreCase));

                entries.Add(entry);

                Config.Portals.PortalGems.Value = entries;

                gemCommand.Text = "";
                gemHeading.Text = "0";

                RefreshGems();

                status.Text = "Portal gem saved.";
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
                if (!ValidateEditingContext() ||
                    !IsCurrentCharacter ||
                    col != 4 ||
                    row < 0 ||
                    row >= gemRows.Count)
                    return;

                string command = gemRows[row];

                var entries = new List<string>(
                    Config.Portals.PortalGems.Value);

                entries.RemoveAll(x =>
                    string.Equals(
                        x.Split('|')[0],
                        command,
                        StringComparison.OrdinalIgnoreCase));

                Config.Portals.PortalGems.Value = entries;

                RefreshGems();

                status.Text = "Portal gem removed.";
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

            save.Hit -= Save_Hit;
            addGem.Hit -= AddGem_Hit;
            gemList.Click -= GemList_Click;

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
    }
}
