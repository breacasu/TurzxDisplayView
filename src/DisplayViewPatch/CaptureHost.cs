using System.Drawing;
using System.Drawing.Imaging;
using System.Reflection;
using System.Threading;
using TurzxDisplayView.Core;

namespace TurzxDisplayView.Patch;

internal sealed class CaptureHost : IDisposable
{
    private readonly ReflectionFrameSource _source;
    private readonly FramePipeServer _pipe;
    private readonly int _intervalMs;
    private Timer? _timer;
    private int _captureRunning;
    private int _loggedFirstFrame;
    private bool _disposed;

    public CaptureHost(Assembly turzxAssembly)
    {
        _source = new ReflectionFrameSource(turzxAssembly);
        int fps = ReadFramesPerSecond();
        _intervalMs = Math.Max(33, 1000 / fps);
        _pipe = new FramePipeServer(_intervalMs);
    }

    public void Start()
    {
        _pipe.Start();
        _timer = new Timer(_ => CaptureOnceSafely(), null, 0, _intervalMs);
        Console.WriteLine($"[TurzxDisplayView] Capture rate: {1000.0 / _intervalMs:F1} fps");
    }

    private void CaptureOnceSafely()
    {
        if (_disposed || !_pipe.IsClientConnected)
            return;
        if (Interlocked.Exchange(ref _captureRunning, 1) != 0)
            return;

        try
        {
            var frames = _source.CaptureFrames();
            foreach (var frame in frames)
                _pipe.Publish(frame);
            if (frames.Count > 0 && Interlocked.Exchange(ref _loggedFirstFrame, 1) == 0)
            {
                var first = frames[0];
                Console.WriteLine($"[TurzxDisplayView] Captured first frame: {frames.Count} monitor(s), {first.Width}x{first.Height}, {first.ImageData.Length} bytes");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine("[TurzxDisplayView] Capture error: " + ex.Message);
        }
        finally
        {
            Volatile.Write(ref _captureRunning, 0);
        }
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        _timer?.Dispose();
        _pipe.Dispose();
    }

    private static int ReadFramesPerSecond()
    {
        string? value = Environment.GetEnvironmentVariable("TURZX_DISPLAYVIEW_FPS");
        if (int.TryParse(value, out int fps))
        return Math.Min(30, Math.Max(1, fps));
        return 10;
    }
}

internal sealed class ReflectionFrameSource
{
    private const BindingFlags InstanceFlags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private const BindingFlags StaticFlags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;

    private readonly Type? _monitorType;
    private readonly PropertyInfo? _monitorListProperty;
    private readonly PropertyInfo? _currentFrameProperty;
    private readonly PropertyInfo? _screenDevProperty;
    private readonly FieldInfo? _renderLockField;
    private bool _loggedUnavailable;

    public ReflectionFrameSource(Assembly turzxAssembly)
    {
        _monitorType = turzxAssembly.GetType("UsbMonitorL.Monitor", throwOnError: false);
        _monitorListProperty = _monitorType?.GetProperty("MonitorList", StaticFlags);
        _currentFrameProperty = _monitorType?.GetProperty("currentFrame", InstanceFlags);
        _screenDevProperty = _monitorType?.GetProperty("screenDev", InstanceFlags);
        _renderLockField = _monitorType?.GetField("_renderLock", InstanceFlags);

        if (_monitorType == null || _monitorListProperty == null || _currentFrameProperty == null)
        {
            Console.WriteLine("[TurzxDisplayView] TURZX Monitor.currentFrame reflection members were not found.");
        }
    }

    public List<FrameMessage> CaptureFrames()
    {
        var frames = new List<FrameMessage>();
        if (_monitorListProperty == null || _currentFrameProperty == null)
        {
            LogUnavailableOnce();
            return frames;
        }

        object? monitorList;
        try
        {
            monitorList = _monitorListProperty.GetValue(null, null);
        }
        catch (Exception ex)
        {
            Console.WriteLine("[TurzxDisplayView] Could not read Monitor.MonitorList: " + ex.Message);
            return frames;
        }

        if (monitorList is not System.Collections.IEnumerable monitors)
            return frames;

        int index = 0;
        foreach (object? monitor in monitors)
        {
            if (monitor != null)
            {
                try
                {
                    using Bitmap? bitmap = CloneCurrentFrame(monitor);
                    if (bitmap != null)
                    {
                        byte[] encoded = EncodeJpeg(bitmap);
                        frames.Add(new FrameMessage
                        {
                            MonitorIndex = index,
                            DisplayName = GetDisplayName(monitor, index),
                            Width = bitmap.Width,
                            Height = bitmap.Height,
                            TimestampUtcTicks = DateTime.UtcNow.Ticks,
                            ImageData = encoded
                        });
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[TurzxDisplayView] Could not capture monitor {index}: {ex.Message}");
                }
            }
            index++;
        }

        return frames;
    }

    private Bitmap? CloneCurrentFrame(object monitor)
    {
        object? syncRoot = null;
        try
        {
            syncRoot = _renderLockField?.GetValue(monitor);
        }
        catch
        {
            // A missing private lock is handled by the unlocked fallback below.
        }

        if (syncRoot != null)
        {
            lock (syncRoot)
            {
                return CloneFrameValue(monitor);
            }
        }

        return CloneFrameValue(monitor);
    }

    private Bitmap? CloneFrameValue(object monitor)
    {
        object? value = _currentFrameProperty!.GetValue(monitor, null);
        return value is Bitmap bitmap ? new Bitmap(bitmap) : null;
    }

    private string GetDisplayName(object monitor, int index)
    {
        object? screenDev = null;
        try
        {
            screenDev = _screenDevProperty?.GetValue(monitor, null);
        }
        catch
        {
            // Use the monitor index if the device object is not available yet.
        }

        string name = ReadString(screenDev, "name");
        string code = ReadString(screenDev, "dev_code");
        string serial = ReadString(screenDev, "SN");
        if (string.IsNullOrWhiteSpace(name))
            name = "Display " + (index + 1);
        if (!string.IsNullOrWhiteSpace(code))
            name += " [" + code + "]";
        if (!string.IsNullOrWhiteSpace(serial))
            name += " / " + serial;
        return name;
    }

    private static string ReadString(object? target, string memberName)
    {
        if (target == null)
            return string.Empty;

        try
        {
            PropertyInfo? property = target.GetType().GetProperty(memberName, InstanceFlags);
            if (property != null)
                return property.GetValue(target, null)?.ToString() ?? string.Empty;

            FieldInfo? field = target.GetType().GetField(memberName, InstanceFlags);
            return field?.GetValue(target)?.ToString() ?? string.Empty;
        }
        catch
        {
            return string.Empty;
        }
    }

    private void LogUnavailableOnce()
    {
        if (_loggedUnavailable)
            return;
        _loggedUnavailable = true;
        Console.WriteLine("[TurzxDisplayView] Frame capture is unavailable for this TURZX version.");
    }

    private static byte[] EncodeJpeg(Bitmap bitmap)
    {
        using var output = new MemoryStream();
        ImageCodecInfo? codec = ImageCodecInfo.GetImageEncoders()
            .FirstOrDefault(item => item.MimeType.Equals("image/jpeg", StringComparison.OrdinalIgnoreCase));
        if (codec == null)
        {
            bitmap.Save(output, ImageFormat.Jpeg);
            return output.ToArray();
        }

        using var parameters = new EncoderParameters(1);
        using var quality = new EncoderParameter(Encoder.Quality, 85L);
        parameters.Param[0] = quality;
        bitmap.Save(output, codec, parameters);
        return output.ToArray();
    }
}
