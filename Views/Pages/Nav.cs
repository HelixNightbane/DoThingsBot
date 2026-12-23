using System;
using System.Globalization;
using DoThingsBot.Navigation;
using Mag.Shared.Settings;
using VirindiViewService.Controls;

namespace DoThingsBot.Views.Pages
{
    class NavPage : IDisposable
    {
        private HudCheckBox UIEnableNav;
        private HudButton UINavSetStickyPoint;
        private HudTextBox UINavMaxDistance;
        private HudStaticText UINavStickyPoint;

        private HudCheckBox UIEnableStickyRecall;
        private HudCombo UIStickyRecallMethod;
        private HudStaticText UINavStatus;

        private bool refreshing;
        private bool disposed;

        private static readonly string[] RecallMethods =
        {
            "/mp",
            "/hom",
            "/hr",
            "/alh",
            "/ls",
            "primary",
            "secondary",
            "lifestone"
        };

        private static readonly string[] RecallLabels =
        {
            "Marketplace (/mp)",
            "Mansion (/hom)",
            "House (/hr)",
            "Allegiance Hometown (/alh)",
            "Lifestone Sending (/ls)",
            "Primary Portal Recall",
            "Secondary Portal Recall",
            "Lifestone Recall"
        };

        public NavPage(MainView mainView)
        {
            try
            {
                var view = mainView.view;

                UIEnableNav =
                    (HudCheckBox)view["UIEnableNav"];

                UINavSetStickyPoint =
                    (HudButton)view["UINavSetStickyPoint"];

                UINavMaxDistance =
                    (HudTextBox)view["UINavMaxDistance"];

                UINavStickyPoint =
                    (HudStaticText)view["UINavStickyPoint"];

                UIEnableStickyRecall =
                    (HudCheckBox)view["UIEnableStickyRecall"];

                UIStickyRecallMethod =
                    (HudCombo)view["UIStickyRecallMethod"];

                UINavStatus =
                    (HudStaticText)view["UINavStatus"];

                // Populate the recall dropdown.
                for (int i = 0; i < RecallMethods.Length; i++)
                {
                    UIStickyRecallMethod.AddItem(
                        RecallLabels[i],
                        RecallMethods[i]);
                }

                Refresh();

                // UI events.
                UIEnableNav.Change += EnableNav_Change;

                UIEnableStickyRecall.Change +=
                    EnableStickyRecall_Change;

                UIStickyRecallMethod.Change +=
                    StickyRecallMethod_Change;

                UINavSetStickyPoint.Hit +=
                    UINavSetStickyPoint_Hit;

                UINavMaxDistance.LostFocus +=
                    MaxDistance_LostFocus;

                // Configuration events.
                Config.Bot.EnableStickySpot.Changed +=
                    SettingChanged;

                Config.Bot.StickySpotNS.Changed +=
                    SettingChanged;

                Config.Bot.StickySpotEW.Changed +=
                    SettingChanged;

                Config.Bot.StickySpotPosition.Changed +=
                    SettingChanged;

                Config.Bot.StickySpotMaxDistance.Changed +=
                    SettingChanged;

                Config.Bot.StickyRecallEnabled.Changed +=
                    SettingChanged;

                Config.Bot.StickyRecallMethod.Changed +=
                    SettingChanged;

                // Preserve automatic setup for new characters.
                if (Config.Bot.EnableStickySpot.Value &&
                    string.IsNullOrWhiteSpace(
                        Config.Bot.StickySpotPosition.Value) &&
                    Config.Bot.StickySpotNS.Value == 0 &&
                    Config.Bot.StickySpotEW.Value == 0)
                {
                    UINavSetStickyPoint_Hit(null, null);
                }
            }
            catch (Exception ex)
            {
                Util.LogException(ex);
            }
        }

