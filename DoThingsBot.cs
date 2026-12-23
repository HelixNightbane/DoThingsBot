using DoThingsBot.Navigation;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Decal.Adapter;
using Decal.Adapter.Wrappers;
using DoThingsBot;
using DoThingsBot.Chat;
using DoThingsBot.FSM;
using DoThingsBot.FSM.States;
using System.Reflection;
using System.Diagnostics;
using DoThingsBot.Lib;
using DoThingsBot.Lib.Recipes;
using System.Xml;
using System.Linq;
using System.Reflection.Emit;
using static DoThingsBot.Config;
using DoThingsBot.Accounts;
using DoThingsBot.Navigation;

namespace DoThingsBot {
    public class DoThingsBot {
        public bool isRunning = false;
        public DateTime botStartedAt = DateTime.MinValue;
        
        public Chat.ChatManager _chatManager;
        internal RecallManager Recalls { get; }

        public Machine _machine;
        private string activeAccountJobId;


        public struct PlayerCommand {
            public string PlayerName;
            public string Command;

            public PlayerCommand(string name, string cmd) {
                PlayerName = name;
                Command = cmd;
            }
        }

        public List<PlayerCommand> queue = new List<PlayerCommand>();

        public ItemBundle currentItemBundle;

        public bool hasTradeOpen = false;
        public int tradePartnerId = 0;
        private DateTime nextComponentScanAt = DateTime.UtcNow.AddSeconds(5);
        internal PortalNavigator PortalTravel { get; }

        private enum DoThingType {
            Tinker
        }

        public DoThingsBot() {
            _chatManager = new Chat.ChatManager();
            _machine = new Machine();
            Recalls = new RecallManager();
            PortalTravel = new PortalNavigator();

            CoreManager.Current.RenderFrame += new EventHandler<EventArgs>(Current_RenderFrame);
            CoreManager.Current.WorldFilter.EnterTrade += WorldFilter_EnterTrade;
            CoreManager.Current.WorldFilter.EndTrade += WorldFilter_EndTrade;
        }

        private void WorldFilter_EnterTrade(object sender, EnterTradeEventArgs e) {
            try {
                hasTradeOpen = true;
                tradePartnerId = e.TradeeId == Globals.Core.CharacterFilter.Id ? e.TraderId : e.TradeeId;
            }
            catch (Exception ex) { Util.LogException(ex); }
        }

        private void WorldFilter_EndTrade(object sender, EndTradeEventArgs e) {
            try {
                hasTradeOpen = false;
                tradePartnerId = 0;
            }
            catch (Exception ex) { Util.LogException(ex); }
        }

        public void Start() {
            if (!CheckSettings()) {
                ServiceSettings.BotEnabled = false;
                return;
            }

            LoadQueue();

            Globals.Stats = new Stats.Stats();

            Recipes.Init();

            Util.WriteToChat($"DoThingsBot Started");

            CoreManager.Current.Actions.FaceHeading(Config.Bot.DefaultHeading.Value, true);

            isRunning = true;
            botStartedAt = DateTime.UtcNow;
            _machine.Start();

            _machine.ChangeState(new BotIdleState());

            if (Config.Announcements.Enabled.Value == true) {
                if (!string.IsNullOrEmpty(Config.Announcements.StartupMessage.Value)) {
                    ChatManager.AddSpamToChatBox(Config.Announcements.StartupMessage.Value);
                }
            }

            ChatManager.ResetAnnouncementTimer();
            ChatManager.RaiseChatCommandEvent += new EventHandler<ChatCommandEventArgs>(ChatManager_ChatCommand);
        }

        internal bool HasTradeOpen() {
            return hasTradeOpen;
        }

        internal int GetTradePartner() {
            return tradePartnerId;
        }

        private bool CheckSettings() {
            if ((ServiceSettings.TinkeringEnabled || ServiceSettings.CraftingEnabled) && (Globals.Core.CharacterFilter.CharacterOptions & 0x80000000) == 0) {
                Util.WriteToChat("Error: You must enable the UseCraftSuccessDialog setting!");
                return false;
            }

            return true;
        }

        public void Stop() {

            MovementController.Stop();

            if (!isRunning)
                return;

            Globals.Stats.globalStats.Save();

            Util.WriteToChat("DoThingsBot stopped");

            ChatManager.RaiseChatCommandEvent -= new EventHandler<ChatCommandEventArgs>(ChatManager_ChatCommand);
            
            PortalTravel?.Cancel();

            _machine.Stop();
            queue.Clear();
            isRunning = false;

        }

        private bool disposed;

        public void Dispose() {

            MovementController.Stop();

            CoreManager.Current.RenderFrame -= new EventHandler<EventArgs>(Current_RenderFrame);
            CoreManager.Current.WorldFilter.EnterTrade -= WorldFilter_EnterTrade;

            CoreManager.Current.WorldFilter.EndTrade -= WorldFilter_EndTrade;

            if (_chatManager != null)
            {
                _chatManager.Dispose();
            }

            PortalTravel?.Dispose();
            Recalls?.Dispose();

            Dispose(true);  

            // Use SupressFinalize in case a subclass
            // of this type implements a finalizer.
            GC.SuppressFinalize(this);
        }

        protected virtual void Dispose(bool disposing) {
            // If you need thread safety, use a lock around these 
            // operations, as well as in your methods that use the resource.
            if (!disposed) {
                if (disposing) {
                    //Remove the view
                    if (_machine != null)
                        _machine.Dispose();
                }

                // Indicate that the instance has been disposed.
                disposed = true;
            }
        }

        public bool IsLoggedIn = false;

        DateTime lastThought = DateTime.MinValue;

        void Current_RenderFrame(object sender, EventArgs e)
        {
            try
            {
                if (!IsLoggedIn)
                    return;

                if (DateTime.UtcNow - lastThought <
                    TimeSpan.FromMilliseconds(50))
                    return;

                lastThought = DateTime.UtcNow;

                // FSM-owned travel.
                // The active bot state is responsible for updating travel.
                if (TravelController.IsActive &&
                    TravelController.Owner == TravelOwner.Bot)
                {
                    if (!ServiceSettings.BotEnabled ||
                        !isRunning ||
                        HasTradeOpen() ||
                        LoginManager.HasPendingLogin())
                    {
                        TravelController.Cancel();
                    }
                    else
                    {
                        Think();
                        return;
                    }
                }

                // Manual named destination travel.
                if (TravelController.IsActive)
                {
                    if (ServiceSettings.BotEnabled ||
                        isRunning ||
                        HasTradeOpen() ||
                        LoginManager.HasPendingLogin())
                    {
                        TravelController.Cancel();
                    }
                    else
                    {
                        TravelController.Update();
                        return;
                    }
                }

                // Standalone NavMesh navigation.
                if (NavMeshNavigation.IsActive)
                {
                    if (ServiceSettings.BotEnabled ||
                        isRunning ||
                        HasTradeOpen() ||
                        LoginManager.HasPendingLogin())
                    {
                        NavMeshNavigation.Stop(
                            "Normal bot activity is resuming.");
                    }
                    else
                    {
                        NavMeshNavigation.Update();
                        return;
                    }
                }

                // Standalone recall and portal travel.
                Recalls.Update();
                PortalTravel.Update();

                if (Recalls.IsActive || PortalTravel.IsActive)
                    return;

                Think();
                RefreshComponentSnapshotIfDue();
            }
            catch (Exception ex)
            {
                Util.LogException(ex);
            }
        }

        void ChatManager_ChatCommand(object sender, ChatCommandEventArgs e) {
            try {
                if (!IsLoggedIn) return;

                //Util.WriteToChat(String.Format("Got command: '{0}' from '{1}' args: '{2}'", e.Command, e.PlayerName, e.Arguments));
                ProcessCommand(e, false);
            }
            catch (Exception ex) { Util.LogException(ex); }
        }
        
        private static bool IsSubProfile(String s) {
            var profile = Buffs.Buffs.GetProfile(s);
            if (profile == null) return true;
            if (s.ToLower().StartsWith("_")) return true;
            if (profile.IsAutoGenerated()) return true;

            return false;
        }

