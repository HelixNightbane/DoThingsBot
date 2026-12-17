using System;
using System.Collections.Generic;
using System.Text;
using DoThingsBot.Lib;
using Decal.Adapter;
using Decal.Adapter.Wrappers;
using DoThingsBot.Chat;

namespace DoThingsBot.FSM.States {
    public class BotTrading_AwaitingItemsState : IBotState {
        public string Name { get => "BotTrading_AwaitingItemsState"; }

        private Machine _machine;

        public ItemBundle itemBundle;

        private List<WorldObject> tradeItems = new List<WorldObject>();
        private List<int> tradeItemsAwaitingIdentity = new List<int>();
        private HashSet<int> analyzedWeapons = new HashSet<int>();

        public BotTrading_AwaitingItemsState(ItemBundle items) {
            itemBundle = items;
        }

        public void Enter(Machine machine) {
            _machine = machine;

            ChatManager.Tell(itemBundle.GetOwner(), "Add your items to the trade window, and hit Accept Trade.");

            if (itemBundle.GetCraftMode() == CraftMode.Trinket)
            {
                ChatManager.Tell(
                    itemBundle.GetOwner(),
                    "Add your trinket, armatures and " +
                    "salvage in any order.");

                ChatManager.Tell(
                    itemBundle.GetOwner(),
                    "I will help you select the effects " +
                    "for each armature.");
            }

            if (itemBundle.GetCraftMode() == CraftMode.WeaponTinkering)
            {

                var maxSuccess = 33;
                    
                   if (Globals.Core.CharacterFilter.GetCharProperty((int)Augmentations.CharmedSmith) == 1) { maxSuccess = 38;};

                Util.WriteToChat(maxSuccess.ToString());

                    //Globals.Core.CharacterFilter.Augmentations.Contains((int)Augmentations.CharmedSmith) ? 38 : 33;

                ChatManager.Tell(itemBundle.GetOwner(), "I can now apply Foolproof Salvage to your items! I will apply this last.");
                ChatManager.Tell(itemBundle.GetOwner(), "I now support rare usage! Give me multiple rares to layer.");
            }

           CoreManager.Current.WorldFilter.AddTradeItem += new EventHandler<AddTradeItemEventArgs>(WorldFilter_AddTradeItem);
            CoreManager.Current.WorldFilter.AcceptTrade += new EventHandler<AcceptTradeEventArgs>(WorldFilter_AcceptTrade);
            CoreManager.Current.WorldFilter.EndTrade += new EventHandler<EndTradeEventArgs>(WorldFilter_EndTrade);
            CoreManager.Current.WorldFilter.ResetTrade += new EventHandler<ResetTradeEventArgs>(WorldFilter_ResetTrade);
            Globals.Core.WorldFilter.ChangeObject += new EventHandler<ChangeObjectEventArgs>(WorldFilter_ChangeObject);
        }

        public void Exit(Machine machine) {
            CoreManager.Current.WorldFilter.AddTradeItem -= new EventHandler<AddTradeItemEventArgs>(WorldFilter_AddTradeItem);
            CoreManager.Current.WorldFilter.AcceptTrade -= new EventHandler<AcceptTradeEventArgs>(WorldFilter_AcceptTrade);
            CoreManager.Current.WorldFilter.EndTrade -= new EventHandler<EndTradeEventArgs>(WorldFilter_EndTrade);
            CoreManager.Current.WorldFilter.ResetTrade -= new EventHandler<ResetTradeEventArgs>(WorldFilter_ResetTrade);
            Globals.Core.WorldFilter.ChangeObject -= new EventHandler<ChangeObjectEventArgs>(WorldFilter_ChangeObject);
        }