        private void Refresh()
        {
            if (disposed || refreshing)
                return;

            refreshing = true;

            try
            {
                UIEnableNav.Checked =
                    Config.Bot.EnableStickySpot.Value;

                UIEnableStickyRecall.Checked =
                    Config.Bot.StickyRecallEnabled.Value;

                UINavMaxDistance.Text =
                    Config.Bot.StickySpotMaxDistance.Value
                        .ToString(CultureInfo.InvariantCulture);

                UINavStickyPoint.Text =
                    GetStickySpotText();

                int index = Array.FindIndex(
                    RecallMethods,
                    method => string.Equals(
                        method,
                        Config.Bot.StickyRecallMethod.Value,
                        StringComparison.OrdinalIgnoreCase));

                UIStickyRecallMethod.Current =
                    index >= 0 ? index : 0;

                UpdateStatus();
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

        private void SettingChanged<T>(Setting<T> setting)
        {
            Refresh();
        }

        private void EnableNav_Change(
            object sender,
            EventArgs e)
        {
            if (refreshing)
                return;

            Config.Bot.EnableStickySpot.Value =
                UIEnableNav.Checked;

            Refresh();
        }

        private void EnableStickyRecall_Change(
            object sender,
            EventArgs e)
        {
            if (refreshing)
                return;

            if (UIEnableStickyRecall.Checked)
            {
                // Recall recovery requires a real physical
                // destination, not just legacy coordinates.
                if (!WorldPosition.TryParseStoredString(
                    Config.Bot.StickySpotPosition.Value,
                    out _))
                {
                    Util.WriteToChat(
                        "[Nav] Set your sticky point again " +
                        "before enabling recall recovery.");

                    Refresh();
                    return;
                }

                int index = UIStickyRecallMethod.Current;

                if (index < 0 ||
                    index >= RecallMethods.Length)
                {
                    Refresh();
                    return;
                }

                Config.Bot.StickyRecallMethod.Value =
                    RecallMethods[index];
            }

            Config.Bot.StickyRecallEnabled.Value =
                UIEnableStickyRecall.Checked;

            Refresh();
        }

        private void StickyRecallMethod_Change(
            object sender,
            EventArgs e)
        {
            if (refreshing)
                return;

            int index = UIStickyRecallMethod.Current;

            if (index < 0 ||
                index >= RecallMethods.Length)
                return;

            Config.Bot.StickyRecallMethod.Value =
                RecallMethods[index];

            Refresh();
        }

        private void MaxDistance_LostFocus(
            object sender,
            EventArgs e)
        {
            if (refreshing)
                return;

            if (double.TryParse(
                UINavMaxDistance.Text,
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out double distance) &&
                !double.IsNaN(distance) &&
                !double.IsInfinity(distance) &&
                distance > 0)
            {
                Config.Bot.StickySpotMaxDistance.Value =
                    distance;
            }

            Refresh();
        }

        private void UINavSetStickyPoint_Hit(
            object sender,
            EventArgs e)
        {
            try
            {
                if (!WorldPosition.TryGetCurrent(
                    out var position))
                {
                    Util.WriteToChat(
                        "[Nav] Unable to read current position.");

                    return;
                }

                // Retain legacy coordinates for compatibility.
                Config.Bot.StickySpotNS.Value =
                    position.NorthSouth;

                Config.Bot.StickySpotEW.Value =
                    position.EastWest;

                // Save complete physical position.
                Config.Bot.StickySpotPosition.Value =
                    position.ToStoredString();

                Util.WriteToChat(
                    "[Nav] Sticky point saved.");

                Refresh();
            }
            catch (Exception ex)
            {
                Util.LogException(ex);
            }
        }

        private string GetStickySpotText()
        {
            var ns = Math.Round(
                Math.Abs(Config.Bot.StickySpotNS.Value), 2);

            var ew = Math.Round(
                Math.Abs(Config.Bot.StickySpotEW.Value), 2);

            var nst = Config.Bot.StickySpotNS.Value >= 0
                ? "N" : "S";

            var ewt = Config.Bot.StickySpotEW.Value >= 0
                ? "E" : "W";

            return $"{ns:F2}{nst}, {ew:F2}{ewt}";
        }

        private void UpdateStatus()
        {
            if (!Config.Bot.EnableStickySpot.Value)
            {
                UINavStatus.Text =
                    "Navigation disabled.";

                return;
            }

            if (!WorldPosition.TryParseStoredString(
                Config.Bot.StickySpotPosition.Value,
                out _))
            {
                UINavStatus.Text =
                    "Legacy sticky point. Set it again " +
                    "to enable NavMesh navigation.";

                return;
            }

            UINavStatus.Text =
                Config.Bot.StickyRecallEnabled.Value
                    ? "NavMesh navigation and recall recovery enabled."
                    : "Local NavMesh navigation enabled.";
        }

        public void Dispose()
        {
            if (disposed)
                return;

            disposed = true;

            try
            {
                UIEnableNav.Change -= EnableNav_Change;

                UIEnableStickyRecall.Change -=
                    EnableStickyRecall_Change;

                UIStickyRecallMethod.Change -=
                    StickyRecallMethod_Change;

                UINavSetStickyPoint.Hit -=
                    UINavSetStickyPoint_Hit;

                UINavMaxDistance.LostFocus -=
                    MaxDistance_LostFocus;

                Config.Bot.EnableStickySpot.Changed -=
                    SettingChanged;

                Config.Bot.StickySpotNS.Changed -=
                    SettingChanged;

                Config.Bot.StickySpotEW.Changed -=
                    SettingChanged;

                Config.Bot.StickySpotPosition.Changed -=
                    SettingChanged;

                Config.Bot.StickySpotMaxDistance.Changed -=
                    SettingChanged;

                Config.Bot.StickyRecallEnabled.Changed -=
                    SettingChanged;

                Config.Bot.StickyRecallMethod.Changed -=
                    SettingChanged;
            }
            catch (Exception ex)
            {
                Util.LogException(ex);
            }

            GC.SuppressFinalize(this);
        }
    }
}