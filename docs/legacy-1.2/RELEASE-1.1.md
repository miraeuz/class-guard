# ClassroomGuard 1.1 verification

The five solution projects built in Release mode with .NET SDK 8.0.415 and Windows targeting. The four programs were published as self-contained Windows x64 folders. The new Admin studio uses local WebView2 assets. The PDF generator embeds fonts from the supplied DejaVu distribution.

| Suite | Passed | Scope |
| --- | ---: | --- |
| C# | 136 | Original 116 checks plus SQLite, import validation, assignment preservation, scoring, attempt limits, TLS loopback transfer, receipt loss, deduplication, disk failure, recovery, pagination and history |
| Studio | 26 | Chromium with local storage and simulated WebView2 messages, creation, file uploads, editing, search, results, responsive layouts |
| Rich content | 19 | Offline math and code, sanitization and layouts |
| Learning | 106 | Existing lessons, local practice, timed exercises and day/night behavior |
| PowerShell | 10 files parsed | Syntax check only |

The TLS integration test runs the actual session server and pinned Admin client on loopback with a temporary certificate, wired to test storage instead of a running Windows service. No class data, real student computer or Telegram recipient was used. Reports used synthetic names and answers. See the logs under `docs/1.1`. Earlier logs in the project relate to earlier versions.

Native WPF interaction, installed WebView2, Windows services, UAC, task scheduling, firewall rules, multi-PC networking and recovery on Windows still need a pilot. No Authenticode signature is included. Use the checklist in BOSHLASH.md before rollout.
