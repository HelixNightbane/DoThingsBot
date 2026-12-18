using System;
using System.Collections.Generic;

using Decal.Adapter;
using Decal.Adapter.Wrappers;
using DoThingsBot.Chat;

namespace DoThingsBot.FSM.States
{
    public class BotTrading_AwaitingBuffItemsState : IBotState
    {
        public string Name =>
            "BotTrading_AwaitingBuffItemsState";

        private Machine _machine;
        private ItemBundle itemBundle;

        private readonly HashSet<int> offeredItems =
            new HashSet<int>();

        private readonly HashSet<int> requestedIds =
            new HashSet<int>();

        private DateTime firstThought = DateTime.UtcNow;
        private DateTime lastThought = DateTime.MinValue;
        private DateTime acceptedAt = DateTime.MinValue;

        private bool customerAccepted = false;
        private bool botAccepted = false;
        private bool tradeEnded = false;
        private bool didFinish = false;

        public BotTrading_AwaitingBuffItemsState(
            ItemBundle items)
        {
            itemBundle = items;
        }

        public void Enter(Machine machine)
        {
            _machine = machine;

            CoreManager.Current.WorldFilter.AddTradeItem +=
                WorldFilter_AddTradeItem;

            CoreManager.Current.WorldFilter.AcceptTrade +=
                WorldFilter_AcceptTrade;

            CoreManager.Current.WorldFilter.EndTrade +=
                WorldFilter_EndTrade;

            CoreManager.Current.WorldFilter.ResetTrade +=
                WorldFilter_ResetTrade;

            ChatManager.Tell(
                itemBundle.GetOwner(),
                "Please add your rare or other buff items " +
                "to the trade window and hit Accept Trade.");
        }

        public void Exit(Machine machine)
        {
            CoreManager.Current.WorldFilter.AddTradeItem -=
                WorldFilter_AddTradeItem;

            CoreManager.Current.WorldFilter.AcceptTrade -=
                WorldFilter_AcceptTrade;

            CoreManager.Current.WorldFilter.EndTrade -=
                WorldFilter_EndTrade;

            CoreManager.Current.WorldFilter.ResetTrade -=
                WorldFilter_ResetTrade;
        }

        private bool IsCorrectTradePartner()
        {
            var player = Util.FindPlayerWorldObjectByName(
                itemBundle.GetOwner());

            return player != null &&
                Globals.DoThingsBot.HasTradeOpen() &&
                Globals.DoThingsBot.GetTradePartner() == player.Id;
        }

        private void WorldFilter_AddTradeItem(
            object sender,
            AddTradeItemEventArgs e)
        {
            try
            {
                if (didFinish || tradeEnded)
                    return;

                // Do not accept changes after our approval.
                if (botAccepted)
                {
                    CoreManager.Current.Actions.TradeEnd();
                    tradeEnded = true;
                    return;
                }

                if (!IsCorrectTradePartner())
                {
                    CancelBuffTrade(
                        "Unexpected trade partner.");
                    return;
                }

                customerAccepted = false;

                offeredItems.Add(e.ItemId);

                var wo = CoreManager.Current.WorldFilter[
                    e.ItemId];

                if (wo == null || !wo.HasIdData)
                {
                    if (requestedIds.Add(e.ItemId))
                    {
                        CoreManager.Current.Actions.RequestId(
                            e.ItemId);
                    }
                }
            }
            catch (Exception ex)
            {
                Util.LogException(ex);
            }
        }

        private void WorldFilter_AcceptTrade(
            object sender,
            AcceptTradeEventArgs e)
        {
            if (!didFinish && !botAccepted &&
                IsCorrectTradePartner())
            {
                customerAccepted = true;
            }
        }

        private void WorldFilter_EndTrade(
            object sender,
            EndTradeEventArgs e)
        {
            tradeEnded = true;
        }

        private void WorldFilter_ResetTrade(
            object sender,
            ResetTradeEventArgs e)
        {
            try
            {
                customerAccepted = false;

                // After acceptance, allow Think() to verify
                // whether the offered items were received.
                if (botAccepted)
                {
                    tradeEnded = true;
                    return;
                }

                CancelBuffTrade(
                    "The buff item trade was reset.");
            }
            catch (Exception ex)
            {
                Util.LogException(ex);
            }
        }

        private HashSet<int> GetInventoryIds()
        {
            var ids = new HashSet<int>();

            using (var inventory =
                CoreManager.Current.WorldFilter.GetInventory())
            {
                foreach (WorldObject wo in inventory)
                {
                    if (wo != null && wo.Id != 0)
                    {
                        ids.Add(wo.Id);
                    }
                }
            }

            return ids;
        }

