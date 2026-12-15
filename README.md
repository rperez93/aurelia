# Aurelia · Windows particle screensaver

[![Windows build and tests](https://github.com/rperez93/aurelia/actions/workflows/windows.yml/badge.svg)](https://github.com/rperez93/aurelia/actions/workflows/windows.yml)
[![Latest release](https://img.shields.io/github/v/release/rperez93/aurelia)](https://github.com/rperez93/aurelia/releases/latest)
[![MIT license](https://img.shields.io/badge/license-MIT-88c9a1)](LICENSE)
[![Sponsor Rafael Pérez](https://img.shields.io/badge/Sponsor-rperez93-e589ad?logo=githubsponsors)](https://github.com/sponsors/rperez93)

Aurelia is a lightweight, GPU-accelerated screensaver for Windows 10 and 11. Warm dust drifts through a beam of light, or soft circles float against a midnight sky. Each monitor gets a different view. Choose any particle color and switch the background to pure black.

**[Download AureliaSetup.exe for Windows x64](https://github.com/rperez93/aurelia/releases/latest/download/AureliaSetup.exe)** · [Release notes and checksums](https://github.com/rperez93/aurelia/releases/latest) · [Report an issue](https://github.com/rperez93/aurelia/issues)

![Aurelia Light Stream screensaver with champagne gold and silver particles over midnight blue](docs/light-stream.png)

## Choose your look

| Soft Focus · Glacier | Light Stream · True black |
| --- | --- |
| ![Soft blue bokeh drifting across a midnight background](docs/soft-focus.png) | ![Gold particles over a pure black background for OLED displays](docs/true-black.png) |
| Large, defocused lights and smaller points at different depths. | Pure black between particles, with the atmospheric light and haze switched off. |

Both motion styles support **True black**. Pick Champagne, Glacier, Iris, Jade or Rose, or click **Custom** to choose a color. The live preview updates before you save.

## Install on Windows

1. Download and open [AureliaSetup.exe](https://github.com/rperez93/aurelia/releases/latest/download/AureliaSetup.exe). The executable is unsigned. The release includes a SHA-256 checksum and the source is available here.
2. Choose a motion style, background and color. **Preview full screen** runs on every active display. Move the mouse or press a key to return.
3. Click **Install Aurelia** when ready. Windows opens Screen Saver Settings. Set the wait time and your preferred sign-in behavior, then click **OK**.

Setup copies the screensaver to `%LOCALAPPDATA%\Aurelia\Aurelia.scr` and stores its appearance in `appearance.txt`. Closing setup before installation leaves the Windows selection unchanged. Aurelia runs offline without a background service or a video player.

- **Change the look** by searching Windows for **Change screen saver**, selecting Aurelia and opening **Settings**.
- **Update** by selecting another screensaver, closing the settings window and moving the previous `Aurelia.scr` out of the folder. Leave `appearance.txt` in place to keep your preferences. Run the new setup.
- **Remove** by selecting **None** or a different screensaver, clicking **OK**, then deleting the Aurelia folder under `%LOCALAPPDATA%`.

## Rendering and multiple displays

Aurelia requests hardware Direct2D on each monitor and falls back to software rendering if hardware acceleration is unavailable. Windows chooses the graphics adapter. The renderer positions particles at fractional pixel coordinates, samples soft textures with linear filtering and draws directly at each display's physical resolution.

Displays share a Direct2D factory. Cached particle textures and a small static background keep per-frame allocations low. The animation uses elapsed time and reduces its refresh rate on battery power. It responds to docking, rotation, resizing and monitor removal while running. Mirrored displays show the same view.

## Build and test

Use 64-bit Windows 10 version 1703 or newer, or Windows 11, with .NET Framework 4.8. The build uses the Windows .NET Framework C# compiler. Run these commands from a checkout in Command Prompt.

```bat
Build.cmd test
AureliaSetup.exe
```

`Build.cmd` builds just the setup executable. The test command also exercises display changes, color settings, true black pixels, both Direct2D target types where available and the Windows preview host. It exports three PNG previews in the repository root. Run `Test.exe bench` to measure frame submission rate, process CPU and memory on hidden targets sized for the current displays. These figures exclude the cost of visible desktop composition.

| Windows command | Behavior |
| --- | --- |
| `AureliaSetup.exe /preview` | Run full screen without installing |
| `Aurelia.scr /s` | Start the installed screensaver |
| `Aurelia.scr /c` | Configure appearance |
| `Aurelia.scr /p HWND` | Render inside the Windows preview host |

## Contributing and support

Please run the Windows tests before submitting a pull request. For rendering issues, include your GPU, Windows version, monitor resolutions and scaling settings.

Aurelia is distributed under the [MIT license](LICENSE). [Sponsor Rafael Pérez on GitHub](https://github.com/sponsors/rperez93) to support development.
