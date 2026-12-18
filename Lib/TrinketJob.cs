
using System;
using System.Collections.Generic;
using System.Linq;
using Decal.Adapter.Wrappers;

namespace DoThingsBot.Lib
{
    public enum TrinketTargetStatus
    {
        Active,
        Completed,
        Destroyed,
        Stopped
    }

    public sealed class TrinketJobTarget
    {
        public TrinketPlan Plan { get; set; }

        public TrinketTargetStatus Status { get; set; }
            = TrinketTargetStatus.Active;

        public int ExistingApplications { get; set; }

        public int ConfirmedApplications
        {
            get
            {
                return ExistingApplications +
                    Plan.Steps.Count(s =>
                        s.Stage ==
                        TrinketStepStage.Succeeded);
            }
        }
    }

    public sealed class TrinketJob
    {
        public List<TrinketJobTarget> Targets
        { get; private set; }
            = new List<TrinketJobTarget>();

        public List<int> AvailableArmatureIds
        { get; private set; }
            = new List<int>();

        public List<int> AvailableSalvageIds
        { get; private set; }
            = new List<int>();

        public Dictionary<ArmatureTier, Material>
            SelectedEffects
        { get; private set; }
            = new Dictionary<ArmatureTier, Material>();

        public HashSet<ArmatureTier> SkippedTiers
        { get; private set; }
            = new HashSet<ArmatureTier>();

        public HashSet<ArmatureTier> FinishedTiers
        { get; private set; }
            = new HashSet<ArmatureTier>();

        public bool Approved { get; set; }

        public bool NeedsReview { get; set; }

        public ArmatureTier CurrentTier { get; set; }
            = ArmatureTier.Major;

        public int OriginalCount =>
            Targets.Count;

        public int DestroyedCount =>
            Targets.Count(t =>
                t.Status ==
                TrinketTargetStatus.Destroyed);

        public int CompletedCount =>
            Targets.Count(t =>
                t.Status ==
                TrinketTargetStatus.Completed);

        public IEnumerable<TrinketJobTarget>
            GetActiveTargets()
        {
            return Targets.Where(t =>
                t.Status ==
                TrinketTargetStatus.Active);
        }

        public void InvalidateApproval()
        {
            Approved = false;

            foreach (var target in Targets)
            {
                target.Plan.Approved = false;

                foreach (var step in target.Plan.Steps)
                    step.Approved = false;
            }
        }

        public bool ApproveCurrentTier()
        {
            InvalidateApproval();

            if (NeedsReview)
                return false;

            var pending = GetActiveTargets()
                .SelectMany(t => t.Plan.Steps)
                .Where(s =>
                    s.Tier == CurrentTier &&
                    s.Stage != TrinketStepStage.Succeeded &&
                    s.Stage != TrinketStepStage.Skipped)
                .ToList();

            if (pending.Count == 0)
                return false;

            if (pending.Any(s =>
                    !s.ChanceCalculated ||
                    s.Stage == TrinketStepStage.Failed))
            {
                return false;
            }

            foreach (var target in GetActiveTargets())
            {
                bool hasApprovedSteps = false;

                foreach (var step in target.Plan.Steps)
                {
                    if (pending.Contains(step))
                    {
                        step.Approved = true;
                        hasApprovedSteps = true;
                    }
                }

                target.Plan.Approved = hasApprovedSteps;
            }

            Approved = true;

            return true;
        }

        public void MarkDestroyed(
            TrinketJobTarget target)
        {
            target.Status =
                TrinketTargetStatus.Destroyed;

            target.Plan.Approved = false;

            foreach (var step in target.Plan.Steps)
            {
                if (step.Stage ==
                    TrinketStepStage.Pending)
                {
                    step.Stage =
                        TrinketStepStage.Skipped;
                }
            }
        }

        public ArmatureTier GetNextTier()
        {
            var tiers = new[]
            {
                ArmatureTier.Major,
                ArmatureTier.Moderate,
                ArmatureTier.Minor
            };

            foreach (var tier in tiers)
            {
                if (SelectedEffects.ContainsKey(tier) &&
                    !SkippedTiers.Contains(tier) &&
                    !FinishedTiers.Contains(tier))
                {
                    return tier;
                }
            }

            return ArmatureTier.Unknown;
        }
    }
}
