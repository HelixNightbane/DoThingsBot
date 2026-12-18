
using System;
using System.Collections.Generic;
using System.Linq;
using Decal.Adapter;
using Decal.Adapter.Wrappers;

namespace DoThingsBot.Lib
{
    public sealed class TrinketMaterialSelector
    {
        private readonly TrinketJob job;

        private readonly List<ArmatureTier> tiers;

        private readonly List<WorldObject> salvages;

        private int currentIndex;

        public TrinketMaterialSelector(
            ItemBundle bundle)
        {
            job =
                TrinketBatchAllocator.CreateJob(
                    bundle);

            salvages =
                TrinketTradeValidator.GetSalvage(
                    bundle);

            tiers = new List<ArmatureTier>();

            foreach (var tier in new[]
            {
                ArmatureTier.Major,
                ArmatureTier.Moderate,
                ArmatureTier.Minor
            })
            {
                if (TrinketBatchAllocator
                    .GetAvailableArmatures(job, tier)
                    .Count > 0 &&
                    TrinketBatchAllocator
                    .GetEligibleTargets(job, tier)
                    .Count > 0)
                {
                    tiers.Add(tier);
                }
            }
        }

        public TrinketJob Job => job;

        public bool IsComplete =>
            currentIndex >= tiers.Count;

        public ArmatureTier CurrentTier =>
            IsComplete
                ? ArmatureTier.Unknown
                : tiers[currentIndex];

        public sealed class MaterialChoice
        {
            public Material Material { get; set; }

            public int Quantity { get; set; }

            public double MinimumWorkmanship
            { get; set; }

            public double MaximumWorkmanship
            { get; set; }
        }

        public List<MaterialChoice> GetAvailableMaterials()
        {
            return salvages
                .GroupBy(w =>
                    (Material)w.Values(
                        LongValueKey.Material))
                .Select(g =>
                    new MaterialChoice
                    {
                        Material = g.Key,

                        Quantity = g.Count(),

                        MinimumWorkmanship =
                            g.Min(w =>
                                w.Values(
                                    DoubleValueKey
                                        .SalvageWorkmanship)),

                        MaximumWorkmanship =
                            g.Max(w =>
                                w.Values(
                                    DoubleValueKey
                                        .SalvageWorkmanship))
                    })
                .OrderBy(c => c.Material.ToString())
                .ToList();
        }

        public bool Select(int number)
        {
            if (IsComplete)
                return false;

            var choices = GetAvailableMaterials();

            if (number < 1 ||
                number > choices.Count)
            {
                return false;
            }

            job.SelectedEffects[CurrentTier] =
                choices[number - 1].Material;

            currentIndex++;

            return true;
        }

        public void Skip()
        {
            if (IsComplete)
                return;

            job.SkippedTiers.Add(CurrentTier);

            currentIndex++;
        }

        public List<string> GetChoices()
        {
            var messages = new List<string>();

            if (IsComplete)
                return messages;

            int eligible =
                TrinketBatchAllocator
                    .GetEligibleTargets(
                        job, CurrentTier).Count;

            int armatureCount =
                ArmatureHelper.GetTotalQuantity(
                    TrinketBatchAllocator
                        .GetAvailableArmatures(
                            job, CurrentTier));

            messages.Add(
                $"{CurrentTier}: " +
                $"{eligible} eligible trinket(s), " +
                $"{armatureCount} armature(s).");

            messages.Add(
                $"Select material for {CurrentTier}:");

            var choices = GetAvailableMaterials();

            for (int i = 0;
                 i < choices.Count;
                 i++)
            {
                var choice = choices[i];

                messages.Add(
                    $"{i + 1}. " +
                    $"{choice.Material} x{choice.Quantity} " +
                    $"[w{choice.MinimumWorkmanship:0.##}" +
                    $"-{choice.MaximumWorkmanship:0.##}] - " +
                    ArmatureHelper.GetEffectDescription(
                        choice.Material,
                        CurrentTier));
            }

            messages.Add(
                "Reply with a number or 'skip'.");

            return messages;
        }

        public List<string> GetSummary()
        {
            var messages = new List<string>();

            messages.Add(
                $"Proposed order: " +
                $"{job.OriginalCount} trinket(s).");

            foreach (var tier in tiers)
            {
                Material material;

                if (!job.SelectedEffects.TryGetValue(
                    tier, out material))
                {
                    messages.Add($"{tier}: skipped.");

                    continue;
                }

                int available =
                    TrinketBatchAllocator
                        .GetAvailableCount(
                            job, tier, material);

                messages.Add(
                    $"{tier}: " +
                    ArmatureHelper.GetEffectDescription(
                        material, tier) +
                    $" - up to {available} application(s).");
            }

            messages.Add(
                "Major applications will be performed first.");

            messages.Add(
                "Later tiers depend on surviving trinkets " +
                "and remaining materials.");

            messages.Add(
                "Unused materials will not be consumed.");

            return messages;
        }
    }
}
