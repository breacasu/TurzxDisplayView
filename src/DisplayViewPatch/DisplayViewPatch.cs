using System.Reflection;
using TurzxShared.Plugins;

namespace TurzxDisplayView.Patch;

public sealed class DisplayViewPatch : ITurzxPatch
{
    private CaptureHost? _host;

    public string Name => "TurzxDisplayView";

    public int InterfaceVersion => 1;

    public void Apply(Assembly turzxAssembly, string turzxDir)
    {
        try
        {
            if (_host != null)
                return;

            _host = new CaptureHost(turzxAssembly);
            _host.Start();
            AppDomain.CurrentDomain.ProcessExit += OnProcessExit;
            Console.WriteLine("[TurzxDisplayView] Capture plugin started. Start TurzxDisplayView.exe to view frames.");
        }
        catch (Exception ex)
        {
            Console.WriteLine("[TurzxDisplayView] Initialization error: " + ex.Message);
        }
    }

    private void OnProcessExit(object? sender, EventArgs e)
    {
        try
        {
            _host?.Dispose();
        }
        catch
        {
            // Process shutdown must not be delayed by cleanup failures.
        }
    }
}
