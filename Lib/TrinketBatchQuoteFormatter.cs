
using System;
using System.Collections.Generic;

namespace DoThingsBot.Lib
{
    public static class TrinketBatchQuoteFormatter
    {
        public static List<string> BuildQuote(
            TrinketJob job,
            TinkeringSkillSnapshot snapshot)
        {
            var messages = new List<string>();

            var quote =
                TrinketBatchCalculator.Calculate(
                    job, snapshot);

            messages.Add(
                $"{job.CurrentTier} phase: " +
                $"{quote.Attempts} application(s).");

            if (quote.Attempts == 0)
                return messages;

            messages.Add(
                $"Item Tinkering: " +
                $"{snapshot.EffectiveSkill}");

            string low =
                TinkeringCalculator.FormatPercentage(
                    quote.LowestChance);

            string high =
                TinkeringCalculator.FormatPercentage(
                    quote.HighestChance);

            if (low == high)
            {
                messages.Add(
                    $"Success chance: {low} each.");
            }
            else
            {
                messages.Add(
                    $"Success chances: {low}-{high}.");
            }

            messages.Add(
                $"Expected successes: " +
                $"{quote.ExpectedSuccesses:0.00}/" +
                $"{quote.Attempts}.");

            messages.Add(
                "Chance of at least one success: " +
                TinkeringCalculator.FormatPercentage(
                    quote.ChanceAtLeastOne));

            if (quote.MeetsTarget)
            {
                messages.Add(
                    "All applications meet their " +
                    "target chance. No additional " +
                    "buffs recommended.");
            }
            else
            {
                var recommendation =
                    TrinketBatchAdvisor.Recommend(
                        job, snapshot);

                if (recommendation != null)
                {
                    messages.Add(
                        "Recommended: " +
                        recommendation.GetDescription());

                    messages.Add(
                        $"Projected skill: " +
                        $"{recommendation.ProjectedSkill}.");

                    messages.Add(
                        $"Projected successes: " +
                        $"{recommendation.ExpectedSuccesses:0.00}/" +
                        $"{quote.Attempts}.");
                }
            }

            return messages;
        }
    }
}