        void WorldFilter_AddTradeItem(object sender, AddTradeItemEventArgs e) {
            try {
                // item added to trade window
                //Util.WriteToChat("Item added on side: " + e.SideId);

                WorldObject worldObject = CoreManager.Current.WorldFilter[e.ItemId];

                if (worldObject != null && worldObject.HasIdData) {
                    if (itemBundle.GetCraftMode() ==
    CraftMode.Trinket)
                    {
                        if (itemBundle.GetItems().Contains(
                                worldObject.Id))
                        {
                            return;
                        }

                        if (!itemBundle.AddWorldObject(worldObject))
                        {
                            ChatManager.Tell(
                                itemBundle.GetOwner(),
                                itemBundle.GetInvalidReason() ??
                                    "Invalid trinket crafting item.");

                            CoreManager.Current.Actions.TradeEnd();

                            _machine.ChangeState(
                                new BotTrading_TradeCancelledState(
                                    itemBundle));

                            return;
                        }

                        SendTrinketItemRemark(worldObject);

                        return;
                    }
                    tradeItems.Add(worldObject);

                    SendWeaponRecommendation(worldObject);
                }
                else {
                    if (!tradeItemsAwaitingIdentity.Contains(e.ItemId)) {
                        tradeItemsAwaitingIdentity.Add(e.ItemId);
                        CoreManager.Current.Actions.RequestId(e.ItemId);
                    }
                }
            }
            catch (Exception ex) { Util.LogException(ex); }
        }

        private bool tradeAccepted = false;

        void WorldFilter_AcceptTrade(object sender, AcceptTradeEventArgs e) {
            try {
                //Util.WriteToChat("Got AcceptTrade: " + e.TargetId + " me: " + CoreManager.Current.CharacterFilter.Id);

                tradeAccepted = true;
            }
            catch (Exception ex) { Util.LogException(ex); }
        }

        void WorldFilter_EndTrade(object sender, EndTradeEventArgs e) {
            try {
                Util.WriteToDebugLog($"Got EndTrade: tradeAccepted? {tradeAccepted}");
                if (tradeAccepted) return;
                ChatManager.Tell(itemBundle.GetOwner(), "The trade was cancelled, you will need to send me a command to start again.");
                _machine.ChangeState(new BotTrading_TradeCancelledState(itemBundle));
            }
            catch (Exception ex) { Util.LogException(ex); }
        }

        private bool selfResetTrade = false;

        void WorldFilter_ResetTrade(object sender,ResetTradeEventArgs e)
        {
            try
            {
                if (itemBundle.GetCraftMode() ==
                    CraftMode.Trinket)
                {
                    Util.WriteToDebugLog(
                        $"[Trinket] ResetTrade received. " +
                        $"Trader={e.TraderId}, " +
                        $"Accepted={tradeAccepted}, " +
                        $"SelfReset={selfResetTrade}");

                    tradeAccepted = false;

                    return;
                }

                if (tradeAccepted)
                    return;

                if (!selfResetTrade)
                {
                    Util.WriteToChat("I am ending the trade.");

                    CoreManager.Current.Actions.TradeEnd();
                }
            }
            catch (Exception ex)
            {
                Util.LogException(ex);
            }
        }

        void WorldFilter_ChangeObject(object sender, ChangeObjectEventArgs e) {
            try {
                if (e.Change == WorldChangeType.IdentReceived && tradeItemsAwaitingIdentity.Contains(e.Changed.Id)) {
                    WorldObject worldObject = CoreManager.Current.WorldFilter[e.Changed.Id];

                    tradeItemsAwaitingIdentity.Remove(e.Changed.Id);

                    if (itemBundle.GetCraftMode() == CraftMode.Trinket && itemBundle.GetItems().Contains(e.Changed.Id))
                    {
                        Util.WriteToDebugLog(
                            $"[Trinket] Ignoring duplicate ID event: " +
                            $"0x{e.Changed.Id:X8}");

                        return;
                    }

                    if (itemBundle.AddWorldObject(worldObject)) {
                        Util.WriteToDebugLog(itemBundle.GetOwner() + " showed me: " + "(" + worldObject.Id + ")" + Util.GetFullLootName(worldObject));

                        SendWeaponRecommendation(worldObject);

                        SendTrinketItemRemark(worldObject);

                        if (itemBundle.GetCraftMode() == CraftMode.InfiniteLeather || itemBundle.craftMode == CraftMode.InfiniteDye)
                            return;

                        if (e.Changed.ObjectClass == ObjectClass.Armor || e.Changed.ObjectClass == ObjectClass.Clothing || e.Changed.ObjectClass == ObjectClass.Jewelry || ItemBundle.IsWandOrWeapon(e.Changed)) {
                            itemBundle.tinkerCount = e.Changed.Values(LongValueKey.NumberTimesTinkered, 0);
                        }
                    }
                    else {
                        if (itemBundle.GetInvalidReason() != null) {
                            ChatManager.Tell(itemBundle.GetOwner(), itemBundle.GetInvalidReason());
                        }
                        else {
                            ChatManager.Tell(itemBundle.GetOwner(), "Something went wrong!  Please start over.");
                        }

                        if (itemBundle.GetCraftMode() == CraftMode.Trinket)
                        {
                            Util.WriteToDebugLog(
                                "[Trinket] Item validation failed: " +
                                itemBundle.GetInvalidReason());

                            _machine.ChangeState(
                                new BotTrading_TradeCancelledState(
                                    itemBundle));

                            return;
                        }

                        selfResetTrade = true;
                        CoreManager.Current.Actions.TradeReset();
                        itemBundle.ClearItems();

                        System.Threading.Timer timer = null;
                        timer = new System.Threading.Timer((obj) => {
                            _machine.ChangeState(new BotTrading_AwaitingItemsState(itemBundle));
                            timer.Dispose();
                        },
                                    null, 1000, System.Threading.Timeout.Infinite);
                    }
                }
            }
            catch (Exception ex) { Util.LogException(ex); }
        }

