
using Decal.Adapter;
using Decal.Adapter.Wrappers;
using DoThingsBot.Chat;
using DoThingsBot.Lib;
using System;
using System.Collections.Generic;
using System.Linq;

namespace DoThingsBot.FSM.States
{
    public sealed class BotTrinket_AcceptTradeState
        : IBotState
    {
        public string Name =>
            "BotTrinket_AcceptTradeState";

        private readonly ItemBundle itemBundle;

        private List<int> expectedItems;

        private DateTime started;

        private bool finished;

        public BotTrinket_AcceptTradeState(
            ItemBundle items)
        {
            itemBundle = items;
        }

        public void Enter(Machine machine)
        {
            started = DateTime.UtcNow;

            expectedItems = itemBundle.GetItems()
                .Distinct()
                .ToList();

            if (!Globals.DoThingsBot.HasTradeOpen() ||
                expectedItems.Count == 0 ||
                itemBundle.BulkTrinketJob == null)
            {
                Fail(machine);
                return;
            }

            CoreManager.Current.WorldFilter.ResetTrade +=
                WorldFilter_ResetTrade;

            CoreManager.Current.WorldFilter.AddTradeItem +=
                WorldFilter_AddTradeItem;

            foreach (int id in expectedItems)
            {
                var wo =
                    CoreManager.Current.WorldFilter[id];

                if (wo == null)
                    continue;

                Util.WriteToDebugLog(
                    $"[TrinketTrade] Expecting " +
                    $"ID=0x{id:X8}, " +
                    $"Name={wo.Name}, " +
                    $"Quantity={wo.Values(LongValueKey.StackCount, 1)}");
            }

            LogInventory("BEFORE");

            itemBundle.SavePlayerData();

            Util.WriteToDebugLog(
                "[TrinketTrade] Persisted expected item IDs: " +
                string.Join(", ",
                    itemBundle.GetItems()
                        .Select(id => $"0x{id:X8}")));

            CoreManager.Current.Actions.TradeAccept();
        }

        private bool tradeChanged;

        private void WorldFilter_ResetTrade(
            object sender,
            ResetTradeEventArgs e)
        {
            // A successful completed trade may also
            // generate a reset event.
            tradeChanged = true;
        }

        private void WorldFilter_AddTradeItem(
            object sender,
            AddTradeItemEventArgs e)
        {
            tradeChanged = true;
        }

        public void Think(Machine machine)
        {
            if (finished)
                return;

            var inventory = new HashSet<int>();

            foreach (var wo in
                CoreManager.Current.WorldFilter.GetInventory())
            {
                inventory.Add(wo.Id);
            }

            bool received = expectedItems.All(
                id => inventory.Contains(id));

            if (received)
            {
                finished = true;

                Util.WriteToDebugLog(
                    "[TrinketTrade] All expected items received.");

                itemBundle.SavePlayerData();

                machine.ChangeState(
                    new BotTrading_FinishedState(
                        itemBundle));

                return;
            }

            if (DateTime.UtcNow - started >
                TimeSpan.FromSeconds(15))
            {
                Fail(machine);
            }
        }

        private void Fail(Machine machine)
        {
            if (finished)
                return;

            finished = true;

            LogInventory("AFTER");

            var inventoryIds = new HashSet<int>();

            foreach (var wo in
                CoreManager.Current.WorldFilter.GetInventory())
            {
                inventoryIds.Add(wo.Id);
            }

            foreach (int id in expectedItems)
            {
                if (!inventoryIds.Contains(id))
                {
                    Util.WriteToDebugLog(
                        $"[TrinketTrade] Missing expected " +
                        $"ID=0x{id:X8}");
                }
            }

            CoreManager.Current.Actions.TradeEnd();

            itemBundle.SavePlayerData();

            ChatManager.Tell(
                itemBundle.GetOwner(),
                "Unable to confirm receipt of " +
                "crafting items. Tell me 'lostitems' " +
                "if I received any of yours.");

            machine.ChangeState(
                new BotTrading_TradeCancelledState(
                    itemBundle));
        }

        public void Exit(Machine machine)
        {
            CoreManager.Current.WorldFilter.ResetTrade -=
                WorldFilter_ResetTrade;

            CoreManager.Current.WorldFilter.AddTradeItem -=
                WorldFilter_AddTradeItem;
        }

        public ItemBundle GetItemBundle()
        {
            return itemBundle;
        }
        private void LogInventory(string stage)
        {
            Util.WriteToDebugLog(
                $"[TrinketTrade] Inventory {stage}:");

            foreach (var wo in
                CoreManager.Current.WorldFilter.GetInventory())
            {
                if (!ArmatureHelper.IsArmature(wo) &&
                    !expectedItems.Contains(wo.Id))
                {
                    continue;
                }

                Util.WriteToDebugLog(
                    $"[TrinketTrade] " +
                    $"ID=0x{wo.Id:X8}, " +
                    $"Name={wo.Name}, " +
                    $"Quantity={wo.Values(LongValueKey.StackCount, 1)}");
            }
        }
    }
}
