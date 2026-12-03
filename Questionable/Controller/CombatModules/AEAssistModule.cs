using System;
using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Plugin.Services;
using Microsoft.Extensions.Logging;
using Questionable.Model.Common;

namespace Questionable.Controller.CombatModules;

// CN: AEAssist（国服战斗辅助插件）模块。16.0 新接口：补 Name/Pause/Resume，并改用
// [RegisterSingleton] 属性注册（Injectio 源生成），与上游 External 下的其他模块一致。
[RegisterSingleton<ICombatModule, AeAssistModule>(Duplicate = DuplicateStrategy.Append)]
internal sealed class AeAssistModule(
    ILogger<AeAssistModule> logger,
    Configuration configuration,
    ICommandManager commandManager)
    : ICombatModule, IDisposable
{
    public string Name => "AEAssist";

    public bool CanHandleFight(CombatController.CombatData combatData)
    {
        return configuration.General.CombatModule == ECombatModule.AEAssist;
    }

    public bool Start(CombatController.CombatData combatData)
    {
        logger.LogInformation("Starting AEAssist module");
        commandManager.ProcessCommand("/aeTargetSelector off");
        commandManager.ProcessCommand("/aestop off");
        commandManager.ProcessCommand("/aepull on");
        return true;
    }

    public bool Pause()
    {
        commandManager.ProcessCommand("/aestop on");
        return true;
    }

    public bool Resume()
    {
        commandManager.ProcessCommand("/aestop off");
        return true;
    }

    public bool Stop()
    {
        logger.LogInformation("Stopping AEAssist module");
        commandManager.ProcessCommand("/aepull off");
        commandManager.ProcessCommand("/aestop on");
        return true;
    }

    public void Update(IGameObject nextTarget) {}

    public bool CanAttack(IBattleNpc target) => true;

    public void Dispose() => Stop();
}
