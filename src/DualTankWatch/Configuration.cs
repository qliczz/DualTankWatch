using Dalamud.Configuration;

namespace DualTankWatch;

[Serializable]
public sealed class Configuration : IPluginConfiguration
{
    public int Version { get; set; } = 5;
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
    public float HorizontalOffset { get; set; }
    public float VerticalOffset { get; set; } = 6f;
    public int WarningHpPercent { get; set; } = 35;
    public int CriticalHpPercent { get; set; } = 20;

    public void Save() => Plugin.PluginInterface.SavePluginConfig(this);
}
