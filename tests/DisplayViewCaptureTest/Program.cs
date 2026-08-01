using System.Drawing;
using System.IO.Pipes;
using System.Reflection;
using System.Threading;
using TurzxDisplayView.Core;
using TurzxDisplayView.Patch;

namespace DisplayViewCaptureTest;

internal static class Program
{
    private static int Main()
    {
        UsbMonitorL.Monitor.MonitorList = new List<UsbMonitorL.Monitor>
        {
            new UsbMonitorL.Monitor
            {
                currentFrame = CreateTestBitmap(),
                screenDev = new UsbMonitorL.ScreenDev
                {
                    name = "Fake A088",
                    dev_code = "VID_1CBE&PID_A088",
                    SN = "TEST"
                }
            }
        };

        var patch = new DisplayViewPatch();
        patch.Apply(Assembly.GetExecutingAssembly(), Environment.CurrentDirectory);

        using var client = new NamedPipeClientStream(
            ".",
            FrameProtocol.PipeName,
            PipeDirection.In,
            PipeOptions.Asynchronous);
        client.Connect(5000);
        FrameMessage frame = FrameProtocol.ReadFrame(client);

        Assert(frame.MonitorIndex == 0, "monitor index");
        Assert(frame.DisplayName.Contains("Fake A088"), "display name");
        Assert(frame.Width == 16 && frame.Height == 8, "dimensions");
        Assert(frame.ImageData.Length > 100, "encoded image");

        Console.WriteLine("DisplayView reflection capture: PASS");
        return 0;
    }

    private static Bitmap CreateTestBitmap()
    {
        var bitmap = new Bitmap(16, 8);
        for (int y = 0; y < bitmap.Height; y++)
        {
            for (int x = 0; x < bitmap.Width; x++)
                bitmap.SetPixel(x, y, Color.FromArgb(255, x * 12, y * 24, 120));
        }
        return bitmap;
    }

    private static void Assert(bool condition, string name)
    {
        if (!condition)
            throw new InvalidOperationException("Assertion failed: " + name);
    }
}
