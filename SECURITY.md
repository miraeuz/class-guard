# Security and privacy

## Report a concern privately

Contact the project owner, Muhammadiev Jahongirxon, through your existing private school or project contact. If the repository owner has enabled private vulnerability reporting, use GitHub's **Security → Report a vulnerability**. A public issue may say that a private contact is needed. Keep device identifiers, student activity, passwords, enrollment files, certificates, network traces and proof of impact in the private exchange.

Include the build version, OS, desktop, teacher or student role, affected operation, expected outcome and observed outcome. Use synthetic names. The maintainer will coordinate validation and a corrected release through the private channel. No security support period or response deadline has been established.

## Trust boundaries in this build

Windows UDP discovery supplies candidates. Enrollment establishes the device TLS fingerprint. The client verifies the pin and the server uses a fresh challenge and classroom-key HMAC to check command access. This protocol identifies possession of a shared secret. Individual controller identity, agent-enforced roles and signed actor-specific auditing await Stage 1.

Windows local IPC and OS-specific enforcement live in Platform.Windows and Agent.Windows. The approved audit identified local student-mode activation, pre-admission question disclosure, credential storage, process termination and recovery after controller loss as priority work. Treat these as open findings. Protect the existing classroom key, administrator access and local data during evaluation. The Windows 1.2 restriction mechanisms do not provide a verified temporary-session lease.

Linux readiness windows and the agent perform no screen capture, enrollment or remote command dispatch. The proposed service unit uses a dynamic service account and a read-only system filesystem. Native installation, logout/reboot and systemd supervision need a real test system.

## Classroom data

Question banks, attempts, enrollment, activity logs and PDFs may identify children. Use access-controlled school devices, give students notice of active restrictions and monitoring, and agree retention with the school. Use disposable synthetic data in CI. Keep classroom keys, private certificates, bot tokens and production databases outside version control. Screen observation needs a disclosed school policy and a visible indicator for the affected student.

See the [capability and evidence matrix](docs/SUPPORT.md) before promising a protection.
