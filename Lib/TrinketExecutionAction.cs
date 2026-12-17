
namespace DoThingsBot.Lib
{
    public enum TrinketActionType
    {
        PrepareArmature,
        CompleteArmature,
        ApplyArmature
    }

    public sealed class TrinketExecutionAction
    {
        public TrinketActionType ActionType { get; set; }

        public int SourceId { get; set; }

        public int TargetId { get; set; }

        public TrinketStep Step { get; set; }
    }

    public static class TrinketExecutionPlanner
    {
        public static TrinketExecutionAction GetNextAction(
            TrinketPlan plan)
        {
            if (plan == null ||
                !plan.Approved ||
                plan.HasFailed ||
                plan.IsComplete)
            {
                return null;
            }

            var step = plan.GetNextStep();

            if (step == null ||
                !step.Approved ||
                !step.ChanceCalculated)
            {
                return null;
            }

            switch (step.Stage)
            {
                case TrinketStepStage.Pending:

                    return new TrinketExecutionAction
                    {
                        ActionType =
                            TrinketActionType.PrepareArmature,

                        SourceId = step.SalvageId,
                        TargetId = step.ArmatureId,
                        Step = step
                    };

                case TrinketStepStage.CompletingArmature:

                    return new TrinketExecutionAction
                    {
                        ActionType =
                            TrinketActionType.CompleteArmature,

                        SourceId = step.SalvageId,
                        TargetId = step.ArmatureId,
                        Step = step
                    };

                case TrinketStepStage.AwaitingApplication:

                    return new TrinketExecutionAction
                    {
                        ActionType =
                            TrinketActionType.ApplyArmature,

                        SourceId = step.ArmatureId,
                        TargetId = plan.TrinketId,
                        Step = step
                    };

                default:
                    return null;
            }
        }
    }
}
