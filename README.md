# ClassroomGuard

ClassroomGuard helps a teacher manage classroom computers, prepare questions, run assessments and collect results on the teacher PC. Muhammadiev Jahongirxon created the application. The interface starts in Uzbek and also supports Russian and English.

**1.3 trial branch.** Use an isolated lab. ClassroomGuard retains the existing Windows WPF and WebView2 applications and adds a separate Linux Avalonia console and desktop client. The Linux desktop currently covers pairing, messages and links. Focus is guidance. Website filtering applies inside the Windows exam window. Neither confines a student to a single application.

## Install and run

From a passing [Actions run](https://github.com/miraeuz/class-guard/actions/workflows/build.yml), download the ClassroomGuard-Setup or ClassroomGuard-Linux artifact and extract it. Install ClassroomGuard-Setup.exe on Windows 10/11 x64 or the .deb or install.sh on Linux x86-64. Choose Teacher on the instructor PC and Student on each school workstation. Packages are unsigned test artifacts. Upgrade endpoints together. Enrollment requires both the device pin and the teacher's public certificate.

Read the [installation and IT guide](docs/DEPLOYMENT.md), [enrollment and rollback guide](docs/SAFETY-ROLLOUT.md), [support matrix](docs/SUPPORT.md), and [manual verification plan](docs/VERIFICATION.md) and [stage log and release checklist](docs/STAGES-1-7.md) before a trial. The original [1.2 instructions](docs/legacy-1.2/BOSHLASH.md) remain available for older deployments.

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

For the complete test sequence including Chromium and the Windows publish script, see [Stage 0 verification](docs/STAGE-0.md). GitHub Actions builds the entire solution on both platforms when pushed. Open **Actions → ClassroomGuard build and test** to review each runner.

## Repository

| Directory | Responsibility |
| --- | --- |
| src/Core | Portable .NET 8 contracts, models, validation, command protocol, pinned TLS, controller logic and storage |
| src/Reports | Portable SQLite archive, archived snapshots, PDF writer and bundled report fonts |
| src/Platform.Windows | Device identity, protected local IPC and Windows policy integration |
| src/Admin.Windows, src/StudentShell.Windows, src/Agent.Windows, src/Ctl.Windows | Existing teacher desktop, student desktop, Windows service and recovery CLI |
| src/Admin.Linux, src/StudentShell.Linux, src/Desktop.Linux | Separate role entry points and shared Avalonia windows |
| src/Agent.Linux | systemd service, credential loading, pinned TLS and local desktop socket |
| installer/windows, installer/linux | Windows Inno Setup, Linux role selection and systemd unit |
| tests, scripts | Regression, migration, UI suites and build entry points |
| docs/legacy-1.2 | Historical 1.2 documents, screenshots and test logs in their original wording |

## Security and privacy

Do not store private keys, passphrases, live records or real student screenshots in the repository. Enrollment and scope confirmation protect different steps. Read the [security model](SECURITY.md), [threat model](docs/THREAT-MODEL.md) and [architecture decision](docs/adr/0001-platform-boundaries.md). The software does not capture screens. Student notices identify temporary sessions. Access to administrator accounts, the device OS and other networks remains a school responsibility.

The existing result directory on the Windows teacher PC is `%LOCALAPPDATA%\ClassroomGuard\result`. A unique suffix on each dated PDF prevents two results from overwriting one another. The archive stores the history and original report snapshot.

[Preview images and screenshot placeholders](docs/screenshots/README.md) · [Examples](examples/README.md) · [Change log](CHANGELOG.md) · [Rights](LICENSE) · [Third-party notices](THIRD_PARTY_NOTICES.md)

## Practice results

The public practice pages display scores locally. Use the print control to save the result as a PDF. Desktop exam submission uses the existing authenticated teacher channel, SQLite archive and dated reports.
