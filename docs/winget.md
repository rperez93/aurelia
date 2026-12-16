# WinGet packaging plan

Aurelia 1.3.1 ships with an interactive setup. The proposed package identifier is `rperez93.Aurelia`. The identifier passed a local manifest schema check. WinGet warned that silent switches are missing. It has not been submitted to the WinGet community repository.

## Installer changes

Use a per-user x64 installer. Keep the interactive preview for direct downloads. Under WinGet, install the files without changing the selected screensaver, timeout, lock picture or sign-in preferences. Expose a Start menu entry so users can enable Aurelia when they choose.

- Provide unattended install, upgrade and removal. The current setup opens a window and the Windows installation verb opens Screen Saver Settings. Neither is suitable for silent setup.
- Register the product name, publisher, display version, icon and uninstaller under the current user's Windows uninstall key. Keep the registration in sync when upgrading through Aurelia.
- Preserve existing appearance settings on upgrade. On removal, handle selection of the installed screensaver without changing an unrelated selection. Test with the screensaver running and with Windows hosting a preview.
- Ensure error exits give a nonzero result and never report success for an unsupported argument.

## Release checklist

1. Build the package from a release tag and publish an immutable versioned installer URL with a SHA-256 digest. Verify the file downloaded from GitHub.
2. Prepare the version, installer and en-US locale manifests under `manifests/r/rperez93/Aurelia/<version>/`. Use the precise installer type, per-user scope, silent switches for a custom EXE, versioned URL, digest, MIT license and release notes URL.
3. Run `winget validate <manifest-directory>`. In Windows Sandbox test a clean non-admin install, detection by `winget list`, upgrade from the previous version and uninstall. Verify selection and saved settings after each operation.
4. Submit a pull request to [microsoft/winget-pkgs](https://github.com/microsoft/winget-pkgs). Once accepted and indexed, confirm discovery with `winget search --id rperez93.Aurelia --exact --source winget`. Submit a new manifest for each subsequent release.

See Microsoft's [manifest guidance](https://learn.microsoft.com/en-us/windows/package-manager/package/manifest), [validation checks](https://github.com/microsoft/winget-pkgs/blob/master/doc/Validation.md) and [submission process](https://learn.microsoft.com/en-us/windows/package-manager/package/repository).
