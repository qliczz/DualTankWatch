using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Party;
using Dalamud.Interface.Windowing;

namespace DualTankWatch;

internal sealed class ConfigWindow : Window
{
    private readonly Plugin plugin;
    private string actionMessage = string.Empty;

    public ConfigWindow(Plugin plugin)
        : base("副坦克监控设置##DualTankWatchConfig")
    {
        this.plugin = plugin;
        Size = new Vector2(510, 440);
        SizeCondition = ImGuiCond.FirstUseEver;
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(430, 360),
            MaximumSize = new Vector2(760, 700),
        };
    }

    public override void Draw()
    {
        var config = plugin.Configuration;
        var changed = false;

        ImGui.TextWrapped("原生焦点目标监控一名玩家；插件在其下方显示另一名自定义玩家。可以右键任意当前可见的玩家选择“加入副坦克监控”，也可以先选中玩家，再点击下方按钮。点击插件监控框会把该角色设为游戏当前目标，但不会自动施法。");
        ImGui.Spacing();

        var auto = config.AutoSelectOtherTank;
        if (ImGui.Checkbox("自动选择焦点目标以外的另一名坦克", ref auto))
        {
            config.AutoSelectOtherTank = auto;
            changed = true;
        }

        if (ImGui.Button("监控当前选中的玩家"))
        {
            actionMessage = plugin.TryMonitorCurrentTarget()
                ? $"已加入：{plugin.Monitor.ManualTargetLabel()}"
                : "当前目标不是可读取的玩家角色。";
        }
        ImGui.SameLine();
        if (ImGui.Button("清除自定义目标"))
        {
            plugin.Monitor.ClearManualTarget();
            actionMessage = "已清除自定义监控目标。";
        }
        if (!string.IsNullOrWhiteSpace(actionMessage))
            ImGui.TextDisabled(actionMessage);

        if (!config.AutoSelectOtherTank)
        {
            var members = plugin.Monitor.PartyMembers();
            var monitored = config.MonitoredContentId;
            if (DrawMemberCombo("监控队员", "monitoredMemberCombo", members, ref monitored))
            {
                var selected = members.FirstOrDefault(member => member.ContentId == monitored);
                if (selected is null)
                    plugin.Monitor.ClearManualTarget();
                else
                    plugin.Monitor.SetManualTarget(selected);
            }

            ImGui.TextDisabled($"当前固定监控：{plugin.Monitor.ManualTargetLabel()}");
        }

        var debugMode = config.DebugMode;
        if (ImGui.Checkbox("Debug 模式（显示目标捕获与解析详情）", ref debugMode))
        {
            config.DebugMode = debugMode;
            changed = true;
        }
        if (config.DebugMode)
        {
            DrawSectionTitle("Debug 状态");
            foreach (var line in plugin.DebugLines())
                ImGui.TextWrapped(line);
        }

        DrawSectionTitle("窗口外观");
        changed |= DrawCheckbox("显示护盾条", config.ShowShield, value => config.ShowShield = value);
        changed |= DrawCheckbox("状态后显示 ID（便于排查漏识别）", config.ShowStatusIds, value => config.ShowStatusIds = value);
        changed |= DrawCheckbox("只在战斗中显示", config.ShowOnlyInCombat, value => config.ShowOnlyInCombat = value);

        var opacity = config.BackgroundOpacity;
        if (ImGui.SliderFloat("背景透明度", ref opacity, 0.05f, 1f, "%.2f"))
        {
            config.BackgroundOpacity = opacity;
            changed = true;
        }

        var windowWidth = config.WindowWidth;
        if (ImGui.SliderFloat("窗口宽度", ref windowWidth, 260f, 900f, "%.0f px"))
        {
            config.WindowWidth = windowWidth;
            changed = true;
        }

        var windowHeight = config.WindowHeight;
        if (ImGui.SliderFloat("窗口高度", ref windowHeight, 120f, 500f, "%.0f px"))
        {
            config.WindowHeight = windowHeight;
            changed = true;
        }

        var contentScale = config.ContentScale;
        if (ImGui.SliderFloat("内容缩放", ref contentScale, 0.7f, 2f, "%.2f"))
        {
            config.ContentScale = contentScale;
            changed = true;
        }

        var horizontalOffset = config.HorizontalOffset;
        if (ImGui.SliderFloat("水平微调", ref horizontalOffset, -300f, 300f, "%.0f px"))
        {
            config.HorizontalOffset = horizontalOffset;
            changed = true;
        }

        var verticalOffset = config.VerticalOffset;
        if (ImGui.SliderFloat("垂直间距", ref verticalOffset, -100f, 200f, "%.0f px"))
        {
            config.VerticalOffset = verticalOffset;
            changed = true;
        }

        if (ImGui.Button("恢复窗口外观默认值"))
        {
            config.BackgroundOpacity = 0.88f;
            config.WindowWidth = 360f;
            config.WindowHeight = 155f;
            config.ContentScale = 1f;
            config.HorizontalOffset = 0f;
            config.VerticalOffset = 6f;
            changed = true;
        }

        DrawSectionTitle("血量预警");
        var warning = config.WarningHpPercent;
        if (ImGui.SliderInt("警告阈值", ref warning, 10, 70, "%d%%"))
        {
            config.WarningHpPercent = Math.Max(warning, config.CriticalHpPercent);
            changed = true;
        }

        var critical = config.CriticalHpPercent;
        if (ImGui.SliderInt("危险阈值", ref critical, 1, 50, "%d%%"))
        {
            config.CriticalHpPercent = Math.Min(critical, config.WarningHpPercent);
            changed = true;
        }

        if (changed)
            config.Save();

        ImGui.Spacing();
        ImGui.TextDisabled("命令：/dtw 开关监控框；/dtw add 添加当前玩家；/dtw clear 清除；/dtw debug 切换调试；/dtw config 打开设置。");
        ImGui.TextDisabled("防御状态按已知状态 ID 与本地化技能说明双重识别；悬停标签可查看说明。");
    }

    private static bool DrawMemberCombo(
        string label,
        string id,
        IReadOnlyList<IPartyMember> members,
        ref ulong selectedContentId)
    {
        var selectedId = selectedContentId;
        var selected = members.FirstOrDefault(member => member.ContentId == selectedId);
        var preview = selected is null ? "未指定" : MemberLabel(selected);
        var changed = false;
        if (!ImGui.BeginCombo($"{label}##{id}", preview))
            return false;

        if (ImGui.Selectable("未指定", selectedContentId == 0))
        {
            selectedContentId = 0;
            changed = true;
        }

        foreach (var member in members)
        {
            var isSelected = member.ContentId == selectedContentId;
            if (ImGui.Selectable(MemberLabel(member), isSelected))
            {
                selectedContentId = member.ContentId;
                changed = true;
            }
            if (isSelected)
                ImGui.SetItemDefaultFocus();
        }
        ImGui.EndCombo();
        return changed;
    }

    private static string MemberLabel(IPartyMember member)
    {
        var job = member.ClassJob.TryGetValue(out var classJob)
            ? classJob.Abbreviation.ToString()
            : "?";
        return $"{member.Name.TextValue} [{job}]";
    }

    private static bool DrawCheckbox(string label, bool current, Action<bool> update)
    {
        var value = current;
        if (!ImGui.Checkbox(label, ref value))
            return false;
        update(value);
        return true;
    }

    private static void DrawSectionTitle(string title)
    {
        ImGui.Spacing();
        ImGui.Separator();
        ImGui.TextUnformatted(title);
    }
}
