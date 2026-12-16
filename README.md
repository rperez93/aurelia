<img src="assets/aurelia.svg" width="88" height="88" alt="Aurelia star and gold A" align="right">

# Aurelia · PS5-inspired particle screensaver for Windows

[![Windows build and tests](https://github.com/rperez93/aurelia/actions/workflows/windows.yml/badge.svg)](https://github.com/rperez93/aurelia/actions/workflows/windows.yml)
[![Latest release](https://img.shields.io/github/v/release/rperez93/aurelia)](https://github.com/rperez93/aurelia/releases/latest)
[![MIT license](https://img.shields.io/badge/license-MIT-88c9a1)](LICENSE)
[![Sponsor Rafael Pérez](https://img.shields.io/badge/Sponsor-rperez93-e589ad?logo=githubsponsors)](https://github.com/sponsors/rperez93)

Aurelia is a lightweight, GPU-accelerated screensaver for Windows 10 and 11, inspired by the floating particles and soft light of the PlayStation 5 (PS5) interface. Warm dust drifts through a beam of light, or soft circles float against a midnight sky. Particles can travel across your entire desktop, following the way you arrange your monitors in Windows.

The animation is generated from original artwork and code. Aurelia is an independent project unaffiliated with Sony Interactive Entertainment.

**[Download AureliaSetup.exe for Windows x64](https://github.com/rperez93/aurelia/releases/latest/download/AureliaSetup.exe)** · [Release notes and checksums](https://github.com/rperez93/aurelia/releases/latest) · [Report an issue](https://github.com/rperez93/aurelia/issues)

![Aurelia Light Stream screensaver with champagne gold and silver particles over midnight blue](docs/light-stream.png)

## Choose your look

| Soft Focus · Glacier | Light Stream · True black |
| --- | --- |
| ![Soft blue bokeh drifting across a midnight background](docs/soft-focus.png) | ![Blue light beam and Glacier particles on a pure black background](docs/true-black.png) |
| Large, defocused lights and smaller points at different depths. | The light beam and particle glow fade into pure black. |

Both motion styles support **True black**. It removes the blue background while keeping localized lighting. Unlit pixels stay at `#000000`. Pick Champagne, Glacier, Iris, Jade or Rose, or click **Custom** to choose a color. The live preview updates before you save.

Adjust **Haze** from 0% to 200% to control the light beam and ambient glow. At 0% with True black, only the particles light up. **Reset haze** returns to the original 100% brightness. Existing presets start at 100%.

## Install on Windows

1. Download and open [AureliaSetup.exe](https://github.com/rperez93/aurelia/releases/latest/download/AureliaSetup.exe). The executable is unsigned. The release includes a SHA-256 checksum and the source is available here.
2. Choose a motion style, background and color. **Preview full screen** runs on every active display. Move the mouse or press a key to return.
3. Click **Install Aurelia** when ready. Windows opens Screen Saver Settings. Set the wait time and your preferred sign-in behavior, then click **OK**.

The controls are available while the preview prepares its textures. Drag the animated preview to move the borderless window. Use the controls in the upper-right corner to minimize or close it. Esc also closes the window.

Setup copies the screensaver to `%LOCALAPPDATA%\Aurelia\Aurelia.scr` and stores its appearance in `appearance.txt`. Closing setup before installation leaves the Windows selection unchanged. The animation runs offline without a background service or video player.

- **Change the look** by searching Windows for **Change screen saver**, selecting Aurelia and opening **Settings**.
- **Start now** in installed settings asks Windows to run the selected Aurelia screensaver once using your saved settings. **Preview full screen** lets you try unsaved changes.
- **Remove** version 1.4.0 or later from **Settings → Apps → Installed apps → Aurelia**. Removal keeps saved preferences and backups. For older versions, select **None** or another screensaver, click **OK**, then delete the Aurelia folder under `%LOCALAPPDATA%`.

### Unattended setup

Starting with 1.4.0 the same installer supports `AureliaSetup.exe /silent` and `AureliaSetup.exe /uninstall /silent`. It installs for your account, registers in Installed apps and adds **Aurelia** to Start. Silent installation preserves the current screensaver, timeout and sign-in settings. Open Aurelia and choose **Enable** to select it. Close the running preview before upgrading.

The proposed WinGet ID is `rperez93.Aurelia`. See [WinGet publication and validation](docs/winget.md) for the release process and commands to use once indexed.

### Windows settings

Open **Windows settings…** in Aurelia or setup. The **Screensaver & power** window shows the saver wait and both display timers together.

1. Pick **Aurelia** after installing it. Windows uses the same idle wait on your desktop and in a locked session. Select seconds, minutes or hours, then enter a number.
2. Set how long the display stays on while locked for **Plugged in** and **On battery**. Use a longer time than the saver wait to leave room for the animation, or enter 0 for no locked display timeout. Windows sleep and other power policies still apply. The time estimates are approximate.
3. For a quick starting point, **Use preset** selects installed Aurelia with a 20-second wait, one hour plugged in and five minutes on battery. That short wait also applies while the desktop is unlocked.
4. Click **Apply** to save the changes together. Closing discards unapplied edits. Aurelia uses the [Windows lock display timeout](https://learn.microsoft.com/en-us/troubleshoot/windows-client/shell-experience/monitor-powers-off-when-pc-locked) for the active plan without requesting elevation. An administrator can restrict changes through power policies. The unlocked display timer and sign-in preference stay unchanged. Choosing None can prevent a screensaver-based automatic lock.

**Restore saver** and **Restore timers** work independently. Each restores the first value of every edited field, including previously absent screensaver entries. The interactive **Enable** action also saves the desktop saver selection, enabled state and timeout before opening Windows settings. Restore replaces later changes to those saved fields. After a successful restore, the next edit starts a new backup.

**Legacy sign-in…** opens a separate administrator window for older system-wide sign-in settings. You can skip it when configuring Aurelia for a locked session. This experimental picker allows only built-in Windows savers. Microsoft described the [legacy registry setting](https://devblogs.microsoft.com/scripting/how-can-i-configure-the-screensaver-used-when-no-one-is-logged-on-to-a-computer/) for a PC with nobody signed in. Windows 10 and 11 may ignore it.

Timer backups follow the power plan. Switch back to that plan in Windows before restoring it. Personal backups live under `HKCU\Software\Aurelia\Originals` and the logon backup under `HKLM\Software\Aurelia\Originals`. Restore any changes you want to undo before uninstalling. Silent setup and removal leave these backups in place.

### Locking your PC

Use **Win+L** to lock the PC. In a Windows 11 test, Aurelia appeared across three displays about 22 seconds after locking with a 20-second idle wait. **Start now** requests a screensaver and does not guarantee a lock. Set **On resume, display logon screen** in Windows if you want sign-in after the screensaver. Windows uses a [separate desktop for sign-in](https://learn.microsoft.com/en-us/windows/win32/winstation/desktops). Windows can run a secure screensaver on its own desktop. A [lock notification](https://learn.microsoft.com/en-us/windows/win32/taskschd/sessionstatechangetrigger) can start a process, but a window on the ordinary desktop cannot cover the locked session. [Windows services](https://learn.microsoft.com/en-us/windows/win32/services/interactive-services) also have no direct access to the interactive desktop. Aurelia leaves the lock picture alone and never starts itself on unlock.

## Updating Aurelia

Only **Check for updates** contacts GitHub. In Aurelia settings or setup, click it to check the latest stable release. If an update is available, read the [changelog](CHANGELOG.md) for every version since yours. If the tagged changelog is unavailable, Aurelia shows the GitHub release notes.

1. Choose **Later** to dismiss the changelog or **Download setup** to save the installer under `%LOCALAPPDATA%\Aurelia\Updates`.
2. Aurelia verifies the size and SHA-256 digest from GitHub and checks the setup name and version before offering to open it. The executable is unsigned.
3. Close Windows Screen Saver Settings if it is previewing the previous version. Click **Update Aurelia** in setup. It backs up the old screensaver alongside the installed file and keeps your Windows settings.

For versions before 1.3.0, [download the latest setup](https://github.com/rperez93/aurelia/releases/latest/download/AureliaSetup.exe) and follow step 3.

## Rendering and multiple displays

**Span displays** is on by default. Aurelia reads the live layout from Windows and draws one continuous scene across extended displays. Particles crossing a shared edge continue on the adjacent monitor. On offset and stacked displays the central stream bends toward the widest shared part of each edge and narrows at small overlaps. Gaps hide the corresponding part of the animation.

Arrange the screens in **Settings → System → Display** to match your desk. The scene follows Windows pixel coordinates. Physical bezel widths and differences in pixel density can affect alignment. Clear **Span displays** to give each monitor its own independent scene.

Aurelia requests hardware Direct2D on each monitor and falls back to software rendering if hardware acceleration is unavailable. Windows chooses the graphics adapter. The renderer positions particles at fractional pixel coordinates, samples soft textures with linear filtering and draws directly at each display's physical resolution.

Displays share a Direct2D factory. Aurelia generates the light textures once for the panorama and releases the temporary pixels after uploading them to each display. It samples the particle motion eight times per second and interpolates positions and brightness at each frame. This keeps the animation smooth without storing full frames. The animation uses elapsed time and reduces its refresh rate on battery power. Windows notifications trigger a layout refresh after docking, rotation, resizing or monitor removal. No separate monitoring process runs while the screensaver is closed. Mirrored displays show the same view.

## Build and test

Use 64-bit Windows 10 version 1703 or newer, or Windows 11, with .NET Framework 4.8. The build uses the Windows .NET Framework C# compiler. Run these commands from a checkout in Command Prompt.

```bat
Build.cmd test
AureliaSetup.exe
```

`Build.cmd` builds just the setup executable. The test command also exercises changelog filtering, installer checksums, haze levels, horizontal and vertical panorama seams, display changes, color settings, true black pixels and localized lighting, both Direct2D target types where available and the Windows preview host. It exports three PNG previews in the repository root. Run `Test.exe bench` to measure time to the first frame, frame submission times, process CPU and memory using the saved preset on hidden targets sized for the current displays. These figures exclude the cost of visible desktop composition. The optional `Test.exe github` integration test fetches the live changelog and verifies a temporary download without running it.

| Windows command | Behavior |
| --- | --- |
| `AureliaSetup.exe /preview` | Run full screen without installing |
| `Aurelia.scr /s` | Start the installed screensaver |
| `Aurelia.scr /c` | Configure appearance |
| `Aurelia.scr /p HWND` | Render inside the Windows preview host |

The setup and screensaver use the [Aurelia vector icon](assets/aurelia.svg). The build embeds the [Windows icon](assets/aurelia.ico) at ten sizes from 16 to 256 pixels.

## Contributing and support

Please run the Windows tests before submitting a pull request. See the [WinGet release guide](docs/winget.md) for packaging and validation. For rendering issues, include your GPU, Windows version, monitor resolutions and scaling settings.

Aurelia is distributed under the [MIT license](LICENSE). [Sponsor Rafael Pérez on GitHub](https://github.com/sponsors/rperez93) to support development.