        void ProcessCommand(ChatCommandEventArgs e, bool skipQueue) {
            if (!_machine.IsRunning) {
                return;
            }

            Util.WriteToChat($"cnd:{e.Command} p:{e.PlayerName} a:{e.Arguments}");

            if (string.IsNullOrEmpty(e.Command)) return;

            if (!skipQueue && AccountReceptionist.IsEnabled)
            {
                try
                {
                    if (AccountReceptionist.TryHandle(
                        e.PlayerName,
                        e.Command,
                        e.Arguments))
                    {
                        return;
                    }
                }
                catch (Exception ex)
                {
                    Util.LogException(ex);

                    ChatManager.Tell(
                        e.PlayerName,
                        "Unable to process the account request.");

                    return;
                }
            }

            if (JobSuspensionManager.HasSuspendedJob())
            {
                ChatManager.Tell(
                    e.PlayerName,
                    "I am currently restoring a suspended job. " +
                    "Please try again shortly.");

                return;
            }

            if (_machine.IsInState("BotIdleState") &&
                !_machine.IsStrictlyIdle())
            {
                ChatManager.Tell(
                    e.PlayerName,
                    "I am starting another job. Please try again.");

                return;
            }

            if (_machine.IsInState("BotTradingState"))
            {
                int selectionNumber;

                if (e.Command == "select" ||
                    e.Command == "skip" ||
                    e.Command == "restart" ||
                    e.Command == "continue" ||
                    int.TryParse(e.Command, out selectionNumber))
                {
                    return;
                }
            }
            if (_machine.IsInState("BotTrinket_AwaitCommandState"))
            {
                switch (e.Command)
                {
                    case "retry":
                    case "details":
                    case "whatif":
                    case "go":
                    case "cancel":
                        return;
                }
            }

            if (_machine.IsInState("BotTrinket_ExecuteState"))
            {
                if (e.Command == "cancel")
                    return;
            }


            switch (e.Command) {

                case "help":
                    Globals.Stats.AddPlayerCommandIssued(e.PlayerName, e.Command);
                    PrintHelpMessage(e.PlayerName, e.Arguments);
                    break;

                case "about":
                    Globals.Stats.AddPlayerCommandIssued(e.PlayerName, e.Command);
                    PrintAboutMessage(e.PlayerName, e.Arguments);
                    break;

                case "version":
                    Globals.Stats.AddPlayerCommandIssued(e.PlayerName, e.Command);
                    PrintAboutMessage(e.PlayerName, e.Arguments);
                    break;

                case "reset":
                    if (!Config.Bot.EnableResetCommand.Value) {
                        ChatManager.Tell(e.PlayerName, "My reset command is disabled, sorry!");
                        return;
                    }
                    Globals.Stats.AddPlayerCommandIssued(e.PlayerName, e.Command);
                    ChatManager.Say("I am restarting.");
                    Stop();
                    PostMessageTools.SendAltF4();
                    break;

                case "recipe":
                    if (!ServiceSettings.CraftingEnabled) {
                        ChatManager.Tell(e.PlayerName, "My crafting bot functionality is currently disabled, sorry!");
                        return;
                    }
                    Globals.Stats.AddPlayerCommandIssued(e.PlayerName, e.Command);
                    PrintRecipeDetails(e.PlayerName, e.Arguments);
                    break;

                case "tool":
                    if (!ServiceSettings.CraftingEnabled) {
                        ChatManager.Tell(e.PlayerName, "My crafting bot functionality is currently disabled, sorry!");
                        return;
                    }
                    Globals.Stats.AddPlayerCommandIssued(e.PlayerName, e.Command);
                    PrintToolDetails(e.PlayerName, e.Arguments);
                    break;

                case "recipes":
                    if (!ServiceSettings.CraftingEnabled) {
                        ChatManager.Tell(e.PlayerName, "My crafting bot functionality is currently disabled, sorry!");
                        return;
                    }
                    Globals.Stats.AddPlayerCommandIssued(e.PlayerName, e.Command);
                    var message = $"I can make {Recipes.recipes.Count} recipes: ";

                    var names = new List<string>();

                    foreach (var recipe in Recipes.recipes) {
                        names.Add(recipe.name);
                    }

                    names.Sort();

                    foreach (var name in names) {
                        if (message.Length + name.Length + 2 > 230) {
                            ChatManager.Tell(e.PlayerName, message);
                            message = "";
                        }

                        message += $"{name}, ";
                    }

                    if (message.Length > 0) ChatManager.Tell(e.PlayerName, message);

                    ChatManager.Tell(e.PlayerName, "For more information about a recipe, tell me 'recipe Wedding Cake'");

                    break;

                case "message":
                    Globals.Stats.AddPlayerCommandIssued(e.PlayerName, e.Command);
                    break;

                case "forcebuff":
                    if ((_machine.IsOrWillBeInState("BotIdleState") || skipQueue) && e.PlayerName == CoreManager.Current.CharacterFilter.Name) {
                        var itemBundle = new ItemBundle();
                        itemBundle.SetForceBuffMode(true);
                        Globals.Stats.AddPlayerCommandIssued(e.PlayerName, e.Command);
                        _machine.ChangeState(new BotStartState(itemBundle));
                    }
                    break;

                //case "skills":
                //    if (_machine.IsOrWillBeInState("BotIdleState") || skipQueue) {
                //        var itemBundle = new ItemBundle(e.PlayerName);
                //        currentItemBundle = itemBundle;

                //        itemBundle.SetEquipMode(EquipMode.Tinker);
                //        itemBundle.SetCraftMode(CraftMode.CheckSkills);
                //        Globals.Stats.AddPlayerCommandIssued(e.PlayerName, e.Command);
                //        _machine.ChangeState(new BotStartState(itemBundle));
                //    }
                //    else {
                //        AddToQueue(e.PlayerName, "skills");
                //    }
                //    break;

                case "whereto":
                    if (!ServiceSettings.PortalsEnabled) {
                        ChatManager.Tell(e.PlayerName, "My portal bot functionality is currently disabled, sorry!");
                        return;
                    }

                    RespondToWhereTo(e.PlayerName, e.Arguments);

                    break;

                case "remove":
                    Globals.Stats.AddPlayerCommandIssued(e.PlayerName, e.Command);
                    RemoveFromQueue(e.PlayerName);
                    break;

                case "primary":
                    if (!ServiceSettings.PortalsEnabled) {
                        ChatManager.Tell(e.PlayerName, "My portal bot functionality is currently disabled, sorry!");
                        return;
                    }

                    if (_machine.IsOrWillBeInState("BotIdleState") || skipQueue) {
                        var itemBundle = new ItemBundle(e.PlayerName);
                        currentItemBundle = itemBundle;
                        Globals.Stats.AddPlayerCommandIssued(e.PlayerName, e.Command);

                        itemBundle.SetEquipMode(EquipMode.SummonPortal);
                        itemBundle.SetCraftMode(CraftMode.PrimaryPortal);
                        _machine.ChangeState(new BotStartState(itemBundle));
                    }
                    else {
                        AddToQueue(e.PlayerName, "primary");
                    }
                    break;

                case "secondary":
                    if (!ServiceSettings.PortalsEnabled) {
                        ChatManager.Tell(e.PlayerName, "My portal bot functionality is currently disabled, sorry!");
                        return;
                    }

                    if (_machine.IsOrWillBeInState("BotIdleState") || skipQueue) {
                        var itemBundle = new ItemBundle(e.PlayerName);
                        currentItemBundle = itemBundle;
                        Globals.Stats.AddPlayerCommandIssued(e.PlayerName, e.Command);

                        itemBundle.SetEquipMode(EquipMode.SummonPortal);
                        itemBundle.SetCraftMode(CraftMode.SecondaryPortal);
                        _machine.ChangeState(new BotStartState(itemBundle));
                    }
                    else {
                        AddToQueue(e.PlayerName, "secondary");
                    }
                    break;

                case "trinket":
                    if (!ServiceSettings.TinkeringEnabled)
                    {
                        ChatManager.Tell(
                            e.PlayerName,
                            "My trinket crafting functionality " +
                            "is currently disabled.");

                        return;
                    }

                    if (_machine.IsOrWillBeInState("BotIdleState") ||
                        skipQueue)
                    {
                        var itemBundle =
                            new ItemBundle(e.PlayerName);

                        itemBundle.SetCraftMode(
                            CraftMode.Trinket);

                        currentItemBundle = itemBundle;

                        Globals.Stats.AddPlayerCommandIssued(
                            e.PlayerName,
                            e.Command);

                        _machine.ChangeState(
                            new BotStartState(itemBundle));
                    }
                    else
                    {
                        AddToQueue(e.PlayerName, "trinket");
                    }

                    break;

                case "tinker":
                    if (!ServiceSettings.TinkeringEnabled) {
                        ChatManager.Tell(e.PlayerName, "My tinker bot functionality is currently disabled, sorry!");
                        return;
                    }
                    if (_machine.IsOrWillBeInState("BotIdleState") || skipQueue) {
                        var itemBundle = new ItemBundle(e.PlayerName);
                        itemBundle.SetCraftMode(CraftMode.WeaponTinkering);
                        currentItemBundle = itemBundle;
                        Globals.Stats.AddPlayerCommandIssued(e.PlayerName, e.Command);

                        _machine.ChangeState(new BotStartState(itemBundle));
                    }
                    else {
                        AddToQueue(e.PlayerName, "tinker");
                    }
                    break;

                case "craft":
                    if (!ServiceSettings.CraftingEnabled) {
                        ChatManager.Tell(e.PlayerName, "My crafting bot functionality is currently disabled, sorry!");
                        return;
                    }

                    if (_machine.IsOrWillBeInState("BotIdleState") || skipQueue) {
                        var itemBundle = new ItemBundle(e.PlayerName);
                        itemBundle.SetCraftMode(CraftMode.Crafting);
                        currentItemBundle = itemBundle;
                        Globals.Stats.AddPlayerCommandIssued(e.PlayerName, e.Command);

                        _machine.ChangeState(new BotStartState(itemBundle));
                    }
                    else {
                        AddToQueue(e.PlayerName, "craft");
                    }
                    break;

                case "brilliance":
                    if (!ServiceSettings.BrillianceEnabled)
                    {
                        ChatManager.Tell(e.PlayerName, "My Brilliance casting functionality is currently disabled, sorry!");
                        return;
                    }
                   
                    if (_machine.IsOrWillBeInState("BotIdleState") || skipQueue)
                    {
                        var itemBundle = new ItemBundle(e.PlayerName);
                        itemBundle.SetCraftMode(CraftMode.Brill);
                        currentItemBundle = itemBundle;
                        Globals.Stats.AddPlayerCommandIssued(e.PlayerName, e.Command);

                        _machine.ChangeState(new BotStartState(itemBundle));
                    }
                    else
                    {
                        AddToQueue(e.PlayerName, "brilliance");
                    }
                    break;
                
                case "brill":
                    if (!ServiceSettings.BrillianceEnabled)
                    {
                        ChatManager.Tell(e.PlayerName, "My Brilliance casting functionality is currently disabled, sorry!");
                        return;
                    }

                    if (_machine.IsOrWillBeInState("BotIdleState") || skipQueue)
                    {
                        var itemBundle = new ItemBundle(e.PlayerName);
                        itemBundle.SetCraftMode(CraftMode.Brill);
                        currentItemBundle = itemBundle;
                        Globals.Stats.AddPlayerCommandIssued(e.PlayerName, e.Command);

                        _machine.ChangeState(new BotStartState(itemBundle));
                    }
                    else
                    {
                        AddToQueue(e.PlayerName, "brilliance");
                    }
                    break;

                case "stock":
                    if (!ServiceSettings.StockEnabled)
                    {
                        ChatManager.Tell(e.PlayerName, "My Stock Bot functionality is currently disabled, sorry!");
                        return;
                    }

                    if (_machine.IsOrWillBeInState("BotIdleState") || skipQueue)
                    {
                        var itemBundle = new ItemBundle(e.PlayerName);
                        itemBundle.SetCraftMode(CraftMode.Stock);
                        currentItemBundle = itemBundle;
                        Globals.Stats.AddPlayerCommandIssued(e.PlayerName, e.Command);

                        _machine.ChangeState(new BotStartState(itemBundle));
                    }
                    else
                    {
                        AddToQueue(e.PlayerName, "stock");
                    }
                    break;

                case "lostitems":
                    if (_machine.IsOrWillBeInState("BotIdleState") || skipQueue) {
                        ItemBundle itemBundle = new ItemBundle(e.PlayerName);
                        currentItemBundle = itemBundle;
                        Globals.Stats.AddPlayerCommandIssued(e.PlayerName, e.Command);

                        if (itemBundle.GetStolenItems().Count <= 0) {
                            ChatManager.Tell(itemBundle.GetOwner(), "I don't think I have any of your items.  If you think this is an error, leave me a message.");
                        }
                        else {
                            itemBundle.SetCraftMode(CraftMode.GiveBackItems);
                            _machine.ChangeState(new BotTradingState(itemBundle));
                        }
                    }
                    else {
                        AddToQueue(e.PlayerName, "lostitems");
                    }
                    break;

                case "go":
                    break;

                case "cancel":
                    break;

                case "stats":
                    Globals.Stats.AddPlayerCommandIssued(e.PlayerName, e.Command);

                    if (!string.IsNullOrEmpty(e.Arguments) && e.Arguments.Trim() == "global") {
                        ChatManager.Tell(e.PlayerName, Globals.Stats.GetGlobalStatsMessage());
                    }
                    else {
                        ChatManager.Tell(e.PlayerName, Globals.Stats.GetCharacterStatsMessage(e.PlayerName));
                    }

                    break;

                case "comps":
                    List<string> comps = new List<string>();

                    foreach (var comp in ComponentManager.trackedComponents) {
                        comps.Add(string.Format("{0}: {1}", comp.Name, comp.Count()));
                    }

                    var gems = Config.Portals.GetUniqueGemNames();

                    foreach (var gem in gems)
                    {
                        var count =
                            AccountPortalGemInventory.GetActiveCount(gem);

                        comps.Add($"{gem}: {count}");
                    }

                    ChatManager.Tell(e.PlayerName, string.Format("My component levels: {0}", string.Join(", ", comps.ToArray())));
                    break;

                case "profiles":
                    if (!ServiceSettings.BuffingEnabled) {
                        ChatManager.Tell(e.PlayerName, "My buff bot functionality is currently disabled, sorry!");
                        return;
                    }

                    Globals.Stats.AddPlayerCommandIssued(e.PlayerName, e.Command);

                    var profiles = new List<string>(Buffs.Buffs.profiles.Keys);

                    profiles.RemoveAll(IsSubProfile);

                    var msg = "I support these buff profiles: " + string.Join(", ", profiles.ToArray()) + ".";

                    if (Config.BuffBot.EnableSingleBuffs.Value) {
                        msg += " Singles spells like 'focus warmagic' are also supported.";
                    }

                    Util.WriteToChat(msg);

                    ChatManager.Tell(e.PlayerName, msg);

                    if (Config.BuffBot.EnableTreeStatsBuffs.Value) {
                        ChatManager.Tell(e.PlayerName, "You can tell me 'buff' and I will buff you based on your TreeStats profile.");
                    }

                    break;

                case "buff":
                    if (!ServiceSettings.BuffingEnabled)
                    {
                        ChatManager.Tell(e.PlayerName, "My buff bot functionality is currently disabled, sorry!");
                        return;
                    }
                    if (!Config.BuffBot.EnableTreeStatsBuffs.Value) {
                        ChatManager.Tell(e.PlayerName, "My TreeStats buffing profile functionality is currently disabled, sorry!");
                        return;
                    }
                    if (_machine.IsOrWillBeInState("BotIdleState") || skipQueue) {
                        ItemBundle itemBundle = new ItemBundle(e.PlayerName);
                        currentItemBundle = itemBundle;
                        itemBundle.SetCraftMode(CraftMode.Buff);
                        itemBundle.SetEquipMode(EquipMode.Buff);
                        itemBundle.SetBuffProfiles("treestats");

                        Globals.Stats.AddPlayerCommandIssued(e.PlayerName, e.Command);

                        _machine.ChangeState(new BotStartState(itemBundle));
                    }
                    else {
                        AddToQueue(e.PlayerName, "buff");
                    }
                    break;

                case "rations":
                    if (!Config.Bot.HasInfiniteRations()) {
                        ChatManager.Tell(e.PlayerName, "Sorry, I don't have any infinite rations.");
                        return;
                    }
                    if (_machine.IsOrWillBeInState("BotIdleState") || skipQueue) {
                        ItemBundle itemBundle = new ItemBundle(e.PlayerName);
                        currentItemBundle = itemBundle;
                        itemBundle.SetCraftMode(CraftMode.InfiniteRations);
                        itemBundle.SetEquipMode(EquipMode.Idle);

                        Globals.Stats.AddPlayerCommandIssued(e.PlayerName, e.Command);

                        _machine.ChangeState(new BotStartState(itemBundle));
                    }
                    else {
                        AddToQueue(e.PlayerName, "rations");
                    }
                    break;

                case "leather":
                    if (!Config.Bot.HasInfiniteLeather()) {
                        ChatManager.Tell(e.PlayerName, "Sorry, I don't have any infinite leather.");
                        return;
                    }
                    if (_machine.IsOrWillBeInState("BotIdleState") || skipQueue) {
                        ItemBundle itemBundle = new ItemBundle(e.PlayerName);
                        currentItemBundle = itemBundle;
                        itemBundle.SetCraftMode(CraftMode.InfiniteLeather);
                        itemBundle.SetEquipMode(EquipMode.Idle);

                        Globals.Stats.AddPlayerCommandIssued(e.PlayerName, e.Command);

                        _machine.ChangeState(new BotStartState(itemBundle));
                    }
                    else {
                        AddToQueue(e.PlayerName, "leather");
                    }
                    break;

                case "dye":
                    if (!Config.Bot.HasInfiniteDyes()) {
                        ChatManager.Tell(e.PlayerName, "Sorry, I don't have any infinite dyes.");
                        return;
                    }
                    if (_machine.IsOrWillBeInState("BotIdleState") || skipQueue) {
                        ItemBundle itemBundle = new ItemBundle(e.PlayerName);
                        currentItemBundle = itemBundle;
                        itemBundle.SetCraftMode(CraftMode.InfiniteDye);
                        itemBundle.SetEquipMode(EquipMode.Idle);

                        Globals.Stats.AddPlayerCommandIssued(e.PlayerName, e.Command);

                        _machine.ChangeState(new BotStartState(itemBundle));
                    }
                    else {
                        AddToQueue(e.PlayerName, "dye");
                    }
                    break;


                default:
                    // check for buff command
                    var allBuffProfiles = Buffs.Buffs.GetAllProfileCommands();

                    if (allBuffProfiles.Contains(e.Command)) {
                        if (!ServiceSettings.BuffingEnabled) {
                            ChatManager.Tell(e.PlayerName, "My Buff Bot functionality is currently disabled, sorry!");
                            return;
                        }

                        var commands = e.Command;
                        if (!string.IsNullOrEmpty(e.Arguments)) {
                            commands += " " + e.Arguments;
                        }

                        if (_machine.IsOrWillBeInState("BotIdleState") || skipQueue) {
                            ItemBundle itemBundle = new ItemBundle(e.PlayerName);
                            currentItemBundle = itemBundle;
                            itemBundle.SetCraftMode(CraftMode.Buff);
                            itemBundle.SetEquipMode(EquipMode.Buff);
                            itemBundle.SetBuffProfiles(commands);

                            foreach (var command in commands.Split(' ')) {
                                if (allBuffProfiles.Contains(command)) {
                                    Globals.Stats.AddPlayerCommandIssued(e.PlayerName, command);
                                }
                            }

                            _machine.ChangeState(new BotStartState(itemBundle));
                        }
                        else {
                            AddToQueue(e.PlayerName, commands);
                        }
                        return;
                    }

                    // portal alternative (extra) commands
                    if (e.Command == CharacterPortalConfiguration.Active.PrimaryPortalCommand || e.Command == CharacterPortalConfiguration.Active.SecondaryPortalCommand) {
                        if (!ServiceSettings.PortalsEnabled) {
                            ChatManager.Tell(e.PlayerName, "My portal bot functionality is currently disabled, sorry!");
                            return;
                        }

                        if (_machine.IsOrWillBeInState("BotIdleState") || skipQueue) {
                            var itemBundle = new ItemBundle(e.PlayerName);
                            currentItemBundle = itemBundle;
                            Globals.Stats.AddPlayerCommandIssued(e.PlayerName, e.Command);

                            CraftMode portalMode;

                            if (e.Command == CharacterPortalConfiguration.Active.PrimaryPortalCommand) {
                                portalMode = CraftMode.PrimaryPortal;
                            }
                            else {
                                portalMode = CraftMode.SecondaryPortal;
                            }

                            itemBundle.SetEquipMode(EquipMode.SummonPortal);
                            itemBundle.SetCraftMode(portalMode);
                            _machine.ChangeState(new BotStartState(itemBundle));
                        }
                        else {
                            AddToQueue(e.PlayerName, e.Command);
                        }
                        return;
                    }

                    // portal gem commands
                    if (Config.Portals.PortalGemCommands().ContainsKey(e.Command)) {
                        if (!ServiceSettings.PortalsEnabled) {
                            ChatManager.Tell(e.PlayerName, "My Portal Bot functionality is currently disabled, sorry!");
                            return;
                        }
                        if (_machine.IsOrWillBeInState("BotIdleState") || skipQueue) {
                            var itemBundle = new ItemBundle(e.PlayerName);
                            currentItemBundle = itemBundle;
                            Globals.Stats.AddPlayerCommandIssued(e.PlayerName, e.Command);

                            itemBundle.SetEquipMode(EquipMode.Idle);
                            itemBundle.SetCraftMode(CraftMode.PortalGem);
                            itemBundle.SetPortalCommand(e.Command);

                            _machine.ChangeState(new BotStartState(itemBundle));
                        }
                        else {
                            AddToQueue(e.PlayerName, e.Command);
                        }
                        return;
                    }
                    
                    if (Config.Bot.RespondToUnknownCommands.Value == true) {
                        if (!_machine.IsOrWillBeInState("BotIdleState") && currentItemBundle != null && currentItemBundle.GetOwner() == e.PlayerName)
                            return;

                        ChatManager.Tell(e.PlayerName, "Sorry, I'm a bot and do not understand that command.  Please tell me \"help\" for a list of available commands.");
                    }
                    break;
            }
        }

