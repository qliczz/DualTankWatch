using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Conditions;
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
                | ImGuiWindowFlags.NoSavedSettings
                | ImGuiWindowFlags.NoFocusOnAppearing;
        if (!plugin.Configuration.DebugMode)
            Flags |= ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse;
        BgAlpha = plugin.Configuration.BackgroundOpacity;

        if (!TryGetFocusAnchor(out var anchorPosition, out var anchorSize))
            return;

        var width = plugin.Configuration.WindowWidth;
        Position = new Vector2(
            anchorPosition.X + (anchorSize.X - width) / 2f + plugin.Configuration.HorizontalOffset,
            anchorPosition.Y + anchorSize.Y + plugin.Configuration.VerticalOffset);
        PositionCondition = ImGuiCond.Always;
        var height = plugin.Configuration.DebugMode
            ? Math.Max(360f, plugin.Configuration.WindowHeight)
            : plugin.Configuration.WindowHeight;
        Size = new Vector2(width, height);
        SizeCondition = ImGuiCond.Always;
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(width, height),
            MaximumSize = new Vector2(width, height),
        };
    }

    public override void Draw()
    {
        ImGui.SetWindowFontScale(plugin.Configuration.ContentScale);
        var target = plugin.Monitor.ResolveMonitoredTarget(Plugin.TargetManager.FocusTarget);
        if (target is null)
        {
            ImGui.TextDisabled(plugin.Configuration.AutoSelectOtherTank
                ? "未找到原生焦点目标以外的坦克。"
                : $"监控目标 {plugin.Monitor.ManualTargetLabel()} 当前不在可读取范围。\n靠近该玩家后会自动恢复显示。使用 /dtw add 可改为当前选中的玩家。");
            DrawDebugPanel();
            return;
        }

        DrawTankSlot(target);
        DrawDebugPanel();

        var gameObject = target.GameObject;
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

    private void DrawDebugPanel()
    {
        if (!plugin.Configuration.DebugMode)
            return;

        ImGui.Separator();
        ImGui.TextColored(new Vector4(1f, 0.8f, 0.2f, 1f), "DEBUG 目标检测");
        foreach (var line in plugin.DebugLines())
            ImGui.TextWrapped(line);
    }

    private void DrawTankSlot(MonitoredTarget target)
    {
        var hpRatio = target.MaxHp == 0 ? 0f : Math.Clamp(target.CurrentHp / (float)target.MaxHp, 0f, 1f);
        var hpPercent = (int)MathF.Round(hpRatio * 100f);
        var hpColor = HealthColor(hpPercent);

        var isCurrentTarget = Plugin.TargetManager.Target?.EntityId == target.EntityId;
        ImGui.TextColored(isCurrentTarget ? new Vector4(1f, 0.82f, 0.25f, 1f) : hpColor,
            $"监控目标  {target.Name}");
        ImGui.SameLine();
        ImGui.TextDisabled(isCurrentTarget ? $"[{target.Job}]  当前已选中" : $"[{target.Job}]  点击选中");

        ImGui.PushStyleColor(ImGuiCol.PlotHistogram, hpColor);
        ImGui.ProgressBar(hpRatio, new Vector2(-1, 25),
            $"{target.CurrentHp:N0} / {target.MaxHp:N0}   {hpPercent}%");
        ImGui.PopStyleColor();

        if (plugin.Configuration.ShowShield)
        {
            var shield = target.ShieldPercent;
            if (shield > 0)
            {
                ImGui.PushStyleColor(ImGuiCol.PlotHistogram, new Vector4(0.25f, 0.72f, 1f, 1f));
                ImGui.ProgressBar(shield / 100f, new Vector2(-1, 5), string.Empty);
                ImGui.PopStyleColor();
                if (ImGui.IsItemHovered())
                    ImGui.SetTooltip($"护盾：最大生命值的 {shield}%");
            }
        }

        var defensiveStatuses = target.Statuses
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
