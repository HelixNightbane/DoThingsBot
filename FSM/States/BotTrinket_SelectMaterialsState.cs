
using System;
using Decal.Adapter;
using DoThingsBot.Chat;
using DoThingsBot.Lib;
using Decal.Adapter.Wrappers;

namespace DoThingsBot.FSM.States
{
    public class BotTrinket_SelectMaterialsState
        : IBotState
    {
        public string Name
        {
            get
            {
                return "BotTrinket_SelectMaterialsState";
            }
        }

        private readonly ItemBundle itemBundle;

        private Machine _machine;

        private TrinketMaterialSelector selector;

        private DateTime lastActivity;

        private bool selectionComplete;

        private bool exiting;
        private bool acceptingTrade;

        public BotTrinket_SelectMaterialsState(
            ItemBundle items)
        {
            itemBundle = items;
        }

        public void Enter(Machine machine)
        {
            Util.WriteToDebugLog("[Trinket] Entered material selection state.");
            CoreManager.Current.WorldFilter.AddTradeItem += WorldFilter_AddTradeItem;

            CoreManager.Current.WorldFilter.ResetTrade += WorldFilter_ResetTrade;

            CoreManager.Current.WorldFilter.EndTrade += WorldFilter_EndTrade;

            _machine = machine;

            lastActivity = DateTime.UtcNow;

            ChatManager.RaiseChatCommandEvent += ChatManager_ChatCommand;

            try
            {
                selector =
                    new TrinketMaterialSelector(
                        itemBundle);

                PromptNextTier();
            }
            catch (Exception ex)
            {
                Util.LogException(ex);

                Tell("Unable to prepare trinket plan.");

                Cancel();
            }
        }

        public void Exit(Machine machine)
        {
            exiting = true;
            CoreManager.Current.WorldFilter.AddTradeItem -=
    WorldFilter_AddTradeItem;

            CoreManager.Current.WorldFilter.ResetTrade -=
                WorldFilter_ResetTrade;

            CoreManager.Current.WorldFilter.EndTrade -=
                WorldFilter_EndTrade;

            ChatManager.RaiseChatCommandEvent -=
                ChatManager_ChatCommand;
        }

        private void Tell(string message)
        {
            ChatManager.Tell(
                itemBundle.GetOwner(),
                message);
        }

        private void PromptNextTier()
        {
            if (exiting)
                return;

            while (!selector.IsComplete)
            {
                var available =
                    selector.GetAvailableMaterials();

                if (available.Count == 0)
                {
                    Tell(
                        $"Skipping {selector.CurrentTier}: " +
                        "No remaining salvage.");

                    selector.Skip();

                    continue;
                }

                foreach (string line in
                    selector.GetChoices())
                {
                    Tell(line);
                }

                return;
            }

            CompleteSelection();
        }

        private void CompleteSelection()
        {
            selectionComplete = true;

            itemBundle.BulkTrinketJob = selector.Job;

            foreach (string line in selector.GetSummary())
            {
                Tell(line);
            }

            if (selector.Job.SelectedEffects.Count == 0)
            {
                Tell("No applications selected. " +
                     "Reply 'restart' or 'cancel'.");

                return;
            }

            Tell("Reply 'continue' to transfer items " +
             "and calculate crafting chances, " +
             "'restart' to change selections, or 'cancel'.");
        }

        private void Restart()
        {
            itemBundle.BulkTrinketJob = null;

            selectionComplete = false;

            selector =
                new TrinketMaterialSelector(
                    itemBundle);

            PromptNextTier();
        }

        private void ChatManager_ChatCommand(
            object sender,
            ChatCommandEventArgs e)
        {
            try
            {
                if (exiting || acceptingTrade || selector == null)
                    return;
                if (!string.Equals(
                    e.PlayerName,
                    itemBundle.GetOwner(),
                    StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }

                string command =
                    (e.Command ?? "")
                    .Trim()
                    .ToLowerInvariant();

                if (command == "continue")
                {
                    if (!selectionComplete ||
                        acceptingTrade ||
                        itemBundle.BulkTrinketJob == null ||
                        itemBundle.BulkTrinketJob.SelectedEffects.Count == 0)
                    {
                        return;
                    }

                    string reason;

                    if (!TrinketTradeValidator.ValidateFinal(
                            itemBundle,
                            out reason))
                    {
                        Tell(reason);
                        Cancel();
                        return;
                    }

                    acceptingTrade = true;

                    itemBundle.BulkTrinketJob.InvalidateApproval();

                    _machine.ChangeState(
                        new BotTrinket_AcceptTradeState(
                            itemBundle));

                    return;
                }

                if (command == "cancel")
                {
                    Cancel();
                    return;
                }

                if (command == "restart")
                {
                    lastActivity = DateTime.UtcNow;

                    Restart();
                    return;
                }

                if (command == "continue")
                {
                    if (!selectionComplete ||
                        acceptingTrade ||
                        itemBundle.TrinketJob == null ||
                        itemBundle.TrinketJob.Steps.Count == 0)
                    {
                        return;
                    }

                    string reason;

                    if (!TrinketTradeValidator.ValidateFinal(
                            itemBundle,
                            out reason))
                    {
                        Tell(reason);
                        Cancel();
                        return;
                    }

                    acceptingTrade = true;

                    itemBundle.TrinketJob.Approved = false;

                    _machine.ChangeState(
                        new BotTrinket_AcceptTradeState(
                            itemBundle));

                    return;
                }

                if (selectionComplete)
                    return;

                if (command == "skip")
                {
                    lastActivity = DateTime.UtcNow;

                    Tell(
                        $"Skipping {selector.CurrentTier}.");

                    selector.Skip();

                    PromptNextTier();
                    return;
                }

                // Support both '1' and 'select 1'.
                string choice =
                    command == "select"
                        ? (e.Arguments ?? "").Trim()
                        : command;

                int number;

                if (!int.TryParse(
                    choice,
                    out number))
                {
                    return;
                }

                var tier = selector.CurrentTier;

                if (!selector.Select(number))
                {
                    Tell("Invalid selection.");

                    PromptNextTier();
                    return;
                }

                lastActivity = DateTime.UtcNow;

                Tell($"Selected {tier}: " +
                    ArmatureHelper.GetEffectDescription(
                        selector.Job.SelectedEffects[tier],
                        tier));

                PromptNextTier();
            }
            catch (Exception ex)
            {
                Util.LogException(ex);

                Cancel();
            }
        }

        private void Cancel()
        {
            if (exiting)
                return;
            Util.WriteToDebugLog("[Trinket] Cancelling material selection.");

            Util.WriteToDebugLog(Environment.StackTrace);

            exiting = true;

            itemBundle.BulkTrinketJob = null;

            CoreManager.Current.Actions.TradeEnd();

            _machine.ChangeState(
                new BotTrading_TradeCancelledState(
                    itemBundle));
        }

        public void Think(Machine machine)
        {
            if (exiting)
                return;

            if (DateTime.UtcNow - lastActivity >
                TimeSpan.FromSeconds(120))
            {
                Tell("Trinket selection timed out.");

                Cancel();
            }
        }

        public ItemBundle GetItemBundle()
        {
            return itemBundle;
        }
        private void WorldFilter_AddTradeItem(
    object sender,
    AddTradeItemEventArgs e)
        {
            if (exiting)
                return;

            Tell("Trade contents changed. Please start again.");

            Cancel();
        }

        private void WorldFilter_ResetTrade(
            object sender,
            ResetTradeEventArgs e)
        {
            if (exiting)
                return;

            Tell("Trade was reset. Please start again.");

            Cancel();
        }

        private void WorldFilter_EndTrade(
            object sender,
            EndTradeEventArgs e)
        {
            if (exiting)
                return;

            exiting = true;

            itemBundle.BulkTrinketJob = null;

            _machine.ChangeState(
                new BotTrading_TradeCancelledState(
                    itemBundle));
        }
    }
}