        internal bool HasBuffingJobInQueue() {
            foreach (var qi in queue) {
                if (IsBuffingJob(qi)) return true;
            }

            return false;
        }

        internal bool HasTinkeringJobInQueue() {
            foreach (var qi in queue) {
                if (IsTinkeringJob(qi)) return true;
            }

            return false;
        }

        internal bool HasLostItemsJobInQueue() {
            foreach (var qi in queue) {
                if (IsLostItemJob(qi)) return true;
            }

            return false;
        }

        internal bool IsBuffingJob(PlayerCommand command) {
            var allBuffProfiles = Buffs.Buffs.GetAllProfileCommands();

            if (command.Command.StartsWith("buff")) return true;
            if (allBuffProfiles.Contains(command.Command.Split(' ')[0])) return true;

            return false;
        }

        internal bool IsTinkeringJob(PlayerCommand command) {
            return command.Command.StartsWith("tinker");
        }

        internal bool IsLostItemJob(PlayerCommand command) {
            return command.Command.StartsWith("lostitems");
        }

        private void PrintToolDetails(string playerName, string arguments) {
            var toolLocation = Recipes.GetToolLocation(arguments);

            if (String.IsNullOrEmpty(toolLocation)) {
                ChatManager.Tell(playerName, $"Unable to find a tool with the name '{arguments}'");
            }
            else {
                ChatManager.Tell(playerName, $"{arguments} {toolLocation}");
            }
        }

