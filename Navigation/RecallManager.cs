using System;
using System.Collections.Generic;
using Decal.Adapter;
using Decal.Adapter.Wrappers;

namespace DoThingsBot.Navigation
{
    internal sealed class RecallManager : IDisposable
    {
        private static readonly Dictionary<string, string> Commands =
            new Dictionary<string, string>(
                StringComparer.OrdinalIgnoreCase)
            {
                { "ls", "/ls" },
                { "mp", "/mp" },
                { "hr", "/hr" },
                { "hom", "/hom" },
                { "alh", "/alh" }
            };

        private string pendingCommand;

        private bool commandIssued;
        private bool enteredPortal;
        private bool exitedPortal;

        private DateTime startedAt;
        private DateTime arrivalReadyAt;

        public bool IsActive => pendingCommand != null;
        private readonly RecallDestinationCache cache;
        public IReadOnlyList<RecallDestination> Destinations => cache.GetAll();
        public static RecallManager Current { get; private set; }
        private static readonly Dictionary<string, int> RecallSpells =
    new Dictionary<string, int>(
        StringComparer.OrdinalIgnoreCase)
    {
        { "primary", 0x0030 },
        { "secondary", 0x0A57 },
        { "lifestone", 0x0663 }
    };

        private int? pendingSpellId;

        public WorldPosition? LastDestination
        {
            get;
            private set;
        }
        private bool observing;

        public RecallManager()
        {
            CoreManager.Current.CharacterFilter.ChangePortalMode +=
                CharacterFilter_ChangePortalMode;
            CoreManager.Current.CommandLineText +=
                Current_CommandLineText;

            CoreManager.Current.CharacterFilter.SpellCast +=
                CharacterFilter_SpellCast;
            cache = new RecallDestinationCache();
            Current = this;
        }

        public bool TryStart(string recall)
        {
            if (IsActive)
                return false;

            if (CoreManager.Current.CharacterFilter.LoginStatus != 3)
                return false;

            if (string.IsNullOrWhiteSpace(recall))
                return false;
            recall = recall.Trim().ToLowerInvariant();

            recall = recall.TrimStart('/');

            if (recall.StartsWith("spell."))
                recall = recall.Substring(6);

            if (recall == "ah")
                recall = "alh";

            switch (recall)
            {
                case "lifestonesending":
                    recall = "ls";
                    break;

                case "lifestonetie":
                    recall = "lifestone";
                    break;
            }
            pendingSpellId = null;

            if (Commands.TryGetValue(recall, out string command))
            {
                pendingCommand = command;
            }
            else if (RecallSpells.TryGetValue(recall, out int spellId))
            {
                if (!CoreManager.Current.CharacterFilter.SpellBook
                    .Contains(spellId))
                {
                    Util.WriteToChat(
                        "This character does not know that recall spell.");

                    return false;
                }

                if (!Util.HasWandEquipped())
                {
                    Util.WriteToChat(
                        "Equip a spellcasting implement first.");

                    return false;
                }

                pendingCommand = "spell." + recall.ToLowerInvariant();
                pendingSpellId = spellId;
            }
            else
            {
                return false;
            }

            commandIssued = false;
            enteredPortal = false;
            exitedPortal = false;
            observing = false;

            LastDestination = null;
            startedAt = DateTime.UtcNow;

            return true;
        }

