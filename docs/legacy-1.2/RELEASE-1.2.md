# ClassroomGuard 1.2 for Windows 10 and 11 x64

Created by Muhammadiev Jahongirxon. See [BOSHLASH.md](../BOSHLASH.md) for setup and classroom use.

## Changes

- One interactive installer offers teacher or student setup. Teacher setup creates shortcuts, an uninstall entry and an optional Private/Domain discovery rule for UDP 8788. If you later retire the teacher computer, review the ClassroomGuard-AdminDiscovery firewall rule separately. Uninstalling the teacher app leaves its database and reports in the user profile.
- Student setup lists enabled standard local accounts, requests the classroom key, checks new recovery passwords and offers a copy of the enrollment JSON. Recovery credentials are passed to the installation script in memory. Configuration still requires administrator permission. Keep the key and bootstrap password private.
- The student start screen explains the two roles. Quick cards, question buttons, checked answers, review text, navigation and lock screen inputs follow live theme resources. The teacher sidebar retains a compact theme switch when collapsed. The activity table uses themed rows and headers.
- The embedded editor and learning page receive live theme changes. The single-file editor also remembers its own preference. Missing score fields show a dash. The offline editor stores drafts in the browser and can export JSON. The teacher desktop app handles network assignment, SQLite and PDFs.

## What was verified

- A release build and four self-contained Windows x64 publishes succeeded on Linux.
- 136 automated .NET regression checks passed. They cover exam state and timing, SQLite persistence, certificate checks, loopback TLS delivery, retry after a lost acknowledgement, avoiding duplicate results, PDF regeneration and a 200-question report.
- Chromium passed 27 studio, 106 learning, 19 rich question and 19 additional theme checks. The last suite exercised the single-file editor and the student learning page with simulated WebView messages. It tested live changes with drafts and answers, reloading the theme, the upload dialog, preview widths of 390, 768 and 1280 pixels, and calculated text contrast.
- 94 checks of selected foreground/background pairs from the native theme dictionaries passed. The minimum calculated ratio was 5.28 to 1. The checks inspect the source palette and templates. They cannot measure the final Windows display.
- PowerShell 7.4 parser checks passed for the setup wizard and 10 project scripts. The wizard XAML parsed as XML. NSIS 3.11 produced a 64-bit Unicode executable. The 7-Zip integrity test passed. All 1,453 published application files in the extracted payload matched the build by SHA-256. The bundled student installation scripts also matched their sources.

## Windows acceptance still required

The installer is unsigned. Neither Windows installation nor the native WPF windows were executed in this Linux environment. WebView2 Runtime is required. Use a test teacher PC and a test student PC before broader rollout.

1. Verify UAC and both role choices. Confirm the teacher shortcut, the student service, the selected accounts, logon task and device enrollment. Use the Windows network profile approved for your lab.
2. In both apps change the theme during navigation, text input, a live question, review and teacher history. Test keyboard focus, 125% and 150% scaling, and app restart.
3. Import the sample questions, assign a test to the enrolled computer, answer it and submit. Open the PDF from Natijalar. Confirm it is present under `%LOCALAPPDATA%\ClassroomGuard\result` on the teacher PC. Disconnect and reconnect a test machine to confirm one report after retry.
4. Verify the recovery password, upgrade and removal on test accounts. The [Windows acceptance checklist](WINDOWS_ACCEPTANCE.md) covers earlier classroom controls.

## Rebuild

On Windows with .NET 8 SDK, run `scripts\build.ps1` in PowerShell. Install NSIS 3.11 with the amd64 Unicode target and run `makensis installer\Setup.nsi` from the source root. The default input directory is `artifacts`. To create the browser-only editor run `python tools/editor.py ClassroomGuard-1.2-Editor.html`.

Run `python tests/night/native.py` for palette checks. With Playwright and Chromium installed, run `node tests/night/browser.cjs ClassroomGuard-1.2-Editor.html` and the browser.cjs scripts under tests/studio, tests/learning and tests/rich. Set CHROMIUM_EXECUTABLE if using a custom Chromium path.
