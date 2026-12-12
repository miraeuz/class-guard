# ADR 0001 • Separate portable contracts from OS privileges

Accepted for Stage 0 on 8 December 2026. The baseline is ClassroomGuard 1.2.

## Context

The old Core targeted net8.0-windows, mixed policy and storage with WMI, registry and pipe code, and required tests to compile copies of production files. The existing WPF and WebView2 applications, Windows service, device pins, SQLite records and assessment files must remain usable.

## Decision

Keep .NET 8 and the existing Windows programs, executable names, data locations and wire numbers. Put models, validation, protocol, pinned TLS, shared synchronization logic and portable persistence in src/Core targeting net8.0. Keep portable PDF and SQLite code in src/Reports so a service need not load UI or report packages. Preserve existing namespaces where moving a type avoids changing serialized contracts. Reference assemblies directly from tests.

Isolate Windows registry identity, privileged local IPC and OS enforcement in src/Platform.Windows. The Windows service supplies its existing certificate provider to the shared TLS listener. Keep the Windows-only command-line recovery tool. Build two unprivileged Avalonia desktops for Linux and a separate .NET worker with systemd lifetime integration. At this gate these are readiness hosts. They do not expose network controls, request elevated desktop rights, or claim enforcement. Never infer a capability from the desktop name alone.

## Alternatives rejected

- Rewriting the Windows front end in Avalonia would discard tested WPF and WebView2 behavior and increase upgrade risk.
- A Windows-only Core, Wine or conditional no-op enforcement would make a successful Linux build misleading.
- A second protocol or independent Linux database schema would duplicate security review and create incompatible records.

## Consequences and rollback

Build the entire solution on Windows and Linux, with Windows targeting enabled for cross-builds. Native execution remains a separate gate. New protocol privileges and installer migration are later decisions. No live data rewrite is permitted at this stage. Test synthetic 1.2 stores and compare hashes before and after reads. Revert the repository change or return to the preserved 1.2 package before deployment. Do not run old binaries on a future migrated store without a verified recovery plan.