        public void Update()
        {
            if (!IsActive)
                return;

            try
            {
                var now = DateTime.UtcNow;

                if (observing && !enteredPortal &&
                     (now - startedAt).TotalSeconds >= 20)
                {
                    Finish(false, "Manual recall not confirmed.");
                    return;
                }

                if ((now - startedAt).TotalSeconds >= 45)
                {
                    Finish(false, "Recall timed out.");
                    return;
                }

                if (!commandIssued)
                {
                    if (CoreManager.Current.Actions.ChatState)
                        return;

                    if (CoreManager.Current.Actions.BusyState != 0)
                        return;

                    MovementController.Stop();

                    if (pendingSpellId.HasValue)
                    {
                        if (!Util.HasWandEquipped())
                        {
                            Finish(false, "No spellcasting implement equipped.");
                            return;
                        }

                        if (!Util.EnsureCombatState(CombatState.Magic))
                            return;

                        commandIssued = true;

                        Util.WriteToDebugLog(
                            $"[Recall] Casting {pendingCommand} " +
                            $"(Spell ID: {pendingSpellId.Value})");

                        CoreManager.Current.Actions.CastSpell(
                            pendingSpellId.Value,
                            CoreManager.Current.CharacterFilter.Id);
                    }
                    else
                    {
                        commandIssued = true;

                        Util.WriteToDebugLog(
                            $"[Recall] Executing {pendingCommand}");

                        CoreManager.Current.Actions.InvokeChatParser(
                            pendingCommand);
                    }

                    return;
                }

                if (!exitedPortal || now < arrivalReadyAt)
                    return;

                if (!WorldPosition.TryGetCurrent(out var position))
                    return;

                LastDestination = position;

                cache.Remember(
                  pendingCommand,
                  position,
                  pendingSpellId);

                Finish(
                    true,
                    $"Arrived at {position.NorthSouth:F5}, " +
                    $"{position.EastWest:F5} " +
                    $"(0x{position.Landcell:X8})");
            }
            catch (Exception ex)
            {
                Util.LogException(ex);
                Finish(false, "Recall failed.");
            }
        }
        private void BeginObservation(
            string key,
            int? spellId = null)
        {
            if (IsActive)
                return;

            pendingCommand = key;
            pendingSpellId = spellId;

            observing = true;
            commandIssued = true;
            enteredPortal = false;
            exitedPortal = false;

            LastDestination = null;
            startedAt = DateTime.UtcNow;

            Util.WriteToDebugLog(
                $"[Recall] Observing manual recall: {key}");
        }
        private void CharacterFilter_SpellCast(
            object sender,
            SpellCastEventArgs e)
        {
            try
            {
                switch (e.SpellId)
                {
                    case 0x0030:
                        BeginObservation("spell.primary", 0x0030);
                        break;

                    case 0x0A57:
                        BeginObservation("spell.secondary", 0x0A57);
                        break;

                    case 0x0663:
                        BeginObservation("spell.lifestone", 0x0663);
                        break;

                    case 0x0664:
                        BeginObservation("/ls");
                        break;

                    case 0x002F:
                        cache.Invalidate("spell.primary");
                        break;

                    case 0x0A56:
                        cache.Invalidate("spell.secondary");
                        break;

                    case 0x0A54:
                        cache.Invalidate("spell.lifestone");
                        break;
                }
            }
            catch (Exception ex)
            {
                Util.LogException(ex);
            }
        }
        private void Current_CommandLineText(
            object sender,
            ChatParserInterceptEventArgs e)
        {
            if (IsActive || e.Eat)
                return;

            string command = (e.Text ?? "")
                .Trim()
                .ToLowerInvariant();

            if (command.StartsWith("@"))
                command = "/" + command.Substring(1);

            switch (command)
            {
                case "/ls":
                case "/lifestone":
                    BeginObservation("/ls");
                    break;

                case "/mp":
                case "/marketplace":
                    BeginObservation("/mp");
                    break;

                case "/hr":
                case "/house":
                case "/house recall":
                    BeginObservation("/hr");
                    break;

                case "/hom":
                case "/hoa":
                case "/house mansion_recall":
                    BeginObservation("/hom");
                    break;

                case "/ah":
                case "/alh":
                case "/allegiance hometown":
                    BeginObservation("/alh");
                    break;
            }
        }
        private void CharacterFilter_ChangePortalMode(
            object sender,
            ChangePortalModeEventArgs e)
        {
            if (!IsActive || !commandIssued)
                return;

            if (e.Type == PortalEventType.EnterPortal)
            {
                enteredPortal = true;

                Util.WriteToDebugLog(
                    "[Recall] Entered portal space.");
            }
            else if (e.Type == PortalEventType.ExitPortal &&
                     enteredPortal)
            {
                exitedPortal = true;

                arrivalReadyAt = DateTime.UtcNow.AddMilliseconds(750);

                Util.WriteToDebugLog(
                    "[Recall] Exited portal space.");
            }
        }

        private void Finish(bool success, string message)
        {
            if (!success)
                LastDestination = null;
            string result = success ? "Success" : "Failed";

            string log =
                $"[Recall] {pendingCommand}: {result}. {message}";

            pendingCommand = null;
            pendingSpellId = null;
            observing = false;

            Util.WriteToDebugLog(log);
            Util.WriteToChat(log);
        }

        public void Dispose()
        {
            CoreManager.Current.CharacterFilter.ChangePortalMode -=
                CharacterFilter_ChangePortalMode;

            CoreManager.Current.CommandLineText -=
                 Current_CommandLineText;

            CoreManager.Current.CharacterFilter.SpellCast -=
                CharacterFilter_SpellCast;
            if (Current == this)
                Current = null;
            pendingCommand = null;
        }
        public void Cancel()
        {
            if (!IsActive)
                return;

            LastDestination = null;

            Finish(false, "Recall cancelled.");
        }
    }
}