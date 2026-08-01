using System.IO.Pipes;
using System.Threading;
using TurzxDisplayView.Core;

namespace TurzxDisplayView.Patch;

internal sealed class FramePipeServer : IDisposable
{
    private readonly object _sync = new();
    private readonly Dictionary<int, FrameMessage> _latestFrames = new();
    private readonly int _sendIntervalMs;
    private Thread? _thread;
    private NamedPipeServerStream? _activePipe;
    private volatile bool _stopping;
    private volatile bool _clientConnected;
    private bool _disposed;

    public FramePipeServer(int sendIntervalMs)
    {
        _sendIntervalMs = Math.Max(33, sendIntervalMs);
    }

    public bool IsClientConnected => _clientConnected;

    public void Start()
    {
        _thread = new Thread(Run)
        {
            IsBackground = true,
            Name = "TurzxDisplayViewPipeServer"
        };
        _thread.Start();
    }

    public void Publish(FrameMessage frame)
    {
        if (_stopping)
            return;
        lock (_sync)
        {
            _latestFrames[frame.MonitorIndex] = frame;
        }
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        _stopping = true;
        try
        {
            _activePipe?.Dispose();
        }
        catch
        {
            // The server thread will exit through its normal exception path.
        }
        _thread?.Join(2000);
    }

    private void Run()
    {
        while (!_stopping)
        {
            NamedPipeServerStream? pipe = null;
            try
            {
                pipe = new NamedPipeServerStream(
                    FrameProtocol.PipeName,
                    PipeDirection.Out,
                    1,
                    PipeTransmissionMode.Message,
                    PipeOptions.Asynchronous);
                _activePipe = pipe;
                _clientConnected = false;

                Console.WriteLine("[TurzxDisplayView] Waiting for viewer connection on \\\\.\\pipe\\" + FrameProtocol.PipeName + ".");
                pipe.WaitForConnection();
                if (_stopping)
                    break;

                _clientConnected = true;
                Console.WriteLine("[TurzxDisplayView] Viewer connected.");
                while (!_stopping && pipe.IsConnected)
                {
                    List<FrameMessage> snapshot;
                    lock (_sync)
                    {
                        snapshot = _latestFrames.Values.ToList();
                    }

                    foreach (FrameMessage frame in snapshot)
                        FrameProtocol.WriteFrame(pipe, frame);
                    pipe.Flush();
                    Thread.Sleep(_sendIntervalMs);
                }
            }
            catch (ObjectDisposedException)
            {
                if (!_stopping)
                    Console.WriteLine("[TurzxDisplayView] Viewer pipe was disposed.");
            }
            catch (IOException ex)
            {
                if (!_stopping)
                    Console.WriteLine("[TurzxDisplayView] Viewer disconnected: " + ex.Message);
            }
            catch (Exception ex)
            {
                if (!_stopping)
                    Console.WriteLine("[TurzxDisplayView] Pipe server error: " + ex.Message);
            }
            finally
            {
                _clientConnected = false;
                if (ReferenceEquals(_activePipe, pipe))
                    _activePipe = null;
                pipe?.Dispose();
            }
        }

        _clientConnected = false;
    }
}