        public void RespondWithItemRemark(WorldObject wo) {
            string message = "";

            if (ItemBundle.IsWandOrWeapon(wo)) {
                if (wo.ObjectClass == ObjectClass.WandStaffOrb) {
                    message = String.Format("That's a sweet looking {0}!", Util.GetItemName(wo));
                }
                else {
                    message = String.Format("That's a deadly looking {0}!", Util.GetItemName(wo));
                }
            }
            else if (Salvage.IsSalvage(wo)) {
                SalvageData d = Salvage.GetFromWorldObject(wo);
                WorldObject weapon = itemBundle.GetWeapon();

                if (weapon != null) {
                    message = String.Format("This {0} is gonna make your {1} even better!", d.Name, weapon.Name);
                }
                else {
                    message = String.Format("This {0} is gonna go great on something!", d.Name);
                }
            }

            if (message.Length > 0) {
                ChatManager.Tell(itemBundle.GetOwner(), message);
            }
        }

        private DateTime startedThinking = DateTime.UtcNow;
        private bool hasSentTimeoutWarning = false;

        public void Think(Machine machine) {
            if (hasSentTimeoutWarning == false && DateTime.UtcNow - startedThinking > TimeSpan.FromSeconds(90)) {
                hasSentTimeoutWarning = true;
                ChatManager.Tell(itemBundle.GetOwner(), "This bot session will timeout in 30 seconds unless you complete the trade.");
            }

            if (DateTime.UtcNow - startedThinking > TimeSpan.FromSeconds(120)) {
                ChatManager.Tell(itemBundle.GetOwner(), "This bot session has timed out.");
                CoreManager.Current.Actions.TradeEnd();
                _machine.ChangeState(new BotTrading_TradeCancelledState(itemBundle));
                return;
            }

            if (tradeItemsAwaitingIdentity.Count > 0) {
                //Util.WriteToChat("Waiting to ID " + tradeItemsAwaitingIdentity.Count + " items.");
                return;
            }
            else {
                if (tradeAccepted) {
                    if (itemBundle.CheckIsValidFinal()) {

                        tradeAccepted = true;

                        if (itemBundle.GetCraftMode() == CraftMode.Trinket)
                        {
                            Util.WriteToDebugLog(
                                "[Trinket] Entering material selection.");

                            _machine.ChangeState(
                                new BotTrinket_SelectMaterialsState(
                                    itemBundle));

                            return;
                        }

                        CoreManager.Current.Actions.TradeAccept();

                        Util.WriteToChat("ItemBundle is valid: " + itemBundle.GetItemNames());

                        //ChatManager.Tell(itemBundle.GetOwner(), "I got your: " + itemBundle.GetItemNames());
                        _machine.ChangeState(new BotTrading_FinishedState(itemBundle));
                    }
                    else {
                        Util.WriteToChat("ItemBundle is invalid: " + itemBundle.GetInvalidReason());

                        ChatManager.Tell(itemBundle.GetOwner(), itemBundle.GetInvalidReason());
                        _machine.ChangeState(new BotTrading_TradeCancelledState(itemBundle));
                    }
                }
            }
        }

