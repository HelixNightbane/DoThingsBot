
using System;

namespace DoThingsBot.Lib
{
    public static class TrinketCalculator
    {
        public static double CalculateSuccessChance(
            TrinketPlan plan,
            TrinketStep step,
            int effectiveSkill,
            int craftsmanRanks,
            bool hasCharmedSmith,
            int previousApplications)
        {
            if (plan == null)
                throw new ArgumentNullException(
                    nameof(plan));

            if (step == null)
                throw new ArgumentNullException(
                    nameof(step));

            bool isMajor =
                step.Tier == ArmatureTier.Major;

            return TinkeringCalculator.CalculateSuccessChance(
                step.Material,
                plan.TrinketWorkmanship,
                step.SalvageWorkmanship,
                previousApplications,
                effectiveSkill,
                craftsmanRanks,
                isMajor,
                hasCharmedSmith,
                false,
                false);
        }

        public static bool MeetsTarget(
            TrinketStep step,
            double chance,
            bool hasCharmedSmith)
        {
            if (step.Tier == ArmatureTier.Major)
            {
                double maximum =
                    100.0 / 3.0;

                if (hasCharmedSmith)
                    maximum += 5.0;

                return chance >= maximum - 0.005;
            }

            return chance >= 99.99;
        }

        public static void CalculatePlan(
            TrinketPlan plan,
            TinkeringSkillSnapshot snapshot,
            int previousApplications = 0)
        {
            int applications = previousApplications;

            foreach (var step in plan.GetOrderedSteps())
            {
                if (step.Stage ==
                        TrinketStepStage.Succeeded ||
                    step.Stage ==
                        TrinketStepStage.Skipped ||
                    step.Stage ==
                        TrinketStepStage.Failed)
                {
                    continue;
                }

                step.SuccessChance =
                    CalculateSuccessChance(
                        plan,
                        step,
                        snapshot.EffectiveSkill,
                        snapshot.CraftsmanRanks,
                        snapshot.HasCharmedSmith,
                        applications);

                step.ChanceCalculated = true;
                step.Approved = false;

                applications++;
            }

            plan.Approved = false;
        }
    }
}
