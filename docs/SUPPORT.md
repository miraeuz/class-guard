# Support and limits for 1.3 trial builds

**Full** covers only the operation stated and tested. **Partial** means narrower implementation or evidence. **Unsupported** means no usable implementation. Unverified is a runtime evidence state. A saved command, an active service and a user-interface report are different levels of evidence.

| Capability | Windows x64 | Linux X11 | Linux Wayland |
| --- | --- | --- | --- |
| Core SQLite migration, PDF creation and authenticated retry | Full · portable suites on Windows | Full · portable suites on Ubuntu | Full · same headless code |
| Role setup | Partial · silent Teacher and Student setup and removal on hosted Windows | Partial · self-contained packages, service, reinstall and removal on Ubuntu | Partial · same packages, compositor untested |
| Agent startup | Partial · service and TLS port tested | Partial · systemd and protected credentials tested | Partial · same service, interactive seat unverified |
| Desktop display | Partial · teacher WPF screenshots, student WebView2 needs a lab | Partial · Avalonia smoke with Xvfb, no physical login | Partial · requires compatible XWayland, native compositor behavior unverified |
| Classroom pairing | Partial · teacher and device public files exchanged manually | Partial · administrator enrollment and manual endpoint entry | Partial · same manual enrollment |
| Authentication and roles | Full · protocol 2, pin, classroom challenge and teacher proof tested in Core | Full · same transport tests | Full · no display dependency |
| Classroom grid, groups, seats and help | Partial · grid and list tested with 40 sample PCs, seat changes can rebuild | Partial · manual list and selected messages, no seating layout | Partial · same limited list under XWayland |
| Messages and saved replies | Partial · visible transient message, no read receipt | Partial · requires active seat and open shell, no saved replies | Partial · compositor may not foreground notifications |
| Screen blanking | Partial · student cover, status freshness and offline lease, not OS authentication | Unsupported · no desktop cover | Unsupported · no compositor integration |
| Viewing or remote input | Unsupported · no monitoring stream | Unsupported · no capture | Unsupported · no portal or input control |
| Application guidance | Partial · signed Office and VS Code, student opens app, visible timer | Unsupported · no validated profiles | Unsupported · no validated profiles |
| Single-app containment | Unsupported · no OS kiosk, helper isolation, automatic restart or switch prevention | Unsupported · no kiosk | Unsupported · no kiosk |
| Filter conflicts | Partial · preflight asks to save and close. Legacy install controls are separate | Unsupported · no process adapter | Unsupported · no process adapter |
| Website exam | Partial · HTTPS rules for a dedicated WebView2 window only. Other programs, network and OS assistants remain available | Unsupported · no managed browser | Unsupported · no managed browser |
| Exam templates, tester and events | Partial · saved versions, start URL check, AI warnings, up to 100 blocked navigation events per PC in memory and CSV | Unsupported · no web exam console | Unsupported · no web exam console |
| Assigned tests, question import, timers and pause | Partial · editor and attempt tests, pause covers current attempts on a device. No individual time extension | Unsupported · no assigned-test client | Unsupported · no assigned-test client |
| Teacher report delivery | Partial · dated PDF, SQLite and retry tests, two real PCs pending | Unsupported · shared library only | Unsupported · shared library only |
| Links | Partial · registered browser or installed Edge, Chrome, Firefox. Receipt means dispatch, never successful page load | Partial · xdg-open or known browsers on active logind seat, teacher sends default only | Partial · same launcher, foreground cannot be guaranteed |
| Theme and keyboard | Partial · System, Light and Dark, 44 px base styles, Ctrl+K, high-contrast mapping. Some legacy surfaces remain | Partial · shared tokens and Fluent controls, manual accessibility run pending | Partial · needs XWayland and manual checks |
| Signed operations and expiry | Partial · signed mutations, owner-scoped leases and rollback. Physical recovery unverified | Partial · signed operations, no enforced temporary OS policies | Partial · same as X11 |
| Role management, updates and retention | Partial · admin enrollment script, manual upgrades and school-managed retention | Partial · root-managed public trust files, manual updates | Partial · same service administration |

A Linux service may answer status while the student desktop is offline. A command sent to an unsupported platform must fail explicitly. A successful desktop receipt cannot prove the student read a message or stayed in the approved window. The protocol does not attest the OS. Do not use this build as the only control for a high-stakes exam.
