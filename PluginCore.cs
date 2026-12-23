using DoThingsBot.Navigation;
using Decal.Adapter;
using Decal.Adapter.Messages;
using Decal.Adapter.Wrappers;
using Decal.Filters;
using DoThingsBot.Buffs;
using DoThingsBot.FSM;
using DoThingsBot.Lib;
using DoThingsBot.Views;
using MyClasses.MetaViewWrappers;
using System;
using System.IO;
using System.Runtime.InteropServices;
using DoThingsBot.Accounts;
using DoThingsBot.Navigation;

namespace DoThingsBot {
    //Attaches events from core
    [WireUpBaseEvents]

    // FriendlyName is the name that will show up in the plugins list of the decal agent (the one in windows, not in-game)
    [FriendlyName("DoThingsBot")]
	public class PluginCore : PluginBase {

        internal static string PluginName = "DoThingsBot";
        private static string _assemblyDirectory = null;
        private DoThingsBot bot;
        private bool started;

        // Views, depends on VirindiViewService.dll
        internal MainView mainView;
        public static string AssemblyDirectory
        {
            get
            {
                if (_assemblyDirectory == null)
                {
                    try
                    {
                        _assemblyDirectory = System.IO.Path.GetDirectoryName(typeof(PluginCore).Assembly.Location);
                    }
                    catch
                    {
                        _assemblyDirectory = Environment.CurrentDirectory;
                    }
                }
                return _assemblyDirectory;
            }
            set
            {
                _assemblyDirectory = value;
            }
        }
        internal static DirectoryInfo PluginPersonalFolder {
            get {
                
                DirectoryInfo pluginPersonalFolder = new DirectoryInfo(Environment.GetFolderPath(Environment.SpecialFolder.Personal) + @"\Decal Plugins\" + PluginName);

                try {
                    if (!pluginPersonalFolder.Exists)
                        pluginPersonalFolder.Create();
                }
                catch (Exception ex) { Util.LogException(ex); }

                return pluginPersonalFolder;
            }
        }

        /// <summary>
        /// This is called when the plugin is started up. This happens only once.
        /// </summary>
        protected override void Startup()
		{
            
            try
            {;
                Globals.Init("DoThingsBot", Core);


                CoreManager.Current.PluginInitComplete += Current_PluginInitComplete;
                CoreManager.Current.CommandLineText += Current_CommandLineText;

                CoreManager.Current.CharacterFilter.LoginComplete += CharacterFilter_LoginComplete;
                if (CoreManager.Current.CharacterFilter.LoginStatus == 3)
                {
                    CharacterFilter_LoginComplete(this,EventArgs.Empty);
                }
                
            }
            catch (Exception ex) { Log(ex); }
		}

		/// <summary>
		/// This is called when the plugin is shut down. This happens only once.
		/// </summary>
		protected override void Shutdown()
		{
			try {
                CoreManager.Current.PluginInitComplete -= new EventHandler<EventArgs>(Current_PluginInitComplete);
                CoreManager.Current.CommandLineText -= new EventHandler<ChatParserInterceptEventArgs>(Current_CommandLineText);

                CoreManager.Current.CharacterFilter.LoginComplete -= CharacterFilter_LoginComplete;
                
                MovementController.Stop();
                NavMeshNavigation.Reset();

                if (bot != null) bot.Dispose();
                if (Globals.StatsView != null) {
                    Globals.StatsView.Dispose(); 
                }
                if (mainView != null) mainView.Dispose();
            }
			catch (Exception ex) { Util.LogException(ex); }
        }

        void Current_PluginInitComplete(object sender, EventArgs e) {
            try {
                
            }
            catch (Exception ex) { Log(ex); }
        }
        
   

        //[BaseEvent("CharacterFilter")]
		private void CharacterFilter_LoginComplete(object sender, EventArgs e)
		{
            try {

                string configFilePath = Util.GetCharacterDataDirectory() + "config.xml";

                Util.CreateDataDirectories();

                Util.TruncateLogFiles();
                Util.PruneOldLogs();

                Util.WriteToDebugLog("LoginComplete - DoThingsBot - " + Util.GetVersion());
                Util.WriteToChat(String.Format("Config file: {0}", configFilePath));

                Mag.Shared.Settings.SettingsFile.Init(configFilePath, PluginName);

                Config.Init();

                Mag.Shared.Settings.SettingsFile.SaveXmlDocument();
                Buffs.Buffs.LoadProfiles();

                try
                {
                    var account = AccountProfileManager.Refresh();

                    Util.WriteToDebugLog(
                        "[Account] Loaded profile " +
                        account.AccountId.ToString("N"));

                    Util.WriteToChat(
                        $"[Account] Loaded {account.DisplayName} " +
                        $"({account.Characters.Count} known characters)");
                }
                catch (Exception ex)
                {
                    Util.LogException(ex);

                    Util.WriteToDebugLog(
                        "[Account] Account management unavailable. " +
                        "Continuing in standalone mode.");
                }

                mainView = new MainView();
                Globals.MainView = mainView;
                Globals.Stats = new Stats.Stats();
                Globals.StatsView = new StatsView();
                bot = new DoThingsBot();
                Globals.DoThingsBot = bot;

                bot.IsLoggedIn = true;

                if (ServiceSettings.BotEnabled == true) {
                    bot.Start();
                }

                Globals.ProfileManagerView = new ProfileManagerView();
                Globals.ProfileManagerView.ReloadProfiles();

                UpdateChecker.CheckForUpdate();
            }
            catch (Exception ex) { Util.LogException(ex); }
		}

        [BaseEvent("Logoff", "CharacterFilter")]
        private void CharacterFilter_Logoff(object sender, Decal.Adapter.Wrappers.LogoffEventArgs e) {
            try {

                AccountProfileManager.Clear();
                MovementController.Stop();
                NavMeshNavigation.Reset();

                if (bot.isRunning) {
                    bot.Stop();
                }

                bot.IsLoggedIn = false;

                if (bot != null) bot.Dispose();
                if (Globals.StatsView != null)
                {
                    Globals.StatsView.Dispose();
                }
                if (mainView != null) mainView.Dispose();

                Util.WriteToDebugLog("Logoff");
            }
            catch (Exception ex) { Util.LogException(ex); }
        }

        void Current_CommandLineText(object sender, ChatParserInterceptEventArgs e) {
            try {
                if (NavigationLocationCommands.TryHandle(e.Text))
                {
                    e.Eat = true;
                    return;
                }
                if (LoginCommands.TryHandle(
                    e.Text,
                    () => Globals.DoThingsBot != null &&
                          Globals.DoThingsBot._machine != null &&
                          Globals.DoThingsBot._machine.IsStrictlyIdle() &&
                          !JobSuspensionManager.HasSuspendedJob() &&
                          !Globals.DoThingsBot.HasTradeOpen() &&
                          Globals.DoThingsBot.queue.Count == 0 &&
                          (Globals.DoThingsBot.currentItemBundle == null ||
                           Globals.DoThingsBot.currentItemBundle
                               .GetItems().Count == 0)))
                {
                    e.Eat = true;
                    return;
                }

                if (e.Text.StartsWith(
                    "/dtb navto ",
                    StringComparison.OrdinalIgnoreCase))
                {
                    e.Eat = true;

                    if (bot == null ||
                        bot.isRunning ||
                        ServiceSettings.BotEnabled ||
                        bot.HasTradeOpen() ||
                        LoginManager.HasPendingLogin())
                    {
                        Util.WriteToChat(
                            "[Travel] Stop DTB before travel testing.");

                        return;
                    }

                    string locationName =
                        e.Text.Substring("/dtb navto ".Length).Trim();

                    TravelController.Start(locationName);

                    return;
                }

                if (e.Text.Equals(
                    "/dtb doortest",
                    StringComparison.OrdinalIgnoreCase))
                {
                    e.Eat = true;
                    DoorNavigator.Test();
                    return;
                }

                if (e.Text.Equals("/dtb navmark", StringComparison.OrdinalIgnoreCase))
                {
                    e.Eat = true;
                    NavMeshNavigation.Mark();
                    return;
                }

                if (e.Text.Equals(
                    "/dtb navgoto", StringComparison.OrdinalIgnoreCase))
                {
                    e.Eat = true;

                    if (bot == null ||
                        bot.isRunning ||
                        ServiceSettings.BotEnabled ||
                        bot.HasTradeOpen() ||
                        LoginManager.HasPendingLogin())
                    {
                        Util.WriteToChat(
                            "[Nav] Stop DTB and finish trades before navigation testing.");

                        return;
                    }

                    NavMeshNavigation.GoToMarked();
                    return;
                }

                if (e.Text.Equals(
                    "/dtb navstop", StringComparison.OrdinalIgnoreCase))
                {
                    e.Eat = true;
                    TravelController.Cancel();
                    NavMeshNavigation.Stop("Cancelled.");
                    return;
                }

                if (e.Text.Equals(
                    "/dtb navstatus", StringComparison.OrdinalIgnoreCase))
                {
                    e.Eat = true;
                    NavMeshNavigation.PrintStatus();
                    return;
                }
                if (e.Text == "/dtb navmesh")
                {
                    e.Eat = true;

                    NavMeshSmokeTest.Run();

                    return;
                }
                if (e.Text == "/dtb dattest")
                {
                    e.Eat = true;
                    DatGeometryTest.Run();
                    return;
                }
                if (e.Text == "/dtb enterportal")
                {
                    e.Eat = true;

                    if (bot == null || !bot.IsLoggedIn || bot.isRunning)
                    {
                        Util.WriteToChat(
                            "Stop the bot before testing portal navigation.");
                        return;
                    }

                    if (bot.Recalls.IsActive)
                    {
                        Util.WriteToChat("Recall already in progress.");
                        return;
                    }

                    int id = CoreManager.Current.Actions.CurrentSelection;

                    if (!bot.PortalTravel.TryStart(id))
                    {
                        Util.WriteToChat(
                            "Unable to navigate to selected portal.");
                    }

                    return;
                }
                if (e.Text.Equals(
                    "/dtb recalls",
                    StringComparison.OrdinalIgnoreCase))
                {
                    e.Eat = true;

                    if (bot == null || !bot.IsLoggedIn)
                        return;

                    var destinations = bot.Recalls.Destinations;

                    if (destinations.Count == 0)
                    {
                        Util.WriteToChat(
                            "No recall destinations learned.");
                        return;
                    }

                    Util.WriteToChat("Known recall destinations:");

                    foreach (var destination in destinations)
                    {
                        string location = destination.IsInterior
                            ? $"Interior (0x{destination.Landcell:X8})"
                            : $"{destination.NorthSouth:F4}, " +
                              $"{destination.EastWest:F4}";

                        Util.WriteToChat(
                            $"{destination.Command}: {location}");
                    }

                    return;
                }
                if (e.Text.StartsWith(

                    "/dtb recall ",
                    StringComparison.OrdinalIgnoreCase))
                {
                    e.Eat = true;

                    if (bot == null || !bot.IsLoggedIn || bot.isRunning)
                    {
                        Util.WriteToChat(
                            "Stop the bot before testing recalls.");
                        return;
                    }

                    string recall = e.Text.Substring(
                        "/dtb recall ".Length).Trim();

                    if (!bot.Recalls.TryStart(recall))
                    {
                        Util.WriteToChat(
                            "Recall unavailable or invalid. " +
                            "Options: ls, lifestone, mp, hr, hom, alh");
                    }

                    return;
                }

                if (e.Text == "/dtb move")
                {
                    e.Eat = true;

                    if (bot == null || !bot.IsLoggedIn || bot.isRunning)
                    {
                        Util.WriteToChat("Stop the bot before testing movement.");
                        return;
                    }

                    if (MovementController.StartForward())
                        Util.WriteToChat("Movement started.");
                    else
                        Util.WriteToChat("Unable to start movement.");

                    return;
                }

                if (e.Text == "/dtb halt")
                {
                    e.Eat = true;

                    MovementController.Stop();

                    Util.WriteToChat("Movement stopped.");
                    return;
                }
                if (e.Text == "/dtb pos")
                {
                    e.Eat = true;

                    if (!WorldPosition.TryGetCurrent(out var pos))
                    {
                        Util.WriteToChat("Unable to read current position.");
                        return;
                    }

                    var decal = CoreManager.Current.WorldFilter[
                        CoreManager.Current.CharacterFilter.Id
                    ].Coordinates();

                    var sticky = WorldPosition.FromMapCoordinates(
                        Config.Bot.StickySpotNS.Value,
                        Config.Bot.StickySpotEW.Value);

                    Util.WriteToChat(
                        $"Landcell: 0x{pos.Landcell:X8}");

                    Util.WriteToChat(
                        $"World: X={pos.X:F3}, Y={pos.Y:F3}, Z={pos.Z:F3}");

                    Util.WriteToChat(
                        $"Physics: {pos.NorthSouth:F5}, {pos.EastWest:F5}");

                    Util.WriteToChat(
                        $"Decal: {decal.NorthSouth:F5}, {decal.EastWest:F5}");

                    Util.WriteToChat(
                        $"Sticky distance: {pos.DistanceTo(sticky):F2}m");

                    Util.WriteToChat(
                        $"Sticky heading: {pos.HeadingTo(sticky):F2}");

                    return;
                }

                if (e.Text == "/dtb test") {
                    e.Eat = true;
                }

                if (e.Text == "/dtb start") {
                    ServiceSettings.BotEnabled = true;
                    MovementController.Stop();
                    e.Eat = true;
                }

                if (e.Text == "/dtb stop") {
                    TravelController.Cancel();
                    NavMeshNavigation.Stop("DTB stopped.");
                    ServiceSettings.BotEnabled = false;
                    e.Eat = true;
                }

                if (e.Text == "/dtb forcebuff") {
                    e.Eat = true;
                    if (bot.isRunning) {
                        Util.WriteToChat("Adding forcebuff to queue");
                        bot.AddToQueue("forcebuff");
                    }
                    else {
                        Util.WriteToChat("Bot is not running, won't forcebuff.");
                    }
                }

                if (e.Text.StartsWith("/dtb buff")) {
                    if (!bot.isRunning) {
                        e.Eat = true;
                        Util.WriteToChat("Bot is not running, won't add buffs to queue.");
                        return;
                    }

                    if (e.Text == "/dtb buff") {
                        var current = CoreManager.Current.Actions.CurrentSelection;

                        if (CoreManager.Current.Actions.IsValidObject(current)) {
                            var selected = CoreManager.Current.WorldFilter[current];
                            if (selected.ObjectClass == Decal.Adapter.Wrappers.ObjectClass.Player) {
                                Util.WriteToChat(string.Format("Adding {0} to the buff queue using treestats profile buffs", selected.Name));
                                Globals.DoThingsBot.queue.Add(new DoThingsBot.PlayerCommand(selected.Name, "buff"));
                                e.Eat = true;
                                return;
                            }
                        }

                        Util.WriteToChat("You must have a player selected to use this command.");
                        return;
                    }

                    if (e.Text.Contains(" with ")) {
                        var parts = e.Text.Replace("/dtb buff ", "").Replace(" with ", "|").Split('|');
                        if (parts.Length == 2) {
                            Util.WriteToChat(string.Format("Adding {0} to the buff queue with profiles: ", parts[0], parts[1]));
                            Globals.DoThingsBot.queue.Add(new DoThingsBot.PlayerCommand(parts[0], parts[1]));
                            e.Eat = true;
                        }
                    }
                    else {
                        var playerName = e.Text.Replace("/dtb buff ", "");

                        if (!Config.BuffBot.EnableTreeStatsBuffs.Value) {
                            e.Eat = true;
                            Util.WriteToChat("My TreeStats buffing profile functionality is currently disabled!");
                            return;
                        }

                        if (!string.IsNullOrEmpty(playerName)) {
                            Util.WriteToChat(string.Format("Adding {0} to the buff queue using treestats profile buffs", playerName));
                            Globals.DoThingsBot.queue.Add(new DoThingsBot.PlayerCommand(playerName, "buff"));
                            e.Eat = true;
                        }
                    }
                }
            }
            catch (Exception ex) { Util.LogException(ex); }
        }
        #region logging
        /// <summary>
        /// Log an exception to log.txt in the same directory as the plugin.
        /// </summary>
        /// <param name="ex"></param>
        internal static void Log(Exception ex)
        {
            Log(ex.ToString());
        }

        /// <summary>
        /// Log a string to log.txt in the same directory as the plugin.
        /// </summary>
        /// <param name="message"></param>
        internal static void Log(string message)
        {
            try
            {
                File.AppendAllText(System.IO.Path.Combine(AssemblyDirectory, "log.txt"), $"{message}\n");

                CoreManager.Current.Actions.AddChatText(message, 1);
            }
            catch { }
        }
        #endregion // logging
    }
}
