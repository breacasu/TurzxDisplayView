using System.Text;

namespace TurzxDisplayView.Core;

/// <summary>
/// Length-delimited binary protocol used over the DisplayView named pipe.
/// Named-pipe message mode supplies the outer message boundary; the header
/// keeps the protocol safe if a stream transport is used for diagnostics.
/// </summary>
public static class FrameProtocol
{
    public const string PipeName = "TurzxDisplayView";

    private const int Magic = 0x545A4456; // ASCII "TZDV"
    private const byte Version = 1;
    private const int MaxDisplayNameBytes = 4096;
    private const int MaxImageBytes = 64 * 1024 * 1024;

    public static void WriteFrame(Stream stream, FrameMessage frame)
    {
        if (frame == null) throw new ArgumentNullException(nameof(frame));
        if (frame.ImageData == null || frame.ImageData.Length == 0)
            throw new ArgumentException("Frame image data is empty.", nameof(frame));

        byte[] nameBytes = Encoding.UTF8.GetBytes(frame.DisplayName ?? string.Empty);
        if (nameBytes.Length > MaxDisplayNameBytes)
            throw new ArgumentException("Display name is too long.", nameof(frame));
        if (frame.ImageData.Length > MaxImageBytes)
            throw new ArgumentException("Frame image is too large.", nameof(frame));

        using var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true);
        writer.Write(Magic);
        writer.Write(Version);
        writer.Write((byte)0);
        writer.Write(frame.MonitorIndex);
        writer.Write(frame.Width);
        writer.Write(frame.Height);
        writer.Write(frame.TimestampUtcTicks);
        writer.Write(nameBytes.Length);
        writer.Write(frame.ImageData.Length);
        writer.Write(nameBytes);
        writer.Write(frame.ImageData);
        writer.Flush();
    }

    public static FrameMessage ReadFrame(Stream stream)
    {
        using var reader = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);
        int magic = reader.ReadInt32();
        if (magic != Magic)
            throw new InvalidDataException("Invalid DisplayView frame magic.");

        byte version = reader.ReadByte();
        if (version != Version)
            throw new InvalidDataException("Unsupported DisplayView frame version: " + version);

        reader.ReadByte(); // reserved
        int monitorIndex = reader.ReadInt32();
        int width = reader.ReadInt32();
        int height = reader.ReadInt32();
        long timestampUtcTicks = reader.ReadInt64();
        int nameLength = reader.ReadInt32();
        int imageLength = reader.ReadInt32();

        if (monitorIndex < 0)
            throw new InvalidDataException("Invalid monitor index.");
        if (width <= 0 || width > 16384 || height <= 0 || height > 16384)
            throw new InvalidDataException("Invalid frame dimensions.");
        if (nameLength < 0 || nameLength > MaxDisplayNameBytes)
            throw new InvalidDataException("Invalid display name length.");
        if (imageLength <= 0 || imageLength > MaxImageBytes)
            throw new InvalidDataException("Invalid image length.");

        string displayName = Encoding.UTF8.GetString(ReadExactly(stream, nameLength));
        byte[] imageData = ReadExactly(stream, imageLength);

        return new FrameMessage
        {
            MonitorIndex = monitorIndex,
            DisplayName = displayName,
            Width = width,
            Height = height,
            TimestampUtcTicks = timestampUtcTicks,
            ImageData = imageData
        };
    }

    private static byte[] ReadExactly(Stream stream, int count)
    {
        byte[] buffer = new byte[count];
        int offset = 0;
        while (offset < count)
        {
            int read = stream.Read(buffer, offset, count - offset);
            if (read == 0)
                throw new EndOfStreamException("DisplayView frame ended before the declared payload length.");
            offset += read;
        }
        return buffer;
    }
}
