# TurzxDisplayView

**Live preview and screenshot capture for TURZX displays**

## Status

The first local implementation targets the reflection model of TURZX 4.2.1.3
and captures the final rendered frame from `Monitor.currentFrame`. It is
designed to work with every display that exposes the same TURZX monitor model;
the A088 display is the available end-to-end test target.

## How It Works

`DisplayViewPatch.dll` is loaded by [TurzxPatcher](https://github.com/breacasu/TurzxPatcher)
as an `ITurzxPatch` plugin. It periodically reads the already rendered
`System.Drawing.Bitmap` from each `UsbMonitorL.Monitor` instance and publishes
JPEG frames over the local named pipe `TurzxDisplayView`.

`TurzxDisplayView.exe` is a separate WPF viewer. It connects to the pipe,
shows one tab-like display selector for every detected TURZX monitor, and can
save the current frame as JPEG or PNG.

The implementation does not intercept USB traffic and does not modify
`TURZX.exe` on disk.

## In Action

The viewer shows the final rendered frame from the selected TURZX monitor and
provides direct JPEG/PNG export buttons:

![TurzxDisplayView live preview](assets/screenshots/turzx-display-view.png)

## Installation From Build Output

1. Build the solution in Release mode.
2. Create `<TURZX>\patches` next to `TURZX.exe`.
3. Copy `DisplayViewPatch.dll` and `DisplayView.Core.dll` into that `patches`
   directory.
4. Start TURZX through `TurzxPatcher.exe`.
5. Start `TurzxDisplayView.exe` manually from the build output directory.

The viewer can be started before or after TURZX. The plugin waits for a viewer
connection and reconnects after the viewer is closed.

## Installer

The Inno Setup installer installs the two plugin DLLs into the selected
`TURZX\patches` directory and installs the viewer with its
`DisplayView.Core.dll` dependency under `Program Files\TurzxDisplayView`. It
also creates a Start Menu entry and can create a desktop shortcut.

TurzxPatcher is still required because it is the plugin host. The installer
does not replace or modify `TurzxPatcher.exe`.

To build the installer locally, install Inno Setup 6 and run:

```powershell
powershell -ExecutionPolicy Bypass -File installer\build.ps1
```

Use `-SkipInnoSetup` to only build and stage the files. The installer is
written to `installer\output\TurzxDisplayViewSetup-X.Y.Z.exe`.

## Capture Rate

The default capture rate is 10 frames per second. Set the environment variable
`TURZX_DISPLAYVIEW_FPS` before starting TURZX to choose a value from 1 to 30:

```powershell
$env:TURZX_DISPLAYVIEW_FPS = "15"
```

The frame shown by the viewer is the final `currentFrame`, after TURZX applies
its display rotation. `currentFrameNotFlip` is intentionally not used for the
first version because the goal is a preview of the physical display output.

## Building

```powershell
dotnet build TurzxDisplayView.sln -c Release
dotnet run --project tests\DisplayViewProtocolTest\DisplayViewProtocolTest.csproj -c Release
```

The protocol test is hardware-independent. A live test requires TURZX and a
display to be started with administrator privileges as required by the normal
TurzxPatcher workflow.

## Related Projects

- **[TurzxPatcher](https://github.com/breacasu/TurzxPatcher)** - TURZX patch host
- **[TurzxSensorBridge](https://github.com/breacasu/TurzxSensorBridge)** - custom sensors
- **[TurzxThemeToolkit](https://github.com/breacasu/TurzxThemeToolkit)** - `.turtheme` inspection

## Version History

### v1.1.0 (current)
- The viewer now dims the last frame and shows a disconnect overlay when the plugin goes offline.
- Fixed the staged and installed viewer failing to start because `DisplayView.Core.dll` was missing next to the executable.
- The application and setup icon is now embedded with transparent corners.

### v1.0.0
- Added a TURZX plugin that captures final rendered display frames.
- Added a named-pipe protocol and a separate WPF live viewer.
- Added JPEG and PNG screenshot export.
- Added the application icon and an Inno Setup installer for the plugin DLLs and viewer.

## License

MIT - see [LICENSE](LICENSE).

For technical details and the reflection assumptions see [TECHNICAL.md](TECHNICAL.md).

---

**Made with ❤️ by breacasu and AI**
