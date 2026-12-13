# Acceptance report and remaining lab work

## Engineering review

The initial values are from the approved 1.2 audit. New values are conservative engineering estimates, not ratings from a classroom study. A score of eight for every category has not been demonstrated.

| Area | 1.2 | Trial estimate | Evidence and remaining gap |
|---|---:|---:|---|
| UX | 5 | 7 | Selected scope by default, persistent controls, operation drawer, recovery cues. Time the actual tasks with teachers. |
| UI | 6 | 7 | Four synthetic captures at 960 and 1366 pixels, incremental cards. Check large fonts, every dialog and Linux layout. |
| Dark mode | 6 | 7 | Measured text and control-border pairs, theme persistence, contrast tests. Verify OS changes and accessible popups on physical PCs. |
| Features | 5 | 6 | Visible resource dispatch, exam profiles and signed guidance. System-wide confinement and Linux exam parity remain open. |
| Security | 4 | 6 | Protocol 2, pinned identities, agent roles, DPAPI, protected Linux state and offline leases. No independent penetration test or OS attestation. |
| Performance | 5 | 6 | CI exercises eight size combinations on 40 synthetic entries. Real LAN latency and resource use are unknown. |
| Accessibility | 5 | 6 | Keyboard palette, larger base targets, status text and visible focus. Narrator, Orca, zoom, legacy dialogs and high contrast need human review. |

## Automated checks

On this branch the local .NET 8 Release suite reported 192 regression and 12 migration checks, four Avalonia role/theme checks and a clean cross-platform build. Browser automation exercised test creation, import, choice editing, assignment, math, practice, drafts, theme changes, 70 lessons and 140 distinct practice questions. The contrast test checked 102 text pairs (minimum 5.49 to 1), plus essential border pairs. No 1.2 SQLite schema rewrite is required. The regression suite exercises a real loopback TLS transfer, an interrupted acknowledgement, duplicate prevention, missing-PDF recovery and a 200-question report.

The [installer and platform run](https://github.com/miraeuz/class-guard/actions/runs/49062678199) tested both Windows roles and Ubuntu packages. The Linux job checked Teacher-only deployment, Student service startup, mode 0600, upgrade identity continuity and removal. Windows checks cover the service listener and silent setup and uninstall. The console test renders a labeled synthetic class. These are hosted runners, not a school LAN. The workflow currently checks reporting at the component level. Review the latest commit's checks before distributing a build. Release publication, signatures and live management between two physical PCs were not exercised.

## Classroom acceptance

Use a disposable room and synthetic accounts only. Photograph or inventory the baseline under school policy and remove all personal information. Record device ID, version, session type, time, observed notice, actual result and recovery. Mark every unobserved cell Unverified.

1. Install once for each role, then upgrade a copy of a 1.2 database. Compare question counts, history, timestamps, archived answers and existing PDF hashes. Reopen the new console twice.
2. Pair two devices, keep a third offline and exclude a fourth. Check a wrong pin and an unapproved controller fail. Verify Observer cannot change state. Rotate one controller and check the old one is rejected. Do not use live classroom credentials.
3. In the test bank create a sample quiz, import a second one and try a malformed import. Check the last good draft survives both theme changes and errors. Assign with an authorized role. Inspect the student list before admission for metadata only.
4. Start, answer, pause and resume a sample attempt on Windows. Interrupt the connection before acknowledgement, submit, reconnect and check for one matching SQLite row and PDF under %LOCALAPPDATA%\ClassroomGuard\result on Teacher. Confirm the student eventually sees receipt. Repeat with two students submitting simultaneously.
5. Test one saved message, one help reply, a valid HTTPS link, a disallowed URL, a missing browser, default fallback and a retry with the same operation ID. Confirm one launch at most and a visible notice. Queued, expired, unsupported and unverified are distinct from launched.
6. Run the [role and recovery checklist](SAFETY-ROLLOUT.md). Test shutdown, restart, revoked trust, loss of controller, partial failure, clock rollback, failed restoration and access to unsaved work. Record verified recovery separately for each device.

## Focus and exam limits

The expectation below describes this build, including missing protections. Apply only non-destructive school-approved tests. Do not score an untested action as blocked. On both Linux desktops, Focus and web exam policy are unsupported. An Unsupported result is expected for each restriction test.

| Scenario | Windows Focus | Windows web exam | Linux X11 | Linux Wayland |
|---|---|---|---|---|
| Unsigned or altered application | Refuse invalid profile or digest | No application control | Unsupported | Unsupported |
| Save, print, dialogs, input methods, audio and monitors | Normal app behavior, verify student work remains intact | WebView behavior, downloads restricted | Unsupported | Unsupported |
| Other or portable browser | Outside control | Outside exam window | Unsupported | Unsupported |
| Private browsing or new windows | Outside control | In-window popups denied, external browsers unaffected | Unsupported | Unsupported |
| VPN, proxy, hotspot | Outside control | Allowed URLs rechecked inside the exam only | Unsupported | Unsupported |
| DNS over HTTPS or hosts edits | Outside control | No machine DNS restriction | Unsupported | Unsupported |
| AI, translation or external search domain | Outside control | Denied by default in exam window. Review broad authorizations and allowed-site content | Unsupported | Unsupported |
| Clipboard, USB, recording, remote desktop | Outside control | No OS isolation | Unsupported | Unsupported |
| Second account or safe mode | No boot or account control | No boot or account control | Unsupported | Unsupported |
| Clock changed | Monotonic lease remains bounded | Same bound | Unsupported | Unsupported |
| Controller disconnected | Stop renewing and remove strip on expiry | Close supervised exam window on expiry | Unsupported | Unsupported |
| Agent interrupted or PC rebooted | Shell watchdog releases notice, startup restores baseline | Close on missing service replies, verify actual desktop | Unsupported | Unsupported |

## 40-PC and usability plan

Use 40 enrolled lab PCs with 10, 25 and 40 online in turn. Run each configuration for 20 minutes, repeat five times and record OS and network conditions. Sample controller CPU, working set, network bytes, UI stalls and individual receipt latency at five-second intervals. Repeat during a simultaneous reconnect and while collecting large reports. Track stale devices, duplicate launches and restoration times separately. There is no thumbnail stream to benchmark.

Give five teachers the following tasks without coaching. Find the offline PC, select a group excluding one, send a link, blank and release screens, answer help, start a web exam, check an unapproved domain and locate the dated report. Repeat on both themes in reversed order. Record clicks, wrong targets, median time and 95th percentile. Stop immediately for unintended scope or data loss.

| Metric | Definition | Trial target |
|---|---|---|
| Time to cover a class | First action to last fresh shell display confirmation | Report median and p95, with missing receipts counted |
| Time to start exam | Select saved profile to first confirmed allowed page on each online PC | Report p95 and exclusions |
| Routine action | Teacher intent to dispatch confirmation, excluding typing | At most two clicks and three seconds |
| Command success | Verified requested outcome divided by all targeted devices, with offline count separate | At least 99% of ready PCs, zero wrong recipients |
| False blocking | Approved test URLs incorrectly denied divided by approved URL attempts | Under 1% |
| Teacher satisfaction | Anonymous 1–5 post-task rating and reasons | Mean at least 4 |
| Restoration | Confirmed baseline divided by affected PCs | 100% before classroom rollout |

These are targets. No physical 40-PC performance or teacher study results have been collected.
