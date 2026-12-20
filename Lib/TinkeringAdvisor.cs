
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
            public string Name;
            public Material Material;
            public double Workmanship;
            public bool IsImbue;
            public bool IsFoolproof;

            public int ReplacementIndex = -1;

            public bool IsReplaced(int mask)
            {
                return ReplacementIndex >= 0 &&
                    (mask & (1 << ReplacementIndex)) != 0;
            }

            public double GetWorkmanship(int mask)
            {
                return IsReplaced(mask)
                    ? 10.0
                    : Workmanship;
            }

            public int Priority
            {
                get
                {
                    return IsImbue ? 0 :
                           IsFoolproof ? 2 : 1;
                }
            }
        }

        private sealed class BuffCombination
        {
            public bool UseBrilliance;
            public int ProjectedSkill;

            public List<TinkeringRare> Rares =
                new List<TinkeringRare>();

            public TinkeringScenario[] BestResults;
        }

        public static List<TinkeringScenario> Evaluate(
            ItemBundle bundle,
            TinkeringSkillSnapshot snapshot)
        {
            var results = new List<TinkeringScenario>();

            var target = bundle.GetTargetItem();

            if (target == null || !target.HasIdData)
                return results;

            int currentTinks = target.Values(
                LongValueKey.NumberTimesTinkered);

            double itemWorkmanship = target.Values(
                LongValueKey.Workmanship);

            if (currentTinks < 0 ||
                currentTinks +
                    bundle.PlannedTinkOrder.Count > 10 ||
                bundle.PlannedTinkOrder.Count == 0)
            {
                return results;
            }

            // Capture all live Decal properties once.
            var salvages =
                new List<SimulatedSalvage>();

            int replaceableCount = 0;

            foreach (int id in bundle.PlannedTinkOrder)
            {
                var wo =
                    CoreManager.Current.WorldFilter[id];

                if (wo == null || !wo.HasIdData)
                    return results;

                var type =
                    Salvage.GetFromWorldObject(wo)
                        .tinkerType;

                if (!Salvage.IsSalvageFP(wo) &&
                    type != snapshot.SkillType)
                {
                    Util.WriteToDebugLog(
                        $"[TinkerAdvisor] Mixed skill: " +
                        $"Expected={snapshot.SkillType}, " +
                        $"Actual={type}, Item={wo.Name}");

                    return results;
                }

                var salvage = new SimulatedSalvage
                {
                    Id = id,

                    Name = Salvage.GetName(wo),

                    Material = (Material)wo.Values(
                        LongValueKey.Material),

                    Workmanship = wo.Values(
                        DoubleValueKey.SalvageWorkmanship),

                    IsImbue =
                        Salvage.IsImbueSalvage(wo),

                    IsFoolproof =
                        Salvage.IsSalvageFP(wo)
                };

                // Foolproof salvage does not need
                // workmanship improvements.
                if (!salvage.IsFoolproof &&
                    salvage.Workmanship < 10.0)
                {
                    salvage.ReplacementIndex =
                        replaceableCount++;
                }

                salvages.Add(salvage);
            }

            var buffs = BuildBuffCombinations(
                snapshot,
                replaceableCount);

            int replacementCombinations =
                1 << replaceableCount;

            var chances = new double[salvages.Count];

            // Evaluate every subset of replacement bags.
            for (int mask = 0;
                 mask < replacementCombinations;
                 mask++)
            {
                int replacementCount =
                    CountBits(mask);

                // Re-sort using hypothetical workmanship.
                // Match ItemBundle's existing sorting rules.
                var ordered =
                    new List<SimulatedSalvage>(salvages);

                ordered.Sort((a, b) =>
                {
                    int comparison =
                        a.Priority.CompareTo(b.Priority);

                    if (comparison != 0)
                        return comparison;

                    comparison =
                        a.GetWorkmanship(mask).CompareTo(
                            b.GetWorkmanship(mask));

                    if (comparison != 0)
                        return comparison;

                    return a.Id.CompareTo(b.Id);
                });

                // The salvage order is shared by every
                // buff combination for this replacement mask.
                foreach (var buff in buffs)
                {
                    double overall = 1.0;

                    int safestFinalTink =
                        currentTinks;

                    for (int i = 0;
                         i < ordered.Count;
                         i++)
                    {
                        var salvage = ordered[i];

                        double chance =
                            TinkeringCalculator
                                .CalculateSuccessChance(
                                    salvage.Material,
                                    itemWorkmanship,
                                    salvage.GetWorkmanship(mask),
                                    currentTinks + i,
                                    buff.ProjectedSkill,
                                    snapshot.CraftsmanRanks,
                                    salvage.IsImbue,
                                    snapshot.HasCharmedSmith,
                                    salvage.IsFoolproof,
                                    false);

                        chances[i] = chance;

                        overall *= chance / 100.0;

                        if (overall * 100.0 >= TargetChance)
                        {
                            safestFinalTink =
                                currentTinks + i + 1;
                        }
                    }

                    double overallChance =
                        overall * 100.0;

                    var existing =
                        buff.BestResults[replacementCount];

                    // Only retain an improvement over the
                    // existing scenario of the same cost.
                    if (existing != null &&
                        existing.OverallChance >= overallChance)
                    {
                        continue;
                    }

                    var scenario =
                        new TinkeringScenario
                        {
                            UseBrilliance =
                                buff.UseBrilliance,

                            UsePerfectWorkmanship =
                                replacementCount > 0,

                            ProjectedSkill =
                                buff.ProjectedSkill,

                            ReplacementBags =
                                replacementCount,

                            OverallChance =
                                overallChance,

                            SafestFinalTink =
                                safestFinalTink
                        };

                    scenario.Rares.AddRange(buff.Rares);

                    for (int i = 0;
                         i < ordered.Count;
                         i++)
                    {
                        var salvage = ordered[i];

                        scenario.TinkChances[salvage.Id] = chances[i];

                        AccumulateChance(
                            scenario,
                            salvage,
                            chances[i],
                            snapshot.HasCharmedSmith);

                        if (salvage.IsReplaced(mask))
                        {
                            scenario.ReplacementSalvages.Add(
                                salvage.Name);

                            scenario.ReplacementWorkmanship[
                                salvage.Id] = 10.0;

                            scenario.ReplacementNames[
                                salvage.Id] = salvage.Name;
                        }
                    }

                    if (IsBetterScenario(scenario,buff.BestResults[replacementCount]))
                    {
                        buff.BestResults[replacementCount] = scenario;
                    }
                }
            }

            // Return only the best retained scenarios.
            foreach (var buff in buffs)
            {
                foreach (var result in buff.BestResults)
                {
                    if (result != null)
                        results.Add(result);
                }
            }

            return results;
        }

        private static List<BuffCombination>
            BuildBuffCombinations(
                TinkeringSkillSnapshot snapshot,
                int replaceableCount)
        {
            var results =
                new List<BuffCombination>();

            var missingRares =
                TinkeringRareCatalog.GetMissingRares(
                    snapshot);

            int combinations =
                1 << missingRares.Count;

            for (int mask = 0;
                 mask < combinations;
                 mask++)
            {
                var selectedRares =
                    new List<TinkeringRare>();

                int additionalSkill = 0;

                for (int i = 0;
                     i < missingRares.Count;
                     i++)
                {
                    if ((mask & (1 << i)) == 0)
                        continue;

                    var rare = missingRares[i];

                    selectedRares.Add(rare);

                    additionalSkill += rare.SkillBonus;
                }

                if (selectedRares.Count >
                    MaxAdditionalRares)
                {
                    continue;
                }

                for (int brill = 0;
                     brill <= 1;
                     brill++)
                {
                    if (brill == 1 &&
                        snapshot.HasBrilliance)
                    {
                        continue;
                    }

                    int skill =
                        snapshot.EffectiveSkill +
                        additionalSkill;

                    if (brill == 1)
                        skill += snapshot.BrillianceBonus;

                    var combination =
                        new BuffCombination
                        {
                            UseBrilliance = brill == 1,

                            ProjectedSkill = skill,

                            BestResults =
                                new TinkeringScenario[
                                    replaceableCount + 1]
                        };

                    combination.Rares.AddRange(
                        selectedRares);

                    results.Add(combination);
                }
            }

            return results;
        }

        private static int CountBits(int value)
        {
            int count = 0;

            while (value != 0)
            {
                value &= value - 1;
                count++;
            }

            return count;
        }

        public static TinkeringScenario OptimizeWorkmanship(
            ItemBundle bundle,
            TinkeringSkillSnapshot snapshot,
            TinkeringScenario scenario)
        {
            if (scenario == null ||scenario.ReplacementBags == 0 ||scenario.ReplacementWorkmanship.Count == 0)
            {
                return scenario;
            }

            bool MeetsGoal(TinkeringScenario candidate)
            {
                if (scenario.MeetsTarget)
                    return candidate.MeetsTarget;

                return TinkeringCalculator.FormatPercentage(
                           candidate.OverallChance) ==
                       TinkeringCalculator.FormatPercentage(
                           scenario.OverallChance);
            }

            var target = bundle.GetTargetItem();

            if (target == null || !target.HasIdData)
                return scenario;

            int currentTinks = target.Values(
                LongValueKey.NumberTimesTinkered);

            double itemWorkmanship = target.Values(
                LongValueKey.Workmanship);

            var salvages = new List<SimulatedSalvage>();

            // Capture live properties once.
            foreach (int id in bundle.PlannedTinkOrder)
            {
                var wo = CoreManager.Current.WorldFilter[id];

                if (wo == null || !wo.HasIdData)
                    return scenario;

                salvages.Add(new SimulatedSalvage
                {
                    Id = id,

                    Name = Salvage.GetName(wo),

                    Material = (Material)wo.Values(
                        LongValueKey.Material),

                    Workmanship = wo.Values(
                        DoubleValueKey.SalvageWorkmanship),

                    IsImbue = Salvage.IsImbueSalvage(wo),

                    IsFoolproof = Salvage.IsSalvageFP(wo)
                });
            }

            if (currentTinks < 0 ||
                currentTinks + salvages.Count > 10)
            {
                return scenario;
            }

            // Work on a copy. Do not modify the original scenario.
            var requirements = new Dictionary<int, double>(
                scenario.ReplacementWorkmanship);

            var replacementIds = requirements.Keys
                .OrderBy(id => id)
                .ToList();

            // Reduce each replacement independently.
            // Keep all previously accepted improvements.
            foreach (int id in replacementIds)
            {
                var salvage = salvages
                    .FirstOrDefault(s => s.Id == id);

                if (salvage == null)
                    continue;

                double previousRequirement =
                    requirements[id];

                int minimumStep =
                    (int)Math.Floor(
                        salvage.Workmanship * 10.0) + 1;

                int maximumStep =
                    (int)Math.Round(
                        previousRequirement * 10.0);

                for (int step = minimumStep;
                     step <= maximumStep;
                     step++)
                {
                    double candidate = step / 10.0;

                    requirements[id] = candidate;

                    var result = EvaluateWorkmanship(
                        salvages,
                        requirements,
                        scenario,
                        snapshot,
                        currentTinks,
                        itemWorkmanship);

                    if (MeetsGoal(result))
                    {
                        // Found a sufficient requirement.
                        break;
                    }

                    requirements[id] =
                        previousRequirement;
                }
            }

            var optimized = EvaluateWorkmanship(
                salvages,
                requirements,
                scenario,
                snapshot,
                currentTinks,
                itemWorkmanship);

            // Never return an insufficient recommendation.
            if (!MeetsGoal(optimized))
                return scenario;

            return optimized;
        }

        private static TinkeringScenario EvaluateWorkmanship(
            List<SimulatedSalvage> salvages,
            Dictionary<int, double> requirements,
            TinkeringScenario original,
            TinkeringSkillSnapshot snapshot,
            int currentTinks,
            double itemWorkmanship)
        {
            Func<SimulatedSalvage, double> getWorkmanship =
                salvage =>
                {
                    double replacement;

                    return requirements.TryGetValue(
                        salvage.Id, out replacement)
                            ? replacement
                            : salvage.Workmanship;
                };

            // Recalculate the application order.
            var ordered = salvages
                .OrderBy(s => s.Priority)
                .ThenBy(s => getWorkmanship(s))
                .ThenBy(s => s.Id)
                .ToList();

            var result = new TinkeringScenario
            {
                UseBrilliance =
                    original.UseBrilliance,

                UsePerfectWorkmanship =
                    requirements.Count > 0 &&
                    requirements.Values.All(w => w >= 10.0),

                ProjectedSkill =
                    original.ProjectedSkill,

                ReplacementBags =
                    requirements.Count,

                SafestFinalTink =
                    currentTinks
            };

            result.Rares.AddRange(original.Rares);

            double overall = 1.0;

            for (int i = 0; i < ordered.Count; i++)
            {
                var salvage = ordered[i];

                double workmanship =
                    getWorkmanship(salvage);

                double chance =
                    TinkeringCalculator.CalculateSuccessChance(
                        salvage.Material,
                        itemWorkmanship,
                        workmanship,
                        currentTinks + i,
                        original.ProjectedSkill,
                        snapshot.CraftsmanRanks,
                        salvage.IsImbue,
                        snapshot.HasCharmedSmith,
                        salvage.IsFoolproof,
                        false);

                result.TinkChances[salvage.Id] =
                    chance;

                overall *= chance / 100.0;

                if (overall * 100.0 >= TargetChance)
                {
                    result.SafestFinalTink =
                        currentTinks + i + 1;
                }

                if (requirements.ContainsKey(salvage.Id))
                {
                    result.ReplacementWorkmanship[
                        salvage.Id] = workmanship;

                    result.ReplacementNames[
                        salvage.Id] = salvage.Name;

                    result.ReplacementSalvages.Add(
                        salvage.Name);
                }
            }

            result.OverallChance = overall * 100.0;

            return result;
        }

        public static TinkeringScenario Recommend(List<TinkeringScenario> scenarios)
        {
            // If the target is achievable, prioritize
            // fewer rares and fewer replacement bags.
            var successful = scenarios
                .Where(s => s.MeetsTarget)
                .OrderBy(s => s.Rares.Count)
                .ThenBy(s => s.ReplacementBags)
                .ThenBy(s => s.UseBrilliance ? 1 : 0)
                .ThenByDescending(s => s.OverallChance)
                .FirstOrDefault();

            if (successful != null)
                return successful;

            // Otherwise return the highest attainable
            // probability among the evaluated scenarios.
            if (scenarios.Count == 0)
                return null;

            double maximumChance = scenarios.Max(
                s => s.OverallChance);

            string maximumDisplayed =
                TinkeringCalculator.FormatPercentage(
                    maximumChance);

            return scenarios
                .Where(s =>
                    TinkeringCalculator.FormatPercentage(
                        s.OverallChance) == maximumDisplayed)
                .OrderBy(s => s.Rares.Count)
                .ThenBy(s => s.ReplacementBags)
                .ThenBy(s => s.UseBrilliance ? 1 : 0)
                .ThenByDescending(s => s.OverallChance)
                .FirstOrDefault();
        }
        private static void AccumulateChance(
            TinkeringScenario scenario,
            SimulatedSalvage salvage,
            double chance,
            bool hasCharmedSmith)
        {
            if (salvage.IsImbue && !salvage.IsFoolproof)
            {
                scenario.HasRegularImbue = true;

                scenario.ImbueChance *= chance / 100.0;

                double maximumChance = 100.0 / 3.0;

                if (hasCharmedSmith)
                    maximumChance += 5.0;

                scenario.MaximumImbueChance *=
                    maximumChance / 100.0;
            }
            else
            {
                scenario.NonImbueChance *=
                    chance / 100.0;
            }
        }
        private static bool IsBetterScenario(
            TinkeringScenario candidate,
            TinkeringScenario existing)
        {
            if (existing == null)
                return true;

            if (candidate.MeetsTarget != existing.MeetsTarget)
                return candidate.MeetsTarget;

            return candidate.OverallChance >
                   existing.OverallChance;
        }
    }
}