        private void PrintRecipeDetails(string playerName, string arguments) {
            var recipe = Recipes.FindByName(arguments);

            if (recipe == null) {
                ChatManager.Tell(playerName, $"Unable to find a recipe with the name '{arguments}'");
            }
            else {
                ChatManager.Tell(playerName, recipe.summary());
            }
        }

        internal void RespondToWhereTo(string playerName, string arguments="") {
            if (!ServiceSettings.PortalsEnabled)
            {
                return;
            }

            Globals.Stats.AddPlayerCommandIssued(playerName, "whereto");

            if (string.IsNullOrEmpty(arguments)) {
                ChatManager.Tell(playerName, String.Format("I am currently tied to {0} and {1}. '/t {2}, primary' for {0}. '/t {2}, secondary' for {1}",
                    CharacterPortalConfiguration.Active.PrimaryPortalLocation,
                    CharacterPortalConfiguration.Active.SecondaryPortalLocation,
                    CoreManager.Current.CharacterFilter.Name));

                var validPortalCommands = Config.Portals.GetValidPortalGemCommands();
                if (validPortalCommands.Length > 0) {
                    ChatManager.Tell(playerName, string.Format("I can also summon: {0}", string.Join(", ", validPortalCommands)));
                }
            }
            else {
                string willSummon = "";

                if (arguments == CharacterPortalConfiguration.Active.PrimaryPortalCommand) {
                    willSummon = CharacterPortalConfiguration.Active.PrimaryPortalLocation;
                }
                else if (arguments == CharacterPortalConfiguration.Active.SecondaryPortalCommand) {
                    willSummon = CharacterPortalConfiguration.Active.SecondaryPortalLocation;
                }
                else if (Config.Portals.PortalGemCommands().ContainsKey(arguments)) {
                    willSummon = Config.Portals.PortalGemCommands()[arguments].Name;
                }

                if (string.IsNullOrEmpty(willSummon)) {
                    ChatManager.Tell(playerName, string.Format("I don't know how to summon '{0}'", arguments));
                }
                else {
                    ChatManager.Tell(playerName, string.Format("If you '/t {0}, {1}' I will summon {2}",
                        Globals.Core.CharacterFilter.Name,
                        arguments,
                        willSummon));
                }
            }
        }

