using Dalamud.Game.Command;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.Gui.ContextMenu;
using Dalamud.Interface.Windowing;
using Dalamud.IoC;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;

namespace DualTankWatch;

public sealed class Plugin : IDalamudPlugin
{
    private const string CommandName = "/dtw";

    [PluginService] internal static IDalamudPluginInterface PluginInterface { get; private set; } = null!;
    [PluginService] internal static ICommandManager CommandManager { get; private set; } = null!;
    [PluginService] internal static IPartyList PartyList { get; private set; } = null!;
    [PluginService] internal static ICondition Condition { get; private set; } = null!;
    [PluginService] internal static ITargetManager TargetManager { get; private set; } = null!;
    [PluginService] internal static IObjectTable ObjectTable { get; private set; } = null!;
    [PluginService] internal static IGameGui GameGui { get; private set; } = null!;
    [PluginService] internal static IContextMenu ContextMenu { get; private set; } = null!;
    [PluginService] internal static IPluginLog Log { get; private set; } = null!;

    private readonly WindowSystem windowSystem = new("DualTankWatch");
    private readonly MainWindow mainWindow;
    private readonly ConfigWindow configWindow;
    internal string LastContextMenuDebug { get; private set; } = "尚未捕获玩家右键菜单";
    internal string LastSelectionDebug { get; private set; } = "尚未执行添加或清除操作";

    internal Configuration Configuration { get; }
    internal TankMonitorService Monitor { get; }

    public Plugin()
    {
        Configuration = PluginInterface.GetPluginConfig() as Configuration ?? new Configuration();
        var configurationChanged = false;
        if (Configuration.Version < 2)
        {
            Configuration.AutoSelectOtherTank = true;
            configurationChanged = true;
        }
        if (Configuration.Version < 6)
        {
            Configuration.Version = 6;
            if (Configuration.WindowWidth <= 0)
                Configuration.WindowWidth = 360f;
            if (Configuration.WindowHeight <= 0)
                Configuration.WindowHeight = 155f;
            if (Configuration.ContentScale <= 0)
                Configuration.ContentScale = 1f;
            configurationChanged = true;
        }
        if (configurationChanged)
            Configuration.Save();
        Monitor = new TankMonitorService(PartyList, ObjectTable, Configuration);
        mainWindow = new MainWindow(this) { IsOpen = true };
        configWindow = new ConfigWindow(this);

        windowSystem.AddWindow(mainWindow);
        windowSystem.AddWindow(configWindow);
        CommandManager.AddHandler(CommandName, new CommandInfo(OnCommand)
        {
            HelpMessage = "打开副坦克监控。参数：add / clear / debug / config",
        });
        PluginInterface.UiBuilder.Draw += windowSystem.Draw;
        PluginInterface.UiBuilder.OpenMainUi += ToggleMainUi;
        PluginInterface.UiBuilder.OpenConfigUi += ToggleConfigUi;
        ContextMenu.OnMenuOpened += OnMenuOpened;
        Log.Information("Dual Tank Watch loaded.");
    }

    public void Dispose()
    {
        PluginInterface.UiBuilder.Draw -= windowSystem.Draw;
        PluginInterface.UiBuilder.OpenMainUi -= ToggleMainUi;
        PluginInterface.UiBuilder.OpenConfigUi -= ToggleConfigUi;
        ContextMenu.OnMenuOpened -= OnMenuOpened;
        CommandManager.RemoveHandler(CommandName);
        windowSystem.RemoveAllWindows();
    }

    internal void ToggleMainUi() => mainWindow.Toggle();
    internal void ToggleConfigUi() => configWindow.Toggle();

