
using System;
using System.Collections.Generic;
using System.Linq;

namespace DoThingsBot.Lib
{
    public static class TrinketBatchAdvisor
    {
        public sealed class Recommendation
        {
            public List<TinkeringRare> Rares
            { get; private set; }
                = new List<TinkeringRare>();

            public bool UseBrilliance { get; set; }

            public int ProjectedSkill { get; set; }

            public int ApplicationsAtTarget { get; set; }

            public int TotalApplications { get; set; }

            public double ExpectedSuccesses { get; set; }

            public bool MeetsTarget =>
                TotalApplications > 0 &&
                ApplicationsAtTarget ==
                    TotalApplications;

            public string GetDescription()
            {
                var parts = new List<string>();

                if (UseBrilliance)
                    parts.Add("Brilliance");

                parts.AddRange(
                    Rares.Select(r => r.ItemName));

                return parts.Count == 0
                    ? "Current buffs"
                    : string.Join(" + ", parts);
            }
        }

        public static Recommendation Recommend(
            TrinketJob job,
            TinkeringSkillSnapshot snapshot)
        {
            var missing =
                TinkeringRareCatalog.GetMissingRares(
                    snapshot);

            var results =
                new List<Recommendation>();

            for (int mask = 0;
                 mask < (1 << missing.Count);
                 mask++)
            {
                var rares =
                    new List<TinkeringRare>();

                int bonus = 0;

                for (int i = 0;
                     i < missing.Count;
                     i++)
                {
                    if ((mask & (1 << i)) == 0)
                        continue;

                    rares.Add(missing[i]);

                    bonus += missing[i].SkillBonus;
                }

                int brillianceOptions =
                    snapshot.HasBrilliance ? 1 : 2;

                for (int b = 0;
                     b < brillianceOptions;
                     b++)
                {
                    int skill =
                        snapshot.EffectiveSkill +
                        bonus +
                        (b == 1
                            ? snapshot.BrillianceBonus
                            : 0);

                    var result =
                        new Recommendation
                        {
                            ProjectedSkill = skill,
                            UseBrilliance = b == 1
                        };

                    result.Rares.AddRange(rares);

                    foreach (var target in
                        job.GetActiveTargets())
                    {
                        foreach (var step in
                            target.Plan.Steps)
                        {
                            if (step.Tier !=
                                    job.CurrentTier ||
                                step.Stage ==
                                    TrinketStepStage
                                        .Succeeded ||
                                step.Stage ==
                                    TrinketStepStage
                                        .Skipped)
                            {
                                continue;
                            }

                            double chance =
                                TrinketCalculator
                                    .CalculateSuccessChance(
                                        target.Plan,
                                        step,
                                        skill,
                                        snapshot
                                            .CraftsmanRanks,
                                        snapshot
                                            .HasCharmedSmith,
                                        target
                                            .ConfirmedApplications);

                            result.TotalApplications++;

                            result.ExpectedSuccesses +=
                                chance / 100.0;

                            if (TrinketCalculator.MeetsTarget(
                                step,
                                chance,
                                snapshot.HasCharmedSmith))
                            {
                                result.ApplicationsAtTarget++;
                            }
                        }
                    }

                    results.Add(result);
                }
            }

            var successful = results
                .Where(r => r.MeetsTarget)
                .OrderBy(r => r.Rares.Count)
                .ThenBy(r => r.UseBrilliance ? 1 : 0)
                .FirstOrDefault();

            if (successful != null)
                return successful;

            // Target could not be achieved.
            // Prefer the best attainable result,
            // without wasting rares on negligible
            // improvements.

            double best = results.Count == 0
                ? 0
                : results.Max(
                    r => r.ExpectedSuccesses);

            return results
                .Where(r =>
                    best - r.ExpectedSuccesses <
                    0.0001)
                .OrderBy(r => r.Rares.Count)
                .ThenBy(r =>
                    r.UseBrilliance ? 1 : 0)
                .FirstOrDefault();
        }
    }
}
