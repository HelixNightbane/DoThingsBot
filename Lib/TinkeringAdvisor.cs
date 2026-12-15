using System;
using System.Collections.Generic;
using System.Linq;
using Decal.Adapter;
using Decal.Adapter.Wrappers;

namespace DoThingsBot.Lib
{
    public static class TinkeringAdvisor
    {
        public const double TargetChance = 99.99;

        public const int MaxAdditionalRares = 3;

        private sealed class SimulatedSalvage
        {
            public int Id;
            public Material Material;
            public double Workmanship;
            public bool IsImbue;
            public bool IsFoolproof;
        }

        public static List<TinkeringScenario> Evaluate(
            ItemBundle bundle,
            TinkeringSkillSnapshot snapshot)
        {
            var results = new List<TinkeringScenario>();

            var target = bundle.GetTargetItem();

            if (target == null || !target.HasIdData)
                return results;

            var missingRares =
                TinkeringRareCatalog.GetMissingRares(snapshot);

            int combinations = 1 << missingRares.Count;

            for (int mask = 0;
                 mask < combinations;
                 mask++)
            {
                var selectedRares =
                    new List<TinkeringRare>();

                for (int i = 0;
                     i < missingRares.Count;
                     i++)
                {
                    if ((mask & (1 << i)) != 0)
                    {
                        selectedRares.Add(missingRares[i]);
                    }
                }

                if (selectedRares.Count > MaxAdditionalRares)
                    continue;

                for (int brill = 0; brill <= 1; brill++)
                {
                    if (brill == 1 && snapshot.HasBrilliance)
                        continue;

                    for (int wm = 0; wm <= 1; wm++)
                    {
                        var result = Simulate(
                            bundle,
                            snapshot,
                            selectedRares,
                            brill == 1,
                            wm == 1);

                        if (result != null)
                            results.Add(result);
                    }
                }
            }

            return results;
        }

        private static TinkeringScenario Simulate(
            ItemBundle bundle,
            TinkeringSkillSnapshot snapshot,
            List<TinkeringRare> rares,
            bool useBrilliance,
            bool perfectWorkmanship)
        {
            var target = bundle.GetTargetItem();

            int currentTinks = target.Values(
                LongValueKey.NumberTimesTinkered);

            double itemWorkmanship = target.Values(
                LongValueKey.Workmanship);

            var scenario = new TinkeringScenario
            {
                UseBrilliance = useBrilliance,

                UsePerfectWorkmanship =
                    perfectWorkmanship,

                ProjectedSkill =
                    snapshot.EffectiveSkill,

                SafestFinalTink = currentTinks
            };

            scenario.Rares.AddRange(rares);

            if (useBrilliance)
            {
                scenario.ProjectedSkill +=
                    snapshot.BrillianceBonus;
            }

            foreach (var rare in rares)
            {
                scenario.ProjectedSkill +=
                    rare.SkillBonus;
            }

            var salvages =
                new List<SimulatedSalvage>();

            foreach (int id in bundle.PlannedTinkOrder)
            {
                var wo =
                    CoreManager.Current.WorldFilter[id];

                if (wo == null || !wo.HasIdData)
                    return null;

                // This initial advisor supports
                // single-skill tinkering jobs.
                if (Salvage.GetFromWorldObject(wo).tinkerType
                    != snapshot.SkillType)
                {
                    return null;
                }

                bool foolproof =
                    Salvage.IsSalvageFP(wo);

                double workmanship = wo.Values(
                    DoubleValueKey.SalvageWorkmanship);

                if (perfectWorkmanship &&
                    !foolproof &&
                    workmanship < 10.0)
                {
                    workmanship = 10.0;
                    scenario.ReplacementBags++;
                }

                salvages.Add(new SimulatedSalvage
                {
                    Id = id,

                    Material = (Material)wo.Values(
                        LongValueKey.Material),

                    Workmanship = workmanship,

                    IsImbue =
                        Salvage.IsImbueSalvage(wo),

                    IsFoolproof = foolproof
                });
            }

            // Match ItemBundle ordering.
            salvages = salvages
                .OrderBy(s => s.IsImbue ? 0 :
                              s.IsFoolproof ? 2 : 1)
                .ThenBy(s => s.Workmanship)
                .ThenBy(s => s.Id)
                .ToList();

            double overall = 1.0;

            int tinkCount = currentTinks;

            foreach (var salvage in salvages)
            {
                if (tinkCount >= 10)
                    return null;

                double chance =
                    TinkeringCalculator.CalculateSuccessChance(
                        salvage.Material,
                        itemWorkmanship,
                        salvage.Workmanship,
                        tinkCount,
                        scenario.ProjectedSkill,
                        snapshot.CraftsmanRanks,
                        salvage.IsImbue,
                        snapshot.HasCharmedSmith,
                        salvage.IsFoolproof,
                        false);

                scenario.TinkChances[salvage.Id] =
                    chance;

                overall *= chance / 100.0;

                tinkCount++;

                if (overall * 100.0 >= TargetChance)
                {
                    scenario.SafestFinalTink =
                        tinkCount;
                }
            }

            scenario.OverallChance =
                overall * 100.0;

            return scenario;
        }

        public static TinkeringScenario Recommend(
            List<TinkeringScenario> scenarios)
        {
            var successful = scenarios
                .Where(s => s.OverallChance >= TargetChance)
                .OrderBy(s => s.Rares.Count)
                .ThenBy(s => s.ReplacementBags)
                .ThenBy(s => s.UseBrilliance ? 1 : 0)
                .ThenByDescending(s => s.OverallChance)
                .FirstOrDefault();

            if (successful != null)
                return successful;

            return scenarios
                .OrderByDescending(s => s.OverallChance)
                .ThenBy(s => s.Rares.Count)
                .ThenBy(s => s.ReplacementBags)
                .FirstOrDefault();
        }
    }
}