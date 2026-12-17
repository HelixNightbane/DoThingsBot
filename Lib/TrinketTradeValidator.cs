
using System;
using System.Collections.Generic;
using System.Linq;
using Decal.Adapter;
using Decal.Adapter.Wrappers;

namespace DoThingsBot.Lib
{
    public static class TrinketTradeValidator
    {
        private const int TrinketSlot = 0x04000000;

        public static bool IsTrinket(WorldObject wo)
        {
            if (wo == null ||
                !wo.HasIdData ||
                wo.ObjectClass != ObjectClass.Jewelry)
            {
                return false;
            }

            int slots = wo.Values(
                LongValueKey.EquipableSlots, 0);

            return (slots & TrinketSlot) != 0;
        }

        public static List<WorldObject> GetItems(
            ItemBundle bundle)
        {
            var items = new List<WorldObject>();

            foreach (int id in bundle.GetItems())
            {
                var wo =
                    CoreManager.Current.WorldFilter[id];

                if (wo != null && wo.HasIdData)
                    items.Add(wo);
            }

            return items;
        }

        public static List<WorldObject> GetArmatures(
            ItemBundle bundle)
        {
            return GetItems(bundle)
                .Where(ArmatureHelper.IsEmptyArmature)
                .OrderByDescending(ArmatureHelper.GetTier)
                .ToList();
        }

        public static List<WorldObject> GetSalvage(
            ItemBundle bundle)
        {
            return GetItems(bundle)
                .Where(ArmatureHelper.IsGearcraftSalvage)
                .ToList();
        }

        public static List<WorldObject> GetTrinkets(
    ItemBundle bundle)
        {
            return GetItems(bundle)
                .Where(IsTrinket)
                .OrderBy(w => w.Id)
                .ToList();
        }

        // Temporary compatibility with the old states.
        public static WorldObject GetTrinket(
            ItemBundle bundle)
        {
            return GetTrinkets(bundle).FirstOrDefault();
        }


        public static bool Validate(
            IEnumerable<WorldObject> items,
            bool final,
            out string reason)
        {
            reason = "";

            int trinkets = 0;
            int armatureCount = 0;
            int salvageBags = 0;

            var ids = new HashSet<int>();

            foreach (var wo in items)
            {
                if (wo == null || !wo.HasIdData)
                {
                    reason = "An item has not been identified.";
                    return false;
                }

                if (!ids.Add(wo.Id))
                    continue;

                if (Util.IsValidBuffItem(wo) &&
                    Util.CanUseBuffItem(wo))
                {
                    continue;
                }

                if (IsTrinket(wo))
                {
                    trinkets++;
                    continue;
                }

                if (ArmatureHelper.IsArmature(wo))
                {
                    if (!ArmatureHelper.IsEmptyArmature(wo))
                    {
                        reason =
                            "I currently only support " +
                            "empty armatures.";

                        return false;
                    }

                    if (ArmatureHelper.GetTier(wo) ==
                        ArmatureTier.Unknown)
                    {
                        reason = "Unknown armature tier.";
                        return false;
                    }

                    armatureCount += Math.Max(1,wo.Values(LongValueKey.StackCount, 1));

                    continue;
                }

                if (ArmatureHelper.IsGearcraftSalvage(wo))
                {
                    salvageBags++;
                    continue;
                }

                reason =
                    $"I cannot use {wo.Name} " +
                    "for trinket crafting.";

                return false;
            }

            if (!final)
                return true;

            if (trinkets < 1)
            {
                reason = "Please add at least one trinket.";
                return false;
            }

            if (armatureCount < 1)
            {
                reason = "Please add at least one armature.";
                return false;
            }

            if (salvageBags < 1)
            {
                reason = "Please add compatible salvage.";
                return false;
            }

            return true;
        }


        public static bool CanAdd(
            ItemBundle bundle,
            WorldObject candidate,
            out string reason)
        {
            var items = GetItems(bundle);

            if (candidate != null &&
                !items.Any(w => w.Id == candidate.Id))
            {
                items.Add(candidate);
            }

            return Validate(
                items,
                false,
                out reason);
        }

        public static bool ValidateFinal(
            ItemBundle bundle,
            out string reason)
        {
            return Validate(
                GetItems(bundle),
                true,
                out reason);
        }
    }
}
