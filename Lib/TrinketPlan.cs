
using System;
using System.Collections.Generic;
using System.Linq;
using Decal.Adapter.Wrappers;

namespace DoThingsBot.Lib
{
    public enum TrinketStepStage
    {
        Pending = 0,
        PreparingArmature = 1,
        CompletingArmature = 2,
        AwaitingApplication = 3,
        Applying = 4,
        Succeeded = 5,
        Failed = 6,
        Skipped = 7
    }

    public sealed class TrinketStep
    {
        public ArmatureTier Tier { get; set; }

        public int ArmatureId { get; set; }

        public int SalvageId { get; set; }

        public Material Material { get; set; }

        public double SalvageWorkmanship { get; set; }

        public double SuccessChance { get; set; }

        public bool ChanceCalculated { get; set; }

        public bool Approved { get; set; }

        public TrinketStepStage Stage { get; set; }

        public string GetDescription()
        {
            return $"{Tier}: " +
                ArmatureHelper.GetEffectDescription(
                    Material,
                    Tier);
        }
    }

    public sealed class TrinketPlan
    {
        public int TrinketId { get; set; }

        public string TrinketName { get; set; }

        public double TrinketWorkmanship { get; set; }

        public bool Approved { get; set; }

        public List<TrinketStep> Steps { get; private set; }
            = new List<TrinketStep>();

        public bool HasTier(ArmatureTier tier)
        {
            return Steps.Any(s => s.Tier == tier);
        }

        public bool AddStep(TrinketStep step)
        {
            if (step == null ||
                step.Tier == ArmatureTier.Unknown ||
                step.ArmatureId == 0 ||
                step.SalvageId == 0 ||
                !ArmatureHelper.IsValidMaterial(
                    step.Material))
            {
                return false;
            }

            if (HasTier(step.Tier))
                return false;

            if (Steps.Any(s =>
                    s.SalvageId == step.SalvageId ||
                    s.ArmatureId == step.ArmatureId))
            {
                return false;
            }

            Steps.Add(step);

            Approved = false;

            return true;
        }

        public List<TrinketStep> GetOrderedSteps()
        {
            return Steps
                .OrderByDescending(s => s.Tier)
                .ToList();
        }

        public TrinketStep GetNextStep()
        {
            return GetOrderedSteps()
                .FirstOrDefault(s =>
                    s.Stage != TrinketStepStage.Succeeded &&
                    s.Stage != TrinketStepStage.Skipped);
        }

        public bool IsComplete
        {
            get
            {
                return Steps.Count > 0 &&
                    Steps.All(s =>
                        s.Stage == TrinketStepStage.Succeeded ||
                        s.Stage == TrinketStepStage.Skipped);
            }
        }

        public bool HasFailed
        {
            get
            {
                return Steps.Any(s =>
                    s.Stage == TrinketStepStage.Failed);
            }
        }

        public double? GetOverallChance()
        {
            if (HasFailed)
                return 0;

            double overall = 1.0;

            foreach (var step in Steps)
            {
                if (step.Stage ==
                        TrinketStepStage.Skipped ||
                    step.Stage ==
                        TrinketStepStage.Succeeded)
                {
                    continue;
                }

                if (!step.ChanceCalculated)
                    return null;

                overall *= step.SuccessChance / 100.0;
            }

            return overall * 100.0;
        }
    }
}
