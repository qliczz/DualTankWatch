using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Party;
using Dalamud.Interface.Windowing;

namespace DualTankWatch;

internal sealed class MainWindow : Window
{
    private readonly Plugin plugin;

    public MainWindow(Plugin plugin)
        : base("副坦克监控##DualTankWatch")
    {
        this.plugin = plugin;
        ShowCloseButton = false;
        AllowClickthrough = false;
    }

    public override bool DrawConditions()
        => !Plugin.GameGui.GameUiHidden
           && TryGetFocusAnchor(out _, out _)
           && (!plugin.Configuration.ShowOnlyInCombat || Plugin.Condition[ConditionFlag.InCombat]);

    public override void PreDraw()
    {
        Flags = ImGuiWindowFlags.NoTitleBar
                | ImGuiWindowFlags.NoMove
                | ImGuiWindowFlags.NoResize
                | ImGuiWindowFlags.NoScrollbar
                | ImGuiWindowFlags.NoScrollWithMouse
                | ImGuiWindowFlags.NoSavedSettings
                | ImGuiWindowFlags.NoFocusOnAppearing;
        BgAlpha = plugin.Configuration.BackgroundOpacity;

        if (!TryGetFocusAnchor(out var anchorPosition, out var anchorSize))
            return;

        var width = Math.Max(320f, anchorSize.X);
        Position = new Vector2(
            anchorPosition.X + (anchorSize.X - width) / 2f + plugin.Configuration.HorizontalOffset,
            anchorPosition.Y + anchorSize.Y + plugin.Configuration.VerticalOffset);
        PositionCondition = ImGuiCond.Always;
        Size = new Vector2(width, 155f);
        SizeCondition = ImGuiCond.Always;
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(width, 155f),
            MaximumSize = new Vector2(width, 155f),
        };
    }

    public override void Draw()
    {
        var member = plugin.Monitor.ResolveMonitoredMember(Plugin.TargetManager.FocusTarget);
        if (member is null)
        {
            ImGui.TextDisabled(plugin.Configuration.AutoSelectOtherTank
                ? "未找到原生焦点目标以外的坦克。"
                : "指定队员当前不在小队。使用 /dtw config 重新选择。");
            return;
        }

        DrawTankSlot(member);

        var gameObject = member.GameObject;
        if (!ImGui.IsWindowHovered(ImGuiHoveredFlags.AllowWhenBlockedByActiveItem))
            return;

        if (gameObject is null)
        {
            ImGui.SetTooltip("该队员当前不在可选中范围内");
            return;
        }

        ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
        ImGui.SetTooltip("点击将其设为游戏当前目标");
        if (ImGui.IsMouseClicked(ImGuiMouseButton.Left))
            Plugin.TargetManager.Target = gameObject;
    }

    private void DrawTankSlot(IPartyMember member)
    {
        var hpRatio = member.MaxHP == 0 ? 0f : Math.Clamp(member.CurrentHP / (float)member.MaxHP, 0f, 1f);
        var hpPercent = (int)MathF.Round(hpRatio * 100f);
        var job = member.ClassJob.TryGetValue(out var classJob)
            ? classJob.Abbreviation.ToString()
            : "TANK";
        var hpColor = HealthColor(hpPercent);

        var isCurrentTarget = Plugin.TargetManager.Target?.EntityId == member.EntityId;
        ImGui.TextColored(isCurrentTarget ? new Vector4(1f, 0.82f, 0.25f, 1f) : hpColor,
            $"另一名坦克  {member.Name.TextValue}");
        ImGui.SameLine();
        ImGui.TextDisabled(isCurrentTarget ? $"[{job}]  当前已选中" : $"[{job}]  点击选中");

        ImGui.PushStyleColor(ImGuiCol.PlotHistogram, hpColor);
        ImGui.ProgressBar(hpRatio, new Vector2(-1, 25),
            $"{member.CurrentHP:N0} / {member.MaxHP:N0}   {hpPercent}%");
        ImGui.PopStyleColor();

        if (plugin.Configuration.ShowShield)
        {
            var shield = TankMonitorService.ShieldPercent(member);
            if (shield > 0)
            {
                ImGui.PushStyleColor(ImGuiCol.PlotHistogram, new Vector4(0.25f, 0.72f, 1f, 1f));
                ImGui.ProgressBar(shield / 100f, new Vector2(-1, 5), string.Empty);
                ImGui.PopStyleColor();
                if (ImGui.IsItemHovered())
                    ImGui.SetTooltip($"护盾：最大生命值的 {shield}%");
            }
        }

        var defensiveStatuses = member.Statuses
            .Where(DefensiveStatusDetector.IsDefensive)
            .OrderBy(status => status.RemainingTime <= 0 ? float.MaxValue : status.RemainingTime)
            .ToList();

        if (defensiveStatuses.Count == 0)
        {
            ImGui.TextColored(new Vector4(1f, 0.65f, 0.28f, 1f), "减伤：无已识别防御状态");
        }
        else
        {
            ImGui.TextDisabled("减伤：");
            ImGui.SameLine(0, 4);
            DrawStatusPills(defensiveStatuses);
        }
    }

    private static bool TryGetFocusAnchor(out Vector2 position, out Vector2 size)
    {
        var addon = Plugin.GameGui.GetAddonByName("_FocusTargetInfo");
        if (addon.IsNull || !addon.IsReady || !addon.IsVisible)
        {
            position = default;
            size = default;
            return false;
        }

        position = addon.Position;
        size = addon.ScaledSize;
        return size.X > 0 && size.Y > 0;
    }

    private void DrawStatusPills(IReadOnlyList<Dalamud.Game.ClientState.Statuses.IStatus> statuses)
    {
        var available = ImGui.GetContentRegionAvail().X;
        var lineWidth = 0f;
        for (var i = 0; i < statuses.Count; i++)
        {
            var status = statuses[i];
            var name = status.GameData.TryGetValue(out var data) && !string.IsNullOrWhiteSpace(data.Name.ToString())
                ? data.Name.ToString()
                : $"状态 {status.StatusId}";
            var timer = status.RemainingTime > 0 ? $" {status.RemainingTime:0.0}s" : string.Empty;
            var id = plugin.Configuration.ShowStatusIds ? $" #{status.StatusId}" : string.Empty;
            var text = $"{name}{timer}{id}";
            var width = ImGui.CalcTextSize(text).X + 16f;

            if (i > 0 && lineWidth + width + 6f <= available)
            {
                ImGui.SameLine(0, 6);
                lineWidth += 6f;
            }
            else if (i > 0)
            {
                lineWidth = 0;
            }

            var color = status.RemainingTime is > 0 and < 3
                ? new Vector4(0.92f, 0.42f, 0.25f, 1f)
                : new Vector4(0.22f, 0.55f, 0.78f, 1f);
            ImGui.PushStyleColor(ImGuiCol.Button, color);
            ImGui.PushStyleColor(ImGuiCol.ButtonHovered, color);
            ImGui.PushStyleColor(ImGuiCol.ButtonActive, color);
            ImGui.Button(text);
            ImGui.PopStyleColor(3);
            lineWidth += width;

            if (ImGui.IsItemHovered() && status.GameData.TryGetValue(out var tooltipData))
                ImGui.SetTooltip(tooltipData.Description.ToString());
        }
    }

    private Vector4 HealthColor(int percent)
    {
        if (percent <= plugin.Configuration.CriticalHpPercent)
            return new Vector4(1f, 0.18f, 0.18f, 1f);
        if (percent <= plugin.Configuration.WarningHpPercent)
            return new Vector4(1f, 0.62f, 0.12f, 1f);
        return new Vector4(0.25f, 0.82f, 0.40f, 1f);
    }
}