        private void CancelBuffTrade(string reason)
        {
            if (didFinish)
                return;

            // If we already accepted, verify receipt before
            // deciding whether the trade failed.
            if (botAccepted)
            {
                tradeEnded = true;
                CoreManager.Current.Actions.TradeEnd();
                return;
            }

            didFinish = true;

            CoreManager.Current.Actions.TradeEnd();

            itemBundle.CollectingAdditionalBuffItems = false;
            itemBundle.TinkPlanApproved = false;

            itemBundle.SavePlayerData();

            ChatManager.Tell(
                itemBundle.GetOwner(),
                reason + " I still have your original items. " +
                "Returning to your tinkering request.");

            _machine.ChangeState(
                new BotTinkering_TrySuccessState(itemBundle));
        }

        private void CompleteBuffTrade(
            HashSet<int> inventoryIds)
        {
            if (didFinish)
                return;

            didFinish = true;

            int receivedCount = 0;

            foreach (int id in offeredItems)
            {
                // Only record items actually received.
                if (!inventoryIds.Contains(id))
                    continue;

                var wo = CoreManager.Current.WorldFilter[id];

                if (wo == null || wo.Id == 0)
                    continue;

                if (!itemBundle.GetItems().Contains(id))
                {
                    // Already validated before accepting.
                    itemBundle.AddWorldObject(wo, true);
                }

                if (itemBundle.GetItems().Contains(id))
                {
                    receivedCount++;

                    Util.WriteToDebugLog(
                        $"[BuffTrade] Received {wo.Name} " +
                        $"(0x{id:X8})");
                }
            }

            itemBundle.CollectingAdditionalBuffItems = false;
            itemBundle.TinkPlanApproved = false;

            itemBundle.SavePlayerData();

            if (Globals.DoThingsBot.HasTradeOpen())
            {
                CoreManager.Current.Actions.TradeEnd();
            }

            if (receivedCount > 0)
            {
                ChatManager.Tell(
                    itemBundle.GetOwner(),
                    $"Received {receivedCount} buff item(s). " +
                    "I will use them and recalculate your chances.");

                _machine.ChangeState(
                    new BotTinkering_UseBuffItemsState(
                        itemBundle));
            }
            else
            {
                ChatManager.Tell(
                    itemBundle.GetOwner(),
                    "No buff items were received. " +
                    "Recalculating your original tinkering plan.");

                _machine.ChangeState(
                    new BotTinkering_TrySuccessState(
                        itemBundle));
            }
        }

        public void Think(Machine machine)
        {
            try
            {
                if (didFinish)
                    return;

                if (DateTime.UtcNow - lastThought <
                    TimeSpan.FromMilliseconds(250))
                {
                    return;
                }

                lastThought = DateTime.UtcNow;

                // Once accepted, verify actual receipt.
                if (botAccepted)
                {
                    var inventoryIds = GetInventoryIds();

                    bool receivedAll = true;

                    foreach (int id in offeredItems)
                    {
                        if (!inventoryIds.Contains(id))
                        {
                            receivedAll = false;
                            break;
                        }
                    }

                    if (receivedAll)
                    {
                        CompleteBuffTrade(inventoryIds);
                        return;
                    }

                    // Allow time for inventory updates.
                    if (DateTime.UtcNow - acceptedAt >
                        TimeSpan.FromSeconds(10))
                    {
                        CompleteBuffTrade(inventoryIds);
                    }

                    return;
                }

                if (tradeEnded ||
                    !Globals.DoThingsBot.HasTradeOpen())
                {
                    CancelBuffTrade(
                        "The buff item trade was cancelled.");

                    return;
                }

                if (!IsCorrectTradePartner())
                {
                    CancelBuffTrade(
                        "Unexpected trade partner.");

                    return;
                }

                if (DateTime.UtcNow - firstThought >
                    TimeSpan.FromSeconds(60))
                {
                    CancelBuffTrade(
                        "The buff item trade timed out.");

                    return;
                }

                if (!customerAccepted)
                    return;

                if (offeredItems.Count == 0)
                {
                    CancelBuffTrade(
                        "No buff items were offered.");

                    return;
                }

                var existingInventory = GetInventoryIds();

                // Validate every offered item.
                foreach (int id in offeredItems)
                {
                    var wo = CoreManager.Current.WorldFilter[id];

                    if (wo == null || !wo.HasIdData)
                    {
                        if (requestedIds.Add(id))
                        {
                            CoreManager.Current.Actions.RequestId(id);
                        }

                        return;
                    }

                    // Reject items already owned by Melinda.
                    if (existingInventory.Contains(id))
                    {
                        CancelBuffTrade(
                            "An unexpected item was found in the trade.");

                        return;
                    }

                    if (!Util.IsValidBuffItem(wo) ||
                        !Util.CanUseBuffItem(wo))
                    {
                        CancelBuffTrade(
                            $"I cannot use {wo.Name} as a buff item.");

                        return;
                    }
                }

                botAccepted = true;
                acceptedAt = DateTime.UtcNow;

                CoreManager.Current.Actions.TradeAccept();
            }
            catch (Exception ex)
            {
                Util.LogException(ex);
            }
        }

        public ItemBundle GetItemBundle()
        {
            return itemBundle;
        }
    }
}