using Decal.Adapter;
using Decal.Adapter.Wrappers;
using DoThingsBot.Chat;
using DoThingsBot.Lib;
using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace DoThingsBot.FSM.States {
    public class BotTinkeringState : IBotState {
        public string Name { get => "BotTinkeringState"; }

        private Machine _machine;
        private Machine parentMachine;
        private bool IsRunning = false;
        private ItemBundle itemBundle;

        public BotTinkeringState(ItemBundle items) {
            itemBundle = items;
            itemBundle.playerData.jobType = "tinker";

            _machine = new Machine();
        }

        public void Enter(Machine machine) {
            parentMachine = machine;
            IsRunning = true;
            try {
                PostMessageTools.ClickNo();
            }
            catch (Exception e) { Util.LogException(e); }

            _machine.SetParentState(this.Name);
            _machine.ChangeState(new BotTinkering_UseBuffItemsState(itemBundle));
            _machine.Start();

            ChatManager.RaiseChatCommandEvent += new EventHandler<ChatCommandEventArgs>(ChatManager_ChatCommand);
        }

        public void Exit(Machine machine) {
            IsRunning = false;
            _machine.Stop();

            ChatManager.RaiseChatCommandEvent -= new EventHandler<ChatCommandEventArgs>(ChatManager_ChatCommand);
        }

        DateTime firstThought = DateTime.UtcNow;
        DateTime lastThought = DateTime.UtcNow;
        bool didFail = false;
        bool didCancel = false;

        void ChatManager_ChatCommand(object sender, ChatCommandEventArgs e) {
            try {
                if (JobSuspensionManager.HasSuspendedJob())
                    return;

                if (!string.Equals(
                        e.PlayerName,
                        itemBundle.GetOwner(),
                        StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }

                if (_machine.IsOrWillBeInState("BotTinkering_AwaitCommandState")) return;

                switch (e.Command) {
                    case "cancel":
                        didCancel = true;
                        ChatManager.Tell(itemBundle.GetOwner(), "Cancelling this tinkering session.");
                        itemBundle.SavePlayerData();
                        itemBundle.SetCraftMode(CraftMode.GiveBackItems);
                        parentMachine.ChangeState(new BotTradingState(itemBundle));
                        break;
                }
            }
            catch (Exception ex) { Util.LogException(ex); }
        }

        public void Think(Machine machine)
        {
            if (itemBundle.PendingRelogJob != null)
            {
                var job = itemBundle.PendingRelogJob;
                int delay = itemBundle.PendingRelogDelaySeconds;

                itemBundle.PendingRelogJob = null;

                // Unsubscribe the child state's chat listener.
                if (_machine.CurrentState != null)
                {
                    _machine.CurrentState.Exit(_machine);
                }

                _machine.Stop();

                // Transition the MAIN machine, not the
                // nested tinkering machine.
                machine.ChangeState(
                    new BotRelogJobState(
                        itemBundle,
                        job,
                        delay));

                return;
            }

            if (didCancel) return;

            if (itemBundle.CollectingAdditionalBuffItems)
            {
                firstThought = DateTime.UtcNow;
            }

            if (DateTime.UtcNow - firstThought > TimeSpan.FromSeconds(180)) {
                if (!didFail) {
                    didFail = true;
                    ChatManager.Tell(itemBundle.GetOwner(), "The tinkering request timed out, probably because something went wrong.");
                    _machine.ChangeState(new BotTinkering_CancelledState(itemBundle));
                }
                return;
            }

            if (DateTime.UtcNow - lastThought > TimeSpan.FromMilliseconds(200)) {
                lastThought = DateTime.UtcNow;
                if (itemBundle.CollectingAdditionalBuffItems &&
                    _machine.IsInState("BotTrading_TradeCancelledState"))
                {
                    itemBundle.CollectingAdditionalBuffItems = false;
                    itemBundle.TinkPlanApproved = false;

                    ChatManager.Tell(
                        itemBundle.GetOwner(),
                        "I couldn't collect your buff items. " +
                        "Returning to your tinkering request.");

                    _machine.ChangeState(
                        new BotTinkering_TrySuccessState(itemBundle));

                    return;
                }

                if (_machine.IsInState("BotTinkering_FinishedState")) {
                    if (itemBundle.GetItems().Count > 0) {
                        itemBundle.SetCraftMode(CraftMode.GiveBackItems);
                        machine.ChangeState(new BotTradingState(itemBundle));
                    }
                    else {
                        machine.ChangeState(new BotFinishState(itemBundle));
                    }
                    return;
                }
            }

            if (IsRunning) _machine.Think();
        }

        public ItemBundle GetItemBundle() {
            return itemBundle;
        }
    }
}
