using DoThingsBot.Accounts;
using System;
using System.Linq;

namespace DoThingsBot.Accounts
{
    public sealed class CharacterServiceSnapshot
    {
        public DateTime CapturedAtUtc { get; set; }

        public string PrimaryPortalLocation { get; set; }
        public string PrimaryPortalCommand { get; set; }
        public int PrimaryPortalHeading { get; set; }

        public string SecondaryPortalLocation { get; set; }
        public string SecondaryPortalCommand { get; set; }
        public int SecondaryPortalHeading { get; set; }

        public bool HasBrillianceFocus { get; set; }
        public string BrillianceFocusName { get; set; }

        public static CharacterServiceSnapshot Capture()
        {
            var snapshot = new CharacterServiceSnapshot
            {
                CapturedAtUtc = DateTime.UtcNow,

                PrimaryPortalLocation =
                    Config.Portals.PrimaryPortalTieLocation.Value,

                PrimaryPortalCommand =
                    Config.Portals.PrimaryPortalExtraCommand.Value,

                PrimaryPortalHeading =
                    Config.Portals.PrimaryPortalHeading.Value,

                SecondaryPortalLocation =
                    Config.Portals.SecondaryPortalTieLocation.Value,

                SecondaryPortalCommand =
                    Config.Portals.SecondaryPortalExtraCommand.Value,

                SecondaryPortalHeading =
                    Config.Portals.SecondaryPortalHeading.Value
            };

            var inventory =
                Decal.Adapter.CoreManager.Current
                    .WorldFilter.GetInventory();

            try
            {
                foreach (var item in inventory)
                {
                    if (item == null || item.Id == 0)
                        continue;

                    if (!Lib.BrillianceFocus.Matches(item))
                        continue;

                    if (!Config.Equipment.BrillEquipmentIds
                        .Value.Contains(item.Id))
                    {
                        continue;
                    }

                    snapshot.HasBrillianceFocus = true;
                    snapshot.BrillianceFocusName = item.Name;

                    break;
                }
            }
            finally
            {
                inventory.Dispose();
            }

            return snapshot;
        }
    }
}
