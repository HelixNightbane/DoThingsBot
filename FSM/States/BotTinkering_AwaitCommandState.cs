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

            foreach (string line in TinkeringQuoteFormatter.BuildQuote(itemBundle))
            {
                ChatManager.Tell(
                    itemBundle.GetOwner(),
                    line);
            }

            ChatManager.Tell(
                itemBundle.GetOwner(),
                "Overall chance of success: " +
                TinkeringCalculator.FormatPercentage(
                    itemBundle.OverallTinkChance));

            SendAdvisorRecommendations();

            int safestFinalTink = TinkeringQuoteFormatter.GetSafestFinalTink(itemBundle);

            int maximumTink = tinkNumber + itemBundle.PlannedTinkOrder.Count;

            if (safestFinalTink > tinkNumber &&
                safestFinalTink < maximumTink)
            {
                ChatManager.Tell(
                    itemBundle.GetOwner(),
                    $"I can reach tink {safestFinalTink} with at least 99.99% overall success. Reply 'go {safestFinalTink}' if desired.");
            }

            ChatManager.Tell(itemBundle.GetOwner(), 
                "Reply 'go' for all tinks, 'go #' to stop at a specific tink, or 'cancel' to return your items.");

            ChatManager.Tell(itemBundle.GetOwner(), 
                "Use 'retry' after additional buffs, 'buffitem' to supply buff items, or 'details' for the full tinkering plan.");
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
                    case "details":
                        {
                            foreach (string line in
                                TinkeringQuoteFormatter.BuildQuote(
                                    itemBundle, false))
                            {
                                ChatManager.Tell(
                                    itemBundle.GetOwner(),
                                    line);
                            }

                            ChatManager.Tell(
                                itemBundle.GetOwner(),
                                "Overall chance: " +
                                TinkeringCalculator.FormatPercentage(
                                    itemBundle.OverallTinkChance));

                            break;
                        }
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
            if (DateTime.UtcNow - startTime > TimeSpan.FromSeconds(120)) {
                ChatManager.Tell(itemBundle.GetOwner(), "Your request has timed out.");
                _machine.ChangeState(new BotTinkering_CancelledState(itemBundle));
            }
        }

        public ItemBundle GetItemBundle() {
            return itemBundle;
        }
        private void SendAdvisorRecommendations()
        {
            try
            {
                if (itemBundle.OverallTinkChance >=
                    TinkeringAdvisor.TargetChance)
                {
                    return;
                }

                var type = itemBundle.GetTinkerType();

                if (type == TinkerType.Unknown)
                    return;

                var snapshot =
                    TinkeringSkillSnapshot.Capture(type);

                var scenarios =
                    TinkeringAdvisor.Evaluate(
                        itemBundle,
                        snapshot);

                if (scenarios.Count == 0)
                    return;

                ChatManager.Tell(
                    itemBundle.GetOwner(),
                    $"{type} Tinkering skill: " +
                    $"{snapshot.EffectiveSkill}.");

                var active = new List<string>();

                if (snapshot.HasBrilliance)
                    active.Add("Brilliance");

                foreach (var rare in
                    TinkeringRareCatalog.GetRelevantRares(type))
                {
                    if (snapshot.HasEnchantment(rare.SpellName))
                    {
                        active.Add(rare.SpellName);
                    }
                }

                if (active.Count > 0)
                {
                    ChatManager.Tell(
                        itemBundle.GetOwner(),
                        "Active bonuses: " +
                        string.Join(", ", active));
                }

                var recommendation =
                    TinkeringAdvisor.Recommend(scenarios);

                if (recommendation == null)
                    return;

                if (recommendation.OverallChance <=
                    itemBundle.OverallTinkChance)
                {
                    ChatManager.Tell(
                        itemBundle.GetOwner(),
                        "No available improvements found.");

                    return;
                }

                string description =
                    recommendation.GetDescription();

                ChatManager.Tell(
                    itemBundle.GetOwner(),
                    "Recommended: " + description);

                ChatManager.Tell(
                    itemBundle.GetOwner(),
                    $"Projected skill: " +
                    $"{recommendation.ProjectedSkill} | " +
                    "Projected overall chance: " +
                    TinkeringCalculator.FormatPercentage(
                        recommendation.OverallChance));

                if (recommendation.OverallChance <
                    TinkeringAdvisor.TargetChance)
                {
                    ChatManager.Tell(
                        itemBundle.GetOwner(),
                        "This is the best projected chance " +
                        "from the evaluated improvements.");
                }

                ChatManager.Tell(
                    itemBundle.GetOwner(),
                    "These chances are hypothetical. " +
                    "Additional buffs require a new quote.");
            }
            catch (Exception ex)
            {
                Util.LogException(ex);
            }
        }
    }
}
