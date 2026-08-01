param(
    [Parameter(Mandatory = $true)]
    [string]$ViewerExe,
    [Parameter(Mandatory = $true)]
    [string]$PatcherTestScript,
    [Parameter(Mandatory = $true)]
    [string]$TurzxDir,
    [Parameter(Mandatory = $true)]
    [string]$OutputFile,
    [int]$RuntimeSec = 30,
    [int]$CaptureAfterSec = 18
)

$ErrorActionPreference = 'Stop'

Add-Type -ReferencedAssemblies "System.Drawing.dll" -TypeDefinition @"
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

public static class WindowCapture
{
    [StructLayout(LayoutKind.Sequential)]
    public struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [DllImport("user32.dll")]
    public static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);

    [DllImport("user32.dll")]
    public static extern bool ShowWindow(IntPtr hWnd, int command);

    [DllImport("user32.dll")]
    public static extern bool BringWindowToTop(IntPtr hWnd);

    [DllImport("user32.dll")]
    public static extern bool SetForegroundWindow(IntPtr hWnd);

    public static void Activate(IntPtr handle)
    {
        ShowWindow(handle, 5);
        BringWindowToTop(handle);
        SetForegroundWindow(handle);
    }

    public static void Save(IntPtr handle, string path)
    {
        RECT rect;
        if (!GetWindowRect(handle, out rect))
            throw new InvalidOperationException("GetWindowRect failed.");

        int width = rect.Right - rect.Left;
        int height = rect.Bottom - rect.Top;
        if (width <= 0 || height <= 0)
            throw new InvalidOperationException("Invalid window dimensions.");

        using (var bitmap = new Bitmap(width, height))
        using (var graphics = Graphics.FromImage(bitmap))
        {
            graphics.CopyFromScreen(rect.Left, rect.Top, 0, 0, bitmap.Size, CopyPixelOperation.SourceCopy);
            bitmap.Save(path, ImageFormat.Png);
        }
    }
}
"@

$viewer = Start-Process -FilePath $ViewerExe -PassThru
$job = Start-Job -ScriptBlock {
    param($scriptPath, $directory, $outputPath, $seconds)
    & $scriptPath -TurzxDir $directory -RuntimeSec $seconds -OutputFile $outputPath
} -ArgumentList $PatcherTestScript, $TurzxDir, "$env:TEMP\turzx-display-view-screenshot-run.txt", $RuntimeSec

try
{
    Start-Sleep -Seconds $CaptureAfterSec
    $process = Get-Process -Id $viewer.Id -ErrorAction Stop
    $process.Refresh()
    if ($process.MainWindowHandle -eq 0)
    {
        throw "TurzxDisplayView window was not found."
    }

    [WindowCapture]::Activate([IntPtr]$process.MainWindowHandle)
    Start-Sleep -Milliseconds 750
    $outputDirectory = Split-Path -Parent $OutputFile
    if (-not (Test-Path $outputDirectory))
    {
        New-Item -ItemType Directory -Path $outputDirectory -Force | Out-Null
    }
    [WindowCapture]::Save([IntPtr]$process.MainWindowHandle, $OutputFile)
    Write-Host "Screenshot saved: $OutputFile"

    Wait-Job $job -Timeout 60 | Out-Null
    Receive-Job $job
}
finally
{
    Stop-Job $job -ErrorAction SilentlyContinue
    Remove-Job $job -Force -ErrorAction SilentlyContinue
    if ($viewer -and -not $viewer.HasExited)
    {
        Stop-Process -Id $viewer.Id -Force -ErrorAction SilentlyContinue
    }
}