        void PrintHelpMessage(string playerName, string arguments) {

            switch (arguments) {
                case "tinker":
                    ChatManager.Tell(playerName, "tinker - Tinkers a loot generated item by adding salvage. Make sure you are standing nearby.");
                    break;

                case "lostitems":
                    ChatManager.Tell(playerName, "lostitems - I will check my inventory for any items you may have lost to me. Make sure you are standing nearby.");
                    break;

                case "message":
                    ChatManager.Tell(playerName, "message - Leave me a message. eg: /tell " + CoreManager.Current.CharacterFilter.Name + ", message I think your bot is broken.");
                    break;

                case "remove":
                    ChatManager.Tell(playerName, "remove - Remove yourself from the queue.");
                    break;

                //case "skills":
                //    ChatManager.Tell(playerName, "skills - I will tell you my current skill levels.");
                //    break;

                case "tool":
                    ChatManager.Tell(playerName, "tool [tool name] - I will tell where to find a tool.");
                    break;

                case "recipe":
                    ChatManager.Tell(playerName, "recipe [recipe name] - I will tell you information about a recipe.");
                    break;

                case "recipes":
                    ChatManager.Tell(playerName, "recipes - I will tell you all the recipes I know. Careful, there are a lot of them!");
                    break;

                case "reset":
                    ChatManager.Tell(playerName, "I will reset my client, in case I am stuck.");
                    break;

                case "whereto":
                    ChatManager.Tell(playerName, "whereto [location] - I will tell you where my portals are currently tied to, and what portal gems I can use.");
                    break;

                case "about":
                    ChatManager.Tell(playerName, "about - I will tell you about my software.");
                    break;

                case "stats":
                    ChatManager.Tell(playerName, "stats [global] - I will tell you some stats about yourself, or global stats about the bot.");
                    break;

                case "comps":
                    ChatManager.Tell(playerName, "comps - I will tell you my current component levels.");
                    break;

                case "buff":
                    ChatManager.Tell(playerName, "buff - I will automatically buff you based on your TreeStats profile.");
                    break;

                case "profiles":
                    ChatManager.Tell(playerName, "profiles - I will tell you what buff profiles I support.");
                    break;

                case "brilliance":
                    ChatManager.Tell(playerName, "brilliance - I will attempt to cast Brilliance on you.");
                    break;
                case "stock":
                    ChatManager.Tell(playerName, "stock - I will attempt to supply stocked items for use.");
                    break;
                default:
                    ChatManager.Tell(playerName, $"Hello! I am a DoThingsBot. You can issue me the following command profiles to get started:");

                    if (ServiceSettings.BuffingEnabled)
                    {
                        ChatManager.Tell(playerName, "'buff' for TreeStats profiles, or 'profiles' to see what buff profiles I support; ");
                    }
                    if (ServiceSettings.CraftingEnabled)
                    {
                        ChatManager.Tell(playerName, "'craft'; ");
                    }
                    if (ServiceSettings.PortalsEnabled)
                    {
                        ChatManager.Tell(playerName, "'whereto' to see where I can summon; ");
                    }
                    if (ServiceSettings.TinkeringEnabled)
                    {
                        ChatManager.Tell(playerName, "'tinker'; ");
                    }
                    if (ServiceSettings.BrillianceEnabled)
                    {
                        ChatManager.Tell(playerName, "'brill' to get extra Focus; ");
                    }
                    if (ServiceSettings.StockEnabled)
                    {
                        ChatManager.Tell(playerName, "'stock' to see what items I can restock you with; ");
                    }
                    ChatManager.Tell(playerName, $"additional commands: lostitems, message, about, stats, comps, recipes, recipe, tool, reset.");
                    ChatManager.Tell(playerName, "You can also try 'help [command]' to get more information about a specific command.");
                    DisplayInfinites(playerName);
                    break;

            }
        }

        private void DisplayInfinites(string playerName) {
            var message = "";
            if (Config.Bot.HasInfiniteLeather()) {
                message += "I have Infinite Leather! Tell me 'leather' and add your item to trade, and i'll add the leather to it. ";
            }
            if (Config.Bot.HasInfiniteRations()) {
                message += "I have infinite rations! Tell me 'rations' and I'll give you some. ";
            }
            if (Config.Bot.HasInfiniteDyes()) {
                var colors = string.Join(", ", Config.Bot.InfiniteDyeColors().ToArray());
                message += $"I have infinite dye ({colors})! Tell me 'dye' and I'll dye your stuff.";
            }
            if (message != "")
            {
                ChatManager.Tell(playerName, message);
            }
        }

        void PrintAboutMessage(string playerName, string arguments) {
            ChatManager.Tell(playerName, String.Format("I'm a Bot running DoThingsBot v{0}. - Download the plugin yourself at https://github.com/HelixNightbane/DoThingsBot .", Util.GetVersion()));
        }

        void RemoveFromQueue(string playerName, bool silent=false) {
            if (queue.Exists(x => x.Equals(playerName))) {
                int index = queue.FindIndex(x => x.Equals(playerName));
                queue.RemoveAt(index);

                if (!silent) ChatManager.Tell(playerName, "You have been removed from the queue");
            }
            else {
                if (!silent) ChatManager.Tell(playerName, "You aren't in line!");
            }

            SaveQueue();
        }

        public void AddToQueue(string command) {
            queue.Add(new PlayerCommand(CoreManager.Current.CharacterFilter.Name, command));

            SaveQueue();
        }

        public void AddToQueue(string playerName, string command, bool silent=false) {
            if (currentItemBundle != null && currentItemBundle.HasOwner() && currentItemBundle.GetOwner() == playerName) {
                if (!silent) ChatManager.Tell(playerName, "I am already helping you.  Please wait until you are finished before issuing more commands.");
                return;
            }

            foreach (PlayerCommand pc in queue) {
                if (pc.PlayerName == playerName) {
                    if (!silent) ChatManager.Tell(playerName, "You are already in line!");
                    return;
                }
            }

            if (_machine.IsOrWillBeInState("BotBuffingState")) {
                if (!silent) ChatManager.Tell(playerName, String.Format("I am currently buffing, but you have been added to the queue."));
            }
            else {
                if (!silent) ChatManager.Tell(playerName, String.Format("I am currently helping someone else, but you have been added to the queue.  There are currently {0} people ahead of you.", queue.Count + 1));
            }

            queue.Add(new PlayerCommand(playerName, command));

            SaveQueue();
        }

        private void SaveQueue() {
            try {
                XmlWriterSettings settings = new XmlWriterSettings();
                settings.Indent = true;
                settings.NewLineOnAttributes = true;

                XmlWriter writer = XmlWriter.Create(Path.Combine(Util.GetCharacterDataDirectory(), "queue.xml"), settings);

                writer.WriteStartElement("Queue");
                foreach (var item in queue) {
                    writer.WriteStartElement("Item");
                    writer.WriteAttributeString("PlayerName", null, item.PlayerName);
                    writer.WriteAttributeString("Command", null, item.Command);
                    writer.WriteEndElement();
                }
                writer.WriteEndElement();

                writer.Close();
                Util.WriteToChat($"Queue count: {queue.Count}");
            }
            catch (Exception ex) { Util.LogException(ex); }
        }

        private void LoadQueue() {
            try {
                if (!File.Exists(Path.Combine(Util.GetCharacterDataDirectory(), "queue.xml"))) return;

                XmlDocument doc = new XmlDocument();
                doc.Load(Path.Combine(Util.GetCharacterDataDirectory(), "queue.xml"));

                foreach (XmlNode node in doc.DocumentElement.ChildNodes) {
                    try {
                        if (node.Attributes["PlayerName"] != null && node.Attributes["PlayerName"].Value.Length > 0 && node.Attributes["Command"] != null && node.Attributes["Command"].Value.Length > 0) {
                            AddToQueue(node.Attributes["PlayerName"].Value, node.Attributes["Command"].Value, true);
                        }
                    }
                    catch (Exception ex) { Util.LogException(ex); }
                }
            }
            catch (Exception ex) { Util.LogException(ex); }
        }

        DateTime lastUpdatedUptime = DateTime.UtcNow;
        DateTime lastDequeue = DateTime.UtcNow;
        internal bool needsEquipmentCheck = true;

