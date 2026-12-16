# Changelog

## 1.5.2

- Show the Aurelia icon and a thin gold border on settings, update, confirmation and error windows so they stand out over the main window.
- Keep the update window resizable and preserve the edge-to-edge screensaver and preview.

## 1.5.1

- Set the screensaver wait and both locked display timers together in **Windows settings**. Choose seconds, minutes or hours. Windows uses the same saver wait on the desktop and while locked.
- See when a display would turn off too soon. **Use preset** stages a 20-second saver wait, one hour plugged in and five minutes on battery. Click **Apply** to save.
- Edit power timers without an administrator prompt on unrestricted plans. Restore saver and timer settings separately. Legacy sign-in remains optional.
- Improve button contrast and keyboard focus in settings, setup and the updater.

## 1.5.0

- Set separate plugged-in and battery display timers after Win+L for the active power plan.
- Choose a desktop screensaver and idle wait. Restore the original values for each section.
- Optionally edit legacy system logon saver settings with administrator approval. Only built-in Windows savers are available and Windows may ignore these settings.

## 1.4.0

- Install or remove Aurelia silently with the same setup executable. Find it in Start and Installed apps. Choose **Enable** to select it after silent setup.
- Display settings controls while preparing the animated preview in the background.
- Let Windows manage locking on its own secure screensaver desktop. Win+L continues to show the normal Windows lock screen.
- Prepare automatic WinGet submissions for stable releases.

## 1.3.1

- Reuse particle motion samples between frames and across displays. Share generated textures during startup.
- Refresh the display layout on Windows notifications and remove the extra polling timer. Lock and unlock events never start the screensaver.
- Add an Aurelia icon to setup, settings and the screensaver.
- Measure first-frame time and frame submission latency in the local benchmark.

## 1.3.0

- Set **Haze** from 0% to 200%. Keep the original look at 100% or turn off the light beam while preserving particle glow.
- Guide the particle stream through shared monitor edges, including narrow overlaps on offset and stacked displays.
- Use **Start now** in installed settings to request the screensaver once. Aurelia exits on session changes and leaves the Windows lock screen alone.
- Click **Check for updates** to read changes since your version. Choose whether to download the installer, open it and apply the update.
- Check the installer against GitHub's SHA-256 digest and back up the previous version during an upgrade.

## 1.2.0

- Add **Span displays** to carry particles across the current Windows monitor layout, including stacked and offset screens. Turn it off for independent views.
- Keep the light beam, reflections and particle glow over pure black in both motion styles.
- Integrate Minimize and Close into the preview. Drag the preview to move the window or press Esc to close it.
- Preserve existing motion, color and background preferences. Spanning starts enabled.

## 1.1.0

First public release.

- Render directly at each display's resolution with hardware Direct2D and automatic software fallback.
- Use fractional coordinates and filtered light textures for smoother motion.
- Add a pure black background option to Light Stream and Soft Focus.
- Preserve earlier color and motion settings.
- Support monitor changes while the screensaver runs.
- Include a Windows build, preview host tests and a local benchmark.
