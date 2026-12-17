using System;
using System.Collections.Generic;
using System.Linq;
using Decal.Adapter;
using Decal.Adapter.Wrappers;

namespace DoThingsBot.Lib
{
    public enum ArmatureTier
    {
        Unknown = 0,
        Minor = 1,
        Moderate = 2,
        Major = 3
    }

    public enum ArmatureStage
    {
        Unknown = 0,
        Empty = 1,
        Prepared = 2,
        Completed = 3
    }

    public static class ArmatureHelper
    {
        public const int EmptyMajorWcid = 41508;
        public const int EmptyModerateWcid = 41507;
        public const int EmptyMinorWcid = 41509;
        public const int PreparedMajorWcid = 41502;
        public static ArmatureTier GetTier(
            WorldObject wo)
        {
            if (wo == null ||
                string.IsNullOrEmpty(wo.Name))
            {
                return ArmatureTier.Unknown;
            }

            string name = wo.Name;

            if (name.IndexOf(
                    "Armature",
                    StringComparison.OrdinalIgnoreCase) < 0)
            {
                return ArmatureTier.Unknown;
            }

            if (name.IndexOf(
                    "Major",
                    StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return ArmatureTier.Major;
            }

            if (name.IndexOf(
                    "Moderate",
                    StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return ArmatureTier.Moderate;
            }

            if (name.IndexOf(
                    "Minor",
                    StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return ArmatureTier.Minor;
            }

            return ArmatureTier.Unknown;
        }

        public static bool IsArmature(WorldObject wo)
        {
            return GetTier(wo) != ArmatureTier.Unknown;
        }

        public static bool IsEmptyArmature(WorldObject wo)
{
    if (wo == null ||
        wo.ObjectClass != ObjectClass.CraftedAlchemy)
    {
        return false;
    }

    switch (wo.Name)
    {
        case "Major Item Tinkering Armature":
        case "Moderate Item Tinkering Armature":
        case "Minor Item Tinkering Armature":
            return true;

        default:
            return false;
    }
}

        public static bool IsValidMaterial(
            Material material)
        {
            switch (material)
            {
                case Material.AMBER:
                case Material.DIAMOND:
                case Material.GROMNIE_HIDE:
                case Material.PYREAL:
                case Material.RUBY:
                case Material.SAPPHIRE:
                    return true;

                default:
                    return false;
            }
        }

        public static bool IsGearcraftSalvage(
            WorldObject wo)
        {
            if (wo == null || IsArmature(wo))
                return false;

            if (wo == null ||
                !wo.HasIdData ||
                !Salvage.IsSalvage(wo) ||
                Salvage.IsSalvageFP(wo))
            {
                return false;
            }

            return IsValidMaterial(
                (Material)wo.Values(
                    LongValueKey.Material));
        }

        public static string GetEffectName(
            Material material)
        {
            switch (material)
            {
                case Material.DIAMOND:
                    return "Augmented Damage";

                case Material.GROMNIE_HIDE:
                    return "Augmented Damage Reduction";

                case Material.RUBY:
                    return "Augmented Health";

                case Material.AMBER:
                    return "Augmented Stamina";

                case Material.SAPPHIRE:
                    return "Augmented Mana";

                case Material.PYREAL:
                    return "Augmented Understanding";

                default:
                    return "Unknown";
            }
        }

        public static string GetEffectDescription(
            Material material,
            ArmatureTier tier)
        {
            int level = (int)tier;

            if (level < 1 || level > 3)
                return "Unknown";

            switch (material)
            {
                case Material.DIAMOND:
                    return $"+{level} Damage Rating";

                case Material.GROMNIE_HIDE:
                    return $"+{level} Damage Reduction";

                case Material.RUBY:
                    return $"+{level * 5} Health";

                case Material.AMBER:
                    return $"+{level * 10} Stamina";

                case Material.SAPPHIRE:
                    return $"+{level * 10} Mana";

                case Material.PYREAL:
                    return $"+{level * 2}% XP";

                default:
                    return "Unknown";
            }
        }

        public static double GetMaximumChance(
            ArmatureTier tier,
            bool hasCharmedSmith)
        {
            switch (tier)
            {
                case ArmatureTier.Major:
                    return 100.0 / 3.0 +
                        (hasCharmedSmith ? 5.0 : 0.0);

                case ArmatureTier.Moderate:
                case ArmatureTier.Minor:
                    return 100.0;

                default:
                    return 0.0;
            }
        }
        public static bool IsPreparedArmature(WorldObject wo)
        {
            if (wo == null ||
                !wo.HasIdData ||
                wo.ObjectClass != ObjectClass.Salvage ||
                !IsArmature(wo))
            {
                return false;
            }

            return string.IsNullOrEmpty(
                wo.Values(StringValueKey.ImbuedBy, ""));
        }

        public static bool IsCompletedArmature(WorldObject wo)
        {
            if (wo == null ||
                !wo.HasIdData ||
                wo.ObjectClass != ObjectClass.Salvage ||
                !IsArmature(wo))
            {
                return false;
            }

            return !string.IsNullOrEmpty(
                wo.Values(StringValueKey.ImbuedBy, ""));
        }
        public static bool HasAppliedTier(
    WorldObject wo,
    ArmatureTier tier)
        {
            return !string.IsNullOrEmpty(
                GetAppliedEffect(wo, tier));
        }

        public static string GetAppliedEffect(
            WorldObject wo,
            ArmatureTier tier)
        {
            if (wo == null || !wo.HasIdData)
                return null;

            string suffix;

            switch (tier)
            {
                case ArmatureTier.Major:
                    suffix = " III";
                    break;

                case ArmatureTier.Moderate:
                    suffix = " II";
                    break;

                case ArmatureTier.Minor:
                    suffix = " I";
                    break;

                default:
                    return null;
            }

            for (int i = 0; i < wo.SpellCount; i++)
            {
                string name =
                    Spells.GetNameFromId(wo.Spell(i));

                if (string.IsNullOrEmpty(name))
                    continue;

                if (!name.StartsWith(
                        "Augmented ",
                        StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (name.EndsWith(
                        suffix,
                        StringComparison.OrdinalIgnoreCase))
                {
                    return name;
                }
            }

            return null;
        }
        public static bool VerifyAppliedEffect(
    WorldObject trinket,
    TrinketStep step)
        {
            if (trinket == null || step == null)
                return false;

            string applied = GetAppliedEffect(
                trinket,
                step.Tier);

            if (string.IsNullOrEmpty(applied))
                return false;

            string expected =
                GetEffectName(step.Material);

            return applied.StartsWith(
                expected + " ",
                StringComparison.OrdinalIgnoreCase);
        }
        public static int GetQuantity(WorldObject wo)
        {
            if (wo == null || !IsArmature(wo))
                return 0;

            return Math.Max(
                1,
                wo.Values(LongValueKey.StackCount, 1));
        }

        public static int GetTotalQuantity(
            IEnumerable<WorldObject> armatures)
        {
            return armatures.Sum(w => GetQuantity(w));
        }
    }
}
