# Changelog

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
