
using System;
using System.Collections.Generic;
using System.Linq;

namespace DoThingsBot.Lib
{
    public sealed class TrinketBatchQuote
    {
        public int Attempts { get; set; }

        public double ExpectedSuccesses { get; set; }

        public double ChanceAtLeastOne { get; set; }

        public double ChanceAllSucceed { get; set; }

        public double LowestChance { get; set; }

        public double HighestChance { get; set; }

        public bool MeetsTarget { get; set; }
    }

    public static class TrinketBatchCalculator
    {
        public static TrinketBatchQuote Calculate(
            TrinketJob job,
            TinkeringSkillSnapshot snapshot)
        {
            var probabilities =
                new List<double>();

            bool meetsTarget = true;

            job.InvalidateApproval();

            foreach (var target in
                job.GetActiveTargets())
            {
                foreach (var step in target.Plan.Steps)
                {
                    if (step.Tier != job.CurrentTier ||
                        step.Stage ==
                            TrinketStepStage.Succeeded ||
                        step.Stage ==
                            TrinketStepStage.Skipped)
                    {
                        continue;
                    }

                    step.SuccessChance =
                        TrinketCalculator
                            .CalculateSuccessChance(
                                target.Plan,
                                step,
                                snapshot.EffectiveSkill,
                                snapshot.CraftsmanRanks,
                                snapshot.HasCharmedSmith,
                                target.ConfirmedApplications);

                    step.ChanceCalculated = true;

                    probabilities.Add(
                        step.SuccessChance / 100.0);

                    if (!TrinketCalculator.MeetsTarget(
                        step,
                        step.SuccessChance,
                        snapshot.HasCharmedSmith))
                    {
                        meetsTarget = false;
                    }
                }
            }

            if (probabilities.Count == 0)
                return new TrinketBatchQuote();

            double allSucceed = 1.0;

            double allFail = 1.0;

            foreach (double probability in
                probabilities)
            {
                allSucceed *= probability;

                allFail *= 1.0 - probability;
            }

            return new TrinketBatchQuote
            {
                Attempts =
                    probabilities.Count,

                ExpectedSuccesses =
                    probabilities.Sum(),

                ChanceAtLeastOne =
                    (1.0 - allFail) * 100.0,

                ChanceAllSucceed =
                    allSucceed * 100.0,

                LowestChance =
                    probabilities.Min() * 100.0,

                HighestChance =
                    probabilities.Max() * 100.0,

                MeetsTarget = meetsTarget
            };
        }
    }
}
