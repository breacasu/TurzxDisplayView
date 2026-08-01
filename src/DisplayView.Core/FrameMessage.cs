namespace TurzxDisplayView.Core;

/// <summary>
/// One JPEG-encoded frame captured from a TURZX monitor.
/// </summary>
public sealed class FrameMessage
{
    public int MonitorIndex { get; set; }

    public string DisplayName { get; set; } = string.Empty;

    public int Width { get; set; }

    public int Height { get; set; }

    public long TimestampUtcTicks { get; set; }

    public byte[] ImageData { get; set; } = Array.Empty<byte>();
}
