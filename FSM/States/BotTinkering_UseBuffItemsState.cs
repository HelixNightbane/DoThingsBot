using System;
using System.Collections.Generic;
using System.Text;

using Decal.Adapter;
using Decal.Adapter.Wrappers;
using DoThingsBot.Chat;
using DoThingsBot.Lib;

namespace DoThingsBot.FSM.States
{
    public class BotTinkering_UseBuffItemsState : IBotState
    {
        public string Name { get => "BotTinkering_UseBuffItemsState"; }

        public ItemBundle itemBundle;
        public DateTime lastThought = DateTime.UtcNow;
        public DateTime firstThought = DateTime.UtcNow;

        public bool didUseRareAndNeedsConfirmation = false;
        public bool waitingOnUseConfirmation = false;

        private int usingItemId;
        private string usingItemName;
        private bool usingRare;

        private DateTime lastConfirmedRareAt =
            DateTime.MinValue;

        public BotTinkering_UseBuffItemsState(ItemBundle items)
        {
            itemBundle = items;
        }

        public void Enter(Machine machine)
        {
            try
            {
                if (!itemBundle.HasBuffItems())
                {
                    machine.ChangeState(
                        new BotTinkering_TrySuccessState(itemBundle));
                }
                else
                {
                    CoreManager.Current.ChatBoxMessage +=
                        Current_ChatBoxMessage;
                }
            }
            catch (Exception e)
            {
                Util.LogException(e);
            }
        }

        private void Current_ChatBoxMessage(
            object sender, ChatTextInterceptEventArgs e)
        {
            try
            {
                if (!waitingOnUseConfirmation || usingItemId == 0)
                    return;

                Util.WriteToDebugLog(
                    $"[BuffCheck] Color={e.Color}, " +
                    $"Expected='{usingItemName}', " +
                    $"Text='{e.Text}'");

                if (!string.IsNullOrEmpty(e.Text) &&
                    !string.IsNullOrEmpty(usingItemName) &&
                    e.Text.Contains("used the rare item") &&
                    e.Text.Contains(usingItemName))
                {

                    ConfirmBuffItemUsed("Rare chat confirmation");
                    return;
                }

                // Original confirmation for non-rare buff items.
                if (!usingRare && e.Color == 7 &&
                    !string.IsNullOrEmpty(e.Text) &&
                    !string.IsNullOrEmpty(usingItemName) &&
                    e.Text.Contains(usingItemName))
                {

                    ConfirmBuffItemUsed("Chat confirmation");
                }
            }
            catch (Exception ex)
            {
                Util.LogException(ex);
            }
        }
        private void ConfirmBuffItemUsed(string reason)
        {
            if (!waitingOnUseConfirmation || usingItemId == 0)
                return;

            Util.WriteToDebugLog(
                $"Used: {usingItemName} ({usingItemId}) - {reason}");
            
            if (usingRare)
            {
                lastConfirmedRareAt = DateTime.UtcNow;
            }

            firstThought = DateTime.UtcNow;
            itemBundle.RemoveItem(usingItemId);

            usingItemId = 0;
            usingItemName = null;

            didUseRareAndNeedsConfirmation = false;
            waitingOnUseConfirmation = false;
        }
        public void Exit(Machine machine)
        {
            try
            {
                CoreManager.Current.ChatBoxMessage -=
                    Current_ChatBoxMessage;
            }
            catch (Exception e)
            {
                Util.LogException(e);
            }
        }

