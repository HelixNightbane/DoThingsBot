using System;
using System.Collections.Generic;
using Decal.Adapter;
using Decal.Adapter.Wrappers;

namespace DoThingsBot.Lib
{
    public static class TinkeringEquipment
    {
        public static EquipMode GetEquipMode(
            TinkerType type)
        {
            switch (type)
            {
                case TinkerType.Armor:
                    return EquipMode.TinkerArmor;

                case TinkerType.Weapon:
                    return EquipMode.TinkerWeapon;

                case TinkerType.Item:
                    return EquipMode.TinkerItem;

                case TinkerType.MagicItem:
                    return EquipMode.TinkerMagic;

                default:
                    throw new ArgumentException(
                        "Unknown tinkering skill.");
            }
        }

        public static List<int> GetRequiredEquipment(
            TinkerType type)
        {
            switch (type)
            {
                case TinkerType.Armor:
                    return Config.Equipment
                        .ArmorTinkerEquipmentIds.Value;

                case TinkerType.Weapon:
                    return Config.Equipment
                        .WeaponTinkerEquipmentIds.Value;

                case TinkerType.Item:
                    return Config.Equipment
                        .ItemTinkerEquipmentIds.Value;

                case TinkerType.MagicItem:
                    return Config.Equipment
                        .MagicTinkerEquipmentIds.Value;

                default:
                    throw new ArgumentException(
                        "Unknown tinkering skill.");
            }
        }

        public static bool IsTinkeringMode(
            EquipMode mode)
        {
            return mode == EquipMode.Tinker ||
                   mode == EquipMode.TinkerArmor ||
                   mode == EquipMode.TinkerWeapon ||
                   mode == EquipMode.TinkerMagic ||
                   mode == EquipMode.TinkerItem;
        }

        public static bool Verify(
            TinkerType type,
            out string reason)
        {
            reason = "";

            var required =
                GetRequiredEquipment(type);

            if (required == null)
            {
                reason = "Equipment configuration unavailable.";
                return false;
            }

            var inventoryIds = new HashSet<int>();

            foreach (var item in
                CoreManager.Current.WorldFilter.GetInventory())
            {
                inventoryIds.Add(item.Id);
            }

            foreach (int id in required)
            {
                var wo =
                    CoreManager.Current.WorldFilter[id];

                if (wo == null ||
                    wo.Id == 0 ||
                    !inventoryIds.Contains(id))
                {
                    reason =
                        $"Equipment missing: 0x{id:X8}";

                    return false;
                }

                int equippedSlots = wo.Values(
                    LongValueKey.EquippedSlots, 0);

                if (equippedSlots == 0)
                {
                    reason =
                        $"Not equipped: {wo.Name}";

                    return false;
                }
            }

            return true;
        }
    }
}