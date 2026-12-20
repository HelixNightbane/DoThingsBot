using Decal.Adapter;
using Decal.Adapter.Wrappers;
using DoThingsBot.Chat;
using System;
using System.Collections.Generic;
using System.Text;
using DoThingsBot.Accounts;
using DoThingsBot.Lib;

namespace DoThingsBot.FSM.States {
    class BotSummonPortalState : IBotState {
        public string Name { get => "BotSummonPortalState"; }

        private ItemBundle itemBundle;
        private string portalGemName;
        private bool gemUseRequested;
        private int gemCountBeforeUse;
        private DateTime gemUseRequestedAtUtc;
        private bool bailEarly = false;
        private CharacterPortalConfiguration portalConfiguration;

        public BotSummonPortalState(ItemBundle items) {
            itemBundle = items;
        }

        public void Enter(Machine machine) {
            portalConfiguration = CharacterPortalConfiguration.Active;

            if (itemBundle.GetCraftMode() == CraftMode.PrimaryPortal) {
                CoreManager.Current.Actions.FaceHeading(portalConfiguration.PrimaryPortalHeading, true);
                ChatManager.Tell(itemBundle.GetOwner(), String.Format("I am summoning a portal to {0}.", portalConfiguration.PrimaryPortalLocation));
                ChatManager.Say(String.Format("I am summoning a portal to {0}.", portalConfiguration.PrimaryPortalLocation));

            }
            else if (itemBundle.GetCraftMode() == CraftMode.SecondaryPortal) {
                CoreManager.Current.Actions.FaceHeading(portalConfiguration.SecondaryPortalHeading, true);
                ChatManager.Tell(itemBundle.GetOwner(), String.Format("I am summoning a portal to {0}.", portalConfiguration.SecondaryPortalLocation));
                ChatManager.Say(String.Format("I am summoning a portal to {0}.", portalConfiguration.SecondaryPortalLocation));
            }

            else
            {
                var portalGemCommands =
                    Config.Portals.PortalGemCommands();

                if (!portalGemCommands.TryGetValue(
                    itemBundle.GetPortalCommand(),
                    out var portalGem))
                {
                    ChatManager.Tell(
                        itemBundle.GetOwner(),
                        "Invalid portal gem command.");

                    bailEarly = true;
                    return;
                }

                portalGemName = portalGem.Name;

                if (!PortalGemInventory.TryFind(
                    portalGemName, out int gemId))
                {
                    ChatManager.Tell(
                        itemBundle.GetOwner(),
                        "Sorry, I am out of " + portalGemName);

                    bailEarly = true;
                    return;
                }

                CoreManager.Current.Actions.FaceHeading(
                    portalGem.Heading, true);

                ChatManager.Tell(
                    itemBundle.GetOwner(),
                    "I am using a " + portalGemName + ".");

                ChatManager.Say(
                    "I am using a " + portalGemName + ".");
            }

        }

        public void Exit(Machine machine) {
            //Util.WriteToChat("Exited Idle State.");

            CoreManager.Current.Actions.FaceHeading(Config.Bot.DefaultHeading.Value, true);
        }

        private DateTime lastThought = DateTime.UtcNow;
        private DateTime firstThought = DateTime.UtcNow;
        private bool didCastSpell = false;

        public void Think(Machine machine) {
            if (DateTime.UtcNow - firstThought > TimeSpan.FromSeconds(20))
            {
                Util.EnsureCombatState(CombatState.Peace);

                ChatManager.Tell(
                    itemBundle.GetOwner(),
                    "Something went wrong, I was unable to summon the portal.");

                Globals.DoThingsBot.ReportAccountPortalResult(
                    itemBundle.GetOwner(),
                    false,
                    "Portal summon timed out.");

                Finished(machine);
                return;
            }

            if (DateTime.UtcNow - lastThought > TimeSpan.FromSeconds(2)) {
                lastThought = DateTime.UtcNow;

                if (bailEarly)
                {
                    Globals.DoThingsBot.ReportAccountPortalResult(
                        itemBundle.GetOwner(),
                        false,
                        "Portal validation failed.");

                    Finished(machine);
                    return;
                }

                if (itemBundle.GetCraftMode() == CraftMode.PrimaryPortal || itemBundle.GetCraftMode() == CraftMode.SecondaryPortal) {
                    CastSummonPortal(machine);
                }
                else {
                    UsePortalGem(machine);
                }
            }
        }