    private void OnMenuOpened(IMenuOpenedArgs args)
    {
        if (args.MenuType != ContextMenuType.Default || args.Target is not MenuTargetDefault target)
            return;

        var targetEntityId = target.TargetObject?.EntityId ?? target.TargetObjectId;
        var member = Monitor.FindPartyMember(target.TargetContentId, targetEntityId);
        var player = target.TargetObject as IPlayerCharacter ?? member?.GameObject as IPlayerCharacter;
        LastContextMenuDebug = $"{DateTime.Now:HH:mm:ss} 捕获：{target.TargetName}，CID={target.TargetContentId}，OID={target.TargetObjectId}，对象类型={target.TargetObject?.GetType().Name ?? "null"}";
        if (member is null && player is null)
        {
            LastContextMenuDebug += "；未注入菜单：无法解析为当前小队成员或可见玩家";
            DebugLog(LastContextMenuDebug);
            return;
        }

        var memberName = member?.Name.TextValue ?? player!.Name.TextValue;
        var alreadyMonitored = member is not null
            ? Monitor.IsManualTarget(member)
            : Monitor.IsManualTarget(player!, target.TargetContentId);
        LastContextMenuDebug += member is not null
            ? "；已注入菜单，来源=小队成员"
            : "；已注入菜单，来源=可见玩家对象";
        DebugLog(LastContextMenuDebug);
        args.AddMenuItem(new MenuItem
        {
            Name = alreadyMonitored ? "从副坦克监控移除" : "加入副坦克监控",
            UseDefaultPrefix = true,
            Priority = 50,
            OnClicked = _ =>
            {
                if (alreadyMonitored)
                {
                    Monitor.ClearManualTarget();
                }
                else
                {
                    if (member is not null)
                        Monitor.SetManualTarget(member);
                    else
                        Monitor.SetManualTarget(player!, target.TargetContentId);
                    mainWindow.IsOpen = true;
                }
                Log.Information(
                    alreadyMonitored
                        ? "Removed {Name} from the monitor through the player context menu."
                        : "Added {Name} to the monitor through the player context menu.",
                    memberName);
                LastSelectionDebug = alreadyMonitored
                    ? $"{DateTime.Now:HH:mm:ss} 已从监控移除：{memberName}"
                    : $"{DateTime.Now:HH:mm:ss} 已通过右键菜单添加：{memberName}";
                DebugLog(LastSelectionDebug);
            },
        });
    }

    internal bool TryMonitorCurrentTarget()
    {
        if (TargetManager.Target is not IPlayerCharacter player)
        {
            LastSelectionDebug = $"{DateTime.Now:HH:mm:ss} 添加失败：当前目标不是可读取玩家（{TargetManager.Target?.GetType().Name ?? "null"}）";
            DebugLog(LastSelectionDebug);
            return false;
        }

        var partyMember = Monitor.FindPartyMember(0, player.EntityId);
        if (partyMember is not null)
            Monitor.SetManualTarget(partyMember);
        else
            Monitor.SetManualTarget(player);
        mainWindow.IsOpen = true;
        LastSelectionDebug = $"{DateTime.Now:HH:mm:ss} 已添加当前目标：{player.Name.TextValue}@{player.HomeWorld.RowId}";
        DebugLog(LastSelectionDebug);
        return true;
    }

    internal IReadOnlyList<string> DebugLines()
    {
        var current = TargetManager.Target;
        var focus = TargetManager.FocusTarget;
        var focusAddon = GameGui.GetAddonByName("_FocusTargetInfo");
        return
        [
            $"模式：{(Configuration.AutoSelectOtherTank ? "自动选择另一坦克" : "固定自定义目标")}",
            $"保存值：Name='{Configuration.MonitoredName}'，World={Configuration.MonitoredHomeWorldId}，CID={Configuration.MonitoredContentId}，OID={Configuration.MonitoredObjectId}",
            $"当前目标：{current?.Name.TextValue ?? "null"}，Entity={current?.EntityId ?? 0}，类型={current?.GetType().Name ?? "null"}",
            $"焦点目标：{focus?.Name.TextValue ?? "null"}，Entity={focus?.EntityId ?? 0}",
            $"解析结果：{Monitor.DescribeResolution(focus)}",
            $"窗口条件：IsOpen={mainWindow.IsOpen}，GameUiHidden={GameGui.GameUiHidden}，FocusAddonReady={!focusAddon.IsNull && focusAddon.IsReady}，FocusAddonVisible={!focusAddon.IsNull && focusAddon.IsVisible}，InCombat={Condition[Dalamud.Game.ClientState.Conditions.ConditionFlag.InCombat]}",
            $"右键事件：{LastContextMenuDebug}",
            $"最近操作：{LastSelectionDebug}",
        ];
    }

    private void DebugLog(string message)
    {
        if (Configuration.DebugMode)
            Log.Information("[Debug] {Message}", message);
    }

    private void OnCommand(string _, string args)
    {
        switch (args.Trim().ToLowerInvariant())
        {
            case "add":
                if (!TryMonitorCurrentTarget())
                    Log.Warning("The current target is not a player character and cannot be monitored.");
                break;
            case "clear":
            case "remove":
                Monitor.ClearManualTarget();
                LastSelectionDebug = $"{DateTime.Now:HH:mm:ss} 已通过命令清除自定义目标";
                DebugLog(LastSelectionDebug);
                break;
            case "debug":
                Configuration.DebugMode = !Configuration.DebugMode;
                Configuration.Save();
                configWindow.IsOpen = true;
                Log.Information("Debug mode {State}.", Configuration.DebugMode ? "enabled" : "disabled");
                break;
            case "config":
                configWindow.IsOpen = true;
                break;
            default:
                ToggleMainUi();
                break;
        }
    }
}
