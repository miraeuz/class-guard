# ClassroomGuard · Stage 0 handoff

11 December 2026 · 1.3.0-alpha.0 · Muhammadiev Jahongirxon

**Local build and automated checks passed. The Stage 0 exit gate is open.** The delivered workflow requires separate hosted Windows and Ubuntu runs. This report records the local baseline. The integration branch is based on miraeuz/class-guard at 246aabd. Check its pull request for hosted results. Stage 1 is waiting for both green jobs and the owner's “next”.

## 1. Changes and full files

The accompanying ZIP is the repository root with complete files. [STAGE-0-FILES.tsv](STAGE-0-FILES.tsv) lists every baseline and delivery path, including unchanged files, moves, edits and additions. It includes a SHA-256 for each delivered file except the inventory itself. The source archive supplied for 1.2 is the comparison base. There was no Git commit history in that archive.

| Slice | Paths and rationale | Migration and rollback |
| --- | --- | --- |
| Decision and extraction | The [ADR](adr/0001-platform-boundaries.md) records the decision before the extraction. Core now targets net8.0. Platform.Windows owns registry identity, certificate creation, OS policy glue and local privileged IPC. Reports owns SQLite and the portable PDF/font pipeline. Windows entry points, executable names, wire numbers and persistent paths are preserved. Tests now reference production assemblies directly. | No schema change. Restore the corresponding 1.2 sources together, including old project references and original paths. |
| Compatibility | tests/Fixtures contains frozen synthetic 1.2 SQLite, activity, policy, attempts, PDF and last-good state. Migration.Tests reads copies, continues a paused attempt, regenerates a missing report and appends history. Opening an archive with an unknown future schema now fails before schema initialization. | Schema stays at 1. The compatibility tests work in a disposable copy and remove it afterwards. Future schemas require their own migration. |
| Platform hosts | Separate Linux role entry points share an Avalonia view. The agent implements systemd lifetime integration, validates an in-memory policy at startup and exits cleanly under --check. The service unit permits only Unix-domain sockets. Its preview account needs no administrative desktop rights. | No Linux database or host policy is installed. Discard the development output to undo this slice. |
| Repository and CI | Added root governance, all-rights-reserved license, preserved third-party notices, issue/PR templates, build workflow, lockfile, support matrix, screenshots index and verification evidence. Updated Windows setup and signing source paths after the move. | Documentation and automation only. Revert this slice as a unit. The Windows setup recipe has only been checked with synthetic payloads here. |

Retain the existing source-control history by importing on a normal branch of the existing repository if one exists. The ZIP contains source and test data, and excludes .git, generated binaries and private credentials. The original 1.2 package remains the recovery reference.

## 2. Tests and exact commands

| Check | Result on the local Linux host |
| --- | --- |
| Release build | All 14 projects built from a fresh staging checkout with .NET SDK 8.0.415. Zero warnings and zero errors. |
| Original regression runner | 136 passed, including TLS pin checks, grading, acknowledgements, archive and PDF behavior. |
| 1.2 storage compatibility | 12 passed. Reading preserved the fixture bytes. A missing PDF regenerated and a new result appended without replacing prior history. |
| Avalonia role windows | Four headless checks passed across teacher/student × light/dark. Each opened with the selected theme, laid out a Close control at least 44 × 44 logical pixels and closed via that control. |
| Linux agent | Production entry point started, validated Core policy and shut down with exit code 0. |
| Embedded browser suites | 171 passed in Chromium (27 editor, 19 rich content, 106 learning, 19 theme). Local execution used Chromium 131.0.6778.0; Windows CI installs Playwright’s matched browser. Ubuntu CI uses the runner’s Chrome. |
| Native theme sources | 94 foreground/background pairs passed, minimum 5.28:1 within this set. Wizard markup and selected native templates parsed. |
| Packaging and source checks | The 10 PowerShell scripts and student setup wizard parsed. NSIS 3.11 compiled the preserved recipe with four synthetic payload directories. A filename/content scan found no private keys or common token patterns in the delivered sources. |

Local restore used a populated NuGet cache with remote vulnerability auditing disabled. CI performs a normal online restore. The two hosted jobs use Node.js 22. The local browser tests used Node.js 24.

The first two slices were also built and tested before adding Linux hosts. [Selected output from the final clean checkout](verification/stage-0.txt) records individual regression, migration and browser checks. The standalone test projects are executable runners and return a nonzero exit status on failure.

From the repository root on either OS, with .NET 8 SDK, Node.js 22+ and Python 3 installed:

```sh
dotnet restore ClassroomGuard.sln
dotnet build ClassroomGuard.sln -c Release --no-restore
dotnet run -c Release --no-build --project tests/ClassroomGuard.Tests
dotnet run -c Release --no-build --project tests/Migration.Tests
dotnet run -c Release --no-build --project tests/Desktop.Tests
python tests/night/native.py
npm ci --ignore-scripts
npx playwright install chromium
npm test
```

On Linux, point `CHROMIUM_EXECUTABLE` to an installed Chrome or Chromium binary when the pinned Playwright installer lacks support for the host distribution. On Linux systems with only the python3 command use `python3 tests/night/native.py`. The tested Linux shortcut is `bash scripts/build.sh`. It builds the solution with one MSBuild worker and runs all three .NET suites. This also works on hosts that restrict build-worker sockets. The Windows build/publish shortcut is `.\scripts\build.ps1` in PowerShell. It also produces the four self-contained Windows publish directories beneath artifacts.

Run the existing Windows teacher UI on a Windows desktop with WebView2 Runtime:

```powershell
dotnet run -c Release --no-build --project src/Admin.Windows
```

Run the Linux readiness windows interactively, closing each window after inspection, and then test the worker:

```sh
dotnet run -c Release --no-build --project src/Admin.Linux
dotnet run -c Release --no-build --project src/StudentShell.Linux
dotnet run -c Release --no-build --project src/Agent.Linux -- --check
```

Native Linux CI smoke checks on a host with Xvfb and xauth:

```sh
xvfb-run -a dotnet run -c Release --no-build --project src/Admin.Linux -- --smoke
xvfb-run -a dotnet run -c Release --no-build --project src/StudentShell.Linux -- --smoke
```

Suggested initial commit for a new repository after extracting the contents:

```sh
git init -b main
git add --all
git commit -m "Establish .NET 8 platform boundaries and verify ClassroomGuard 1.2 compatibility"
```

In an existing repository, use a feature branch instead of the init command. Apply the moves in the inventory, review the staged diff and use the same commit message. Push the branch to the owner's GitHub repository to run the workflow. Record the two job URLs and their results before closing this stage.

## 3. Unverified

The Windows programs cross-compiled on Linux. A hosted Windows build, WPF interaction, WebView2 hosting, service enrollment and real two-PC PDF transfer still need verification. The Ubuntu CI workflow includes a native X11 startup check; this local host denied X11 socket creation, so XOpenDisplay failed. The local window smoke checks use Avalonia.Headless. Native Wayland/XWayland, assistive technology, display scaling, boot/reboot under systemd and installer upgrade/uninstall remain unverified. Software-only checks cannot supply an 8/10 design score. The [platform matrix](SUPPORT.md) distinguishes tested APIs from desktop and enforcement support.

## 4. Risks and rollback

The 1.2 command channel still uses a shared classroom key. The audit's authorization, unsaved-work and offline-release findings remain open. The Linux host cannot control classroom devices at this stage. Use synthetic data in development. Do not deploy this alpha as a security upgrade.

No live database was opened or migrated during this work. If importing into an existing Git repository, record the baseline commit before applying the stage. To undo a committed Stage 0 change, run `git revert <stage-0-commit>` on the same branch. For a fresh trial checkout, keep the original 1.2 source archive and discard the trial directory. If separately testing installed software, close the teacher application, back up its entire ClassroomGuard profile including SQLite sidecars and result PDFs, and use the original signed or otherwise school-verified deployment media and a matching backup to recover the test PC.

## 5. Before and after the UI

The Windows teacher console, student shell, theme resources and embedded editor retain the 1.2 layouts. Source contrast and browser checks exercise the existing light/dark behavior. Native dark-mode appearance and overall usability still require Stage 2/3 work and reviews on real displays.

The new Linux windows are 620 × 350 logical pixels by default. They show the role, the explicit “Tasdiqlanmagan” state, one sentence explaining capability, and a Close button with a minimum 96 × 44 target. The student sees that screen viewing and restrictions are off. Neither window displays mock students or claims device enrollment. See the [screenshot index](screenshots/README.md).

## 6. Next stage

After the Windows and Ubuntu CI jobs pass and the owner replies **next**, start Stage 1 with immutable device targets and separate request/save/display/confirmation states. Follow with owner-bound leases, offline release and tested rollback before enabling a Linux restriction. The next gate is baseline recovery after reboot, controller loss and partial application on both operating systems.
