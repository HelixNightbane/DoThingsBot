
using System;
using System.Collections.Generic;
using System.Linq;
using DoThingsBot.Accounts;
using VirindiViewService.Controls;

namespace DoThingsBot.Views.Pages
{
    class SkillsPage : IDisposable
    {
        private readonly HudList roster;
        private readonly HudList skills;

        private readonly HudButton scanCurrent;

        private readonly HudStaticText selectedName;
        private readonly HudStaticText lastScan;
        private readonly HudStaticText augmentations;

        private readonly List<string> rowNames =
            new List<string>();

        private string selectedCharacter;
        private bool refreshing;
        private bool disposed;

        public SkillsPage(MainView mainView)
        {
            var view = mainView.view;

            roster = (HudList)view["UISkillsRosterList"];

            skills = (HudList)view["UISkillsList"];

            scanCurrent =
                (HudButton)view["UISkillsScanCurrent"];

            selectedName =
                (HudStaticText)view["UISkillsSelectedCharacter"];

            lastScan =
                (HudStaticText)view["UISkillsLastScan"];

            augmentations =
                (HudStaticText)view["UISkillsAugmentations"];

            roster.Click += Roster_Click;
            scanCurrent.Hit += ScanCurrent_Hit;

            Refresh();

            AccountProfileManager.ComponentSnapshotUpdated
                += Refresh;
        }

        private static bool SameName(string a, string b)
        {
            return string.Equals(
                a, b,
                StringComparison.OrdinalIgnoreCase);
        }

        public void Refresh()
        {
            if (disposed || refreshing)
                return;

            refreshing = true;

            try
            {
                var rosterScroll = roster.ScrollPosition;
                var skillScroll = skills.ScrollPosition;

                roster.ClearRows();
                skills.ClearRows();
                rowNames.Clear();

                augmentations.Text = "";

                var account = AccountProfileManager.Current;

                if (account == null)
                {
                    selectedName.Text = "Account unavailable";
                    lastScan.Text = "No skill data available.";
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
                    Math.Min(rosterScroll, roster.MaxScroll);

                var selected = characters.FirstOrDefault(c =>
                    SameName(c.Name, selectedCharacter));

                if (selected == null)
                {
                    selectedName.Text = "Select a character";
                    lastScan.Text = "";
                    return;
                }

                selectedName.Text = selected.Name;

                var snapshot = selected.SkillSnapshot;

                if (snapshot == null)
                {
                    lastScan.Text = "Never scanned";
                    return;
                }

                lastScan.Text =
                    "Last scan: " +
                    snapshot.CapturedAtUtc
                        .ToLocalTime()
                        .ToString("g");

                foreach (var skill in snapshot.Skills)
                {
                    var row = skills.AddRow();

                    ((HudStaticText)row[0]).Text =
                        skill.Name;

                    ((HudStaticText)row[1]).Text =
                        skill.Training == "Specialized"
                            ? "Spec"
                            : skill.Training;

                    ((HudStaticText)row[2]).Text =
                        skill.Known
                            ? skill.BaseSkill.ToString()
                            : "-";

                    ((HudStaticText)row[3]).Text =
                        skill.Known
                            ? skill.EffectiveSkill.ToString()
                            : "-";
                }

                skills.ScrollPosition =
                    Math.Min(skillScroll, skills.MaxScroll);

                string craftsman = snapshot.CraftsmanRanks.HasValue
                    ? $"{snapshot.CraftsmanRanks.Value}/5"
                    : "Unknown";

                string charmedSmith = snapshot.HasCharmedSmith.HasValue
                    ? (snapshot.HasCharmedSmith.Value ? "Yes" : "No")
                    : "Unknown";

                augmentations.Text =
                    $"Craftsman: {craftsman} | " +
                    $"Charmed Smith: {charmedSmith}";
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

        private void Roster_Click(
            object sender,
            int row,
            int col)
        {
            if (refreshing ||
                row < 0 ||
                row >= rowNames.Count)
                return;

            selectedCharacter = rowNames[row];

            skills.ScrollPosition = 0;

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
                    "[DTB] Character snapshot refreshed.");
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

            roster.Click -= Roster_Click;
            scanCurrent.Hit -= ScanCurrent_Hit;

            AccountProfileManager.ComponentSnapshotUpdated
                -= Refresh;
        }
    }
}
