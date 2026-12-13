# ClassroomGuard 1.3 work log and release checklist

This branch builds on the existing Stage 0 integration. The [complete diff and files](https://github.com/miraeuz/class-guard/pull/2/files) retain the original applications. See [support and limits](SUPPORT.md) for the exact scope of each implemented feature. Several production acceptance conditions are still open.

## Review by stage

| Stage | Change and UI effect | Automated evidence | Open verification and rollback |
|---|---|---|---|
| 1 · Safety | Snapshot target IDs, add controller signatures, separate role and screen states, protect keys, hide pre-admission content and show an owner/countdown strip. | Real loopback TLS retry, role tests, synthetic lease loss, restart and partial failure. | Check live recovery. DPAPI migration requires paired backups and matching endpoints. See [recovery](SAFETY-ROLLOUT.md). |
| 2 · Layout | Reduce the 28 by 24 px content margins to 20 by 12 px at the top. Replace the duplicated header and command row with a sticky scope row and six actions. Move lesson setup into Amallar. Add health, notices, help replies, history and an operation drawer. Keep seat layout and exam editor. | Check 40 samples with grid S/M/L and list at two widths. Keep unchanged sibling cards on refresh. Check Linux windows on both themes. | Time real two-click tasks, seating mode, screen readers and large text. Roll back the console alongside its compatible protocol. Preserve saved drafts and messages. |
| 3 · Themes | Resolve appearance before WPF windows. Light uses #F4F6FA and #FFFFFF. Dark uses #0F1115, #171A20 and raised #20242C. System, Light and Dark preserve drafts. Shared generator emits Core colors, WPF adapters and embedded CSS. | Color contrasts, 44 px primary action checks, XML parsing, browser exercises and sample screenshots. | Check real monitor glare, High Contrast and OS changes. Restore the previous token file and regenerate together. |
| 4 · Resources | Replace a destructive app filter with save-and-close checks. Signed application guidance requires a student click. Add versioned web exam profiles, URL tester, per-device feedback, CSV and a scoped link dialog. | Exact path, wildcard boundary, AI review, protocol, duplicate claim and recovery checks. | [Physical-device matrix](VERIFICATION.md) remains open. End sessions before reverting. Preserve link receipts, test archives, profiles and historical results. |
| 5 · Installers | Retain Inno Setup for its existing Windows app ID and role flow. Add one Debian setup package and one self-extracting installer for Linux. Both select a role. | Windows silent student and teacher setup/removal. Ubuntu role separation, systemd, key mode, upgrade identity and removal. | Test interactive setup, account recovery, clean image upgrade and signing. Roll back using the [IT guide](DEPLOYMENT.md). |
| 6 · GitHub | Build and test both platforms, collect artifacts, add CodeQL and Dependabot. A numeric version tag enables checksums and release notes. No user interface change. | YAML parse and normal push and pull request jobs. | No tag was pushed. Verify CodeQL, dependency updates and a real signed release in a controlled release process. Revert workflow changes before tagging if necessary. |
| 7 · Verification | Publish the feature matrix, risks, scorecard and lab protocol. Add a disposable Linux installed-service test for enrollment, loss of the desktop, upgrade and revocation. | [CI](https://github.com/miraeuz/class-guard/actions/workflows/build.yml), test instructions below and synthetic samples. | Physical Windows, X11, Wayland and 40-PC school acceptance remain open. Revert documentation or test changes independently. |

### Design details

The first row controls scope, group, search and connection evidence. Search narrows the view. The explicit scope determines dispatch. Always inspect the frozen names and exclusions. The default is Selected. Ctrl+K opens quick commands, Tab reaches tile controls and Escape closes the operation drawer. A screen receipt means the service saved a command. A fresh shell report means the cover was displayed. An expired report is not evidence of continued coverage.

Normal cards use a 12 px gap. Primary actions have 44 px minimum height. The default layout uses about 236 px per column and offers 204 and 340 px alternatives plus a list. Seats remain separate. Display and operation text is kept apart from the optional copied diagnostic. Status includes symbols and text. There are no simulated desktop thumbnails. Use 4 and 8 px spacing steps, 8, 12 and 16 px corners, 12–14 px body or metadata, 16 px labels and 20–24 px headings. Prefer immediate updates for safety states. Use short motion only where needed and suppress it under reduced motion. Some legacy controls still use their original spacing or templates.

### Build, test and inspect each stage

Use a clean worktree and .NET 8. Repeat the commands after each slice. Use the following repository-relative commands from the repository root. The historical commit list at the end identifies exact changes. A previous commit can depend on the one before it. Use git revert in reverse dependency order on a review branch and restore matching backups before a binary downgrade.

```bash
git switch classroomguard-next
bash scripts/build.sh
python3 scripts/theme.py --check
python3 tests/night/native.py
npm ci --ignore-scripts
npx playwright install chromium
npm test
dotnet run -c Release --no-build --project src/Agent.Linux -- --check
dotnet run -c Release --no-build --project src/Admin.Linux
dotnet run -c Release --no-build --project src/StudentShell.Linux
bash scripts/package-linux.sh
git diff --check
git diff --name-status stage-0-integration...HEAD
```

Use the theme generator from Stage 3 onward and Linux packaging from Stage 5. The browser tests need a Chromium binary. CI runs native Linux smoke checks with Xvfb. The Windows console smoke should be run under a separate clean account.

```powershell
dotnet build ClassroomGuard.sln -c Release
dotnet run --no-build -c Release --project tests/ClassroomGuard.Tests
dotnet run --no-build -c Release --project tests/Migration.Tests
dotnet run --no-build -c Release --project tests/Desktop.Tests
dotnet run --no-build -c Release --project src/Admin.Windows -- --ui-smoke
dotnet run --no-build -c Release --project src/Admin.Windows
.\scripts\build.ps1 -Out "$PWD\artifacts"
```

The Windows installer job obtains the WebView2 bootstrapper, compiles the Inno recipe and exercises both roles. The Linux installer integration test deliberately requires a clean, disposable GitHub-hosted runner.

## Release owner checklist

- [ ] The public repository already exists. Preserve its all-rights-reserved license and third-party notices. Verify the two private illustrations remain excluded.
- [ ] Review PR 1 and the stacked PR 2, including the migration and enrollment steps. Preserve the Stage 0 branch until PR 2 is retargeted. Review the final diff against main before merging. Do not accidentally merge a partial base.
- [ ] Require the Windows, Ubuntu, setup and Linux package jobs. Complete the physical tests and address signed distribution, missing protections and school acceptance before production.
- [ ] Review tag permissions, repository release settings, CodeQL results and generated notes. Confirm no secret, roster, attempt data or private art is tracked.
- [ ] After approval, use the release commands below. These commands are for the release owner and have not been executed.
- [ ] Open GitHub Releases, select the new release, verify SHA256SUMS and the publisher signature, and retain a known-good rollback build. The supplied workflow does not automatically sign the installers.

```bash
git switch main
git pull --ff-only
git status --short
git tag -a v1.3.0 -m "ClassroomGuard 1.3.0"
git push origin v1.3.0
```

For future work use git add with the paths in the corresponding section, review git diff --cached and use the section heading as a suggested git commit -m message. No second copy or manual re-entry of the source is required.

## Changed files by commit

### Protect teacher commands and restore temporary sessions after controller loss

[Full files at 6f189bb](https://github.com/miraeuz/class-guard/commit/6f189bb4ea00cd7a29290f4c5d8d7c18c2889562)

- `.github/workflows/build.yml`
- `.gitignore`
- `docs/SAFETY-ROLLOUT.md`
- `scripts/enroll-controller.ps1`
- `scripts/install.ps1`
- `scripts/setup-teacher.ps1`
- `src/Admin.Windows/ClassroomTools.cs`
- `src/Admin.Windows/MainWindow.xaml.cs`
- `src/Admin.Windows/Services/AdminConfig.cs`
- `src/Agent.Windows/Worker.cs`
- `src/Core/AgentConfig.cs`
- `src/Core/Controller/AdminClient.cs`
- `src/Core/Controller/AuditedAdminClient.cs`
- `src/Core/Controller/LeaseClient.cs`
- `src/Core/Controller/TargetSnapshot.cs`
- `src/Core/Models/AgentHealth.cs`
- `src/Core/Models/EnforcementState.cs`
- `src/Core/Models/TestModels.cs`
- `src/Core/Net/Messages.cs`
- `src/Core/Net/TlsCommandServer.cs`
- `src/Core/Security/ControllerIdentity.cs`
- `src/Core/Security/ProtectedStorage.cs`
- `src/Core/Sessions/SessionCoordinator.cs`
- `src/Ctl.Windows/Program.cs`
- `src/Platform.Windows/Enforcement/AppAllowListEnforcer.cs`
- `src/Platform.Windows/Security/WindowsDeviceCertificate.cs`
- `src/StudentShell.Windows/MainWindow.xaml.cs`
- `src/StudentShell.Windows/ScreenLock.cs`
- `src/StudentShell.Windows/SessionStrip.cs`
- `tests/ClassroomGuard.Tests/Program.cs`
- `tests/ClassroomGuard.Tests/SafetyChecks.cs`

### Add scoped classroom actions, live device tiles, announcements and owned session stop

[Full files at 05fd6b6](https://github.com/miraeuz/class-guard/commit/05fd6b6627c1df042e6b0b9a5783aa0917e007e0)

- `.github/workflows/build.yml`
- `src/Admin.Windows/Dashboard.cs`
- `src/Admin.Windows/ExamStudio.cs`
- `src/Admin.Windows/LiveTiles.cs`
- `src/Admin.Windows/MainWindow.xaml`
- `src/Admin.Windows/MainWindow.xaml.cs`
- `src/Admin.Windows/Sidebar.cs`
- `src/Admin.Windows/Workspace.cs`
- `src/Admin.Windows/WorkspaceChecks.cs`
- `src/Agent.Windows/Worker.cs`
- `src/Core/Controller/LeaseClient.cs`
- `src/Core/Ipc/ControlMessages.cs`
- `src/Core/Models/AgentHealth.cs`
- `src/Core/Net/Messages.cs`
- `src/Core/Sessions/SessionCoordinator.cs`
- `src/StudentShell.Windows/SessionStrip.cs`
- `tests/ClassroomGuard.Tests/SafetyChecks.cs`

### Connect the Avalonia teacher console to explicitly paired TLS devices

[Full files at c83d9c0](https://github.com/miraeuz/class-guard/commit/c83d9c007c071cf0e81ab3bcb8e50d2a768f45a6)

- `src/Core/Controller/AdminClient.cs`
- `src/Core/Security/OperatorProfile.cs`
- `src/Desktop.Linux/DesktopApp.cs`
- `src/Desktop.Linux/TeacherWorkspace.cs`
- `tests/ClassroomGuard.Tests/SafetyChecks.cs`
- `tests/Desktop.Tests/Program.cs`

### Use shared semantic colors and accessible controls for System, Light and Dark themes

[Full files at b96d5b8](https://github.com/miraeuz/class-guard/commit/b96d5b8d701cdf509fa703a57199bb1cc510fc1e)

- `.github/workflows/build.yml`
- `design/ThemeManager.cs`
- `design/tokens.json`
- `scripts/theme.py`
- `src/Admin.Windows/App.xaml`
- `src/Admin.Windows/App.xaml.cs`
- `src/Admin.Windows/Dashboard.cs`
- `src/Admin.Windows/ExamStudio.cs`
- `src/Admin.Windows/Sidebar.cs`
- `src/Admin.Windows/Studio/studio.css`
- `src/Admin.Windows/ThemeManager.cs`
- `src/Core/ThemeColors.cs`
- `src/Desktop.Linux/DesktopApp.cs`
- `src/StudentShell.Windows/App.xaml`
- `src/StudentShell.Windows/App.xaml.cs`
- `src/StudentShell.Windows/LearningPage.cs`
- `src/StudentShell.Windows/MainWindow.xaml.cs`
- `src/StudentShell.Windows/RichQuestion.cs`
- `src/StudentShell.Windows/TestAssets/question.css`
- `src/StudentShell.Windows/ThemeManager.cs`
- `tests/night/native.py`

### Read shared theme inputs explicitly as UTF-8 on Windows

[Full files at 583ceec](https://github.com/miraeuz/class-guard/commit/583ceecff6fddfcff6e637032b11b0495a09cbef)

- `scripts/theme.py`

### Add visible exam browser, scoped link delivery and durable launch receipts

[Full files at 4008095](https://github.com/miraeuz/class-guard/commit/40080958cfeb1ef3f5f01eccad73ef0e0b760f9e)

- `src/Admin.Windows/Dashboard.cs`
- `src/Admin.Windows/LiveTiles.cs`
- `src/Admin.Windows/MainWindow.xaml`
- `src/Admin.Windows/ResourceDialogs.cs`
- `src/Admin.Windows/Workspace.cs`
- `src/Admin.Windows/WorkspaceChecks.cs`
- `src/Agent.Windows/Worker.cs`
- `src/Core/Ipc/ControlMessages.cs`
- `src/Core/Models/AgentHealth.cs`
- `src/Core/Net/Messages.cs`
- `src/Core/Resources/ClassResources.cs`
- `src/StudentShell.Windows/MainWindow.xaml.cs`
- `src/StudentShell.Windows/Resources.cs`
- `src/StudentShell.Windows/SessionStrip.cs`
- `tests/ClassroomGuard.Tests/Program.cs`
- `tests/ClassroomGuard.Tests/ResourceChecks.cs`

### Wire Linux desktop delivery, signed Windows focus guidance and installer role selection

[Full files at 7f9f2cc](https://github.com/miraeuz/class-guard/commit/7f9f2ccee47a7b930369de98663d1a93073ac583)

- `.github/workflows/build.yml`
- `installer/linux/classroomguard-agent.service`
- `installer/windows/ClassroomGuard.iss`
- `src/Admin.Windows/ResourceDialogs.cs`
- `src/Admin.Windows/Workspace.cs`
- `src/Admin.Windows/WorkspaceChecks.cs`
- `src/Agent.Linux/LinuxAgent.cs`
- `src/Agent.Linux/Program.cs`
- `src/Agent.Windows/Worker.cs`
- `src/Core/Models/AgentHealth.cs`
- `src/Core/Net/Messages.cs`
- `src/Core/Net/TlsCommandServer.cs`
- `src/Core/Resources/ClassResources.cs`
- `src/Desktop.Linux/DesktopApp.cs`
- `src/Desktop.Linux/DesktopInbox.cs`
- `src/Desktop.Linux/TeacherWorkspace.cs`
- `src/Platform.Windows/Security/FocusCatalog.cs`
- `src/StudentShell.Windows/SessionStrip.cs`

### Build role-selecting Linux packages and verify both installers on isolated runners

[Full files at ac32140](https://github.com/miraeuz/class-guard/commit/ac32140ee69dfda151c97d814e77730984d42c3f)

- `.github/workflows/build.yml`
- `installer/linux/enroll.sh`
- `installer/linux/install.sh`
- `scripts/package-linux.sh`
- `src/Admin.Windows/WorkspaceChecks.cs`
- `tests/install-linux.sh`

### Gate tagged release packaging on both OS builds, add deployment guidance and CI checks

[Full files at e47c6ee](https://github.com/miraeuz/class-guard/commit/e47c6eeb81018adb355237212dff58fcad570520)

- `.github/dependabot.yml`
- `.github/release.yml`
- `.github/workflows/build.yml`
- `.github/workflows/codeql.yml`
- `Directory.Build.props`
- `docs/DEPLOYMENT.md`
- `docs/RELEASE-NOTES.md`
- `src/Admin.Windows/MainWindow.xaml`
- `src/Admin.Windows/WorkspaceChecks.cs`
- `src/Core/Resources/ClassResources.cs`
- `tests/ClassroomGuard.Tests/ResourceChecks.cs`

### Verify installed service enrollment and document remaining 1.3 acceptance work

- `CHANGELOG.md`
- `README.md`
- `SECURITY.md`
- `docs/STAGES-1-7.md`
- `docs/SUPPORT.md`
- `docs/THREAT-MODEL.md`
- `docs/VERIFICATION.md`
- `tests/ClassroomGuard.Tests/LinuxServiceChecks.cs`
- `tests/ClassroomGuard.Tests/Program.cs`
- `tests/install-linux.sh`

### Secure Windows account creation during Stage 5 verification

Windows setup previously created missing local users without passwords. The wizard now requires a separate password to create a user. Existing account setup leaves the password unchanged. For silent deployment provision a standard account ahead of time. Run the Windows workflow on disposable hosted runners for the account and installer checks. Verify the interactive wizard separately. If setup fails after creating an account, inspect the account and any files before deciding whether to keep it. Do not restore the passwordless creation path during rollback.

- `.github/workflows/build.yml`
- `CHANGELOG.md`
- `docs/DEPLOYMENT.md`
- `docs/STAGES-1-7.md`
- `installer/windows/ClassroomGuard.iss`
- `scripts/install.ps1`
- `scripts/setup-common.ps1`
- `src/Admin.Windows/MainWindow.xaml` (whitespace)
- `tests/install-accounts.ps1`
