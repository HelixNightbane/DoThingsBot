using System;
using System.Collections.Generic;
using Decal.Adapter;
using Decal.Adapter.Wrappers;

namespace DoThingsBot.Lib
{
    public static class TinkeringCalculator
    {

        private static readonly float[] AttemptModifiers = {
            1.0f,
            1.1f,
            1.3f,
            1.6f,
            2.0f,
            2.5f,
            3.0f,
            3.5f,
            4.0f,
            4.5f
        };

        public static float GetMaterialModifier(Material material)
        {
            switch (material)
            {
                case Material.GOLD:
                case Material.OAK:
                    return 10.0f;

                case Material.ALABASTER:
                case Material.DILLO_HIDE:
                case Material.BRASS:
                case Material.BRONZE:
                case Material.CERAMIC:
                case Material.GRANITE:
                case Material.LINEN:
                case Material.MARBLE:
                case Material.MOONSTONE:
                case Material.OPAL:
                case Material.PINE:
                case Material.REEDSHARK_HIDE:
                case Material.VELVET:
                case Material.WOOL:
                    return 11.0f;

                case Material.EBONY:
                case Material.GREEN_GARNET:
                case Material.IRON:
                case Material.MAHOGANY:
                case Material.PORCELAIN:
                case Material.SATIN:
                case Material.STEEL:
                case Material.TEAK:
                    return 12.0f;

                case Material.BLOODSTONE:
                case Material.CARNELIAN:
                case Material.CITRINE:
                case Material.HEMATITE:
                case Material.LAVENDER_JADE:
                case Material.MALACHITE:
                case Material.RED_JADE:
                case Material.ROSE_QUARTZ:
                    return 25.0f;

                default:
                    return 20.0f;
            }
        }
        public static int GetEffectiveSkill(TinkerType type)
        {
            var cf = CoreManager.Current.CharacterFilter;

            switch (type)
            {
                case TinkerType.Weapon:
                    return cf.EffectiveSkill[
                        CharFilterSkillType.WeaponTinkering];

                case TinkerType.MagicItem:
                    return cf.EffectiveSkill[
                        CharFilterSkillType.MagicItemTinkering];

                case TinkerType.Armor:
                    return cf.EffectiveSkill[
                        CharFilterSkillType.ArmorTinkering];

                case TinkerType.Item:
                    return cf.EffectiveSkill[
                        CharFilterSkillType.ItemTinkering];

                default:
                    throw new ArgumentException(
                        $"Unknown tinkering skill type: {type}");
            }
        }
        public static int CalculateDifficulty(
            Material material,
            double itemWorkmanship,
            double salvageWorkmanship,
            int previousTinks)
        {

            if (previousTinks < 0 || previousTinks >= 10)
                throw new ArgumentOutOfRangeException(
                    nameof(previousTinks));

            float materialMod = GetMaterialModifier(material);

            float workmanshipMod =
                salvageWorkmanship >= itemWorkmanship
                ? 2.0f
                : 1.0f;

            float attemptMod =
                AttemptModifiers[previousTinks];

            return (int)Math.Floor(
                (
                    materialMod * 5.0f
                    + itemWorkmanship * materialMod * 2.0f
                    - salvageWorkmanship * workmanshipMod
                    * materialMod / 5.0f
                ) * attemptMod
            );
        }

