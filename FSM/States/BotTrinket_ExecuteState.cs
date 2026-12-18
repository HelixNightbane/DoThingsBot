
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Decal.Adapter;
using Decal.Adapter.Wrappers;
using Decal.Interop.Filters;
using DoThingsBot.Chat;
using DoThingsBot.Lib;

using WorldObject = Decal.Adapter.Wrappers.WorldObject;
using LongValueKey = Decal.Adapter.Wrappers.LongValueKey;
using DoubleValueKey = Decal.Adapter.Wrappers.DoubleValueKey;

namespace DoThingsBot.FSM.States
{
    public sealed class BotTrinket_ExecuteState
        : IBotState
    {
        public string Name =>
            "BotTrinket_ExecuteState";

        private readonly ItemBundle itemBundle;

        private Machine _machine;

        private TrinketBatchAction pending;

        private DateTime actionStarted;

        private DateTime lastAction;

        private bool stopping;

        private bool confirmed;

        private bool successReceived;

        private bool failureReceived;

        private bool preparationReceived;

        private double? dialogChance;

        private int originalStackCount;

        private string sourceName;

        private string targetName;

        private string materialName;

        private readonly HashSet<int> inventoryBefore =
            new HashSet<int>();

        private readonly HashSet<int> requestedIds =
            new HashSet<int>();

        private TrinketJob Job =>
            itemBundle.BulkTrinketJob;

        public BotTrinket_ExecuteState(
            ItemBundle items)
        {
            itemBundle = items;
        }

        public void Enter(Machine machine)
        {
            _machine = machine;

            lastAction = DateTime.UtcNow;

            if (Job == null || !Job.Approved)
            {
                Stop("No approved trinket job.");
                return;
            }

            CoreManager.Current.EchoFilter.ServerDispatch +=
                EchoFilter_ServerDispatch;

            CoreManager.Current.ChatBoxMessage +=
                Current_ChatBoxMessage;

            ChatManager.RaiseChatCommandEvent +=
                ChatManager_ChatCommand;

            Tell(
                $"Beginning {Job.CurrentTier} applications.");
        }

        public void Exit(Machine machine)
        {
            stopping = true;

            CoreManager.Current.EchoFilter.ServerDispatch -=
                EchoFilter_ServerDispatch;

            CoreManager.Current.ChatBoxMessage -=
                Current_ChatBoxMessage;

            ChatManager.RaiseChatCommandEvent -=
                ChatManager_ChatCommand;
        }

        private void Tell(string message)
        {
            ChatManager.Tell(
                itemBundle.GetOwner(),
                message);
        }

        private Dictionary<int, WorldObject>
            GetInventory()
        {
            var result =
                new Dictionary<int, WorldObject>();

            foreach (var wo in
                CoreManager.Current.WorldFilter.GetInventory())
            {
                result[wo.Id] = wo;
            }

            return result;
        }

        private bool ContainsText(
            string text,
            string value)
        {
            return !string.IsNullOrEmpty(text) &&
                   !string.IsNullOrEmpty(value) &&
                   text.IndexOf(
                       value,
                       StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public void Think(Machine machine)
        {
            if (stopping)
                return;

            try
            {
                if (pending != null)
                {
                    ProcessPendingAction();
                    return;
                }

                if (DateTime.UtcNow - lastAction <
                    TimeSpan.FromMilliseconds(750))
                {
                    return;
                }

                if (CoreManager.Current.Actions.BusyState != 0)
                    return;

                if (Job == null ||
                    !Job.Approved ||
                    Job.NeedsReview)
                {
                    Stop("Trinket approval is no longer valid.");
                    return;
                }

                if (TrinketBatchExecutionPlanner
                    .IsTierComplete(Job))
                {
                    FinishTier();
                    return;
                }

                string reason;

                if (!TinkeringEquipment.Verify(
                        TinkerType.Item,
                        out reason))
                {
                    Stop(
                        "Tinkering equipment incomplete: " +
                        reason);

                    return;
                }

                var next =
                    TrinketBatchExecutionPlanner
                        .GetNextAction(Job);

                if (next == null)
                {
                    Stop("Unable to determine next action.");
                    return;
                }

                BeginAction(next);
            }
            catch (Exception ex)
            {
                Util.LogException(ex);

                Stop("Unexpected trinket crafting error.");
            }
        }

        private void BeginAction(
            TrinketBatchAction next)
        {
            var action = next.Action;

            var inventory = GetInventory();

            WorldObject source;
            WorldObject target;

            if (!inventory.TryGetValue(
                    action.SourceId, out source) ||
                !inventory.TryGetValue(
                    action.TargetId, out target))
            {
                Stop("A required crafting item is missing.");
                return;
            }

            if (!source.HasIdData ||
                !target.HasIdData)
            {
                if (requestedIds.Add(source.Id))
                {
                    CoreManager.Current.Actions.RequestId(
                        source.Id);
                }

                if (requestedIds.Add(target.Id))
                {
                    CoreManager.Current.Actions.RequestId(
                        target.Id);
                }

                if (DateTime.UtcNow - lastAction >
                    TimeSpan.FromSeconds(15))
                {
                    Stop("Unable to identify crafting items.");
                }

                return;
            }

            if (!ValidateAction(next, source, target))
            {
                Stop("Crafting item verification failed.");
                return;
            }

            inventoryBefore.Clear();

            foreach (int id in inventory.Keys)
                inventoryBefore.Add(id);

            requestedIds.Clear();

            sourceName = source.Name;

            targetName = target.Name;

            materialName =
                action.Step.Material.ToString();

            if (action.ActionType !=
                TrinketActionType.ApplyArmature)
            {
                materialName =
                    Salvage.GetFromWorldObject(source).Name;
            }

            originalStackCount =
                ArmatureHelper.GetQuantity(target);

            confirmed = false;

            successReceived = false;

            failureReceived = false;

            preparationReceived = false;

            dialogChance = null;

            pending = next;

            actionStarted = DateTime.UtcNow;

            switch (action.ActionType)
            {
                case TrinketActionType.PrepareArmature:

                    action.Step.Stage =
                        TrinketStepStage.PreparingArmature;

                    break;

                case TrinketActionType.ApplyArmature:

                    action.Step.Stage =
                        TrinketStepStage.Applying;

                    break;
            }

            Util.WriteToDebugLog(
                $"[Trinket] Starting {action.ActionType}: " +
                $"Source=0x{action.SourceId:X8}, " +
                $"Target=0x{action.TargetId:X8}");

            CoreManager.Current.Actions.ApplyItem(
                action.SourceId,
                action.TargetId);
        }

        private bool ValidateAction(
            TrinketBatchAction next,
            WorldObject source,
            WorldObject target)
        {
            var action = next.Action;

            var step = action.Step;

            switch (action.ActionType)
            {
                case TrinketActionType.PrepareArmature:

                    return
                        ArmatureHelper.IsGearcraftSalvage(
                            source) &&
                        (Material)source.Values(
                            LongValueKey.Material) ==
                            step.Material &&
                        ArmatureHelper.IsEmptyArmature(
                            target) &&
                        ArmatureHelper.GetTier(target) ==
                            step.Tier;

                case TrinketActionType.CompleteArmature:

                    return
                        ArmatureHelper.IsGearcraftSalvage(
                            source) &&
                        (Material)source.Values(
                            LongValueKey.Material) ==
                            step.Material &&
                        ArmatureHelper.IsPreparedArmature(
                            target) &&
                        ArmatureHelper.GetTier(target) ==
                            step.Tier;

                case TrinketActionType.ApplyArmature:

                    return
                        ArmatureHelper.IsCompletedArmature(
                            source) &&
                        ArmatureHelper.GetTier(source) ==
                            step.Tier &&
                        TrinketTradeValidator.IsTrinket(
                            target) &&
                        !ArmatureHelper.HasAppliedTier(
                            target, step.Tier);
            }

            return false;
        }

        private void ProcessPendingAction()
        {
            if (DateTime.UtcNow - actionStarted >
                TimeSpan.FromSeconds(20))
            {
                Stop("Unable to verify crafting result.");
                return;
            }

            var action = pending.Action;

            if (dialogChance.HasValue && !confirmed)
            {
                if (!ConfirmDialog())
                    return;
            }

            if (failureReceived)
            {
                ProcessFailure();
                return;
            }

            switch (action.ActionType)
            {
                case TrinketActionType.PrepareArmature:

                    if (preparationReceived)
                        VerifyPreparedArmature();

                    break;

                case TrinketActionType.CompleteArmature:

                    if (successReceived)
                        VerifyCompletedArmature();

                    break;

                case TrinketActionType.ApplyArmature:

                    if (successReceived)
                        VerifyAppliedArmature();

                    break;
            }
        }

        private bool ConfirmDialog()
        {
            var action = pending.Action;

            double displayed = dialogChance.Value;

            if (action.ActionType ==
                TrinketActionType.CompleteArmature)
            {
                if (displayed < 100.0)
                {
                    Stop(
                        $"Unexpected armature completion " +
                        $"chance: {displayed}%.");

                    return false;
                }
            }
            else if (action.ActionType ==
                TrinketActionType.ApplyArmature)
            {
                string reason;

                if (!TinkeringEquipment.Verify(
                        TinkerType.Item,
                        out reason))
                {
                    Stop("My equipment has changed.");
                    return false;
                }

                var snapshot =
                    TinkeringSkillSnapshot.Capture(
                        TinkerType.Item);

                double currentChance =
                    TrinketCalculator.CalculateSuccessChance(
                        pending.Target.Plan,
                        action.Step,
                        snapshot.EffectiveSkill,
                        snapshot.CraftsmanRanks,
                        snapshot.HasCharmedSmith,
                        pending.Target.ConfirmedApplications);

                double approvedChance =
                    action.Step.SuccessChance;

                if (!Job.Approved ||
                    !action.Step.Approved ||
                    currentChance + 0.000001 <
                        approvedChance)
                {
                    Stop(
                        "The approved crafting chance " +
                        "has decreased.");

                    return false;
                }

                // The game may display an integer
                // percentage, e.g. 38 instead of 38.33.
                if (displayed <
                    Math.Floor(approvedChance))
                {
                    Stop(
                        $"The server reports {displayed}%, " +
                        $"below the approved estimate of " +
                        $"{approvedChance:F2}%.");

                    return false;
                }
            }
            else
            {
                Stop("Unexpected preparation dialog.");
                return false;
            }

            confirmed = true;

            Util.WriteToDebugLog(
                $"[Trinket] Confirming " +
                $"{action.ActionType}: {displayed}%.");

            PostMessageTools.ClickYes();

            return true;
        }

        private void VerifyPreparedArmature()
        {
            var action = pending.Action;

            var inventory = GetInventory();

            WorldObject oldArmature;

            bool originalRemains =
                inventory.TryGetValue(
                    action.TargetId,
                    out oldArmature);

            var candidates =
                new List<WorldObject>();

            foreach (var wo in inventory.Values)
            {
                if (inventoryBefore.Contains(wo.Id))
                    continue;

                if (!ArmatureHelper.IsArmature(wo))
                    continue;

                if (ArmatureHelper.GetTier(wo) !=
                    action.Step.Tier)
                {
                    continue;
                }

                if (!wo.HasIdData)
                {
                    if (requestedIds.Add(wo.Id))
                    {
                        CoreManager.Current.Actions.RequestId(
                            wo.Id);
                    }

                    continue;
                }

                if (ArmatureHelper.IsPreparedArmature(wo))
                    candidates.Add(wo);
            }

            if (candidates.Count == 0)
                return;

            if (candidates.Count != 1)
            {
                Stop("Ambiguous armature transformation.");
                return;
            }

            var prepared = candidates[0];

            // Record the new customer-owned item
            // before advancing the crafting plan.
            if (!itemBundle.TrackCreatedItem(prepared.Id))
            {
                Stop("Unable to track prepared armature.");
                return;
            }

            if (originalRemains)
            {
                int remaining =
                    ArmatureHelper.GetQuantity(
                        oldArmature);

                if (remaining !=
                    originalStackCount - 1)
                {
                    return;
                }
            }
            else
            {
                if (originalStackCount != 1)
                {
                    Stop(
                        "An entire armature stack " +
                        "unexpectedly disappeared.");

                    return;
                }

                itemBundle.SetItemDestroyed(
                    action.TargetId);
            }

            if (!inventory.ContainsKey(action.SourceId))
            {
                Stop("Salvage disappeared during preparation.");
                return;
            }

            action.Step.ArmatureId = prepared.Id;

            action.Step.Stage =
                TrinketStepStage.CompletingArmature;

            CompleteAction();
        }

        private void VerifyCompletedArmature()
        {
            var action = pending.Action;

            var inventory = GetInventory();

            WorldObject armature;

            if (!inventory.TryGetValue(
                    action.TargetId,
                    out armature))
            {
                return;
            }

            if (requestedIds.Add(armature.Id))
            {
                CoreManager.Current.Actions.RequestId(
                    armature.Id);

                return;
            }

            if (!ArmatureHelper.IsCompletedArmature(
                    armature))
            {
                return;
            }

            if (inventory.ContainsKey(action.SourceId))
                return;

            double workmanship =
                armature.Values(
                    DoubleValueKey.SalvageWorkmanship);

            if (Math.Abs(
                    workmanship -
                    action.Step.SalvageWorkmanship) > 0.011)
            {
                Stop(
                    "Completed armature workmanship " +
                    "does not match supplied salvage.");

                return;
            }

            itemBundle.SetItemDestroyed(
                action.SourceId);

            action.Step.Stage =
                TrinketStepStage.AwaitingApplication;

            CompleteAction();
        }

        private void VerifyAppliedArmature()
        {
            var action = pending.Action;

            var inventory = GetInventory();

            WorldObject target;

            if (!inventory.TryGetValue(
                    action.TargetId,
                    out target))
            {
                return;
            }

            if (requestedIds.Add(target.Id))
            {
                CoreManager.Current.Actions.RequestId(
                    target.Id);

                return;
            }

            if (!ArmatureHelper.VerifyAppliedEffect(
                    target,
                    action.Step))
            {
                return;
            }

            if (inventory.ContainsKey(action.SourceId))
                return;

            itemBundle.SetItemDestroyed(
                action.SourceId);

            action.Step.Stage =
                TrinketStepStage.Succeeded;

            Tell(
                $"{pending.Target.Plan.TrinketName}: " +
                $"{action.Step.GetDescription()} succeeded.");

            CompleteAction();
        }

        private void ProcessFailure()
        {
            var action = pending.Action;

            if (action.ActionType !=
                TrinketActionType.ApplyArmature)
            {
                Stop(
                    "Unexpected failure while " +
                    "preparing an armature.");

                return;
            }

            var inventory = GetInventory();

            // Do not mark items destroyed solely
            // because a failure message appeared.
            if (inventory.ContainsKey(action.TargetId) ||
                inventory.ContainsKey(action.SourceId))
            {
                return;
            }

            itemBundle.SetItemDestroyed(
                action.SourceId);

            itemBundle.SetItemDestroyed(
                action.TargetId);

            TrinketBatchExecutionPlanner
                .ConfirmDestroyed(Job, pending);

            Tell(
                $"{pending.Target.Plan.TrinketName}: " +
                $"{Job.CurrentTier} failed. " +
                "Continuing with remaining trinkets.");

            CompleteAction();
        }

        private void CompleteAction()
        {
            Util.WriteToDebugLog(
                $"[Trinket] Confirmed " +
                $"{pending.Action.ActionType}.");

            pending = null;

            dialogChance = null;

            requestedIds.Clear();

            lastAction = DateTime.UtcNow;

            itemBundle.SavePlayerData();
        }

        private void FinishTier()
        {
            int succeeded = Job.Targets
                .SelectMany(t => t.Plan.Steps)
                .Count(s =>
                    s.Tier == Job.CurrentTier &&
                    s.Stage ==
                        TrinketStepStage.Succeeded);

            int failed = Job.Targets
                .SelectMany(t => t.Plan.Steps)
                .Count(s =>
                    s.Tier == Job.CurrentTier &&
                    s.Stage ==
                        TrinketStepStage.Failed);

            Tell(
                $"{Job.CurrentTier} phase completed: " +
                $"{succeeded} succeeded, " +
                $"{failed} failed.");

            TrinketBatchExecutionPlanner
                .ConfirmTierFinished(Job);

            stopping = true;

            _machine.ChangeState(
                new BotTrinket_AwaitCommandState(
                    itemBundle));
        }

        private void EchoFilter_ServerDispatch(
            object sender,
            NetworkMessageEventArgs e)
        {
            if (stopping ||
                pending == null ||
                confirmed)
            {
                return;
            }

            try
            {
                if (e.Message.Type != 0xF7B0 ||
                    (int)e.Message["event"] != 0x0274 ||
                    e.Message.Value<int>("type") != 5)
                {
                    return;
                }

                string text =
                    e.Message.Value<string>("text");

                Util.WriteToDebugLog(
                    "[Trinket] Confirmation: " + text);

                var match =
                    Globals.PercentConfirmation.Match(text);

                if (!match.Success)
                {
                    Stop("Unrecognized crafting confirmation.");
                    return;
                }

                bool sourceMatches =
                    ContainsText(text, sourceName) ||
                    ContainsText(text, materialName);

                bool targetMatches =
                    ContainsText(text, targetName);

                bool genericConfirmation =
                    System.Text.RegularExpressions.Regex.IsMatch(
                        text.Trim(),
                        @"^You determine that you have a \d+(\.\d+)? percent chance to succeed\.(?:\s+\d+(\.\d+)? percent is due to your augmentation\.)?$",
                        System.Text.RegularExpressions.RegexOptions.IgnoreCase);

                if (!genericConfirmation &&
                    (!sourceMatches || !targetMatches))
                {
                    Util.WriteToDebugLog(
                        $"[Trinket] Unexpected confirmation: {text}");

                    Stop("Unexpected confirmation targets.");
                    return;
                }

                if (genericConfirmation)
                {
                    Util.WriteToDebugLog(
                        $"[Trinket] Generic confirmation received " +
                        $"for {pending.Action.ActionType}.");
                }

                double percent;

                if (!double.TryParse(
                        match.Groups["percent"].Value,
                        NumberStyles.Float,
                        CultureInfo.InvariantCulture,
                        out percent))
                {
                    Stop("Unable to read confirmation chance.");
                    return;
                }

                if (percent < 0 || percent > 100)
                {
                    Stop("Invalid confirmation chance.");
                    return;
                }

                dialogChance = percent;
            }
            catch (Exception ex)
            {
                Util.LogException(ex);

                Stop("Crafting confirmation error.");
            }
        }

        private void Current_ChatBoxMessage(
            object sender,
            ChatTextInterceptEventArgs e)
        {
            if (stopping || pending == null)
                return;

            string text = e.Text.Trim();

            var action = pending.Action;

            if (action.ActionType ==
                TrinketActionType.PrepareArmature)
            {
                if (text.StartsWith(
                        "You prepare the Armature " +
                        "with trace amounts of ",
                        StringComparison.OrdinalIgnoreCase) &&
                    ContainsText(text, materialName))
                {
                    preparationReceived = true;
                }

                return;
            }

            if (!confirmed)
                return;

            string character =
                CoreManager.Current.CharacterFilter.Name;

            bool sourceMatches =
                ContainsText(text, sourceName) ||
                ContainsText(text, materialName);

            if (!sourceMatches ||
                !ContainsText(text, targetName))
            {
                return;
            }

            if (text.StartsWith(
                    character + " successfully applies ",
                    StringComparison.OrdinalIgnoreCase))
            {
                successReceived = true;

                Util.WriteToDebugLog(
                    "[Trinket] Success: " + text);
            }
            else if (text.StartsWith(
                    character + " fails to apply ",
                    StringComparison.OrdinalIgnoreCase))
            {
                failureReceived = true;

                Util.WriteToDebugLog(
                    "[Trinket] Failure: " + text);
            }
        }

        private void ChatManager_ChatCommand(
            object sender,
            ChatCommandEventArgs e)
        {
            if (stopping)
                return;

            if (!string.Equals(
                    e.PlayerName,
                    itemBundle.GetOwner(),
                    StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            if (e.Command == "cancel")
            {
                Stop("Trinket crafting cancelled.");
            }
        }

        private void Stop(string message)
        {
            if (stopping)
                return;

            stopping = true;

            try
            {
                PostMessageTools.ClickNo();
            }
            catch (Exception ex)
            {
                Util.LogException(ex);
            }

            if (Job != null)
            {
                Job.InvalidateApproval();

                if (pending != null)
                    Job.NeedsReview = true;
            }

            Tell(message);

            itemBundle.SavePlayerData();

            if (pending != null)
            {
                // An unresolved transformation must
                // be inspected before returning items.
                Tell(
                    "A crafting action requires review. " +
                    "Use lostitems to recover tracked items.");

                _machine.ChangeState(
                    new BotFinishState(itemBundle));

                return;
            }

            itemBundle.SetCraftMode(
                CraftMode.GiveBackItems);

            _machine.ChangeState(
                new BotTradingState(itemBundle));
        }

        public ItemBundle GetItemBundle()
        {
            return itemBundle;
        }
    }
}
