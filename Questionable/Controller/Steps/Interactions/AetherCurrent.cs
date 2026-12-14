using Dalamud.Game.ClientState.Objects.Enums;
namespace Questionable.Controller.Steps.Interactions;

internal static class AetherCurrent
{
    internal sealed class Factory
    (
        AetherCurrentData aetherCurrentData,
        IChatGui chatGui) : SimpleTaskFactory
    {
        public override ITask? CreateTask(Quest quest, QuestSequence sequence, QuestStep step)
        {
            if (step.InteractionType != EInteractionType.AttuneAetherCurrent)
                return null;
            if (!step.DataId.HasValue)
                throw new ArgumentException($"{nameof(step.DataId)} is missing", nameof(step));
            if (!step.AetherCurrentId.HasValue)
                throw new ArgumentException($"{nameof(step.AetherCurrentId)} is missing", nameof(step));

            if (!aetherCurrentData.IsValid(step.TerritoryId, step.AetherCurrentId.Value))
            {
                chatGui.PrintError(
                    _LF("ID 为 {0} 的以太水晶位置无效，已跳过共鸣步骤", step.AetherCurrentId),
                    CommandHandler.MessageTag, CommandHandler.TagColor);
                return null;
            }

            return new Attune(step.DataId.Value, step.AetherCurrentId.Value);
        }
    }

    internal sealed record Attune(uint DataId, uint AetherCurrentId) : ITask
    {
        public bool ShouldRedoOnInterrupt() => true;
        public override string ToString() => $"共鸣({AetherCurrentId})";
    }

    internal sealed class AttuneExecutor
    (
        GameFunctions gameFunctions,
        MovementController movementController,
        TaskToastClassifier toastClassifier,
        ILogger<AttuneExecutor> logger) : AttuneExecutorBase<Attune>(gameFunctions, movementController, toastClassifier)
    {
        protected override bool Start()
        {
            if (!GameFunctions.IsAetherCurrentUnlocked(Task.AetherCurrentId))
            {
                logger.LogInformation("Attuning to aether current {AetherCurrentId} / {DataId}", Task.AetherCurrentId,
                    Task.DataId);
                return BeginInteract();
            }

            logger.LogInformation("Already attuned to aether current {AetherCurrentId} / {DataId}",
                Task.AetherCurrentId,
                Task.DataId);
            return false;
        }

        protected override bool IsDone() => GameFunctions.IsAetherCurrentUnlocked(Task.AetherCurrentId);

        protected override bool Interact() => GameFunctions.InteractWith(Task.DataId, ObjectKind.EventObj);
    }
}
