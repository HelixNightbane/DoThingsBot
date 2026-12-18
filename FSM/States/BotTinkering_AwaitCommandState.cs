using Decal.Adapter;
using Decal.Adapter.Wrappers;
using DoThingsBot.Chat;
using DoThingsBot.Lib;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace DoThingsBot.FSM.States {
    public class BotTinkering_AwaitCommandState : IBotState {
        public string Name { get => "BotTinkering_AwaitCommandState"; }

        public int ThinkCount { get => _thinkCounter; }
        private int _thinkCounter = 0;
        Machine _machine;

        private ItemBundle itemBundle;
        private TinkeringSkillSnapshot advisorSnapshot;

        private List<TinkeringScenario> advisorScenarios =
            new List<TinkeringScenario>();

        private Dictionary<int, double> brillianceChances;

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

            PrepareAdvisor();

            foreach (string line in
                TinkeringQuoteFormatter.BuildQuote(
                    itemBundle,
                    true,
                    brillianceChances))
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

            if (advisorScenarios.Count == 0 &&
                safestFinalTink > tinkNumber &&
                safestFinalTink < maximumTink)
            {
                ChatManager.Tell(
                    itemBundle.GetOwner(),
                    $"I can reach tink {safestFinalTink} with at least 99.99% overall success. Reply 'go {safestFinalTink}' if desired.");
            }

            ChatManager.Tell(itemBundle.GetOwner(),
                "Commands: go, go #, retry, buffitem, whatif, details, cancel.");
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
                                    itemBundle,
                                    false,
                                    brillianceChances))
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
                    case "whatif":
                        {
                            SendAlternativeRecommendations();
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
                if (advisorSnapshot == null ||
                    advisorScenarios.Count == 0)
                {
                    return;
                }

                var snapshot = advisorSnapshot;

                var active = new List<string>();

                if (snapshot.HasBrilliance)
                    active.Add("Brilliance");

                foreach (var rare in
                    TinkeringRareCatalog.GetRelevantRares(
                        snapshot.SkillType))
                {
                    if (snapshot.HasEnchantment(rare.SpellName))
                    {
                        double remaining =
                            snapshot.GetRemainingSeconds(
                                rare.SpellName);

                        active.Add(
                            $"{rare.ItemName} ({remaining / 60.0:0.0}m)");
                    }
                }

                string activeText = active.Count > 0
                    ? string.Join(", ", active)
                    : "No relevant rare/Brilliance buffs";

                ChatManager.Tell(
                    itemBundle.GetOwner(),
                    $"{snapshot.SkillType} Tinkering: " +
                    $"{snapshot.EffectiveSkill} | " +
                    activeText);

                var recommendation =
                    TinkeringAdvisor.Recommend(
                        advisorScenarios);

                if (recommendation == null)
                    return;

                recommendation =TinkeringAdvisor.OptimizeWorkmanship(
                    itemBundle,
                    advisorSnapshot,
                    recommendation);

                ChatManager.Tell(
                    itemBundle.GetOwner(),
                    "Recommended: " +
                    recommendation.GetDescription());

                SendReplacementDetails(recommendation);

                if (recommendation.HasRegularImbue)
                {
                    ChatManager.Tell(
                        itemBundle.GetOwner(),
                        "Projected imbue: " +
                        TinkeringCalculator.FormatPercentage(
                            recommendation.ImbueChance) +
                        " / " +
                        TinkeringCalculator.FormatPercentage(
                            recommendation.MaximumImbueChance) +
                        " max.");

                    ChatManager.Tell(
                        itemBundle.GetOwner(),
                        "Remaining tinks: " +
                        TinkeringCalculator.FormatPercentage(
                            recommendation.NonImbueChance) +
                        " if imbue succeeds.");

                    ChatManager.Tell(
                        itemBundle.GetOwner(),
                        "Projected: " +
                        TinkeringCalculator.FormatPercentage(
                            recommendation.OverallChance) +
                        $" overall | Skill: {recommendation.ProjectedSkill}.");
                }
                else
                {
                    ChatManager.Tell(
                        itemBundle.GetOwner(),
                        "Projected: " +
                        TinkeringCalculator.FormatPercentage(
                            recommendation.OverallChance) +
                        $" overall | Skill: {recommendation.ProjectedSkill}.");
                }

                if (!recommendation.HasRegularImbue)
                {
                    int currentSafeTink =
                        TinkeringQuoteFormatter.GetSafestFinalTink(
                            itemBundle);

                    int projectedSafeTink =
                        recommendation.SafestFinalTink;

                    ChatManager.Tell(
                        itemBundle.GetOwner(),
                        $"99.99%+ completion: " +
                        $"Current T{currentSafeTink} | " +
                        $"With improvements T{projectedSafeTink}.");
                }

                SendConvenienceAlternative(recommendation);
            }
            catch (Exception ex)
            {
                Util.LogException(ex);
            }
        }
        private void PrepareAdvisor()
        {
            advisorSnapshot = null;
            advisorScenarios.Clear();
            brillianceChances = null;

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

                advisorSnapshot =
                    TinkeringSkillSnapshot.Capture(type);

                advisorScenarios =
                    TinkeringAdvisor.Evaluate(
                        itemBundle,
                        advisorSnapshot);

                if (advisorSnapshot.HasBrilliance)
                    return;

                foreach (var scenario in advisorScenarios)
                {
                    if (scenario.UseBrilliance &&
                        !scenario.UsePerfectWorkmanship &&
                        scenario.Rares.Count == 0)
                    {
                        brillianceChances =
                            scenario.TinkChances;

                        break;
                    }
                }
            }
            catch (Exception ex)
            {
                advisorSnapshot = null;
                advisorScenarios.Clear();
                brillianceChances = null;

                Util.LogException(ex);
            }
        }
        private void SendAlternativeRecommendations()
        {
            if (advisorScenarios.Count == 0)
            {
                ChatManager.Tell(
                    itemBundle.GetOwner(),
                    "No additional scenarios are available.");

                return;
            }

            ChatManager.Tell(
                itemBundle.GetOwner(),
                "Alternative tinkering scenarios:");

            for (int rareCount = 0;
                 rareCount <= TinkeringAdvisor.MaxAdditionalRares;
                 rareCount++)
            {
                var candidates =
                    new List<TinkeringScenario>();

                foreach (var scenario in advisorScenarios)
                {
                    if (scenario.Rares.Count == rareCount)
                        candidates.Add(scenario);
                }

                if (candidates.Count == 0)
                    continue;

                var best =
                    TinkeringAdvisor.Recommend(candidates);

                if (best == null)
                    continue;

                best = TinkeringAdvisor.OptimizeWorkmanship(
                    itemBundle,
                    advisorSnapshot,
                    best);

                SendReplacementDetails(best);

                bool reachesTarget =
                    best.OverallChance >=
                        TinkeringAdvisor.TargetChance;

                string suffix = reachesTarget
                    ? ""
                    : " (max)";

                ChatManager.Tell(
                    itemBundle.GetOwner(),
                    $"{rareCount} rare(s): " +
                    best.GetDescription() + " - " +
                    TinkeringCalculator.FormatPercentage(
                        best.OverallChance) +
                    suffix);

                if (reachesTarget)
                    break;
            }

            ChatManager.Tell(
                itemBundle.GetOwner(),
                "Projected chances only. Requote required.");
        }
        private void SendReplacementDetails(TinkeringScenario scenario)
        {
            if (scenario == null ||
                scenario.ReplacementBags == 0)
            {
                return;
            }
            if (scenario.ReplacementBags ==
                itemBundle.PlannedTinkOrder.Count &&
                scenario.ReplacementWorkmanship.Count ==
                scenario.ReplacementBags &&
                scenario.ReplacementWorkmanship.Values.All(
                    wm => wm >= 10.0))
            {
                ChatManager.Tell(
                    itemBundle.GetOwner(),
                    "Replace all supplied salvage with W10 " +
                    "of the same materials.");

                return;
            }
            string line = "";

            foreach (var replacement in
                scenario.ReplacementWorkmanship)
            {
                string originalName;

                if (!scenario.ReplacementNames.TryGetValue(
                        replacement.Key,
                        out originalName))
                {
                    continue;
                }

                string instruction =
                    $"{originalName} -> " +
                    $"W{replacement.Value:0.#}+";

                string next = line.Length == 0
                    ? instruction
                    : line + "; " + instruction;

                if (next.Length > 100 &&
                    line.Length > 0)
                {
                    ChatManager.Tell(
                        itemBundle.GetOwner(),
                        "Replace: " + line);

                    line = instruction;
                }
                else
                {
                    line = next;
                }
            }

            if (line.Length > 0)
            {
                ChatManager.Tell(
                    itemBundle.GetOwner(),
                    "Replace: " + line);
            }
        }
        private void SendConvenienceAlternative(TinkeringScenario recommended)
        {
            if (recommended == null ||
                recommended.OverallChance <
                    TinkeringAdvisor.TargetChance)
            {
                return;
            }

            var candidates =
                new List<TinkeringScenario>();

            foreach (var scenario in advisorScenarios)
            {
                if (scenario.OverallChance <
                    TinkeringAdvisor.TargetChance)
                {
                    continue;
                }

                if (scenario.Rares.Count >
                    recommended.Rares.Count)
                {
                    continue;
                }

                // Find an alternative that trades Brilliance
                // for fewer replacement bags, or vice versa.
                bool alternative =
                    (scenario.UseBrilliance &&
                     !recommended.UseBrilliance &&
                     scenario.ReplacementBags <
                        recommended.ReplacementBags)
                    ||
                    (!scenario.UseBrilliance &&
                     recommended.UseBrilliance &&
                     scenario.ReplacementBags >
                        recommended.ReplacementBags);

                if (alternative)
                    candidates.Add(scenario);
            }

            if (candidates.Count == 0)
                return;

            var best =
                TinkeringAdvisor.Recommend(candidates);

            best = TinkeringAdvisor.OptimizeWorkmanship(
                itemBundle,
                advisorSnapshot,
                best);

            if (best == null)
                return;

            ChatManager.Tell(
                itemBundle.GetOwner(),
                "Alternative: " +
                best.GetDescription() + " - " +
                TinkeringCalculator.FormatPercentage(
                    best.OverallChance));

            SendReplacementDetails(best);
        }
    }
}
