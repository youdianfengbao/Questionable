using Dalamud.Plugin;
using NSubstitute;
using Questionable.Windows.ConfigComponents;
using Xunit;

namespace Questionable.Tests.Steps;

public sealed class PluginSelectionTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void LoadedDevelopmentCopy_BeatsDisabled(bool developmentCopyFirst, bool requireLoaded)
    {
        var disabledPlugin = CreatePlugin("BossMod", isLoaded: false);
        var developmentPlugin = CreatePlugin("BossMod", isLoaded: true);
        IExposedPlugin[] plugins = developmentCopyFirst
            ? [developmentPlugin, disabledPlugin]
            : [disabledPlugin, developmentPlugin];

        Assert.Same(developmentPlugin, PluginConfigComponent.FindInstalledPlugin(plugins, "BossMod", requireLoaded));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LoadedDevelopmentCopyOnly_IsSelected(bool requireLoaded)
    {
        var developmentPlugin = CreatePlugin("BossMod", isLoaded: true);

        Assert.Same(developmentPlugin,
            PluginConfigComponent.FindInstalledPlugin([developmentPlugin], "BossMod", requireLoaded));
    }

    [Fact]
    public void DisabledCopyOnly_IsSelectedForStatus()
    {
        var disabledPlugin = CreatePlugin("BossMod", isLoaded: false);

        Assert.Same(disabledPlugin,
            PluginConfigComponent.FindInstalledPlugin([disabledPlugin], "BossMod", requireLoaded: false));
    }

    [Fact]
    public void DisabledCopyOnly_SkippedIfLoadedNeeded()
    {
        var disabledPlugin = CreatePlugin("BossMod", isLoaded: false);

        Assert.Null(PluginConfigComponent.FindInstalledPlugin([disabledPlugin], "BossMod", requireLoaded: true));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MissingPlugin_ReturnsNull(bool requireLoaded)
    {
        Assert.Null(PluginConfigComponent.FindInstalledPlugin([], "BossMod", requireLoaded));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UnrelatedLoadedPlugin_IsNotSelected(bool requireLoaded)
    {
        var unrelatedPlugin = CreatePlugin("vnavmesh", isLoaded: true);

        Assert.Null(PluginConfigComponent.FindInstalledPlugin([unrelatedPlugin], "BossMod", requireLoaded));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UnrelatedLoaded_KeepsDisabledMatch(bool requireLoaded)
    {
        var unrelatedPlugin = CreatePlugin("vnavmesh", isLoaded: true);
        var disabledPlugin = CreatePlugin("BossMod", isLoaded: false);

        Assert.Same(requireLoaded ? null : disabledPlugin,
            PluginConfigComponent.FindInstalledPlugin([unrelatedPlugin, disabledPlugin], "BossMod", requireLoaded));
    }

    [Theory]
    [InlineData("AEAssistV3")]
    [InlineData("AEAssist")]
    [InlineData("AEAssistLoader")]
    [InlineData("AEAssist4")]
    [InlineData("AEAssist4.Loader")]
    [InlineData("AEAssist4.Custom")]
    public void AeAssistWildcard_MatchesAllVariants(string internalName)
    {
        var plugin = CreatePlugin(internalName, isLoaded: true);

        Assert.Same(plugin, FindAeAssist([plugin], requireLoaded: true));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AeAssistWildcard_LoadedV4BeatsDisabledV3(bool requireLoaded)
    {
        var disabledV3 = CreatePlugin("AEAssistV3", isLoaded: false);
        var loadedV4 = CreatePlugin("AEAssist4", isLoaded: true);

        Assert.Same(loadedV4, FindAeAssist([disabledV3, loadedV4], requireLoaded));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AeAssistWildcard_LoadedV3BeatsDisabledV4(bool requireLoaded)
    {
        var disabledV4 = CreatePlugin("AEAssist4", isLoaded: false);
        var loadedV3 = CreatePlugin("AEAssistV3", isLoaded: true);

        Assert.Same(loadedV3, FindAeAssist([disabledV4, loadedV3], requireLoaded));
    }

    [Fact]
    public void AeAssistWildcard_NonLoaderBeatsLoader_WhenBothLoaded()
    {
        var loader = CreatePlugin("AEAssist4.Loader", isLoaded: true);
        var main = CreatePlugin("AEAssist4", isLoaded: true);

        Assert.Same(main, FindAeAssist([loader, main], requireLoaded: true));
    }

    private static IExposedPlugin? FindAeAssist(IEnumerable<IExposedPlugin> plugins, bool requireLoaded) =>
        PluginConfigComponent.FindInstalledPlugin(
            plugins,
            "AEAssist4",
            ["AEAssist4.Loader", "AEAssistV3", "AEAssist", "AEAssistLoader"],
            "AEAssist",
            requireLoaded);

    private static IExposedPlugin CreatePlugin(string internalName, bool isLoaded)
    {
        var plugin = Substitute.For<IExposedPlugin>();
        plugin.InternalName.Returns(internalName);
        plugin.IsLoaded.Returns(isLoaded);
        return plugin;
    }
}
