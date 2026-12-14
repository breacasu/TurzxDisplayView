# TurzxDisplayView - Technical Documentation

## Runtime Architecture

```text
TURZX.exe loaded by TurzxPatcher
        |
        +-- DisplayViewPatch.dll (same AppDomain)
        |       |
        |       +-- Monitor.MonitorList
        |       +-- Monitor.currentFrame
        |       +-- private Monitor._renderLock
        |       +-- JPEG encoder
        |       +-- named pipe server: TurzxDisplayView
        |
        +-- TURZX's normal display transport remains unchanged

TurzxDisplayView.exe (separate WPF process)
        |
        +-- named pipe client
        +-- frame decoder and display selector
        +-- JPEG/PNG export
```

## Reflection Contract

The plugin currently expects these members in the loaded TURZX assembly:

| Member | Expected shape | Purpose |
|---|---|---|
| `UsbMonitorL.Monitor.MonitorList` | public static enumerable property | Enumerate connected monitor objects |
| `Monitor.currentFrame` | public `System.Drawing.Bitmap` property | Final rendered frame after rotation |
| `Monitor.currentFrameNotFlip` | public bitmap property | Available for a future pre-rotation mode |
| `Monitor.screenDev` | public property | Display name, device code, and serial metadata |
| `Monitor._renderLock` | private object field | Clone a frame without racing TURZX rendering |

The local decompilation of TURZX 4.2.1.3 confirms that the virtual render method
on `Monitor` renders
the `Theme.GraphList` into `currentFrame`, stores a pre-rotation clone in
`currentFrameNotFlip`, and then applies the display rotation. The method name
is obfuscated and is deliberately not called by the plugin. Polling the public
bitmap property avoids a method detour and keeps the plugin additive.

## Named-Pipe Protocol

Pipe name: `TurzxDisplayView`.

The plugin is the single outgoing server and the viewer is the incoming client.
Each message contains:

1. Magic `TZDV`.
2. Protocol version `1`.
3. Monitor index.
4. Frame width and height.
5. UTC timestamp ticks.
6. UTF-8 display name length and value.
7. JPEG payload length and bytes.

The server keeps the latest frame for every monitor. A viewer connection gets
the latest snapshot repeatedly at the configured capture interval. The pipe is
local-only and no data is sent to a network endpoint.

## Version and Safety Limits

- Default capture rate: 10 FPS.
- Configurable range: 1-30 FPS via `TURZX_DISPLAYVIEW_FPS`.
- Maximum display name: 4096 UTF-8 bytes.
- Maximum encoded frame: 64 MiB.
- Maximum accepted dimensions: 16384 x 16384.

If reflection fails, the plugin logs the error and leaves TURZX running. A
future TURZX release may rename or remove the members above; the plugin should
then be updated against a fresh decompilation rather than falling back to USB
interception.

## Deployment

The plugin has one managed dependency:

```text
<TURZX>\patches\DisplayViewPatch.dll
<TURZX>\patches\DisplayView.Core.dll
```

`TurzxDisplayView.exe` does not need to be placed next to TURZX. The shared
`ITurzxPatch.cs` contract is byte-identical to the copies in TurzxPatcher and
 TurzxSensorBridge.

## Installer

`installer\build.ps1` builds the solution, stages the release files, and calls
Inno Setup 6 with `installer\TurzxDisplayView.iss`. The installer asks for the
TURZX directory and writes:

```text
<TURZX>\patches\DisplayViewPatch.dll
<TURZX>\patches\DisplayView.Core.dll
{commonpf}\TurzxDisplayView\TurzxDisplayView.exe
{commonpf}\TurzxDisplayView\DisplayView.Core.dll
```

The uninstaller removes only the two DisplayView plugin files and the files in
the DisplayView application directory. It does not remove the `patches`
directory, TURZX, or TurzxPatcher.
