using Dalamud.Game.Command;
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
    [PluginService] internal static IGameGui GameGui { get; private set; } = null!;
    [PluginService] internal static IContextMenu ContextMenu { get; private set; } = null!;
    [PluginService] internal static IPluginLog Log { get; private set; } = null!;

    private readonly WindowSystem windowSystem = new("DualTankWatch");
    private readonly MainWindow mainWindow;
    private readonly ConfigWindow configWindow;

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
        if (Configuration.Version < 3)
        {
            Configuration.Version = 3;
            configurationChanged = true;
        }
        if (configurationChanged)
            Configuration.Save();
        Monitor = new TankMonitorService(PartyList, Configuration);
        mainWindow = new MainWindow(this) { IsOpen = true };
        configWindow = new ConfigWindow(this);

        windowSystem.AddWindow(mainWindow);
        windowSystem.AddWindow(configWindow);
        CommandManager.AddHandler(CommandName, new CommandInfo(OnCommand)
        {
            HelpMessage = "打开副坦克监控。参数：config",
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
        if (member is null)
            return;

        var contentId = member.ContentId;
        var memberName = member.Name.TextValue;
        var alreadyMonitored = !Configuration.AutoSelectOtherTank
                               && Configuration.MonitoredContentId == contentId;
        args.AddMenuItem(new MenuItem
        {
            Name = alreadyMonitored ? "从副坦克监控移除" : "加入副坦克监控",
            UseDefaultPrefix = true,
            Priority = 50,
            OnClicked = _ =>
            {
                if (alreadyMonitored)
                {
                    Configuration.MonitoredContentId = 0;
                }
                else
                {
                    Configuration.AutoSelectOtherTank = false;
                    Configuration.MonitoredContentId = contentId;
                    mainWindow.IsOpen = true;
                }

                Configuration.Save();
                Log.Information(
                    alreadyMonitored
                        ? "Removed {Name} from the monitor through the player context menu."
                        : "Added {Name} to the monitor through the player context menu.",
                    memberName);
            },
        });
    }

    private void OnCommand(string _, string args)
    {
        switch (args.Trim().ToLowerInvariant())
        {
            case "config":
                configWindow.IsOpen = true;
                break;
            default:
                ToggleMainUi();
                break;
        }
    }
}
