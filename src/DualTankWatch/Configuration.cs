using Dalamud.Configuration;

namespace DualTankWatch;

[Serializable]
public sealed class Configuration : IPluginConfiguration
{
    public int Version { get; set; } = 6;
    public bool AutoSelectOtherTank { get; set; } = true;
    public ulong MonitoredContentId { get; set; }
    public ulong MonitoredObjectId { get; set; }
    public string MonitoredName { get; set; } = string.Empty;
    public uint MonitoredHomeWorldId { get; set; }
    public bool ShowShield { get; set; } = true;
    public bool ShowStatusIds { get; set; }
    public bool ShowOnlyInCombat { get; set; }
    public bool DebugMode { get; set; }
    public float BackgroundOpacity { get; set; } = 0.88f;
    public float WindowWidth { get; set; } = 360f;
    public float WindowHeight { get; set; } = 155f;
    public float ContentScale { get; set; } = 1f;
    public float HorizontalOffset { get; set; }
    public float VerticalOffset { get; set; } = 6f;
    public int WarningHpPercent { get; set; } = 35;
    public int CriticalHpPercent { get; set; } = 20;

    public void Save()
    {
        BackgroundOpacity = Math.Clamp(BackgroundOpacity, 0.05f, 1f);
        WindowWidth = Math.Clamp(WindowWidth, 260f, 900f);
        WindowHeight = Math.Clamp(WindowHeight, 120f, 500f);
        ContentScale = Math.Clamp(ContentScale, 0.7f, 2f);
        Plugin.PluginInterface.SavePluginConfig(this);
    }
}
