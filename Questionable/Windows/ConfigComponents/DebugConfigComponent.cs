using FFXIVClientStructs.FFXIV.Client.Game.Object;
using Questionable.AutoGen.Plugin;
namespace Questionable.Windows.ConfigComponents;

[RegisterSingleton]
internal sealed class DebugConfigComponent
(
    IDalamudPluginInterface pluginInterface,
    Configuration configuration,
    DraftQuestPathService draftQuestPathService) : ConfigComponent(pluginInterface, configuration)
{
    public void Draw()
    {
        DrawGameplay();
        DrawAutoDuty();
        DrawPathWriting();
        DrawTesting();
        DrawReadouts();
    }

    private void DrawGameplay()
    {
        using QstWidgets.CardScope card = QstWidgets.TitledCard(_L("Gameplay"));
        DrawCheckbox(_L("Never fly: MappingTheRealm stays on the ground and flying steps are skipped as locked"),
            () => Configuration.Advanced.NeverFly,
            value => Configuration.Advanced.NeverFly = value);

        bool highlightNpc = DrawCheckbox(_L("高亮显示当前任务线相关的 NPC"),
            () => Configuration.Advanced.HighlightSelectedNpc,
            value => Configuration.Advanced.HighlightSelectedNpc = value);

        using (ImRaii.Disabled(!highlightNpc))
        {
            using (ImRaii.PushIndent())
            {
                ImGui.SetNextItemWidth(150f);
                DrawComboOption(_L("高亮颜色"),
                    Enum.GetValues<ObjectHighlightColor>(),
                    Enum.GetNames<ObjectHighlightColor>(),
                    () => Configuration.Advanced.HighlightColor,
                    v => Configuration.Advanced.HighlightColor = v);
            }
        }
    }

    // CN-only: AutoDuty / BossMod compatibility settings (no upstream equivalent in 16.0).
    private void DrawAutoDuty()
    {
        using QstWidgets.CardScope card = QstWidgets.TitledCard(_L("AutoDuty 设置"));

        DrawCheckbox(_L("使用 AutoDuty 自身的设置"),
            () => Configuration.Advanced.DisableAutoDutyBareMode,
            value => Configuration.Advanced.DisableAutoDutyBareMode = value,
            _L("通常 Questionable 在运行时会禁用 AutoDuty 自己的循环设置，因为这些设置可能导致问题（甚至会让电脑关机）。"));

        DrawCheckbox(_L("恢复 BossMod 默认设置"),
            () => Configuration.Advanced.BMRestoreMovement,
            value => Configuration.Advanced.BMRestoreMovement = value,
            _L("在开始单人副本或 AutoDuty 完成 Questionable 编排的副本自动化后，将 BossMod 的“施法时阻止移动”设置恢复为默认值"));
    }

    private void DrawPathWriting()
    {
        using QstWidgets.CardScope card = QstWidgets.TitledCard(_L("Path writing"));
        string displayName = Configuration.General.DisplayName;
        ImGui.SetNextItemWidth(ImGui.GetContentRegionAvail().X / 2);
        if (ImGui.InputText(_L("Author name for quest paths") + "###Display name", ref displayName, 20))
            Configuration.General.DisplayName = displayName;

        if (ImGui.IsItemDeactivatedAfterEdit())
        {
            if (string.IsNullOrWhiteSpace(Configuration.General.DisplayName))
                Configuration.General.DisplayName = _L("Anonymous");
            Save();
        }

        if (ImGui.IsItemHovered())
        {
            using (ImRaii.Tooltip())
            {
                ImGui.Text(_L("Your name as the author of quest paths you create or generate here."));
                ImGui.Text(_L("Defaults to \"Anonymous\" if left blank."));
            }
        }

        DrawCheckbox(_L("开始任务时打开编辑器"),
            () => Configuration.Advanced.OpenEditor,
            value => Configuration.Advanced.OpenEditor = value,
            _L("启用后，Questionable 会在你的默认文本编辑器中打开当前任务对应的路径文件。"));

        bool allowPathGeneration = DrawCheckbox(_L("Allow quest path generation (experimental)"),
            () => Configuration.Advanced.AllowPathGeneration,
            value => Configuration.Advanced.AllowPathGeneration = value);

        if (allowPathGeneration)
        {
            using (ImRaii.PushIndent())
            {
                ImGui.TextColored(QstTheme.Accent,
                    _L("Unreviewed drafts: expect wrong steps; stay at the keyboard."));
                ImGui.TextUnformatted(
                    _L("Right-click a quest without a path in the Journal Progress window to generate a draft."));

                if (!draftQuestPathService.UserDirectoryIsLoaded)
                {
                    ImGui.TextColored(QstTheme.Danger,
                        _L("Generated paths only load in debug mode or on a dev install; without one of those, this option does nothing."));
                }
            }
        }

        if (!Configuration.Advanced.Debug)
            return;

        ImGui.Separator();
        string adminToken = Configuration.Reports.AdminToken;
        ImGui.SetNextItemWidth(ImGui.GetContentRegionAvail().X / 2);
        if (ImGui.InputText(_L("Report admin token"), ref adminToken, 128, ImGuiInputTextFlags.Password))
        {
            Configuration.Reports.AdminToken = adminToken.Trim();
            Save();
        }

        ImGuiComponents.HelpMarker(_L("Lets you read problem reports from a quest's right-click menu (Community reports). Each admin has their own token."));

        DrawCheckbox(_L("Report project-folder paths too (testing)"),
            () => Configuration.Reports.ReportProjectPaths,
            value => Configuration.Reports.ReportProjectPaths = value);
    }

    private void DrawTesting()
    {
        using QstWidgets.CardScope card = QstWidgets.TitledCard(_L("Testing"));
        using (ImRaii.PushColor(ImGuiCol.Text, QstTheme.Danger))
            ImGui.TextWrapped(_L("启用这里的任何选项都可能导致不可预期的行为，请自行承担风险。"));

        if (Configuration.Advanced.Debug)
        {
            DrawCheckbox(_L("Stop MSQ"),
                () => Configuration.Advanced.StopMSQ,
                value => Configuration.Advanced.StopMSQ = value);
        }

        bool preventQuestCompletion = DrawCheckbox(_L("不要自动交任务"),
            () => Configuration.Advanced.PreventQuestCompletion,
            value => Configuration.Advanced.PreventQuestCompletion = value,
            _L("启用后，Questionable 在做任务时不会自动交任务。除了最后一步交任务，这之前的步骤都会自动帮你完成。"));

        using (ImRaii.PushIndent())
        {
            bool abandonBeforeComplete;
            using (ImRaii.Disabled(!preventQuestCompletion))
            {
                abandonBeforeComplete = DrawCheckbox(_L("交任务前放弃任务"),
                    () => Configuration.Advanced.AbandonQuestBeforeCompletion,
                    value => Configuration.Advanced.AbandonQuestBeforeCompletion = value);
            }

            ImGuiComponents.HelpMarker(_L("启用后，Questionable 将在到达交任务步骤时尝试向服务器发送放弃任务指令。 " +
                "此设置会在插件加载时重置为关闭。"));

            using (ImRaii.PushIndent())
            {
                using (ImRaii.Disabled(!preventQuestCompletion || !abandonBeforeComplete))
                {
                    DrawCheckbox(_L("放弃时从优先队列移除"),
                        () => Configuration.Advanced.RemoveFromPriorityWhenAbandoned,
                        value => Configuration.Advanced.RemoveFromPriorityWhenAbandoned = value);
                }

                ImGuiComponents.HelpMarker(_L("启用后，Questionable 在放弃任务时也会从优先级队列中移除该任务。 " +
                    "此设置会在插件加载时重置为关闭。"));
            }
        }
    }

    private void DrawReadouts()
    {
        using QstWidgets.CardScope card = QstWidgets.TitledCard(_L("Debug readouts"));
        bool debugOverlay = DrawCheckbox(_L("启用调试叠加层"),
            () => Configuration.Advanced.DebugOverlay,
            value => Configuration.Advanced.DebugOverlay = value);

        using (ImRaii.Disabled(!debugOverlay))
        {
            using (ImRaii.PushIndent())
            {
                DrawCheckbox(_L("Show saved position"),
                    () => Configuration.Advanced.ShowSavedPos,
                    value => Configuration.Advanced.ShowSavedPos = value);
                DrawCheckbox(_L("Show flag position"),
                    () => Configuration.Advanced.ShowFlagPos,
                    value => Configuration.Advanced.ShowFlagPos = value);
                DrawCheckbox(_L("启用战斗数据叠加层"),
                    () => Configuration.Advanced.CombatDataOverlay,
                    value => Configuration.Advanced.CombatDataOverlay = value);
            }
        }

        bool showStatusInfo = DrawCheckbox(_L("绘制额外状态信息"),
            () => Configuration.Advanced.AdditionalStatusInformation,
            value => Configuration.Advanced.AdditionalStatusInformation = value);

        using (ImRaii.Disabled(!showStatusInfo))
        {
            using (ImRaii.PushIndent())
            {
                DrawCheckbox(_L("显示已追踪任务"),
                    () => Configuration.Advanced.ShowTracked,
                    value => Configuration.Advanced.ShowTracked = value);
                DrawCheckbox(_L("显示已接受/已完成的日常任务"),
                    () => Configuration.Advanced.ShowDailies,
                    value => Configuration.Advanced.ShowDailies = value);
                DrawCheckbox(_L("显示 Director 信息"),
                    () => Configuration.Advanced.ShowDirector,
                    value => Configuration.Advanced.ShowDirector = value);
                DrawCheckbox(_L("显示 Action Manager"),
                    () => Configuration.Advanced.ShowActionManager,
                    value => Configuration.Advanced.ShowActionManager = value);
                DrawCheckbox(_L("显示 NG+ 章节"),
                    () => Configuration.Advanced.ShowNewGamePlus,
                    value => Configuration.Advanced.ShowNewGamePlus = value);
                DrawCheckbox(_L("Show Hovered Item"),
                    () => Configuration.Advanced.ShowHoveredItem,
                    value => Configuration.Advanced.ShowHoveredItem = value);
            }
        }
    }
}
