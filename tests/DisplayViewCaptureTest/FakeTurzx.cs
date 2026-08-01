using System.Drawing;

namespace UsbMonitorL;

public sealed class ScreenDev
{
    public string name { get; set; } = string.Empty;
    public string dev_code { get; set; } = string.Empty;
    public string SN { get; set; } = string.Empty;
}

public sealed class Monitor
{
    public static List<Monitor> MonitorList { get; set; } = new();

    public ScreenDev? screenDev { get; set; }

    public Bitmap? currentFrame { get; set; }

    private readonly object _renderLock = new();
}
