using System.Text;
using TurzxDisplayView.Core;

namespace DisplayViewProtocolTest;

internal static class Program
{
    private static int Main()
    {
        byte[] image = Encoding.ASCII.GetBytes("fake-jpeg-payload");
        var expected = new FrameMessage
        {
            MonitorIndex = 2,
            DisplayName = "A088 display",
            Width = 480,
            Height = 1920,
            TimestampUtcTicks = DateTime.UtcNow.Ticks,
            ImageData = image
        };

        using var stream = new MemoryStream();
        FrameProtocol.WriteFrame(stream, expected);
        stream.Position = 0;
        FrameMessage actual = FrameProtocol.ReadFrame(stream);

        Assert(actual.MonitorIndex == expected.MonitorIndex, "monitor index");
        Assert(actual.DisplayName == expected.DisplayName, "display name");
        Assert(actual.Width == expected.Width && actual.Height == expected.Height, "dimensions");
        Assert(actual.TimestampUtcTicks == expected.TimestampUtcTicks, "timestamp");
        Assert(actual.ImageData.SequenceEqual(expected.ImageData), "image payload");

        Console.WriteLine("DisplayView protocol round-trip: PASS");
        return 0;
    }

    private static void Assert(bool condition, string name)
    {
        if (!condition)
            throw new InvalidOperationException("Assertion failed: " + name);
    }
}