        // Returns a percentage between 0 and 100.
        public static double CalculateSuccessChance(
            Material material,
            double itemWorkmanship,
            double salvageWorkmanship,
            int previousTinks,
            int effectiveSkill,
            int craftsmanRanks,
            bool isImbue,
            bool hasCharmedSmith,
            bool isFoolproof,
            bool logCalculation = true)
        {
            if (previousTinks < 0 || previousTinks >= 10)
                throw new ArgumentOutOfRangeException(
                    nameof(previousTinks));

            if (isFoolproof)
                return 100.0;

            int difficulty = CalculateDifficulty(
                material,
                itemWorkmanship,
                salvageWorkmanship,
                previousTinks);

            int skill = effectiveSkill + craftsmanRanks;

            if (logCalculation)
            {
                Util.WriteToDebugLog(
                    $"[TinkerCalc] Material={material}, " +
                    $"ItemWK={itemWorkmanship:F6}, " +
                    $"SalvageWK={salvageWorkmanship:F6}, " +
                    $"PreviousTinks={previousTinks}, " +
                    $"EffectiveSkill={effectiveSkill}, " +
                    $"Craftsman={craftsmanRanks}, " +
                    $"TotalSkill={skill}, " +
                    $"Difficulty={difficulty}, " +
                    $"Imbue={isImbue}, " +
                    $"CharmedSmith={hasCharmedSmith}");
            }
            double chance = 1.0 -
                (1.0 / (1.0 + Math.Exp(
                    0.03f * (skill - difficulty))));

            if (isImbue)
            {
                chance /= 3.0;

                if (hasCharmedSmith)
                    chance += 0.05;
            }

            if (logCalculation)
            {
                Util.WriteToDebugLog(
                    $"[TinkerCalc] Tink {previousTinks + 1}: " +
                    $"Calculated chance={chance * 100:F10}%");
            }

            return Math.Max(
                0.0, Math.Min(100.0, chance * 100.0));
        }
        public static double CalculateSuccessChance(
    WorldObject target,
    WorldObject salvage,
    int craftsmanRanks,
    bool hasCharmedSmith)
        {

            var material = (Material)salvage.Values(
                LongValueKey.Material);

            var tinkerType = Salvage.GetFromWorldObject(
                salvage).tinkerType;

            int effectiveSkill = GetEffectiveSkill(tinkerType);

            return CalculateSuccessChance(
                material,
                target.Values(LongValueKey.Workmanship),
                salvage.Values(DoubleValueKey.SalvageWorkmanship),
                target.Values(LongValueKey.NumberTimesTinkered),
                effectiveSkill,
                craftsmanRanks,
                Salvage.IsImbueSalvage(salvage),
                hasCharmedSmith,
                Salvage.IsSalvageFP(salvage));
        }
        public static double CalculateSuccessChance(
            WorldObject target,
            WorldObject salvage,
            int previousTinks,
            int craftsmanRanks,
            bool hasCharmedSmith)
        {
            var material = (Material)salvage.Values(
                LongValueKey.Material);

            var tinkerType = Salvage.GetFromWorldObject(
                salvage).tinkerType;

            int effectiveSkill = GetEffectiveSkill(tinkerType);

            return CalculateSuccessChance(
                material,
                target.Values(LongValueKey.Workmanship),
                salvage.Values(DoubleValueKey.SalvageWorkmanship),
                previousTinks,
                effectiveSkill,
                craftsmanRanks,
                Salvage.IsImbueSalvage(salvage),
                hasCharmedSmith,
                Salvage.IsSalvageFP(salvage));
        }
        public static void BuildTinkPlan(
    ItemBundle bundle,
    IList<WorldObject> orderedSalvages,
    int craftsmanRanks,
    bool hasCharmedSmith)
        {

            bundle.TinkPlanApproved = false;
            bundle.PlannedTinkChances.Clear();
            bundle.PlannedTinkOrder.Clear();
            bundle.OverallTinkChance = 0;

            var target = bundle.GetTargetItem();

            if (target == null || !target.HasIdData)
                throw new InvalidOperationException(
                    "Invalid tinkering target.");

            int tinkCount = target.Values(
                LongValueKey.NumberTimesTinkered);

            double overallChance = 1.0;

            foreach (var salvage in orderedSalvages)
            {

                if (salvage == null || !salvage.HasIdData)
                    throw new InvalidOperationException(
                        "Invalid salvage in tinkering plan.");

                double chance = CalculateSuccessChance(
                    target,
                    salvage,
                    tinkCount,
                    craftsmanRanks,
                    hasCharmedSmith);

                bundle.PlannedTinkOrder.Add(salvage.Id);
                bundle.PlannedTinkChances.Add(
                    salvage.Id, chance);

                overallChance *= chance / 100.0;

                tinkCount++;
            }

            bundle.OverallTinkChance = overallChance * 100.0;
        }
        public static string FormatPercentage(double chance)
        {
            if (chance >= 100.0)
                return "100%";

            if (chance > 99.99)
                return ">99.99%";

            if (chance > 0.0 && chance < 0.01)
                return "<0.01%";

            return chance.ToString("F2") + "%";
        }
    }
}