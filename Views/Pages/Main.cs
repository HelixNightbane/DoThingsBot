
using System;
using DoThingsBot.Accounts;
using VirindiViewService.Controls;

namespace DoThingsBot.Views.Pages
{
    class MainPage : IDisposable
    {
        private readonly HudCheckBox botEnabled;
        private readonly HudCheckBox characterMirror;
        private readonly HudStaticText githubLink;

        private bool refreshing;
        private bool disposed;

        public MainPage(MainView mainView)
        {
            botEnabled = (HudCheckBox)
                mainView.view["UIBotEnabled"];

            characterMirror = (HudCheckBox)
                mainView.view["UICharacterDTBEnabled"];

            githubLink = (HudStaticText)
                mainView.view["UIGitlabLink"];

            botEnabled.Change += BotEnabled_Change;
            characterMirror.Change += BotEnabled_Change;

            githubLink.Hit += GithubLink_Hit;

            AccountRuntime.ServicesChanged += Refresh;

            Refresh();
        }

        public void Refresh()
        {
            if (disposed || refreshing)
                return;

            refreshing = true;

            try
            {
                var account = AccountProfileManager.Current;

                bool enabled =
                    account?.BotEnabled ?? false;

                botEnabled.Checked = enabled;
                characterMirror.Checked = enabled;
            }
            finally
            {
                refreshing = false;
            }
        }

        private void BotEnabled_Change(
            object sender,
            EventArgs e)
        {
            if (refreshing ||
                AccountProfileManager.Current == null)
                return;

            try
            {
                var checkbox = sender as HudCheckBox;

                if (checkbox == null)
                    return;

                ServiceSettings.BotEnabled =
                    checkbox.Checked;
            }
            catch (Exception ex)
            {
                Util.LogException(ex);
            }
            finally
            {
                Refresh();
            }
        }

        private void GithubLink_Hit(
            object sender,
            EventArgs e)
        {
            try
            {
                System.Diagnostics.Process.Start(
                    "https://github.com/HelixNightbane/DoThingsBot");
            }
            catch (Exception ex)
            {
                Util.LogException(ex);
            }
        }

        public void Dispose()
        {
            if (disposed)
                return;

            disposed = true;

            AccountRuntime.ServicesChanged -= Refresh;

            botEnabled.Change -= BotEnabled_Change;
            characterMirror.Change -= BotEnabled_Change;

            githubLink.Hit -= GithubLink_Hit;
        }
    }
}
