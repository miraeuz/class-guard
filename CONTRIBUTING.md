# Contributing

ClassroomGuard is proprietary. Contact Muhammadiev Jahongirxon for written authorization before redistributing project materials or contributing code. Authorized contributors should branch from the maintainer's current revision and keep changes to one stage and one testable behavior per pull request.

1. Record the role, operating system, desktop session and language affected.
2. Preserve the 1.2 wire contracts, SQLite/PDF history and Windows deployment paths. Put shared rules in Core and privileged operations behind an OS boundary.
3. For data changes, add synthetic previous-version data and test recovery, interrupted writes where applicable and reading older records. Never attach classroom data, a key or a private certificate.
4. Run the [build and test sequence](docs/STAGE-0.md). Include evidence for each platform and mark unsupported or unverified cases.
5. Describe UI changes in light and dark themes, keyboard behavior and the student-facing notice. Provide recovery steps for each new temporary restriction.

Security reports belong in the [private reporting process](SECURITY.md). The [code of conduct](CODE_OF_CONDUCT.md) applies to all contributors.
