using System;
using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Game.Command;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.Object;
using Microsoft.Extensions.Logging;
using Questionable.Model.Common;

namespace Questionable.Controller.CombatModules;

// CN: AEAssist（国服战斗辅助插件）模块，同时兼容 AEAssist 3.0 与 4.0。
[RegisterSingleton<ICombatModule, AeAssistModule>(Duplicate = DuplicateStrategy.Append)]
internal sealed class AeAssistModule(
    ILogger<AeAssistModule> logger,
    Configuration configuration,
    ICommandManager commandManager,
    IDalamudPluginInterface pluginInterface,
    ICondition condition,
    IObjectTable objectTable,
    IFramework framework)
    : ICombatModule, IDisposable
{
    private const string InternalNamePrefix = "AEAssist";
    private const uint AutoAttackActionId = 7;
    private const uint AutoAttackGeneralActionId = 1;

    private EAeAssistVersion _activeVersion;
    private bool _running;

    internal enum EAeAssistVersion
    {
        None,
        V3,
        V4,
    }

    public string Name => "AEAssist";

    internal static bool IsAeAssistInternalName(string? internalName) =>
        !string.IsNullOrWhiteSpace(internalName) &&
        internalName.StartsWith(InternalNamePrefix, StringComparison.OrdinalIgnoreCase);

    internal static bool IsAeAssistV4InternalName(string? internalName) =>
        !string.IsNullOrWhiteSpace(internalName) &&
        (internalName.StartsWith("AEAssist4", StringComparison.OrdinalIgnoreCase) ||
         internalName.StartsWith("AEAssistV4", StringComparison.OrdinalIgnoreCase));

    internal static IExposedPlugin? FindPlugin(IEnumerable<IExposedPlugin>? installedPlugins, bool requireLoaded = true)
    {
        if (installedPlugins == null)
            return null;

        IExposedPlugin? best = null;
        int bestScore = -1;
        foreach (IExposedPlugin plugin in installedPlugins)
        {
            if (!IsAeAssistInternalName(plugin.InternalName))
                continue;

            if (requireLoaded && !plugin.IsLoaded)
                continue;

            int score = (plugin.IsLoaded ? 10 : 0) +
                        (plugin.InternalName.EndsWith("Loader", StringComparison.OrdinalIgnoreCase) ? 0 : 1);
            if (score > bestScore)
            {
                best = plugin;
                bestScore = score;
            }
        }

        return best;
    }

    internal static EAeAssistVersion DetectVersion(
        IReadOnlyDictionary<string, IReadOnlyCommandInfo>? commands,
        IEnumerable<IExposedPlugin>? installedPlugins)
    {
        if (HasCommand(commands, "/ae"))
            return EAeAssistVersion.V4;

        if (HasCommand(commands, "/aestop") || HasCommand(commands, "/aepull"))
            return EAeAssistVersion.V3;

        IExposedPlugin? plugin = FindPlugin(installedPlugins, requireLoaded: true);
        if (plugin != null)
            return IsAeAssistV4InternalName(plugin.InternalName) ? EAeAssistVersion.V4 : EAeAssistVersion.V3;

        return EAeAssistVersion.None;
    }

    private static bool HasCommand(IReadOnlyDictionary<string, IReadOnlyCommandInfo>? commands, string command)
    {
        if (commands == null)
            return false;

        if (commands.ContainsKey(command))
            return true;

        return commands.Keys.Any(x => string.Equals(x, command, StringComparison.OrdinalIgnoreCase));
    }

    public bool CanHandleFight(CombatController.CombatData combatData) =>
        configuration.General.CombatModule == ECombatModule.AEAssist &&
        DetectVersion(commandManager.Commands, pluginInterface.InstalledPlugins) != EAeAssistVersion.None;

    public bool Start(CombatController.CombatData combatData)
    {
        EAeAssistVersion version = DetectVersion(commandManager.Commands, pluginInterface.InstalledPlugins);
        if (version == EAeAssistVersion.None)
            return false;

        _activeVersion = version;
        _running = true;
        if (version == EAeAssistVersion.V4)
        {
            logger.LogInformation("Starting AEAssist (v4) module");
            commandManager.ProcessCommand("/ae target off");
            commandManager.ProcessCommand("/ae start");
        }
        else
        {
            logger.LogInformation("Starting AEAssist (v3) module");
            commandManager.ProcessCommand("/aeTargetSelector off");
            commandManager.ProcessCommand("/aestop off");
            commandManager.ProcessCommand("/aepull on");
        }

        return true;
    }

    public bool Pause()
    {
        _running = false;
        EAeAssistVersion version = _activeVersion != EAeAssistVersion.None
            ? _activeVersion
            : DetectVersion(commandManager.Commands, pluginInterface.InstalledPlugins);
        if (version == EAeAssistVersion.V4)
            commandManager.ProcessCommand("/ae stop");
        else if (version == EAeAssistVersion.V3)
            commandManager.ProcessCommand("/aestop on");

        return true;
    }

    public bool Resume()
    {
        EAeAssistVersion version = _activeVersion != EAeAssistVersion.None
            ? _activeVersion
            : DetectVersion(commandManager.Commands, pluginInterface.InstalledPlugins);
        if (version == EAeAssistVersion.None)
            return false;

        _activeVersion = version;
        _running = true;
        if (version == EAeAssistVersion.V4)
            commandManager.ProcessCommand("/ae resume");
        else
            commandManager.ProcessCommand("/aestop off");

        return true;
    }

    public bool Stop()
    {
        if (_activeVersion == EAeAssistVersion.None)
        {
            _running = false;
            return true;
        }

        EAeAssistVersion version = _activeVersion;
        _activeVersion = EAeAssistVersion.None;
        _running = false;
        if (version == EAeAssistVersion.V4)
        {
            logger.LogInformation("Stopping AEAssist (v4) module");
            commandManager.ProcessCommand("/ae stop");
        }
        else
        {
            logger.LogInformation("Stopping AEAssist (v3) module");
            commandManager.ProcessCommand("/aepull off");
            commandManager.ProcessCommand("/aestop on");
        }

        return true;
    }

    public void VerifyActive()
    {
        if (_activeVersion != EAeAssistVersion.None &&
            DetectVersion(commandManager.Commands, pluginInterface.InstalledPlugins) == EAeAssistVersion.None)
        {
            throw NeedsPlayerException.PluginMissing("AEAssist", _LE("combat"));
        }
    }

    public void Update(IGameObject nextTarget)
    {
        if (_activeVersion != EAeAssistVersion.V4 || !_running || condition[ConditionFlag.InCombat])
            return;

        if (objectTable[0] is not { } player || nextTarget is not IBattleNpc { IsDead: false, IsTargetable: true })
            return;

        if (!EzThrottler.Throttle("AEAssist4.AutoAttackPull", 1500))
            return;

        TryStartAutoAttack(player, nextTarget);
    }

    private unsafe void TryStartAutoAttack(IGameObject player, IGameObject nextTarget)
    {
        try
        {
            ActionManager* actionManager = ActionManager.Instance();
            if (actionManager == null)
                return;

            if (ActionManager.GetActionInRangeOrLoS(AutoAttackActionId, (GameObject*)player.Address,
                    (GameObject*)nextTarget.Address) != 0)
            {
                return;
            }

            if (actionManager->GetActionStatus(ActionType.GeneralAction, AutoAttackGeneralActionId,
                    nextTarget.GameObjectId) == 0)
            {
                actionManager->UseAction(ActionType.GeneralAction, AutoAttackGeneralActionId,
                    nextTarget.GameObjectId);
            }
        }
        catch (Exception e)
        {
            logger.LogDebug(e, "Failed to initiate auto-attack for AEAssist4");
        }
    }

    public bool CanAttack(IBattleNpc target) => true;

    public void Dispose()
    {
        if (_activeVersion != EAeAssistVersion.None)
            IpcInvoke.TryOnFrameworkThread(framework, () => Stop(), logger);
    }
}
