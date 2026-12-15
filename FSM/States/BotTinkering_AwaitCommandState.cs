using Decal.Adapter;
using Decal.Adapter.Wrappers;
using DoThingsBot.Chat;
using DoThingsBot.Lib;
using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace DoThingsBot.FSM.States {
    public class BotTinkering_AwaitCommandState : IBotState {
        public string Name { get => "BotTinkering_AwaitCommandState"; }

        public int ThinkCount { get => _thinkCounter; }
        private int _thinkCounter = 0;
        Machine _machine;

        private ItemBundle itemBundle;

        public BotTinkering_AwaitCommandState(ItemBundle items) {
            itemBundle = items;
        }

        public void Enter(Machine machine)
        {
            _machine = machine;

            ChatManager.RaiseChatCommandEvent +=
                new EventHandler<ChatCommandEventArgs>(
                    ChatManager_ChatCommand);

            var target = itemBundle.GetTargetItem();

            if (target == null || target.Id == 0)
            {
                machine.ChangeState(
                    new BotTinkering_CancelledState(itemBundle));
                return;
            }

            int tinkNumber = target.Values(
                LongValueKey.NumberTimesTinkered);

            ChatManager.Tell(
                itemBundle.GetOwner(),
                $"Calculated tinkering chances for {Util.GetItemName(target)}:");

            foreach (int id in itemBundle.PlannedTinkOrder)
            {
                var salvage = CoreManager.Current.WorldFilter[id];

                if (salvage == null)
                    continue;

                tinkNumber++;

                double chance = itemBundle.PlannedTinkChances[id];

                ChatManager.Tell(
                    itemBundle.GetOwner(),
                    $"Tink {tinkNumber}: {Salvage.GetName(salvage)} - " +
                    TinkeringCalculator.FormatPercentage(chance));
            }

            ChatManager.Tell(
                itemBundle.GetOwner(),
                "Overall chance of success: " +
                TinkeringCalculator.FormatPercentage(
                    itemBundle.OverallTinkChance));

            ChatManager.Tell(
                itemBundle.GetOwner(),
                "Respond with 'go' for all tinks, 'go #' to stop at a specific tink number, or 'cancel' to return your items.");

            ChatManager.Tell(
                itemBundle.GetOwner(),
                "You may also cast additional buffs on me and 'retry' or tell me 'buffitem' to give me additional buff items.");
        }

        public void Exit(Machine machine) {
            ChatManager.RaiseChatCommandEvent -= new EventHandler<ChatCommandEventArgs>(ChatManager_ChatCommand);

        }

        void ChatManager_ChatCommand(object sender, ChatCommandEventArgs e) {
            try {
                //Util.WriteToChat(String.Format("Got command: '{0}' from '{1}' args: '{2}'", e.Command, e.PlayerName, e.Arguments));
                if (!string.Equals(
                    e.PlayerName,
                    itemBundle.GetOwner(),
                    StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }
                switch (e.Command) {
                    case "go":
                        {
                            var target = itemBundle.GetTargetItem();

                            if (target == null || target.Id == 0)
                                return;

                            int currentTinks = target.Values(
                                LongValueKey.NumberTimesTinkered);

                            string args = (e.Arguments ?? "").Trim();

                            int availableTinks = itemBundle.PlannedTinkOrder.Count;

                            int maximumTink = Math.Min(
                                10, currentTinks + availableTinks);

                            if (!string.IsNullOrWhiteSpace(args))
                            {
                                int requestedTink;

                                if (!int.TryParse(args, out requestedTink))
                                {
                                    ChatManager.Tell(
                                        itemBundle.GetOwner(),
                                        "Usage: 'go' or 'go <tink number>'.");
                                    return;
                                }

                                if (requestedTink <= currentTinks)
                                {
                                    ChatManager.Tell(
                                        itemBundle.GetOwner(),
                                        $"Your item already has {currentTinks} tinks. " +
                                        $"Please specify a higher tink number.");
                                    return;
                                }

                                if (requestedTink > maximumTink)
                                {
                                    ChatManager.Tell(
                                        itemBundle.GetOwner(),
                                        $"I only have enough salvage to reach " +
                                        $"tink {maximumTink}.");
                                    return;
                                }

                                itemBundle.RequestedFinalTink = requestedTink;
                            }

                            int finalTink =
                                itemBundle.RequestedFinalTink ?? maximumTink;

                            int tinksToApply = Math.Min(
                                availableTinks,
                                finalTink - currentTinks);

                            if (tinksToApply <= 0)
                                return;

                            // Remove unnecessary tinks from the approved plan.
                            // Do NOT remove the actual salvage from the bundle.
                            while (itemBundle.PlannedTinkOrder.Count > tinksToApply)
                            {
                                int index = itemBundle.PlannedTinkOrder.Count - 1;
                                int id = itemBundle.PlannedTinkOrder[index];

                                itemBundle.PlannedTinkOrder.RemoveAt(index);
                                itemBundle.PlannedTinkChances.Remove(id);
                            }

                            // Recalculate the overall chance for the shortened plan.
                            double overallChance = 1.0;

                            foreach (int id in itemBundle.PlannedTinkOrder)
                            {
                                overallChance *=
                                    itemBundle.PlannedTinkChances[id] / 100.0;
                            }

                            itemBundle.OverallTinkChance = overallChance * 100.0;

                            ChatManager.Tell(
                                itemBundle.GetOwner(),
                                $"Applying {tinksToApply} tink(s), " +
                                $"stopping at tink {currentTinks + tinksToApply}. " +
                                $"Overall chance: " +
                                TinkeringCalculator.FormatPercentage(
                                    itemBundle.OverallTinkChance));

                            itemBundle.TinkPlanApproved = true;

                            _machine.ChangeState(
                                new BotTinkering_TrySuccessState(itemBundle));

                            break;
                        }
                    case "buffitem":
                        {
                            itemBundle.TinkPlanApproved = false;
                            itemBundle.CollectingAdditionalBuffItems = true;

                            ChatManager.Tell(
                                itemBundle.GetOwner(),
                                "Please trade me the buff items you would like me to use.");

                            _machine.ChangeState(
                                new BotTrading_OpenTradeState(itemBundle));

                            break;
                        }
                    case "retry":
                        itemBundle.TinkPlanApproved = false;

                        _machine.ChangeState(
                            new BotTinkering_TrySuccessState(itemBundle));
                        break;

                    case "cancel":
                        itemBundle.TinkPlanApproved = false;

                        _machine.ChangeState(
                            new BotTinkering_CancelledState(itemBundle));
                        break;

                    default:
                        break;
                }
            }
            catch (Exception ex) { Util.LogException(ex); }
        }

        DateTime startTime = DateTime.UtcNow;

        public void Think(Machine machine) {
            if (DateTime.UtcNow - startTime > TimeSpan.FromSeconds(30)) {
                ChatManager.Tell(itemBundle.GetOwner(), "Your request has timed out.");
                _machine.ChangeState(new BotTinkering_CancelledState(itemBundle));
            }
        }

        public ItemBundle GetItemBundle() {
            return itemBundle;
        }
    }
}