        void Think()
        {
            try
            {
                if (!IsLoggedIn)
                    return;

                // Start or stop the bot as needed.
                if (ServiceSettings.BotEnabled && !isRunning)
                {
                    Start();
                }
                else if (!ServiceSettings.BotEnabled && isRunning)
                {
                    Stop();
                }

                if (!isRunning)
                    return;

                // Safety checks.
                DangerousMonsterDetector.Think();

                // Resume suspended jobs before accepting new work.
                if (JobSuspensionManager.HasSuspendedJob() &&
                    _machine.IsInState("BotIdleState"))
                {
                    if (_machine.IsStrictlyIdle())
                    {
                        TryResumeSuspendedJob();
                    }

                    return;
                }

                // Process the local job queue.
                if (_machine.IsStrictlyIdle() &&
                    DateTime.UtcNow - lastDequeue >
                    TimeSpan.FromMilliseconds(1000))
                {
                    if (queue.Count > 0)
                    {
                        if (!HasPausedJobs() || !TryResumePausedJob())
                        {
                            lastDequeue = DateTime.UtcNow;

                            var job = queue[0];
                            var parts = job.Command.Split(' ');

                            var command = parts[0];

                            if (parts.Length == 1)
                            {
                                ProcessCommand(
                                    new ChatCommandEventArgs(
                                        job.PlayerName,
                                        command,
                                        job.Command),
                                    true);
                            }
                            else
                            {
                                var p2 = new List<string>(parts);
                                p2.RemoveAt(0);

                                var arguments = string.Join(" ", p2.ToArray());

                                ProcessCommand(
                                    new ChatCommandEventArgs(
                                        job.PlayerName,
                                        command,
                                        job.Command,
                                        arguments),
                                    true);
                            }

                            queue.RemoveAt(0);
                            SaveQueue();
                        }
                    }
                    else if (HasPausedJobs())
                    {
                        TryResumePausedJob();
                    }
                }

                // Chat and state machine processing.
                ChatManager.Think();

                _machine.Think();

                // Account-level job dispatching.
                AccountDispatcher.Think(
                    CanDispatchAccountJob(),
                    CanSwitchAccountCharacter(),
                    ExecuteAccountJob);

                // Background maintenance.
                Globals.Stats.Think();
                Globals.StatsView.Think();
                LostItems.Think();
            }
            catch (Exception ex)
            {
                Util.LogException(ex);
            }
        }

        private bool HasPausedJobs() {
            DirectoryInfo d = new DirectoryInfo(Util.GetResumablePlayersDataDirectory());
            FileInfo[] fileList = d.GetFiles("*.json");

            return fileList.Length > 0;
        }
        private DateTime lastSuspendedJobCheck = DateTime.MinValue;

        private void TryResumeSuspendedJob()
        {
            if (DateTime.UtcNow - lastSuspendedJobCheck <
                TimeSpan.FromSeconds(3))
            {
                return;
            }

            lastSuspendedJobCheck = DateTime.UtcNow;

            try
            {
                var job = JobSuspensionManager.Load();

                if (job == null)
                    return;

                if (LoginManager.HasPendingLogin())
                    return;

                if (DateTime.UtcNow < job.ResumeAfterUtc)
                    return;

                if (!string.Equals(
                        job.Character,
                        Globals.Core.CharacterFilter.Name,
                        StringComparison.OrdinalIgnoreCase) ||
                    !string.Equals(
                        job.Server,
                        Globals.Core.CharacterFilter.Server,
                        StringComparison.OrdinalIgnoreCase))
                {
                    Util.WriteToDebugLog(
                        "[JobSuspension] Wrong character or server.");

                    return;
                }

                if (job.ResumeState !=
                    "BotTinkering_UseBuffItemsState")
                {
                    Util.WriteToDebugLog(
                        "[JobSuspension] Unsupported resume state.");

                    return;
                }

                if (!JobSuspensionManager.OwnsAllItems(
                        job.ItemIds))
                {
                    Util.WriteToDebugLog(
                        "[JobSuspension] Waiting for customer inventory.");

                    return;
                }

                bool needsIdData = false;

                foreach (int id in job.ItemIds)
                {
                    var wo = CoreManager.Current.WorldFilter[id];

                    if (wo == null || wo.Id == 0)
                        return;

                    if (!wo.HasIdData)
                    {
                        needsIdData = true;
                        CoreManager.Current.Actions.RequestId(id);
                    }
                }

                if (needsIdData)
                    return;

                string path = Path.Combine(
                    Util.GetResumablePlayersDataDirectory(),
                    job.Owner + ".json");

                if (!File.Exists(path))
                {
                    Util.WriteToChat(
                        "[JobSuspension] Missing player data.");

                    return;
                }

                // Validate before constructing ItemBundle.
                var saved =
                    Newtonsoft.Json.JsonConvert
                        .DeserializeObject<PlayerData>(
                            File.ReadAllText(path));

                if (saved == null ||
                    saved.jobType != "tinker" ||
                    !new HashSet<int>(saved.itemIds)
                        .SetEquals(job.ItemIds))
                {
                    Util.WriteToChat(
                        "[JobSuspension] Saved job inventory mismatch.");

                    return;
                }

                var bundle = new ItemBundle(job.Owner);

                if (!bundle.DidLoad ||
                    !bundle.WasPaused ||
                    bundle.playerData == null ||
                    !new HashSet<int>(bundle.GetItems())
                        .SetEquals(job.ItemIds))
                {
                    Util.WriteToChat(
                        "[JobSuspension] Unable to restore bundle.");

                    return;
                }

                // These are verified active customer items,
                // not lost items.
                var activeIds = new HashSet<int>(job.ItemIds);

                bundle.playerData.stolenItemIds.RemoveAll(
                    id => activeIds.Contains(id));

                var tinkerType = bundle.GetTinkerType();

                if (tinkerType != TinkerType.Unknown)
                {
                    bundle.SetEquipMode(
                        TinkeringEquipment.GetEquipMode(
                            tinkerType));
                }
                else
                {
                    bundle.SetEquipMode(
                        EquipMode.Tinker);
                }

                bundle.TinkPlanApproved = false;

                bundle.RequestedFinalTink =
                    job.RequestedFinalTink;

                bundle.RareReloggedForItemId =
                    job.NextRareId;

                bundle.SetItemTargets();

                var target = bundle.GetTargetItem();

                if (target != null && target.Id != 0)
                {
                    bundle.tinkerCount = target.Values(
                        LongValueKey.NumberTimesTinkered);
                }

                bundle.SavePlayerData();

                var nextState = new BotStartState(bundle);

                JobSuspensionManager.Clear();

                currentItemBundle = bundle;

                ChatManager.Tell(
                    job.Owner,
                    "I'm back! Resuming your tinkering request.");

                Util.WriteToDebugLog(
                    $"[JobSuspension] Resuming {job.JobId} " +
                    $"for {job.Owner}");

                _machine.ChangeState(nextState);
            }
            catch (Exception ex)
            {
                Util.LogException(ex);
            }
        }
        private bool TryResumePausedJob() {
            DirectoryInfo d = new DirectoryInfo(Util.GetResumablePlayersDataDirectory());
            FileInfo[] fileList = d.GetFiles("*.json");

            Array.Sort<FileInfo>(fileList, delegate (FileInfo m, FileInfo n) {
                return (int)((n.LastWriteTimeUtc - m.LastWriteTimeUtc).TotalSeconds);
            });

            foreach (var file in fileList) {
                var playerName = file.Name.Replace(".json", "");
                var bundle = new ItemBundle(playerName);
                var shouldBreak = false;

                if (bundle == null || bundle.playerData == null || !bundle.DidLoad) {
                    Util.WriteToChat($"Unable to resume job for: {playerName}. Skipping.");
                    File.Delete(Path.Combine(Util.GetResumablePlayersDataDirectory(), file.Name));
                    continue;
                }

                if (bundle.playerData.jobType == "craft" && Config.CraftBot.PauseSessionForOtherJobs.Value == true && queue.Count > 0) {
                    continue;
                }

                Util.WriteToChat($"Attempting to resume job type '{bundle.playerData.jobType}' for player {playerName}");
                
                switch (bundle.playerData.jobType) {
                    case "craft":
                        bundle.SetCraftMode(CraftMode.Crafting);
                        bundle.SetEquipMode(EquipMode.Craft);
                        currentItemBundle = bundle;
                        _machine.ChangeState(new BotStartState(bundle));
                        shouldBreak = true;
                        break;

                    case "tinker":
                        bundle.SetCraftMode(CraftMode.WeaponTinkering);
                        bundle.SetEquipMode(EquipMode.Tinker);
                        currentItemBundle = bundle;
                        _machine.ChangeState(new BotStartState(bundle));
                        shouldBreak = true;
                        break;

                    case "buff":
                        bundle.SetCraftMode(CraftMode.Buff);
                        bundle.SetEquipMode(EquipMode.Buff);
                        currentItemBundle = bundle;
                        _machine.ChangeState(new BotStartState(bundle));
                        shouldBreak = true;
                        break;

                    default:
                        Util.WriteToChat($"I don't know how to resume job type '{bundle.playerData.jobType}' for player {playerName}");
                        bundle.Unpause();
                        break;
                }

                if (shouldBreak) return true;
            }

            return false;
        }

