
using System;
using System.Collections.Generic;
using System.Linq;
using Decal.Adapter;
using Decal.Adapter.Wrappers;

namespace DoThingsBot.Lib
{
    public static class TrinketBatchAllocator
    {
        public static TrinketJob CreateJob(
            ItemBundle bundle)
        {
            var job = new TrinketJob();

            foreach (var wo in
                TrinketTradeValidator.GetTrinkets(bundle))
            {
                int existing = 0;

                foreach (var tier in new[]
                {
                    ArmatureTier.Major,
                    ArmatureTier.Moderate,
                    ArmatureTier.Minor
                })
                {
                    if (ArmatureHelper.HasAppliedTier(
                        wo, tier))
                    {
                        existing++;
                    }
                }

                job.Targets.Add(
                    new TrinketJobTarget
                    {
                        Plan = new TrinketPlan
                        {
                            TrinketId = wo.Id,
                            TrinketName = wo.Name,

                            TrinketWorkmanship =
                                wo.Values(
                                    LongValueKey.Workmanship)
                        },

                        ExistingApplications = existing
                    });
            }

            job.AvailableArmatureIds.AddRange(
                TrinketTradeValidator
                    .GetArmatures(bundle)
                    .Select(w => w.Id)
                    .Distinct());

            job.AvailableSalvageIds.AddRange(
                TrinketTradeValidator
                    .GetSalvage(bundle)
                    .Select(w => w.Id)
                    .Distinct());

            return job;
        }

        public static List<TrinketJobTarget>
            GetEligibleTargets(
                TrinketJob job,
                ArmatureTier tier)
        {
            var result =
                new List<TrinketJobTarget>();

            foreach (var target in
                job.GetActiveTargets())
            {
                if (target.Plan.HasTier(tier))
                    continue;

                var wo =
                    CoreManager.Current.WorldFilter[
                        target.Plan.TrinketId];

                if (wo == null || !wo.HasIdData)
                {
                    throw new InvalidOperationException(
                        "Unable to identify trinket.");
                }

                if (ArmatureHelper.HasAppliedTier(
                    wo, tier))
                {
                    continue;
                }

                result.Add(target);
            }

            return result
                .OrderByDescending(t =>
                    t.Plan.TrinketWorkmanship)
                .ThenBy(t => t.Plan.TrinketId)
                .ToList();
        }

        public static List<WorldObject>
            GetAvailableArmatures(
                TrinketJob job,
                ArmatureTier tier)
        {
            return job.AvailableArmatureIds
                .Select(id =>
                    CoreManager.Current.WorldFilter[id])
                .Where(w =>
                    w != null &&
                    ArmatureHelper.IsEmptyArmature(w) &&
                    ArmatureHelper.GetTier(w) == tier)
                .OrderBy(w => w.Id)
                .ToList();
        }

        public static List<WorldObject>
            GetAvailableSalvages(
                TrinketJob job,
                Material material)
        {
            return job.AvailableSalvageIds
                .Select(id =>
                    CoreManager.Current.WorldFilter[id])
                .Where(w =>
                    w != null &&
                    ArmatureHelper.IsGearcraftSalvage(w) &&
                    (Material)w.Values(
                        LongValueKey.Material) == material)
                .OrderBy(w =>
                    w.Values(
                        DoubleValueKey.SalvageWorkmanship))
                .ThenBy(w => w.Id)
                .ToList();
        }

        public static int GetAvailableCount(
            TrinketJob job,
            ArmatureTier tier,
            Material material)
        {
            int eligible =
                GetEligibleTargets(job, tier).Count;

            int armatures =
                ArmatureHelper.GetTotalQuantity(
                    GetAvailableArmatures(job, tier));

            int salvages =
                GetAvailableSalvages(
                    job, material).Count;

            return Math.Min(
                eligible,
                Math.Min(armatures, salvages));
        }

        public static int AllocateTier(
            TrinketJob job,
            ArmatureTier tier,
            TinkeringSkillSnapshot snapshot)
        {
            Material material;

            if (!job.SelectedEffects.TryGetValue(
                tier, out material))
            {
                return 0;
            }

            job.InvalidateApproval();

            var targets =
                GetEligibleTargets(job, tier);

            var armatures =
                GetAvailableArmatures(job, tier);

            var remainingArmatures = armatures.ToDictionary(w => w.Id,w => ArmatureHelper.GetQuantity(w));

            var salvages =
                GetAvailableSalvages(job, material);

            int allocated = 0;

            foreach (var target in targets)
            {
                if (armatures.Count == 0 ||
                    salvages.Count == 0)
                {
                    break;
                }

                var armature = armatures[0];

                WorldObject bestSalvage = null;

                double bestChance = -1;

                foreach (var salvage in salvages)
                {
                    var candidate =
                        new TrinketStep
                        {
                            Tier = tier,

                            Material = material,

                            SalvageWorkmanship =
                                salvage.Values(
                                    DoubleValueKey
                                        .SalvageWorkmanship)
                        };

                    double chance =
                        TrinketCalculator
                            .CalculateSuccessChance(
                                target.Plan,
                                candidate,
                                snapshot.EffectiveSkill,
                                snapshot.CraftsmanRanks,
                                snapshot.HasCharmedSmith,
                                target.ConfirmedApplications);

                    if (TrinketCalculator.MeetsTarget(
                        candidate,
                        chance,
                        snapshot.HasCharmedSmith))
                    {
                        // Salvages are sorted lowest
                        // workmanship first.
                        bestSalvage = salvage;
                        bestChance = chance;
                        break;
                    }

                    if (chance > bestChance)
                    {
                        bestChance = chance;
                        bestSalvage = salvage;
                    }
                }

                if (bestSalvage == null)
                    continue;

                var step = new TrinketStep
                {
                    Tier = tier,

                    ArmatureId = armature.Id,

                    SalvageId = bestSalvage.Id,

                    Material = material,

                    SalvageWorkmanship =
                        bestSalvage.Values(
                            DoubleValueKey
                                .SalvageWorkmanship),

                    SuccessChance = bestChance,

                    ChanceCalculated = true,

                    Approved = false,

                    Stage = TrinketStepStage.Pending
                };

                if (!target.Plan.AddStep(step))
                {
                    throw new InvalidOperationException(
                        "Unable to allocate armature.");
                }

                remainingArmatures[armature.Id]--;

                if (remainingArmatures[armature.Id] <= 0)
                {
                    job.AvailableArmatureIds.Remove(
                        armature.Id);

                    armatures.Remove(armature);
                }

                job.AvailableSalvageIds.Remove(
                    bestSalvage.Id);

                salvages.Remove(bestSalvage);

                allocated++;
            }

            job.CurrentTier = tier;

            return allocated;
        }
    }
}