        public ItemBundle GetItemBundle() {
            return null;
        }

        private void SendWeaponRecommendation(WorldObject wo)
        {
            try
            {
                if (itemBundle.GetCraftMode() !=
                    CraftMode.WeaponTinkering)
                {
                    return;
                }

                if (wo == null ||
                    !wo.HasIdData ||
                    wo.ObjectClass != ObjectClass.MeleeWeapon ||
                    analyzedWeapons.Contains(wo.Id))
                {
                    return;
                }

                var analysis = IronGraniteAdvisor.Analyze(wo);

                if (analysis == null)
                    return;

                analyzedWeapons.Add(wo.Id);

                var owner = itemBundle.GetOwner();

                if (analysis.AvailableTinks == 0)
                {
                    if (analysis.ReserveImbue)
                    {
                        ChatManager.Tell(
                            owner,
                            "Only the reserved imbue slot remains.");
                    }
                    else
                    {
                        ChatManager.Tell(
                            owner,
                            "This weapon has no remaining tink slots.");
                    }

                    return;
                }

                var current = analysis.Current;
                var optimal = analysis.Optimal;

                var currentBuffed = analysis.CurrentBuffed;
                var optimalBuffed = analysis.OptimalBuffed;

                ChatManager.Tell(
                    owner,
                    $"Weapon: {analysis.WeaponName} | " +
                    $"Damage: {current.MinimumDamage:F1}-" +
                    $"{current.MaximumDamage:F0} | " +
                    $"Variance: {current.Variance:P1}.");

                ChatManager.Tell(owner,
                    $"Assuming Blood Drinker VIII " +
                    $"(+{analysis.BloodDrinkerBonus}) | " +
                    IronGraniteAdvisor.GetBloodThirstName(
                        analysis.BloodThirstBonus) +
                    $" (+{analysis.BloodThirstBonus}).");

                string reserved =
                    analysis.ReserveImbue
                        ? " + 1 imbue slot"
                        : "";

                ChatManager.Tell(
                    owner,
                    $"Available: {analysis.AvailableTinks} " +
                    $"damage tinks{reserved}.");

                ChatManager.Tell(
                    owner,
                    $"Recommended: {optimal.Iron} Iron, " +
                    $"{optimal.Granite} Granite.");

                ChatManager.Tell(
                    owner,
                    $"Projected raw damage: " +
                    $"{optimal.MinimumDamage:F1}-" +
                    $"{optimal.MaximumDamage:F0}.");

                ChatManager.Tell(
                    owner,
                    $"Buffed damage: " +
                    $"{currentBuffed.MinimumDamage:F1}-" +
                    $"{currentBuffed.MaximumDamage:F0} -> " +
                    $"{optimalBuffed.MinimumDamage:F1}-" +
                    $"{optimalBuffed.MaximumDamage:F0} | " +
                    $"Avg +{optimalBuffed.ImprovementPercent:F2}%.");
            }
            catch (Exception ex)
            {
                Util.LogException(ex);
            }
        }
        private void SendTrinketItemRemark(WorldObject wo)
        {
            if (itemBundle.GetCraftMode() !=
                CraftMode.Trinket)
            {
                return;
            }

            var owner = itemBundle.GetOwner();

            if (TrinketTradeValidator.IsTrinket(wo))
            {
                ChatManager.Tell(
                    owner,
                    $"Trinket: {wo.Name}.");

                return;
            }

            if (ArmatureHelper.IsEmptyArmature(wo))
            {
                ChatManager.Tell(itemBundle.GetOwner(),
                    $"{ArmatureHelper.GetTier(wo)} armature " +
                    $"x{ArmatureHelper.GetQuantity(wo)} recognized.");

                return;
            }

            if (ArmatureHelper.IsGearcraftSalvage(wo))
            {
                var material = (Material)wo.Values(
                    LongValueKey.Material);

                ChatManager.Tell(
                    owner,
                    $"{Salvage.GetName(wo)}: " +
                    ArmatureHelper.GetEffectName(material) +
                    ".");
            }
        }

    }
}
