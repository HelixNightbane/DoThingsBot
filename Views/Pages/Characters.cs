
using System;
using System.Collections.Generic;
using System.Linq;
using DoThingsBot.Accounts;
using VirindiViewService.Controls;

namespace DoThingsBot.Views.Pages
{
    class CharactersPage : IDisposable
    {
        private readonly HudList roster;
        private readonly HudStaticText accountName;
        private readonly HudStaticText selectedName;
        private readonly HudStaticText status;

        private readonly HudCheckBox multiCharacter;
        private readonly HudCheckBox characterEnabled;

        private readonly Dictionary<HudCheckBox, BotService>
            serviceControls =
                new Dictionary<HudCheckBox, BotService>();

        private readonly List<string> rowNames =
            new List<string>();

        private string selectedCharacter;
        public string SelectedCharacterName => selectedCharacter;

        public event Action<string> SelectedCharacterChanged;
        private bool refreshing;
        private bool disposed;

        public CharactersPage(MainView mainView)
        {
            var view = mainView.view;

            roster = (HudList)view["UICharacterRosterList"];

            accountName =
                (HudStaticText)view["UICharacterAccountName"];

            selectedName =
                (HudStaticText)view["UISelectedCharacterName"];

            status =
                (HudStaticText)view["UICharacterStatus"];

            multiCharacter =
                (HudCheckBox)view["UIAccountMultiCharacterEnabled"];

            characterEnabled =
                (HudCheckBox)view["UICharacterEnabled"];

            AddService(mainView, "UICharacterReceptionist",
                BotService.Receptionist);

            AddService(mainView, "UICharacterTinkering",
                BotService.Tinkering);

            AddService(mainView, "UICharacterAlchemy",
                BotService.Alchemy);

            AddService(mainView, "UICharacterCooking",
                BotService.Cooking);

            AddService(mainView, "UICharacterFletching",
                BotService.Fletching);

            AddService(mainView, "UICharacterPortals",
                BotService.Portals);

            AddService(mainView, "UICharacterBuffing",
                BotService.Buffing);

            AddService(mainView, "UICharacterBrilliance",
                BotService.Brilliance);

            AddService(mainView, "UICharacterStock",
                BotService.Stock);

            AddService(mainView, "UICharacterInfiniteRations",
                BotService.InfiniteRations);

            AddService(mainView, "UICharacterInfiniteLeather",
                BotService.InfiniteLeather);

            AddService(mainView, "UICharacterInfiniteDye",
                BotService.InfiniteDye);

            roster.Click += Roster_Click;

            multiCharacter.Change += MultiCharacter_Change;

            characterEnabled.Change += CharacterEnabled_Change;

            foreach (var checkbox in serviceControls.Keys)
            {
                checkbox.Change += Service_Change;
            }

            Refresh();
        }

        private void AddService(
            MainView mainView,
            string controlName,
            BotService service)
        {
            var checkbox =
                (HudCheckBox)mainView.view[controlName];

            serviceControls.Add(checkbox, service);
        }

        private CharacterProfile GetSelectedCharacter()
        {
            var account = AccountProfileManager.Current;

            if (account == null ||
                string.IsNullOrEmpty(selectedCharacter))
            {
                return null;
            }

            return account.Characters.FirstOrDefault(c =>
                string.Equals(
                    c.Name,
                    selectedCharacter,
                    StringComparison.OrdinalIgnoreCase));
        }

