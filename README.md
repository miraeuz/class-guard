# ClassroomGuard

ClassroomGuard helps a teacher manage classroom computers, prepare questions, run assessments and collect results on the teacher PC. Muhammadiev Jahongirxon created the application. The interface starts in Uzbek and also supports Russian and English.

**Development snapshot · 1.3.0-alpha.0 · Stage 0.** The Windows apps are the existing 1.2 WPF/WebView2 programs built against the extracted libraries. The Linux console, student window and service can start independently. Both Linux windows show *Tasdiqlanmagan* (Unverified). Classroom pairing and restrictions on Linux are pending.

## Install and run

For an existing 1.2 Windows installation, use the original Windows 10/11 x64 installer and choose O‘qituvchi (Teacher) or O‘quvchi (Student). Set up the teacher first. Use a standard Windows account on the student PC and follow the existing enrollment procedure. The teacher console and student shell need WebView2 Runtime. The student role needs administrator-assisted service setup. The archived [Uzbek installation guide](docs/legacy-1.2/BOSHLASH.md) applies to **1.2**. This source snapshot has no release installer. The role-selecting Windows and Linux installers are scheduled for Stage 5.

For a development build, install the .NET 8 SDK and use these commands from the repository root. The first restore needs NuGet access.

```sh
dotnet restore ClassroomGuard.sln
dotnet build ClassroomGuard.sln -c Release --no-restore
dotnet run -c Release --no-build --project tests/ClassroomGuard.Tests
dotnet run -c Release --no-build --project tests/Migration.Tests
dotnet run -c Release --no-build --project tests/Desktop.Tests
```

On a Windows desktop with WebView2, run the teacher console from PowerShell.

```powershell
dotnet run -c Release --no-build --project src/Admin.Windows
```

On Linux with a graphical session, run each desktop separately. The agent check exits after startup and shutdown.

```sh
dotnet run -c Release --no-build --project src/Admin.Linux
dotnet run -c Release --no-build --project src/StudentShell.Linux
dotnet run -c Release --no-build --project src/Agent.Linux -- --check
```

For the complete test sequence including Chromium and the Windows publish script, see [Stage 0 verification](docs/STAGE-0.md). GitHub Actions builds the entire solution on both platforms when pushed. Open **Actions → Stage 0 build and test** to review each runner.

## Repository

| Directory | Responsibility |
| --- | --- |
| src/Core | Portable .NET 8 contracts, models, validation, command protocol, pinned TLS, controller logic and storage |
| src/Reports | Portable SQLite archive, archived snapshots, PDF writer and bundled report fonts |
| src/Platform.Windows | Device identity, protected local IPC and Windows policy integration |
| src/Admin.Windows, src/StudentShell.Windows, src/Agent.Windows, src/Ctl.Windows | Existing teacher desktop, student desktop, Windows service and recovery CLI |
| src/Admin.Linux, src/StudentShell.Linux, src/Desktop.Linux | Separate role entry points and shared Avalonia windows |
| src/Agent.Linux | systemd-aware service host and startup self-check |
| installer/windows, installer/linux | Existing Windows setup recipe and Linux readiness service unit |
| tests, scripts | Regression, migration, UI suites and build entry points |
| docs/legacy-1.2 | Historical 1.2 documents, screenshots and test logs in their original wording |

The integration branch retains the GitHub history of miraeuz/class-guard. The Windows installer job builds installer/windows/ClassroomGuard.iss with the current Windows binaries and exercises both roles on a hosted Windows runner. When that job passes, its artifact contains ClassroomGuard-Setup.exe. Source and installer builds on this branch are development builds.

The existing Inno setup accepts a classroom password. The 1.2 setup accepts a classroom key file. The upgraded agent can supply its certificate proof to existing teacher consoles. The new console requires a teacher-confirmed device pin before issuing commands.

## Status and privacy

| Scope | Stage 0 status |
| --- | --- |
| Windows | Existing exam editing, attempts, SQLite archive, PDF and pinned command transport have automated coverage. Live WPF, service enrollment and real classroom delivery still need device verification. |
| Linux X11 | Avalonia teacher/student windows and agent readiness host. Native X11 smoke runs are configured in CI. Classroom operations are unsupported. |
| Linux Wayland | Same readiness code. Native compositor integration is unverified. Classroom operations are unsupported. |

The teacher enrolls a Windows agent using its certificate pin. The 1.2 protocol authenticates commands with a classroom-wide shared key. Individual teacher certificates, agent-enforced teacher roles and time-limited restriction recovery remain open safety work. Linux readiness code opens no command listener. Any future screen viewing requires a disclosed school policy and a visible student indicator. See the [security model](SECURITY.md), [feature support matrix](docs/SUPPORT.md) and [architecture decision](docs/adr/0001-platform-boundaries.md).

The existing result directory on the Windows teacher PC is `%LOCALAPPDATA%\ClassroomGuard\result`. A unique suffix on each dated PDF prevents two results from overwriting one another. The archive stores the history and original report snapshot.

[Preview images and screenshot placeholders](docs/screenshots/README.md) · [Examples](examples/README.md) · [Change log](CHANGELOG.md) · [Rights](LICENSE) · [Third-party notices](THIRD_PARTY_NOTICES.md)

## Practice results

The public practice pages display scores locally. Use the print control to save the result as a PDF. Desktop exam submission uses the existing authenticated teacher channel, SQLite archive and dated reports.
