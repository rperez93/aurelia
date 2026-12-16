# WinGet release guide

Aurelia uses one installer for GitHub and WinGet. The package identifier is `rperez93.Aurelia`. Availability in the community catalog depends on [Microsoft's validation and review](https://learn.microsoft.com/en-us/windows/package-manager/package/repository). The [first submission](https://github.com/microsoft/winget-pkgs/pull/507738) covers version 1.4.0.

## Maintainer setup

1. In the publishing account **rperez93**, create a dedicated [classic GitHub token](https://github.com/settings/tokens/new?scopes=public_repo&description=Aurelia%20WinGet%20publishing) with just `public_repo`. Give it an expiration and renew it before it expires. This token can write to public repositories accessible to the account. Keep it out of files, logs and chat.
2. Save it as the [Actions secret WINGET_TOKEN](https://github.com/rperez93/aurelia/settings/secrets/actions/new). GitHub's default repository token cannot create a pull request in Microsoft's repository. Only the submission step uses the dedicated secret.
3. Open **Actions → WinGet → Run workflow** on main with the tag empty and submission unchecked. This builds a local candidate and uploads validated YAML as an artifact. It creates no release, fork or pull request.

## Publish

1. Set the assembly version in `src/Aurelia.cs` and add a matching heading in `CHANGELOG.md`. Run `Build.cmd test` on Windows x64 and merge after the Windows checks pass.
2. Publish a stable GitHub release tagged `vX.Y.Z` with the matching `AureliaSetup.exe` and `SHA256SUMS.txt` attached before publication. Use the GitHub UI or authenticated GitHub CLI. Releases created by a workflow using its default [GITHUB_TOKEN do not trigger another workflow](https://docs.github.com/en/actions/how-tos/write-workflows/choose-when-workflows-run/trigger-a-workflow). Use a manual dispatch for those.
3. Check **Actions → WinGet**. The workflow checks the stable release and GitHub asset digest, verifies the actual x64 installer and version, generates the three manifests and runs `winget validate`. It uses the released bytes rather than rebuilding for submission.
4. The submission job creates the user's fork if necessary. It commits only the new version directory to a dedicated branch and opens a PR against `microsoft/winget-pkgs`. Follow the PR link in the job log for Microsoft's checks. The workflow does not merge the PR.

To validate a single GitHub release while an earlier submission is under review, include `<!-- winget:validate-only -->` in the release notes before publishing. The workflow validates the installer and manifests and uploads the artifact. It skips the public PR step for that release. You can submit the same tag later with a manual dispatch.

Draft and prerelease publications are skipped. The workflow refuses versions before 1.4.0. To retry after a missing asset or expired token, run **WinGet** on main with the published tag. Leave submission unchecked to inspect the artifact, then check it to submit. Reruns check the package ID, version, installer URL and SHA-256 digest on an existing version or an open PR from the same branch. These public checks can confirm a manual submission without a publishing token. New submissions still require the secret. A mismatched branch fails safely. Keep published binaries unchanged and use a new version for corrections.

## Local validation

Run these PowerShell commands from the project root after building. The version must match the executable. The URL in a local dry run becomes usable after publication.

```powershell
./packaging/New-Manifest.ps1 -Tag v1.4.0
./packaging/Validate.ps1 -Tag v1.4.0
python -B packaging/test_submit.py
```

The Windows CI job runs unattended setup, upgrade, repair, downgrade rejection, settings preservation and removal on a fresh GitHub-hosted runner. It checks WinGet download and checksum verification using a loopback URL. It runs the original local build with the manifest's silent switch, then tests WinGet detection and removal. A fresh unsigned download may show an interactive Windows reputation prompt. Test a full install from the catalog after acceptance. Only the disposable machine enables local manifests.

## After Microsoft indexes the package

```powershell
winget search --exact --id rperez93.Aurelia --source winget
winget install --exact --id rperez93.Aurelia --source winget --silent
winget upgrade --exact --id rperez93.Aurelia --source winget --silent
winget uninstall --exact --id rperez93.Aurelia --silent
```

Open **Aurelia** from Start. Choose **Enable** to select the screensaver in Windows. Installing silently leaves the active screensaver and Windows sign-in behavior unchanged.