        public void FinishAccountServiceJob(ItemBundle bundle)
        {
            Util.WriteToDebugLog(
                "[AccountFinish] FinishAccountServiceJob entered.");

            if (bundle == null || !bundle.HasOwner())
            {
                Util.WriteToDebugLog(
                    "[AccountFinish] Skipped: Bundle missing or has no owner.");
                return;
            }

            if (bundle.IsPaused)
            {
                Util.WriteToDebugLog(
                    "[AccountFinish] Skipped: Bundle is paused.");
                return;
            }

            var job = AccountRuntime.Jobs.GetActive();

            Util.WriteToDebugLog(
                $"[AccountFinish] Owner={bundle.GetOwner()} | " +
                $"LocalJobId={activeAccountJobId ?? "NULL"} | " +
                $"QueueJobId={job?.Id ?? "NULL"} | " +
                $"Status={job?.Status} | " +
                $"Customer={job?.Customer} | " +
                $"Service={job?.Service}");

            if (string.IsNullOrEmpty(activeAccountJobId))
            {
                Util.WriteToDebugLog(
                    "[AccountFinish] Skipped: No local active job ID.");
                return;
            }

            if (job == null)
            {
                Util.WriteToDebugLog(
                    "[AccountFinish] Skipped: No persistent active job.");
                return;
            }

            if (job.Id != activeAccountJobId)
            {
                Util.WriteToDebugLog(
                    "[AccountFinish] Skipped: Job ID mismatch.");
                return;
            }

            if (job.Status != AccountJobStatus.Running)
            {
                Util.WriteToDebugLog(
                    "[AccountFinish] Skipped: Job is not Running.");
                return;
            }

            if (!string.Equals(
                job.Customer,
                bundle.GetOwner(),
                StringComparison.OrdinalIgnoreCase))
            {
                Util.WriteToDebugLog(
                    "[AccountFinish] Skipped: Customer mismatch.");
                return;
            }

            switch (job.Service)
            {
                case AccountServiceType.Tinkering:
                case AccountServiceType.Buffing:
                case AccountServiceType.Brilliance:
                case AccountServiceType.LostItems:
                case AccountServiceType.Alchemy:
                case AccountServiceType.Cooking:
                case AccountServiceType.Fletching:
                case AccountServiceType.Stock:
                    break;

                default:
                    return;
            }

            int outstandingItems;

            if (job.Service == AccountServiceType.LostItems)
            {
                try
                {
                    var snapshot =
                        AccountProfileManager.CaptureCurrentLostItems();

                    if (snapshot == null)
                        throw new InvalidOperationException(
                            "Recovery scan unavailable.");

                    outstandingItems =
                        snapshot.GetCount(job.Customer);
                }
                catch (Exception ex)
                {
                    Util.LogException(ex);

                    AccountDispatcher.FailJob(
                        job,
                        "Unable to verify returned items.");

                    activeAccountJobId = null;
                    return;
                }
            }
            else
            {
                outstandingItems =
                    bundle.GetStolenItems().Count;
            }

            bool hasLostItems = outstandingItems > 0;

            string reason = hasLostItems
                ? $"{job.Service} session ended with " +
                  $"{outstandingItems} outstanding customer items."
                : $"{job.Service} session finished.";

            AccountRuntime.Jobs.UpdateStatus(
                job.Id,
                hasLostItems
                    ? AccountJobStatus.Failed
                    : AccountJobStatus.Completed,
                reason);

            Util.WriteToDebugLog(
                $"[AccountDispatcher] " +
                $"{job.Id} | {job.Service} | " +
                $"{job.Customer} | {reason}");

            activeAccountJobId = null;

            RequestComponentSnapshot();
        }

        public void RequestComponentSnapshot()
        {
            var requestedAt = DateTime.UtcNow.AddSeconds(2);

            if (requestedAt < nextComponentScanAt)
            {
                nextComponentScanAt = requestedAt;
            }
        }
        private void RefreshComponentSnapshotIfDue()
        {
            DateTime now = DateTime.UtcNow;

            if (!IsLoggedIn ||
                now < nextComponentScanAt ||
                AccountProfileManager.Current == null)
            {
                return;
            }

            if (CoreManager.Current.CharacterFilter.LoginStatus != 3 ||
                CoreManager.Current.Actions.BusyState != 0 ||
                HasTradeOpen() ||
                (isRunning &&
                    (_machine == null || !_machine.IsStrictlyIdle())))
            {
                nextComponentScanAt = now.AddSeconds(2);
                return;
            }

            nextComponentScanAt = now.AddMinutes(2);

            try
            {
                AccountProfileManager.CaptureCurrentComponents();

            }
            catch (Exception ex)
            {
                nextComponentScanAt = now.AddSeconds(30);

                Util.WriteToDebugLog(
                    "[AccountInventory] Automatic scan failed: " +
                    ex.Message);
            }
            try
            {
                AccountProfileManager.CaptureCurrentLostItems();
            }
            catch (Exception ex)
            {
                Util.WriteToDebugLog(
                    "[AccountLostItems] Scan failed: " +
                    ex.Message);
            }
        }

        internal bool CanStartStickyTravel()
        {
            return CanDispatchAccountJob() &&
                   !TravelController.IsActive &&
                   !NavMeshNavigation.IsActive &&
                   !Recalls.IsActive &&
                   !PortalTravel.IsActive;
        }

        private DateTime nextDispatchDiagnosticUtc =
    DateTime.MinValue;

        private bool CanDispatchAccountJob()
        {
            string reason = null;

            if (!IsLoggedIn)
                reason = "Not logged in";
            else if (!isRunning)
                reason = "Bot not running";
            else if (_machine == null)
                reason = "Machine is null";
            else if (!_machine.IsStrictlyIdle())
                reason = "FSM not strictly idle";
            else if (currentItemBundle != null)
                reason = "Current item bundle exists";
            else if (CoreManager.Current.Actions.BusyState != 0)
                reason = "Character busy";
            else if (HasTradeOpen())
                reason = "Trade open";
            else if (queue.Count > 0)
                reason = "Legacy queue not empty";
            else if (HasPausedJobs())
                reason = "Paused jobs exist";
            else if (JobSuspensionManager.HasSuspendedJob())
                reason = "Suspended job exists";
            else if (LoginManager.HasPendingLogin())
                reason = "Pending login request";

            if (DateTime.UtcNow >= nextDispatchDiagnosticUtc)
            {
                nextDispatchDiagnosticUtc =
                    DateTime.UtcNow.AddSeconds(5);

                Util.WriteToDebugLog(
                    $"[DispatchCheck] " +
                    $"Multi={AccountProfileManager.Current?.MultiCharacterEnabled} | " +
                    $"NeedsEquipment={needsEquipmentCheck} | " +
                    $"Result={reason ?? "READY"}");
            }

            return reason == null;
        }
        private bool CanSwitchAccountCharacter()
        {
            return CanDispatchAccountJob() &&
                   !needsEquipmentCheck;
        }