        public void Think(Machine machine)
        {
            if (DateTime.UtcNow - lastThought <=
                TimeSpan.FromSeconds(1))
            {
                return;
            }

            lastThought = DateTime.UtcNow;

            if (DateTime.UtcNow - firstThought >
                TimeSpan.FromSeconds(15))
            {

                machine.ChangeState(
                    new BotTinkering_FinishedState(itemBundle));

                Chat.ChatManager.Tell(
                    itemBundle.GetOwner(),
                    "Something went wrong using the buff items.");

                return;
            }

            if (didUseRareAndNeedsConfirmation)
            {
                didUseRareAndNeedsConfirmation = false;

                PostMessageTools.ClickYes();

                Util.WriteToDebugLog(
                    "Clicking yes to confirm rare usage.");

                return;
            }

            if (CoreManager.Current.Actions.BusyState != 0 ||
                waitingOnUseConfirmation ||
                Globals.DoThingsBot.HasTradeOpen())
            {
                return;
            }

            var usableBuffItems = itemBundle.GetBuffItems().FindAll(id =>
            {
                var item = CoreManager.Current.WorldFilter[id];

                return item != null &&
                       item.Id != 0 &&
                       Util.CanUseBuffItem(item);
            });

            if (usableBuffItems.Count > 0)
            {
                var itemId = usableBuffItems[0];
                var wo = CoreManager.Current.WorldFilter[itemId];

                if (wo == null || wo.Id == 0)
                {
                    Util.WriteToDebugLog(
                        $"Invalid buff item in bundle: {itemId}");

                    itemBundle.RemoveItem(itemId);
                    return;
                }

                if (Util.IsRare(wo))
                {
                    int remaining =
                        (int)Spells.GetTimeUntilCanUseRareAgain();

                    // Also account for a rare that was just confirmed,
                    // in case its enchantment hasn't appeared yet.
                    if (lastConfirmedRareAt != DateTime.MinValue)
                    {
                        int elapsed = (int)(
                            DateTime.UtcNow - lastConfirmedRareAt
                        ).TotalSeconds;

                        remaining = Math.Max(
                            remaining,
                            180 - elapsed);
                    }

                    // The completed relog already waited for this rare.
                    // Allow one attempt rather than relogging indefinitely
                    // if the client-side enchantment timer is stale.
                    if (itemBundle.RareReloggedForItemId == itemId)
                    {
                        itemBundle.RareReloggedForItemId = 0;

                        Util.WriteToDebugLog(
                            "[RareLayering] Attempting rare after relog.");
                    }
                    else if (remaining > 0)
                    {
                        int delay = remaining + 5;

                        try
                        {
                            var job = JobSuspensionManager.Prepare(
                                itemBundle,
                                Name,
                                delay,
                                itemId);

                            itemBundle.PendingRelogJob = job;
                            itemBundle.PendingRelogDelaySeconds = delay;

                            return;
                        }
                        catch (Exception ex)
                        {
                            Util.LogException(ex);

                            ChatManager.Tell(
                                itemBundle.GetOwner(),
                                "I couldn't safely schedule a relog. " +
                                "I will return your remaining items.");

                            machine.ChangeState(
                                new BotTinkering_FinishedState(
                                    itemBundle));

                            return;
                        }
                    }
                }

                // Cache properties BEFORE consuming the item.
                usingItemId = itemId;
                usingItemName = wo.Name;

                usingRare = Util.IsRare(wo);

                if (string.IsNullOrEmpty(usingItemName))
                {
                    Util.WriteToDebugLog(
                        $"Could not resolve buff item name: {itemId}");

                    usingItemId = 0;
                    usingItemName = null;
                    return;
                }

                didUseRareAndNeedsConfirmation =
                    Util.IsRare(wo) &&
                    (uint)(Globals.Core.CharacterFilter
                        .CharacterOptionFlags & 0x40000) != 0;

                waitingOnUseConfirmation = true;

                Util.WriteToDebugLog(
                    $"Using buff item: {usingItemName} ({usingItemId})");

                CoreManager.Current.Actions.UseItem(itemId, 0);

                return;
            }

            if (itemBundle.GetSalvages().Count == 0)
            {
                machine.ChangeState(
                    new BotTinkering_FinishedState(itemBundle));

                Chat.ChatManager.Tell(
                    itemBundle.GetOwner(),
                    "Thanks for the buffs!");
            }
            else
            {
                machine.ChangeState(
                    new BotTinkering_TrySuccessState(itemBundle));
            }
        }

        public ItemBundle GetItemBundle()
        {
            return itemBundle;
        }
    }
}