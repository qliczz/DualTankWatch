using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Party;
using Dalamud.Interface.Windowing;

namespace DualTankWatch;

internal sealed class ConfigWindow : Window
{
    private readonly Plugin plugin;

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

        ImGui.TextWrapped("原生焦点目标监控一名坦克；插件自动显示另一名坦克，并固定跟随在原生焦点目标框下方。也可以右键当前小队成员，在玩家菜单中选择“加入副坦克监控”。点击插件监控框会把该角色设为游戏当前目标，但不会自动施法。");
        ImGui.Spacing();

        var auto = config.AutoSelectOtherTank;
        if (ImGui.Checkbox("自动选择焦点目标以外的另一名坦克", ref auto))
        {
            config.AutoSelectOtherTank = auto;
            changed = true;
        }

        if (!config.AutoSelectOtherTank)
        {
            var members = plugin.Monitor.PartyMembers();
            var monitored = config.MonitoredContentId;
            if (DrawMemberCombo("监控队员", "monitoredMemberCombo", members, ref monitored))
            {
                config.MonitoredContentId = monitored;
                changed = true;
            }

            var current = members.FirstOrDefault(member => member.ContentId == config.MonitoredContentId);
            ImGui.TextDisabled(current is null
                ? "当前固定监控：未指定或该玩家已离开小队"
                : $"当前固定监控：{MemberLabel(current)}");
        }

        DrawSectionTitle("显示");
        changed |= DrawCheckbox("显示护盾条", config.ShowShield, value => config.ShowShield = value);
        changed |= DrawCheckbox("状态后显示 ID（便于排查漏识别）", config.ShowStatusIds, value => config.ShowStatusIds = value);
        changed |= DrawCheckbox("只在战斗中显示", config.ShowOnlyInCombat, value => config.ShowOnlyInCombat = value);

        var opacity = config.BackgroundOpacity;
        if (ImGui.SliderFloat("背景透明度", ref opacity, 0.05f, 1f, "%.2f"))
        {
            config.BackgroundOpacity = opacity;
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
        ImGui.TextDisabled("命令：/dtw 开关监控框；/dtw config 打开设置。");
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