        private void UsePortalGem(Machine machine)
        {
            if (gemUseRequested)
            {
                int remaining =
                    PortalGemInventory.GetCount(portalGemName);

                if (remaining < gemCountBeforeUse)
                {
                    Util.WriteToDebugLog(
                        $"[PortalGem] Consumption confirmed: " +
                        $"{portalGemName} | " +
                        $"{gemCountBeforeUse} -> {remaining}");

                    Globals.Stats.AddPlayerPortalSummoned(
                        itemBundle.GetOwner(),
                        portalGemName);

                    Globals.DoThingsBot.ReportAccountPortalResult(
                        itemBundle.GetOwner(),
                        true,
                        "Portal gem consumed: " + portalGemName);

                    Globals.DoThingsBot.RequestComponentSnapshot();

                    Finished(machine);
                    return;
                }

                if (DateTime.UtcNow - gemUseRequestedAtUtc >
                    TimeSpan.FromSeconds(12))
                {
                    ChatManager.Tell(
                        itemBundle.GetOwner(),
                        "Unable to confirm portal gem use.");

                    Globals.DoThingsBot.ReportAccountPortalResult(
                        itemBundle.GetOwner(),
                        false,
                        "Portal gem consumption not confirmed.");

                    Globals.DoThingsBot.RequestComponentSnapshot();

                    Finished(machine);
                }

                return;
            }

            if (Globals.Core.Actions.BusyState != 0)
                return;

            if (!Util.EnsureCombatState(CombatState.Peace))
                return;

            if (!PortalGemInventory.TryFind(
                portalGemName, out int gemId))
            {
                ChatManager.Tell(
                    itemBundle.GetOwner(),
                    "Portal gem is no longer available.");

                Globals.DoThingsBot.ReportAccountPortalResult(
                    itemBundle.GetOwner(),
                    false,
                    "Portal gem unavailable.");

                Globals.DoThingsBot.RequestComponentSnapshot();

                Finished(machine);
                return;
            }

            gemCountBeforeUse =
                PortalGemInventory.GetCount(portalGemName);

            gemUseRequested = true;
            gemUseRequestedAtUtc = DateTime.UtcNow;

            Util.WriteToDebugLog(
                $"[PortalGem] Using {portalGemName} | " +
                $"ID={gemId} | Stock={gemCountBeforeUse}");

            Globals.Core.Actions.UseItem(gemId, 0);
        }


        private void CastSummonPortal(Machine machine) {
            if (didCastSpell == false) {
                // enter magic combat state before casting buffs
                if (!Util.EnsureCombatState(CombatState.Magic)) return;

                // make sure we have enough stamina
                if (!Spells.EnsureEnoughStamina()) return;

                // make sure we have enough mana
                if (!Spells.EnsureEnoughMana()) return;

                int spellId = itemBundle.GetCraftMode() == CraftMode.PrimaryPortal ? 157 : 2648;

                CoreManager.Current.Actions.CastSpell(spellId, CoreManager.Current.CharacterFilter.Id);

                didCastSpell = true;
            }
            else {
                // make sure we are in peace mode
                if (!Util.EnsureCombatState(CombatState.Peace)) return;

                var portalLocation = itemBundle.GetCraftMode() == CraftMode.PrimaryPortal ? portalConfiguration.PrimaryPortalLocation : portalConfiguration.SecondaryPortalLocation;
                Globals.Stats.AddPlayerPortalSummoned(itemBundle.GetOwner(), portalLocation);

                Globals.DoThingsBot.ReportAccountPortalResult(
                    itemBundle.GetOwner(),
                    true,
                    "Portal summoned to " + portalLocation);

                Finished(machine);
            }
        }

        private void Finished(Machine machine) {
            itemBundle.SetEquipMode(EquipMode.Idle);
            machine.ChangeState(new BotFinishState(machine.CurrentState.GetItemBundle()));
        }

        public ItemBundle GetItemBundle() {
            return itemBundle;
        }
    }
}
