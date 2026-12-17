using System.Linq;
using System.Collections.Generic;
using Decal.Adapter;
using Decal.Adapter.Wrappers;
using DoThingsBot.Chat;
using DoThingsBot.Lib;
using System;

namespace DoThingsBot.FSM.States
{
    public sealed class BotTrinket_AwaitCommandState
        : IBotState
    {
        public string Name =>
            "BotTrinket_AwaitCommandState";

        private readonly ItemBundle itemBundle;

        private Machine _machine;

        private DateTime lastActivity;

        private TinkeringSkillSnapshot snapshot;

        private bool closing;

        private TrinketJob Job =>
            itemBundle.BulkTrinketJob;

        private bool waitingForIdentification;

        private DateTime identificationStarted;

        private DateTime lastIdentificationRequest;

        private readonly HashSet<int> requestedItemIds =
            new HashSet<int>();


        public BotTrinket_AwaitCommandState(
            ItemBundle items)
        {
            itemBundle = items;
        }

        public void Enter(Machine machine)
        {

            _machine = machine;

            lastActivity = DateTime.UtcNow;

            ChatManager.RaiseChatCommandEvent +=
                ChatManager_ChatCommand;

            try
            {
                waitingForIdentification = true;

                identificationStarted = DateTime.UtcNow;

                lastIdentificationRequest = DateTime.MinValue;

                requestedItemIds.Clear();

            }
            catch (Exception ex)
            {
                Util.LogException(ex);

                Finish("Unable to prepare trinket order.");
            }
        }

        private void Tell(string message)
        {
            ChatManager.Tell(
                itemBundle.GetOwner(),
                message);
        }

        private void PreparePhase()
        {
            if (Job == null)
            {
                Finish("Missing trinket job.");
                return;
            }

            if (Job.NeedsReview)
            {
                Finish("The job requires manual review.");
                return;
            }

            string reason;

            if (!TinkeringEquipment.Verify(
                    TinkerType.Item,
                    out reason))
            {
                Finish(
                    "My Item Tinkering equipment " +
                    "is incomplete: " + reason);

                return;
            }

            snapshot =
                TinkeringSkillSnapshot.Capture(
                    TinkerType.Item);

            while (true)
            {
                if (!Job.GetActiveTargets().Any())
                {
                    Finish(
                        "No surviving trinkets remain.");

                    return;
                }

                var tier = Job.GetNextTier();

                if (tier == ArmatureTier.Unknown)
                {
                    Finish("All selected tiers are finished.");
                    return;
                }

                Job.CurrentTier = tier;

                bool alreadyAllocated =
                    Job.GetActiveTargets()
                        .SelectMany(t => t.Plan.Steps)
                        .Any(s => s.Tier == tier);

                if (!alreadyAllocated)
                {
                    int allocated =
                        TrinketBatchAllocator
                            .AllocateTier(
                                Job,
                                tier,
                                snapshot);

                    if (allocated == 0)
                    {
                        Tell(
                            $"Skipping {tier}: " +
                            "No eligible targets or " +
                            "remaining materials.");

                        Job.FinishedTiers.Add(tier);

                        continue;
                    }
                }

                if (TrinketBatchExecutionPlanner
                    .IsTierComplete(Job))
                {
                    TrinketBatchExecutionPlanner
                        .ConfirmTierFinished(Job);

                    continue;
                }

                break;
            }

            Requote();
        }

        private void Requote()
        {
            Job.InvalidateApproval();

            snapshot =
                TinkeringSkillSnapshot.Capture(
                    TinkerType.Item);

            foreach (string line in
                TrinketBatchQuoteFormatter
                    .BuildQuote(Job, snapshot))
            {
                Tell(line);
            }

            Tell(
                $"Remaining trinkets: " +
                $"{Job.GetActiveTargets().Count()}/" +
                $"{Job.OriginalCount}.");

            Tell(
                "Commands: go, retry, details, " +
                "whatif, cancel.");
        }

        private void SendDetails()
        {
            foreach (var target in
                Job.GetActiveTargets())
            {
                foreach (var step in
                    target.Plan.Steps)
                {
                    if (step.Tier != Job.CurrentTier ||
                        step.Stage ==
                            TrinketStepStage.Succeeded ||
                        step.Stage ==
                            TrinketStepStage.Skipped)
                    {
                        continue;
                    }

                    Tell(
                        $"{target.Plan.TrinketName} " +
                        $"[w{target.Plan.TrinketWorkmanship:0.##}] " +
                        $"{step.GetDescription()} " +
                        $"[w{step.SalvageWorkmanship:0.##}] - " +
                        TinkeringCalculator
                            .FormatPercentage(
                                step.SuccessChance));
                }
            }
        }

        private void ApprovePhase()
        {
            if (closing || Job == null)
                return;

            if (!Job.ApproveCurrentTier())
            {
                Tell(
                    "Unable to approve the current " +
                    "trinket phase.");

                return;
            }

            closing = true;

            Tell(
                $"Approved {Job.CurrentTier} phase. " +
                "Beginning crafting.");

            _machine.ChangeState(
                new BotTrinket_ExecuteState(
                    itemBundle));
        }

        private void ChatManager_ChatCommand(
            object sender,
            ChatCommandEventArgs e)
        {
            if (closing)
                return;

            if (!string.Equals(
                    e.PlayerName,
                    itemBundle.GetOwner(),
                    StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            try
            {
                switch (e.Command)
                {
                    case "retry":
                    case "whatif":

                        lastActivity = DateTime.UtcNow;

                        Requote();

                        break;

                    case "details":

                        lastActivity = DateTime.UtcNow;

                        SendDetails();

                        break;

                    case "go":

                        lastActivity = DateTime.UtcNow;

                        ApprovePhase();

                        break;

                    case "cancel":

                        Finish("Trinket order cancelled.");

                        break;
                }
            }
            catch (Exception ex)
            {
                Util.LogException(ex);

                Finish("Unable to continue trinket order.");
            }
        }

        private void Finish(string message)
        {
            if (closing)
                return;

            closing = true;

            if (Job != null)
            {
                Job.InvalidateApproval();

                Tell(
                    $"Order results: " +
                    $"{Job.DestroyedCount} destroyed, " +
                    $"{Job.OriginalCount - Job.DestroyedCount} " +
                    "not marked destroyed.");
            }

            Tell(message);

            itemBundle.SavePlayerData();

            itemBundle.SetCraftMode(
                CraftMode.GiveBackItems);

            _machine.ChangeState(
                new BotTradingState(itemBundle));
        }

        public void Think(Machine machine)
        {
            if (waitingForIdentification)
            {
                if (DateTime.UtcNow - identificationStarted >
                    TimeSpan.FromSeconds(45))
                {
                    waitingForIdentification = false;

                    Finish(
                        "Unable to identify all crafting items.");

                    return;
                }

                if (DateTime.UtcNow - lastIdentificationRequest <
                    TimeSpan.FromSeconds(1))
                {
                    return;
                }

                lastIdentificationRequest = DateTime.UtcNow;

                if (!EnsureItemsIdentified())
                    return;

                waitingForIdentification = false;

                Util.WriteToDebugLog(
                    "[Trinket] All crafting items identified.");

                PreparePhase();

                return;
            }

            if (!closing &&
                DateTime.UtcNow - lastActivity >
                    TimeSpan.FromSeconds(120))
            {
                Finish("Trinket request timed out.");
            }
        }

        public void Exit(Machine machine)
        {
            ChatManager.RaiseChatCommandEvent -=
                ChatManager_ChatCommand;
        }

        public ItemBundle GetItemBundle()
        {
            return itemBundle;
        }
        private bool EnsureItemsIdentified()
        {
            var inventory = CoreManager.Current.WorldFilter
                .GetInventory()
                .ToDictionary(w => w.Id);

            bool ready = true;

            foreach (int id in itemBundle.GetItems())
            {
                WorldObject wo;

                if (!inventory.TryGetValue(id, out wo))
                {
                    ready = false;
                    continue;
                }

                if (!wo.HasIdData)
                {
                    ready = false;

                    if (requestedItemIds.Add(id))
                    {
                        Util.WriteToDebugLog(
                            $"[Trinket] Requesting ID: " +
                            $"0x{id:X8} - {wo.Name}");

                        CoreManager.Current.Actions.RequestId(id);
                    }
                }
            }

            return ready;
        }
    }
}
