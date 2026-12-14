using System.IO;
using System.IO.Pipes;
using System.Threading;
using TurzxDisplayView.Core;

namespace TurzxDisplayView;

internal sealed class FramePipeClient : IDisposable
{
    private Thread? _thread;
    private NamedPipeClientStream? _activePipe;
    private volatile bool _stopping;
    private bool _disposed;

    public event Action<FrameMessage>? FrameReceived;
    public event Action<string>? StatusChanged;
    public event Action<bool>? ConnectionChanged;

    public void Start()
    {
        _thread = new Thread(Run)
        {
            IsBackground = true,
            Name = "TurzxDisplayViewPipeClient"
        };
        _thread.Start();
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
            // The client thread will exit through its normal exception path.
        }
        _thread?.Join(2000);
    }

    private void Run()
    {
        while (!_stopping)
        {
            NamedPipeClientStream? pipe = null;
            bool connected = false;
            try
            {
                pipe = new NamedPipeClientStream(
                    ".",
                    FrameProtocol.PipeName,
                    PipeDirection.In,
                    PipeOptions.Asynchronous);
                _activePipe = pipe;
                StatusChanged?.Invoke("Connecting to TurzxDisplayView plugin...");
                pipe.Connect(2000);
                connected = true;
                StatusChanged?.Invoke("Connected to TurzxDisplayView plugin.");
                ConnectionChanged?.Invoke(true);

                while (!_stopping && pipe.IsConnected)
                {
                    FrameMessage frame = FrameProtocol.ReadFrame(pipe);
                    FrameReceived?.Invoke(frame);
                }
            }
            catch (TimeoutException)
            {
                StatusChanged?.Invoke("Waiting for the TurzxDisplayView plugin...");
            }
            catch (ObjectDisposedException)
            {
                if (!_stopping)
                    StatusChanged?.Invoke("Viewer pipe was disposed.");
            }
            catch (IOException)
            {
                if (!_stopping)
                    StatusChanged?.Invoke("Plugin disconnected. Retrying...");
            }
            catch (Exception ex)
            {
                if (!_stopping)
                    StatusChanged?.Invoke("Pipe error: " + ex.Message);
            }
            finally
            {
                if (ReferenceEquals(_activePipe, pipe))
                    _activePipe = null;
                pipe?.Dispose();
                if (connected && !_stopping)
                    ConnectionChanged?.Invoke(false);
            }

            if (!_stopping)
                Thread.Sleep(2000);
        }
    }
}
