# Security and privacy

## Report a concern privately

Contact the project owner, Muhammadiev Jahongirxon, through your existing private school or project contact. If the repository owner has enabled private vulnerability reporting, use GitHub's **Security → Report a vulnerability**. A public issue may say that a private contact is needed. Keep device identifiers, student activity, passwords, enrollment files, certificates, network traces and proof of impact in the private exchange.

Include the build version, OS, desktop, teacher or student role, affected operation, expected outcome and observed outcome. Use synthetic names. The maintainer will coordinate validation and a corrected release through the private channel. No security support period or response deadline has been established.

## Trust boundaries in this build

Discovery is untrusted. The teacher pins the student device certificate. The student agent requires a fresh classroom challenge, protocol 2 and a signature from an explicitly enrolled controller. Enrollment is an administrative action on each student PC. See [trust and deployment boundaries](docs/THREAT-MODEL.md). Use the [safety rollout](docs/SAFETY-ROLLOUT.md) for revocation, backups and restart tests.

The Windows application picker checks the local binary against a fixed list, its Authenticode trust and its digest. It cannot enforce a kiosk. The Windows exam browser controls its own requests. Linux does not enforce classroom restrictions. Neither platform streams desktops. A logged receipt only states what a component reported.

## Classroom data

Question banks, attempts, enrollment, activity logs and PDFs may identify children. Use access-controlled school devices, give students notice of active restrictions and monitoring, and agree retention with the school. Use disposable synthetic data in CI. Keep classroom keys, private certificates, bot tokens and production databases outside version control. Screen observation needs a disclosed school policy and a visible indicator for the affected student.

See the [capability and evidence matrix](docs/SUPPORT.md) before promising a protection.
