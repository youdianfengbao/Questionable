using System.Collections.ObjectModel;
using Dalamud.Game.Command;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Questionable.Controller;
using Questionable.Controller.CombatModules;
using Questionable.Controller.Steps;
using Questionable.Model.Common;
using Questionable.Model.Questing;
using Xunit;

namespace Questionable.Tests.Steps;

public sealed class AeAssistModuleTests
{
    [Fact]
    public void CanHandleFight_False_WhenDifferentCombatModuleSelected()
    {
        var fixture = new Fixture(ECombatModule.BossMod, [Plugin("AEAssist4", true)], ["/ae"]);

        Assert.False(fixture.Module.CanHandleFight(EmptyCombatData()));
    }

    [Fact]
    public void CanHandleFight_False_WhenNoAeAssistInstalledOrRegistered()
    {
        var fixture = new Fixture(ECombatModule.AEAssist, [Plugin("BossMod", true)], ["/vbm"]);

        Assert.False(fixture.Module.CanHandleFight(EmptyCombatData()));
    }

    [Theory]
    [InlineData("AEAssistV3")]
    [InlineData("AEAssist")]
    [InlineData("AEAssistLoader")]
    [InlineData("AEAssist4")]
    [InlineData("AEAssist4.Loader")]
    [InlineData("AEAssist4.Custom")]
    public void CanHandleFight_True_ForAllWildcardInternalNames(string internalName)
    {
        var fixture = new Fixture(ECombatModule.AEAssist, [Plugin(internalName, true)], []);

        Assert.True(fixture.Module.CanHandleFight(EmptyCombatData()));
    }

    [Fact]
    public void DetectVersion_PrefersCommandsOverPluginName()
    {
        Assert.Equal(AeAssistModule.EAeAssistVersion.V4,
            AeAssistModule.DetectVersion(Commands("/ae"), [Plugin("AEAssistV3", true)]));
        Assert.Equal(AeAssistModule.EAeAssistVersion.V3,
            AeAssistModule.DetectVersion(Commands("/aestop"), [Plugin("AEAssist4", true)]));
    }

    [Fact]
    public void DetectVersion_FallsBackToLoadedPluginName()
    {
        Assert.Equal(AeAssistModule.EAeAssistVersion.V4,
            AeAssistModule.DetectVersion(commands: null, [Plugin("AEAssist4", true)]));
        Assert.Equal(AeAssistModule.EAeAssistVersion.V4,
            AeAssistModule.DetectVersion(commands: null, [Plugin("AEAssist4.Loader", true)]));
        Assert.Equal(AeAssistModule.EAeAssistVersion.V3,
            AeAssistModule.DetectVersion(commands: null, [Plugin("AEAssistV3", true)]));
        Assert.Equal(AeAssistModule.EAeAssistVersion.V3,
            AeAssistModule.DetectVersion(commands: null, [Plugin("AEAssistLoader", true)]));
        Assert.Equal(AeAssistModule.EAeAssistVersion.None,
            AeAssistModule.DetectVersion(commands: null, [Plugin("AEAssist4", false)]));
    }

    [Fact]
    public void V3Lifecycle_DispatchesExpectedCommands()
    {
        var fixture = new Fixture(ECombatModule.AEAssist, [Plugin("AEAssistV3", true)], ["/aestop", "/aepull"]);

        Assert.True(fixture.Module.Start(EmptyCombatData()));
        Assert.True(fixture.Module.Pause());
        Assert.True(fixture.Module.Resume());
        Assert.True(fixture.Module.Stop());

        Assert.Equal(
            [
                "/aeTargetSelector off",
                "/aestop off",
                "/aepull on",
                "/aestop on",
                "/aestop off",
                "/aepull off",
                "/aestop on",
            ],
            fixture.ProcessedCommands);
    }

    [Fact]
    public void V4Lifecycle_DispatchesIdempotentCommands()
    {
        var fixture = new Fixture(ECombatModule.AEAssist, [Plugin("AEAssist4", true)], ["/ae"]);

        Assert.True(fixture.Module.Start(EmptyCombatData()));
        Assert.True(fixture.Module.Pause());
        Assert.True(fixture.Module.Resume());
        Assert.True(fixture.Module.Stop());

        Assert.Equal(
            [
                "/ae target off",
                "/ae start",
                "/ae stop",
                "/ae resume",
                "/ae stop",
            ],
            fixture.ProcessedCommands);
    }

    [Fact]
    public void StopAndDispose_DoNothing_WhenNeverStarted()
    {
        var fixture = new Fixture(ECombatModule.AEAssist, [Plugin("AEAssist4", true)], ["/ae"]);

        Assert.True(fixture.Module.Stop());
        fixture.Module.Dispose();

        Assert.Empty(fixture.ProcessedCommands);
    }

    [Fact]
    public void VerifyActive_Throws_WhenPluginDisappearsMidFight()
    {
        var plugins = new List<IExposedPlugin> { Plugin("AEAssist4", true) };
        var fixture = new Fixture(ECombatModule.AEAssist, plugins, []);

        Assert.True(fixture.Module.Start(EmptyCombatData()));
        plugins.Clear();

        Assert.Throws<NeedsPlayerException>(() => fixture.Module.VerifyActive());
    }

    private static CombatController.CombatData EmptyCombatData() => new()
    {
        ElementId = null,
        Sequence = 0,
        CompletionQuestVariablesFlags = [],
        SpawnType = EEnemySpawnType.OverworldEnemies,
        KillEnemyDataIds = [],
        ComplexCombatDatas = [],
        CombatItemUse = null,
    };

    private static IExposedPlugin Plugin(string internalName, bool isLoaded)
    {
        var plugin = Substitute.For<IExposedPlugin>();
        plugin.InternalName.Returns(internalName);
        plugin.IsLoaded.Returns(isLoaded);
        return plugin;
    }

    private static ReadOnlyDictionary<string, IReadOnlyCommandInfo> Commands(params string[] names)
    {
        var map = new Dictionary<string, IReadOnlyCommandInfo>(StringComparer.Ordinal);
        foreach (string name in names)
            map[name] = Substitute.For<IReadOnlyCommandInfo>();
        return new ReadOnlyDictionary<string, IReadOnlyCommandInfo>(map);
    }

    private sealed class Fixture
    {
        public List<string> ProcessedCommands { get; } = [];
        public AeAssistModule Module { get; }

        public Fixture(ECombatModule selected, ICollection<IExposedPlugin> installedPlugins, string[] commands)
        {
            var configuration = new Configuration();
            configuration.General.CombatModule = selected;

            var commandManager = Substitute.For<ICommandManager>();
            commandManager.Commands.Returns(Commands(commands));
            commandManager.When(x => x.ProcessCommand(Arg.Any<string>()))
                .Do(call => ProcessedCommands.Add(call.Arg<string>()));

            var pluginInterface = Substitute.For<IDalamudPluginInterface>();
            pluginInterface.InstalledPlugins.Returns(installedPlugins);

            var condition = Substitute.For<ICondition>();
            var objectTable = Substitute.For<IObjectTable>();
            var framework = Substitute.For<IFramework>();

            Module = new AeAssistModule(
                NullLogger<AeAssistModule>.Instance,
                configuration,
                commandManager,
                pluginInterface,
                condition,
                objectTable,
                framework);
        }
    }
}