        public void Refresh()
        {
            if (disposed)
                return;

            refreshing = true;

            try
            {
                var account = AccountProfileManager.Current;

                var oldScroll = roster.ScrollPosition;

                roster.ClearRows();
                rowNames.Clear();

                multiCharacter.Visible = account != null;

                if (account == null)
                {
                    accountName.Text = "Account unavailable";
                    selectedName.Text = "No character selected";
                    status.Text = "No account profile available.";

                    selectedCharacter = null;

                    ShowCharacterControls(null);
                    return;
                }

                accountName.Text =
                    "Account: " + account.DisplayName;

                multiCharacter.Checked =
                    account.MultiCharacterEnabled;

                string currentCharacter =
                    Globals.Core.CharacterFilter.Name;

                var characters = account.Characters
                    .OrderByDescending(c => c.IsPresent)
                    .ThenBy(c => c.Name)
                    .ToList();

                if (GetSelectedCharacter() == null)
                {
                    var initial = characters.FirstOrDefault(c =>
                        string.Equals(
                            c.Name,
                            currentCharacter,
                            StringComparison.OrdinalIgnoreCase))
                        ?? characters.FirstOrDefault();

                    selectedCharacter = initial?.Name;
                }

                foreach (var character in characters)
                {
                    bool isCurrent = string.Equals(
                        character.Name,
                        currentCharacter,
                        StringComparison.OrdinalIgnoreCase);

                    bool isSelected = string.Equals(
                        character.Name,
                        selectedCharacter,
                        StringComparison.OrdinalIgnoreCase);

                    string marker =
                        (isSelected ? ">" : "") +
                        (isCurrent ? "*" : "");

                    var row = roster.AddRow();

                    ((HudStaticText)row[0]).Text = marker;

                    ((HudStaticText)row[1]).Text =
                        character.Name;

                    ((HudStaticText)row[2]).Text =
                        !character.IsPresent ? "Missing" :
                        character.Enabled ? "Enabled" :
                        "Disabled";

                    rowNames.Add(character.Name);
                }

                roster.ScrollPosition =
                    Math.Min(oldScroll, roster.MaxScroll);

                var selected = GetSelectedCharacter();

                selectedName.Text =
                    selected == null
                        ? "Select a character"
                        : selected.Name;

                ShowCharacterControls(selected);
            }
            finally
            {
                refreshing = false;
            }
        }

        private void ShowCharacterControls(
            CharacterProfile character)
        {
            characterEnabled.Visible = character != null;

            characterEnabled.Checked =
                character != null && character.Enabled;

            foreach (var entry in serviceControls)
            {
                entry.Key.Visible = character != null;

                entry.Key.Checked =
                    character != null &&
                    character.HasService(entry.Value);
            }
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

            status.Text = "";

            Refresh();

            SelectedCharacterChanged?.Invoke(selectedCharacter);
        }

        private void MultiCharacter_Change(
            object sender,
            EventArgs e)
        {
            if (refreshing ||
                AccountProfileManager.Current == null)
            {
                return;
            }

            bool enabled = multiCharacter.Checked;

            SaveChange(() =>
            {
                AccountProfileManager
                    .SetMultiCharacterEnabled(enabled);
            });

            Globals.MainView?.portalsPage?.Refresh();
            Globals.MainView?.portalGemsPage?.Refresh();
        }

        private void CharacterEnabled_Change(
            object sender,
            EventArgs e)
        {
            if (refreshing ||
                GetSelectedCharacter() == null)
            {
                return;
            }

            bool enabled = characterEnabled.Checked;

            SaveChange(() =>
            {
                AccountProfileManager.SetCharacterEnabled(
                    selectedCharacter,
                    enabled);
            });
        }

        private void Service_Change(
            object sender,
            EventArgs e)
        {
            if (refreshing ||
                GetSelectedCharacter() == null)
            {
                return;
            }

            var checkbox = sender as HudCheckBox;

            if (checkbox == null ||
                !serviceControls.TryGetValue(
                    checkbox,
                    out BotService service))
            {
                return;
            }

            bool enabled = checkbox.Checked;

            SaveChange(() =>
            {
                AccountProfileManager.SetCharacterService(
                    selectedCharacter,
                    service,
                    enabled);
            });
        }

        private void SaveChange(Action change)
        {
            try
            {
                change();

                status.Text = "Account settings saved.";
            }
            catch (InvalidOperationException ex)
            {
                status.Text = ex.Message;

                Util.WriteToChat("[DTB] " + ex.Message);
            }
            catch (Exception ex)
            {
                status.Text = "Change rejected. See chat.";

                Util.WriteToChat("[DTB] " + ex.Message);

                Util.LogException(ex);
            }
            finally
            {
                Refresh();
            }
        }

        public void Dispose()
        {
            if (disposed)
                return;

            disposed = true;

            roster.Click -= Roster_Click;

            multiCharacter.Change -= MultiCharacter_Change;

            characterEnabled.Change -= CharacterEnabled_Change;

            foreach (var checkbox in serviceControls.Keys)
            {
                checkbox.Change -= Service_Change;
            }
        }
    }
}
