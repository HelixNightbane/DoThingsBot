
using System;
using System.Linq;

namespace DoThingsBot.Lib
{
    public sealed class TrinketBatchAction
    {
        public TrinketJobTarget Target
        { get; set; }

        public TrinketExecutionAction Action
        { get; set; }
    }

    public static class TrinketBatchExecutionPlanner
    {
        public static bool IsTierComplete(
            TrinketJob job)
        {
            return !job.GetActiveTargets()
                .SelectMany(t => t.Plan.Steps)
                .Any(s =>
                    s.Tier == job.CurrentTier &&
                    s.Stage !=
                        TrinketStepStage.Succeeded &&
                    s.Stage !=
                        TrinketStepStage.Skipped &&
                    s.Stage !=
                        TrinketStepStage.Failed);
        }

        public static TrinketBatchAction GetNextAction(
    TrinketJob job)
        {
            if (job == null ||
                !job.Approved ||
                job.NeedsReview)
            {
                return null;
            }

            foreach (var target in job.GetActiveTargets())
            {
                var step = target.Plan.Steps
                    .FirstOrDefault(s =>
                        s.Tier == job.CurrentTier &&
                        s.Stage != TrinketStepStage.Succeeded &&
                        s.Stage != TrinketStepStage.Skipped &&
                        s.Stage != TrinketStepStage.Failed);

                if (step == null)
                    continue;

                if (!step.Approved ||
                    !step.ChanceCalculated ||
                    !target.Plan.Approved)
                {
                    throw new InvalidOperationException(
                        "Unapproved trinket application.");
                }

                var action =
                    TrinketExecutionPlanner
                        .GetNextAction(target.Plan);

                if (action == null ||
                    action.Step != step)
                {
                    throw new InvalidOperationException(
                        "Unexpected trinket action.");
                }

                return new TrinketBatchAction
                {
                    Target = target,
                    Action = action
                };
            }

            return null;
        }

        public static void ConfirmTierFinished(
            TrinketJob job)
        {
            if (!IsTierComplete(job))
            {
                throw new InvalidOperationException(
                    "Current tier is not finished.");
            }

            job.FinishedTiers.Add(
                job.CurrentTier);

            job.InvalidateApproval();

            job.CurrentTier =
                job.GetNextTier();

            if (job.CurrentTier ==
                ArmatureTier.Unknown)
            {
                foreach (var target in
                    job.GetActiveTargets())
                {
                    target.Status =
                        TrinketTargetStatus.Completed;
                }
            }
        }

        public static void ConfirmDestroyed(
            TrinketJob job,
            TrinketBatchAction action)
        {
            action.Action.Step.Stage =
                TrinketStepStage.Failed;

            job.MarkDestroyed(
                action.Target);
        }
    }
}