        internal bool TryCancelActiveAccountJob(out string reason)
        {
            reason = "";

            if (AccountProfileManager.Current == null)
            {
                reason = "No account profile loaded.";
                return false;
            }

            var job = AccountRuntime.Jobs.GetActive();

            if (job == null)
            {
                reason = "No active account job.";
                return false;
            }

            if (!CanDispatchAccountJob())
            {
                reason = "Cannot cancel while the bot is busy.";
                return false;
            }

            if (!AccountRuntime.Jobs.UpdateStatus(
                job.Id,
                AccountJobStatus.Cancelled,
                "Manually cancelled by operator."))
            {
                reason = "Unable to cancel active job.";
                return false;
            }

            activeAccountJobId = null;

            ChatManager.Tell(
                job.Customer,
                "Your " + job.Service +
                " request has been cancelled.");

            Util.WriteToDebugLog(
                $"[AccountDispatcher] Manually cancelled " +
                $"{job.Id} | {job.Service} | {job.Customer}");

            reason = $"{job.Service} job cancelled.";

            return true;
        }
        private void ExecuteAccountJob(AccountJob job)
        {
            if (!CanDispatchAccountJob())
                return;

            if (job.Service == AccountServiceType.LostItems)
            {
                ExecuteAccountLostItems(job);
                return;
            }

            string command;
            string arguments = job.Argument ?? "";

            switch (job.Service)
            {
                case AccountServiceType.PrimaryPortal:
                case AccountServiceType.SecondaryPortal:
                case AccountServiceType.PortalGem:

                    ExecuteAccountPortal(job);
                    return;

                case AccountServiceType.Tinkering:

                    if (!ServiceSettings.TinkeringEnabled)
                    {
                        AccountDispatcher.FailJob(
                            job, "Tinkering is disabled.");

                        return;
                    }

                    command = string.Equals(
                        job.Command,
                        "trinket",
                        StringComparison.OrdinalIgnoreCase)
                            ? "trinket"
                            : "tinker";

                    break;

                case AccountServiceType.Alchemy:
                case AccountServiceType.Cooking:
                case AccountServiceType.Fletching:

                    if (!ServiceSettings.CraftingEnabled)
                    {
                        AccountDispatcher.FailJob(
                            job, "Crafting is disabled.");

                        return;
                    }

                    command = "craft";
                    break;

                case AccountServiceType.Brilliance:

                    if (!ServiceSettings.BrillianceEnabled)
                    {
                        AccountDispatcher.FailJob(
                            job, "Brilliance is disabled.");

                        return;
                    }

                    command = "brill";
                    break;

                case AccountServiceType.Buffing:

                    if (!ServiceSettings.BuffingEnabled)
                    {
                        AccountDispatcher.FailJob(
                            job, "Buffing is disabled.");

                        return;
                    }

                    command = job.Command ?? "buff";

                    if (command == "buff" &&
                        !Config.BuffBot.EnableTreeStatsBuffs.Value)
                    {
                        AccountDispatcher.FailJob(
                            job, "TreeStats buffing is disabled.");

                        return;
                    }

                    if (command != "buff" &&
                        !Buffs.Buffs.GetAllProfileCommands()
                            .Contains(command))
                    {
                        AccountDispatcher.FailJob(
                            job, "Buff profile is unavailable.");

                        return;
                    }

                    break;

                case AccountServiceType.Stock:

                    if (!ServiceSettings.StockEnabled)
                    {
                        AccountDispatcher.FailJob(
                            job, "Stock services are disabled.");

                        return;
                    }

                    command = "stock";
                    break;

                default:

                    AccountDispatcher.FailJob(
                        job, "Unsupported account service.");

                    return;
            }

            try
            {
                activeAccountJobId = job.Id;

                AccountRuntime.Jobs.UpdateStatus(
                    job.Id,
                    AccountJobStatus.Running,
                    "Starting " + command);

                Util.WriteToDebugLog(
                    $"[AccountDispatcher] Executing " +
                    $"{job.Id} | {job.Service} | " +
                    $"{job.Customer} | {command}");

                ProcessCommand(
                    new ChatCommandEventArgs(
                        job.Customer,
                        command,
                        command + " " + arguments,
                        arguments),
                    true);
            }
            catch (Exception ex)
            {
                Util.LogException(ex);

                // Keep the persistent job active if execution
                // may already have begun. Do not retry blindly.
                Util.WriteToDebugLog(
                    "[AccountDispatcher] Execution requires " +
                    "manual inspection: " + job.Id);
            }
        }

        private void ExecuteAccountPortal(AccountJob job)
        {
            if (!CanDispatchAccountJob())
                return;

            if (!ServiceSettings.PortalsEnabled)
            {
                AccountDispatcher.FailJob(
                    job,
                    "Portal bot is disabled.");

                return;
            }

            string command;

            switch (job.Service)
            {
                case AccountServiceType.PrimaryPortal:

                    if (!string.Equals(
                        CharacterPortalConfiguration.Active.PrimaryPortalLocation,
                        job.Argument,
                        StringComparison.OrdinalIgnoreCase))
                    {
                        AccountDispatcher.FailJob(
                            job,
                            "Primary portal destination changed.");

                        return;
                    }

                    command = "primary";
                    break;

                case AccountServiceType.SecondaryPortal:

                    if (!string.Equals(
                        CharacterPortalConfiguration.Active.SecondaryPortalLocation,
                        job.Argument,
                        StringComparison.OrdinalIgnoreCase))
                    {
                        AccountDispatcher.FailJob(
                            job,
                            "Secondary portal destination changed.");

                        return;
                    }

                    command = "secondary";
                    break;


                case AccountServiceType.PortalGem:

                    var gems = Config.Portals.PortalGemCommands();

                    if (string.IsNullOrWhiteSpace(job.Command) ||
                        !gems.TryGetValue(job.Command, out var gem))
                    {
                        AccountDispatcher.FailJob(
                            job,
                            "Portal gem command is no longer configured.");

                        return;
                    }

                    if (!string.Equals(
                        gem.Name,
                        job.Argument,
                        StringComparison.OrdinalIgnoreCase))
                    {
                        AccountDispatcher.FailJob(
                            job,
                            "Portal gem configuration changed.");

                        return;
                    }

                    if (PortalGemInventory.IsExcluded(gem.Name))
                    {
                        AccountDispatcher.FailJob(
                            job,
                            "Portal gem is not authorized.");

                        return;
                    }

                    if (!PortalGemInventory.TryFind(
                        gem.Name, out int gemId))
                    {
                        RequestComponentSnapshot();

                        AccountDispatcher.FailJob(
                            job,
                            "Portal gem is no longer available.");

                        return;
                    }

                    command = job.Command;

                    break;

                default:
                    return;
            }

            try
            {
                activeAccountJobId = job.Id;

                AccountRuntime.Jobs.UpdateStatus(
                    job.Id,
                    AccountJobStatus.Running,
                    "Executing " + command);

                Util.WriteToDebugLog(
                    $"[AccountDispatcher] Starting " +
                    $"{job.Id} | {job.Customer} | {command}");

                ProcessCommand(
                    new ChatCommandEventArgs(
                        job.Customer,
                        command,
                        command),
                    true);
            }
            catch (Exception ex)
            {
                activeAccountJobId = null;

                Util.LogException(ex);

                AccountDispatcher.FailJob(
                    job,
                    "Unable to start portal FSM.");
            }
        }

        public void ReportAccountPortalResult(
            string customer,
            bool success,
            string reason)
        {
            if (string.IsNullOrWhiteSpace(
                activeAccountJobId))
            {
                return;
            }

            var job = AccountRuntime.Jobs.GetActive();

            if (job == null ||
                job.Id != activeAccountJobId ||
                job.Status != AccountJobStatus.Running)
            {
                return;
            }

            if (!string.Equals(
                job.Customer,
                customer,
                StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            AccountRuntime.Jobs.UpdateStatus(
                job.Id,
                success
                    ? AccountJobStatus.Completed
                    : AccountJobStatus.Failed,
                reason);

            Util.WriteToDebugLog(
                $"[AccountDispatcher] Portal result: " +
                $"{job.Id} | {success} | {reason}");

            activeAccountJobId = null;
        }

        private void ExecuteAccountLostItems(AccountJob job)
        {
            if (!CanDispatchAccountJob())
                return;

            string current =
                CoreManager.Current.CharacterFilter.Name;

            if (!string.Equals(
                current,
                job.AssignedCharacter,
                StringComparison.OrdinalIgnoreCase))
            {
                AccountDispatcher.FailJob(
                    job,
                    "Incorrect character for item recovery.");

                return;
            }

            try
            {
                // Never rely solely on the saved snapshot.
                var snapshot =
                    AccountProfileManager.CaptureCurrentLostItems();

                if (snapshot == null)
                {
                    AccountDispatcher.FailJob(
                        job,
                        "Unable to verify inventory.");

                    return;
                }

                if (snapshot.GetCount(job.Customer) == 0)
                {
                    AccountRuntime.Jobs.UpdateStatus(
                        job.Id,
                        AccountJobStatus.Completed,
                        "No outstanding items remain.");

                    ChatManager.Tell(
                        job.Customer,
                        "I no longer have any outstanding " +
                        "items recorded for you on this character.");

                    return;
                }

                var bundle = new ItemBundle(job.Customer);

                if (!bundle.DidLoad ||
                    bundle.GetStolenItems().Count == 0)
                {
                    AccountDispatcher.FailJob(
                        job,
                        "Unable to verify customer recovery bundle.");

                    return;
                }

                // Ensure the return FSM will only select items
                // verified by our live inventory scan.
                var verifiedIds = new HashSet<int>(
                    snapshot.Items
                        .Where(i => string.Equals(
                            i.Customer,
                            job.Customer,
                            StringComparison.OrdinalIgnoreCase))
                        .Select(i => i.ItemId));

                if (!verifiedIds.SetEquals(
                    bundle.GetStolenItems()))
                {
                    AccountDispatcher.FailJob(
                        job,
                        "Recovery inventory does not match " +
                        "customer records.");

                    return;
                }

                bundle.SetCraftMode(CraftMode.GiveBackItems);

                if (!AccountRuntime.Jobs.UpdateStatus(
                    job.Id,
                    AccountJobStatus.Running,
                    "Returning customer items."))
                {
                    return;
                }

                activeAccountJobId = job.Id;
                currentItemBundle = bundle;

                ChatManager.Tell(
                    job.Customer,
                    $"I have {verifiedIds.Count} of your items. " +
                    "Please stand nearby so I can return them.");

                _machine.ChangeState(
                    new BotTradingState(bundle));
            }
            catch (Exception ex)
            {
                Util.LogException(ex);

                activeAccountJobId = null;

                AccountDispatcher.FailJob(
                    job,
                    "Unable to start item recovery.");
            }
        }
    }
}
