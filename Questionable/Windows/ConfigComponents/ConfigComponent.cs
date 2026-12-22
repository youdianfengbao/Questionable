using Dalamud.Interface.Utility;
using Genesis;
namespace Questionable.Windows.ConfigComponents;

internal abstract class ConfigComponent(IDalamudPluginInterface pluginInterface, Configuration configuration)
{
    private readonly IDalamudPluginInterface _pluginInterface = pluginInterface;

    protected readonly string[] SupportedCfcOptions =
    [
        $"{SeIconChar.Circle.ToIconChar()} " + _L("启用 (默认)"),
        $"{SeIconChar.Circle.ToIconChar()} " + _L("启用"),
        $"{SeIconChar.Cross.ToIconChar()} " + _L("禁用")
    ];

    protected readonly string[] UnsupportedCfcOptions =
    [
        $"{SeIconChar.Cross.ToIconChar()} " + _L("禁用 (默认)"),
        $"{SeIconChar.Circle.ToIconChar()} " + _L("启用"),
        $"{SeIconChar.Cross.ToIconChar()} " + _L("禁用")
    ];

    protected Configuration Configuration { get; } = configuration;

    protected void Save() => _pluginInterface.SavePluginConfig(Configuration);

    protected static Vector2 ControlSize =>
        new(Math.Min(280f * ImGuiHelpers.GlobalScale, Widgets.Available * 0.5f), ImGui.GetFrameHeight());

    protected bool DrawSwitch(string label, Func<bool> get, Action<bool> set, string? help = null)
    {
        bool value = get();
        if (Widgets.SwitchRow(label, ref value, help))
        {
            set(value);
            Save();
        }

        return value;
    }

    protected void DrawNumber(string label, Func<int> get, Action<int> set, int min, int max, int step = 1, string? help = null)
    {
        int value = Math.Clamp(get(), min, max);
        if (Widgets.NumberRow(label, ref value, min, max, step, help: help))
        {
            set(value);
            Save();
        }
    }

    protected void DrawComboOption<T>(string label, T[] values, string[] labels, Func<T> get, Action<T> set, string? help = null)
    {
        if (values.Length == 0)
            return;

        int index = Array.IndexOf(values, get());
        if (index == -1)
        {
            index = 0;
            set(values[index]);
            Save();
        }

        Widgets.ComboRow(label, labels[index], () =>
        {
            for (int i = 0; i < labels.Length; i++)
            {
                using ImRaii.IdDisposable id = ImRaii.PushId(i);
                if (ImGui.Selectable(labels[i], i == index))
                {
                    set(values[i]);
                    Save();
                }

                if (i == index)
                    ImGui.SetItemDefaultFocus();
            }
        }, help);
    }

    protected bool DrawCheckbox(string label, Func<bool> get, Action<bool> set, string? help = null)
    {
        bool value = get();
        if (ImGui.Checkbox(label, ref value))
        {
            set(value);
            Save();
        }

        if (help != null)
        {
            ImGuiComponents.HelpMarker(help);
        }

        return value;
    }

    protected static string FormatLevel(int level, bool includePrefix = true)
    {
        if (level == 0)
            return string.Empty;

        return $"{(includePrefix ? SeIconChar.LevelEn.ToIconString() : string.Empty)}{FormatLevel(level / 10, includePrefix: false)}{(SeIconChar.Number0 + level % 10).ToIconChar()}";
    }

    protected static void DrawNotes(bool enabledByDefault, IEnumerable<string> notes)
    {
        using ImRaii.ColorDisposable color = ImRaii.PushColor(ImGuiCol.TextDisabled, !enabledByDefault ? QstTheme.Amber : QstTheme.Info);

        ImGui.SameLine();
        using (ImRaii.PushFont(UiBuilder.IconFont))
        {
            if (!enabledByDefault)
                ImGui.TextDisabled(FontAwesomeIcon.ExclamationTriangle.ToIconString());
            else
                ImGui.TextDisabled(FontAwesomeIcon.InfoCircle.ToIconString());
        }

        if (!ImGui.IsItemHovered())
            return;

        using ImRaii.TooltipDisposable _ = ImRaii.Tooltip();

        ImGui.TextColored(QstTheme.Amber,
            _L("在我们测试时发现了以下问题:"));
        foreach (string note in notes)
            ImGui.BulletText(note);
    }

    protected void DrawResetButton(HashSet<uint> whitelisted, HashSet<uint> blacklisted)
    {
        if (ImGuiComponentsLocal.CtrlIconButtonWithText(FontAwesomeIcon.Undo, _L("Reset to default"), _L("Hold CTRL to enable this button.")))
        {
            whitelisted.Clear();
            blacklisted.Clear();
            Save();
        }
    }
}
