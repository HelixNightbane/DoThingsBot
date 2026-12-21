using Decal.Adapter;
using Decal.Adapter.Wrappers;
using Decal.Interop.Filters;
using DoThingsBot.Chat;
using DoThingsBot.Lib;
using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace DoThingsBot.FSM.States {
    public class BotTinkering_TrySuccessState : IBotState {
        public string Name { get => "BotTinkering_TrySuccessState"; }

        public int ThinkCount { get => _thinkCounter; }
        private int _thinkCounter = 0;

        private ItemBundle itemBundle;
        int useItem;
        int targetItem;
        Machine _machine;

        public BotTinkering_TrySuccessState(ItemBundle items) {
            try {
                itemBundle = items;
             }
            catch (Exception e) { Util.LogException(e); }
        }

        public void Enter(Machine machine) {
            try {
                CoreManager.Current.EchoFilter.ServerDispatch += new EventHandler<NetworkMessageEventArgs>(EchoFilter_ServerDispatch);

                _machine = machine;
                try {
                    PostMessageTools.ClickNo();
                }
                catch (Exception e) { Util.LogException(e); }

                itemBundle.SetItemTargets();

                useItem = itemBundle.GetUseItemTarget();
                targetItem = itemBundle.GetUseItemOnTarget();
            }
            catch (Exception e) { Util.LogException(e); }
        }

        public void Exit(Machine machine) {
            try {
                CoreManager.Current.EchoFilter.ServerDispatch -= new EventHandler<NetworkMessageEventArgs>(EchoFilter_ServerDispatch);
            }
            catch (Exception e) { Util.LogException(e); }
        }

        private bool hasDoneCrafting = false;
        private List<int> requestedIds = new List<int>();

        private DateTime lastThought = DateTime.MinValue;
        private DateTime firstThought = DateTime.UtcNow;
        private bool didFail = false;

        public void Think(Machine machine)
        {
            try
            {
                if (DateTime.UtcNow - firstThought > TimeSpan.FromSeconds(30))
                {
                    if (!didFail)
                    {
                        didFail = true;

                        ChatManager.Tell(
                            itemBundle.GetOwner(),
                            "The tinkering request timed out, probably because something went wrong.");

                        _machine.ChangeState(
                            new BotTinkering_CancelledState(itemBundle));
                    }
                    return;
                }

                if (DateTime.UtcNow - lastThought > TimeSpan.FromSeconds(2))
                {
                    lastThought = DateTime.UtcNow;
                    bool itemsNeedIds = false;

                    foreach (int id in itemBundle.GetItems())
                    {
                        var wo = CoreManager.Current.WorldFilter[id];

                        // Protect against missing or invalid objects.
                        if (wo == null || wo.Id == 0)
                        {
                            Util.WriteToDebugLog(
                                $"TrySuccess: Invalid item in bundle: 0x{id:X8}");
                            continue;
                        }

                        if (!wo.HasIdData)
                        {
                            itemsNeedIds = true;

                            if (!requestedIds.Contains(id))
                            {
                                requestedIds.Add(id);
                                CoreManager.Current.Actions.RequestId(id);
                            }
                        }
                    }

                    if (itemsNeedIds)
                    {
                        Util.WriteToDebugLog(
                            "[TinkerWait] Waiting for item identification.");
                        return;
                    }

                    if (CoreManager.Current.Actions.BusyState != 0)
                    {
                        Util.WriteToDebugLog(
                            $"[TinkerWait] BusyState=" +
                            $"{CoreManager.Current.Actions.BusyState}");
                        return;
                    }
                    var currentSalvage = CoreManager.Current.WorldFilter[useItem];

                    if (currentSalvage != null &&
                        currentSalvage.HasIdData &&
                        !Salvage.IsSalvageFP(currentSalvage))
                    {
                        var requiredType =
                            Salvage.GetFromWorldObject(
                                currentSalvage).tinkerType;

                        if (requiredType != TinkerType.Unknown)
                        {
                            string equipmentReason;

                            if (!TinkeringEquipment.Verify(
                                    requiredType,
                                    out equipmentReason))
                            {
                                itemBundle.TinkPlanApproved = false;

                                Util.WriteToDebugLog(
                                    "[TinkerEquip] Verification failed: " +
                                    equipmentReason);

                                ChatManager.Tell(
                                    itemBundle.GetOwner(),
                                    "My tinkering equipment is incomplete. " +
                                    "I cannot safely continue.");

                                didFail = true;

                                _machine.ChangeState(
                                    new BotTinkering_CancelledState(
                                        itemBundle));

                                return;
                            }
                        }
                    }

                    if (!itemBundle.TinkPlanApproved)
                    {
                        int craftsmanRanks =
                            Globals.Core.CharacterFilter.GetCharProperty(
                                (int)Augmentations.AuraCraftsman);

                        bool hasCharmedSmith =
                            Globals.Core.CharacterFilter.GetCharProperty(
                                (int)Augmentations.CharmedSmith) == 1;

                        var orderedSalvages =
                            itemBundle.GetOrderedTinkeringSalvages();

                        if (itemBundle.RequestedFinalTink.HasValue)
                        {
                            int currentTinks = itemBundle.GetTargetItem()
                                .Values(
                                    Decal.Adapter.Wrappers.LongValueKey
                                        .NumberTimesTinkered);

                            int remaining = Math.Max(
                                0,
                                itemBundle.RequestedFinalTink.Value - currentTinks);

                            if (remaining == 0)
                            {
                                didFinish = true;

                                _machine.ChangeState(
                                    new BotTinkering_FinishedState(itemBundle));

                                return;
                            }

                            if (orderedSalvages.Count > remaining)
                            {
                                orderedSalvages.RemoveRange(
                                    remaining,
                                    orderedSalvages.Count - remaining);
                            }
                        }

                        TinkeringCalculator.BuildTinkPlan(
                            itemBundle,
                            orderedSalvages,
                            craftsmanRanks,
                            hasCharmedSmith);
                        
                        const double autoApproveThreshold = 99.99;

                        bool safeToAutoApprove =
                            Config.Tinkering.SkipMaxSuccessConfirmation.Value &&
                            itemBundle.PlannedTinkOrder.Count > 0 &&
                            itemBundle.OverallTinkChance >= autoApproveThreshold;

                        if (safeToAutoApprove)
                        {
                            itemBundle.TinkPlanApproved = true;

                            foreach (string line in TinkeringQuoteFormatter.BuildQuote(itemBundle))
                            {
                                ChatManager.Tell(
                                    itemBundle.GetOwner(),
                                    line);
                            }

                            ChatManager.Tell(
                                itemBundle.GetOwner(),
                                "The overall chance of success is " +
                                TinkeringCalculator.FormatPercentage(
                                    itemBundle.OverallTinkChance) +
                                ". Proceeding automatically.");
                        }
                        else
                        {
                            didFinish = true;

                            _machine.ChangeState(
                                new BotTinkering_AwaitCommandState(itemBundle));

                            return;
                        }
                    }

                    if (!hasDoneCrafting)
                    {
                        var source = CoreManager.Current.WorldFilter[useItem];
                        var target = CoreManager.Current.WorldFilter[targetItem];

                        if (source == null || source.Id == 0 ||
                            target == null || target.Id == 0)
                        {

                            Util.WriteToDebugLog(
                                $"TrySuccess: Invalid crafting targets. " +
                                $"Source=0x{useItem:X8}, Target=0x{targetItem:X8}");

                            return;
                        }
                        hasDoneCrafting = true;
                        CoreManager.Current.Actions.ApplyItem(useItem, targetItem);
                    }
                }
            }
            catch (Exception e)
            {
                Util.LogException(e);
            }
        }
        private bool didFinish = false;

        void EchoFilter_ServerDispatch(object sender, NetworkMessageEventArgs e) {
            try {
                if (didFinish) return;

                if (e.Message.Type == 0xF7B0 && (int)e.Message["event"] == 0x0274 && e.Message.Value<int>("type") == 5) {
                    Match match = Globals.PercentConfirmation.Match(e.Message.Value<string>("text"));

                    // Util.WriteToChat("I got: " + e.Message.Value<string>("text"));
                    // You have a 33.3% chance of using Black Garnet Salvage (100) on Green Jade Heavy Crossbow.

                    if (match.Success) {
                        double percent;

                        double.TryParse(match.Groups["percent"].Value, out percent);

                        itemBundle.successChanceFullString = match.Groups["msg"].Value;
                        itemBundle.successChance = percent;

                        var toolWo = CoreManager.Current.WorldFilter[useItem];
                        var targetWo = CoreManager.Current.WorldFilter[targetItem];
                        if (toolWo == null || toolWo.Id == 0 || targetWo == null || targetWo.Id == 0)
                        {
                            return;
                        }
                        //if (toolWo != null && targetWo != null) {
                        //    var toolName = Util.GetItemName(toolWo);
                        //    var targetName = Util.GetItemName(targetWo);

                        //    itemBundle.successChanceFullString = $"I have a {percent}% chance of using {toolName} on {targetName} (tink {itemBundle.tinkerCount + 1})";
                        //}
                        bool hasCharmedSmith = Globals.Core.CharacterFilter.GetCharProperty((int)Augmentations.CharmedSmith) == 1;
                        int craftsmanRanks = Globals.Core.CharacterFilter.GetCharProperty((int)Augmentations.AuraCraftsman);
                        double currentChance = TinkeringCalculator.CalculateSuccessChance(
                            targetWo,
                            toolWo,
                            targetWo.Values(Decal.Adapter.Wrappers.LongValueKey.NumberTimesTinkered),
                            craftsmanRanks,
                            hasCharmedSmith);

                        itemBundle.successChance = currentChance;
                        itemBundle.successChanceFullString =
                            $"I have a {TinkeringCalculator.FormatPercentage(currentChance)} " +
                            $"chance of using {Util.GetItemName(toolWo)} " +
                            $"on {Util.GetItemName(targetWo)} " +
                            $"(tink {targetWo.Values(Decal.Adapter.Wrappers.LongValueKey.NumberTimesTinkered) + 1})";

                        double approvedChance;

                        bool canProceed =
                            itemBundle.TinkPlanApproved &&
                            itemBundle.PlannedTinkOrder.Count > 0 &&
                            itemBundle.PlannedTinkOrder[0] == useItem &&
                            itemBundle.PlannedTinkChances.TryGetValue(
                                useItem, out approvedChance) &&
                            currentChance >= approvedChance;
                        
                        if (canProceed)
                        {
                            didFinish = true;

                            Util.WriteToDebugLog(
                                $"TinkPlan: Approved tink. Chance: {currentChance:F4}%");

                            _machine.ChangeState(
                                new BotTinkering_ConfirmedState(itemBundle));
                        }
                        else
                        {
                            didFinish = true;

                            if (itemBundle.TinkPlanApproved)
                            {
                                ChatManager.Tell(
                                    itemBundle.GetOwner(),
                                    "The previously approved tinkering plan has changed. " +
                                    "I need to recalculate your chances.");
                            }

                            itemBundle.TinkPlanApproved = false;

                            PostMessageTools.ClickNo();

                            _machine.ChangeState(
                                new BotTinkering_TrySuccessState(itemBundle));
                        }

                        //if (toolWo.ObjectClass == ObjectClass.Salvage && percent >= 100) {
                        //    didFinish = true;
                        //    _machine.ChangeState(new BotTinkering_ConfirmedState(itemBundle));
                        //}
                        //else if (toolWo.ObjectClass == ObjectClass.Salvage && percent >= maxSuccess && itemBundle.GetImbueSalvages().Count == 1 && itemBundle.GetSalvages().Count == itemBundle.GetImbueSalvages().Count) {
                        //    didFinish = true;
                        //    _machine.ChangeState(new BotTinkering_ConfirmedState(itemBundle));
                        //}
                        //else if (Salvage.IsSalvageFP(toolWo) && itemBundle.tinkerCount == 9)
                        //{
                        //    didFinish = true;
                        //    _machine.ChangeState(new BotTinkering_ConfirmedState(itemBundle));
                        //}
                        //else if (Salvage.IsSalvageFP(toolWo) && itemBundle.tinkerCount < 9)
                        //{
                        //    didFinish = true;
                        //    ChatManager.Tell(itemBundle.GetOwner(), "You have given me foolproof salvage. Typically this is only applied as the last tink.");
                        //    _machine.ChangeState(new BotTinkering_AwaitCommandState(itemBundle));
                        //}
                        //else {
                        //    didFinish = true;
                        //    _machine.ChangeState(new BotTinkering_AwaitCommandState(itemBundle));
                        //}
                    }
                }
            }
            catch (Exception ex) { Util.LogException(ex); }
        }

        public ItemBundle GetItemBundle() {
            try {
                return itemBundle;
            }
            catch (Exception ex) { Util.LogException(ex); }

            return null;
        }
    }
}
