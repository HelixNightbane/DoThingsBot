using DoThingsBot.Accounts;
using System;
using DoThingsBot.Filter;
using System.Linq;
using Decal.Adapter;
using Decal.Adapter.Wrappers;

namespace DoThingsBot.Lib {
    public static class LoginCommands {
        // Call only from local command handler; provide actual idle/job guard.
        public static bool TryHandle(string command, Func<bool> canSwitch) {
            if (string.IsNullOrWhiteSpace(command) || !command.Trim().StartsWith("/dtb ", StringComparison.OrdinalIgnoreCase)) return false;
            var parts=command.Trim().Substring(5).Trim().Split(new[]{' '},2,StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length==0) return false;
            string action=parts[0].ToLowerInvariant(), args=parts.Length>1?parts[1].Trim():"";
            try {
                switch(action) {
                    case "skillapi":
                        {
                            var cf = CoreManager.Current.CharacterFilter;

                            foreach (var property in cf.GetType().GetProperties())
                            {
                                if (property.Name.IndexOf(
                                    "Skill",
                                    StringComparison.OrdinalIgnoreCase) >= 0)
                                {
                                    Util.WriteToChat(
                                        $"[DTB] {property.Name}: " +
                                        property.PropertyType.Name);
                                }
                            }

                            var names = Enum.GetNames(typeof(CharFilterSkillType));

                            for (int i = 0; i < names.Length; i += 6)
                            {
                                Util.WriteToChat(
                                    "[DTB] " + string.Join(", ", names.Skip(i).Take(6)));
                            }
                            foreach (var skillType in new[]
                                {
                                    CharFilterSkillType.MagicItemTinkering,
                                    CharFilterSkillType.Cooking
                                })
                                {
                                object skill = cf.Skills[skillType];

                                if (skill == null)
                                    continue;

                                Util.WriteToChat(
                                    $"[DTB] {skillType}: {skill.GetType().Name}");

                                foreach (var property in skill.GetType().GetProperties())
                                {
                                    if (property.GetIndexParameters().Length != 0)
                                        continue;

                                    Util.WriteToChat(
                                        $"[DTB] {property.Name}: " +
                                        property.GetValue(skill, null));
                                }

                                foreach (var field in skill.GetType().GetFields())
                                {
                                    Util.WriteToChat(
                                        $"[DTB] {field.Name}: " +
                                        field.GetValue(skill));
                                }

                                Util.WriteToChat(
                                    $"[DTB] Effective: {cf.EffectiveSkill[skillType]}");
                            }
                            return true;
                        }
                    case "scancomps":
                        {
                            var snapshot =
                                AccountProfileManager.CaptureCurrentComponents();

                            Util.WriteToChat("[DTB] Component snapshot saved.");

                            foreach (var component in snapshot.Components)
                            {
                                Util.WriteToChat(
                                    $"[DTB] {component.Name}: {component.Count:N0}" +
                                    (component.IsLow() ? " (LOW)" : ""));
                            }

                            return true;
                        }

                    case "comps":
                        {
                            var account = AccountProfileManager.Current;

                            if (account == null)
                            {
                                Util.WriteToChat("[DTB] No account profile available.");
                                return true;
                            }

                            foreach (var character in account.Characters)
                            {
                                Util.WriteToChat($"[DTB] {character.Name}:");

                                var snapshot = character.ComponentSnapshot;

                                if (snapshot == null)
                                {
                                    Util.WriteToChat("[DTB]   Not yet scanned.");
                                    continue;
                                }

                                var age = DateTime.UtcNow - snapshot.CapturedAtUtc;

                                Util.WriteToChat(
                                    $"[DTB]   Last scan: " +
                                    Util.GetFriendlyTimeDifference(age) +
                                    " ago");

                                foreach (var component in snapshot.Components)
                                {
                                    Util.WriteToChat(
                                        $"[DTB]   {component.Name}: " +
                                        $"{component.Count:N0}" +
                                        (component.IsLow() ? " (LOW)" : ""));
                                }
                            }

                            return true;
                        }

                    case "account":
                        {
                            var account = AccountProfileManager.Current
                                ?? AccountProfileManager.Refresh();

                            Util.WriteToChat(
                                "[DTB] Account: " + account.DisplayName);

                            Util.WriteToChat(
                                "[DTB] Account ID: " + account.AccountId);

                            Util.WriteToChat(
                                "[DTB] Server: " + account.Server);

                            Util.WriteToChat(
                                "[DTB] Multi-character mode: " +
                                account.MultiCharacterEnabled);

                            foreach (var character in account.Characters)
                            {
                                string status = !character.IsPresent
                                    ? "Missing"
                                    : character.Enabled
                                        ? "Enabled"
                                        : "Disabled";

                                Util.WriteToChat(
                                    $"[DTB] {character.Name} ({status}) " +
                                    $"- {character.Services}");
                            }

                            return true;
                        }
                    case "characters":
                        {
                            var roster = CharacterRosterStore.Load();

                            if (roster == null || roster.Characters == null)
                            {
                                Util.WriteToChat(
                                    "[DTB] Account roster not available. " +
                                    "Return to character selection and log in again.");

                                return true;
                            }

                            string current =
                                Globals.Core.CharacterFilter.Name;

                            Util.WriteToChat(
                                $"[DTB] Account roster: " +
                                $"{roster.Characters.Length}/{roster.TotalSlots}");

                            foreach (string character in roster.Characters)
                            {
                                bool isCurrent = string.Equals(
                                    character,
                                    current,
                                    StringComparison.OrdinalIgnoreCase);

                                Util.WriteToChat(
                                    "[DTB] " + character +
                                    (isCurrent ? " (Current)" : ""));
                            }

                            return true;
                        }
                    case "relog":
                    case "switch":
                    case "schedulerelog":
                        if (canSwitch==null || !canSwitch()) { Util.WriteToChat("Character switching unavailable during an active job."); return true; }
                        if(action=="switch") { if(args.Length==0) { Util.WriteToChat("Usage: /dtb switch Character Name"); return true; } LoginManager.SwitchCharacter(args); return true; }
                        int seconds=185;
                        if(args.Length>0 && (!int.TryParse(args,out seconds) || seconds<0 || seconds>3600)) { Util.WriteToChat("Usage: /dtb relog [0-3600 seconds]"); return true; }
                        if(action=="schedulerelog") { LoginManager.RequestRelog(seconds); Util.WriteToChat("Scheduled; log out manually to test."); }
                        else LoginManager.Relog(seconds);
                        return true;
                    case "cancelrelog": LoginManager.CancelPendingLogin(); Util.WriteToChat("Pending login cancelled."); return true;
                    case "relogstatus":
                        var request=RelogRequestStore.Load();
                        Util.WriteToChat("Filter alive: " + FilterHeartbeat.IsAlive() + "; " + (request==null?"No pending request.":request.CharacterName+", delay "+request.DelaySeconds+"s")); return true;
                    default: return false;
                }
            } catch(Exception ex) { Util.LogException(ex); Util.WriteToChat("Login command failed: " + ex.Message); return true; }
        }
    }
}
