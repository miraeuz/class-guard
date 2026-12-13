# Trust model for a managed classroom

Operate only on enrolled school-owned devices with a named administrator, informed students and an approved retention schedule. The school must disclose restrictions, destinations and data collection. There is no covert screen feed. Do not enable remote viewing without a separate reviewed policy and a visible indicator.

| Boundary | Implemented control | Residual risk and school action |
|---|---|---|
| Untrusted classroom LAN | UDP only proposes a location. TLS pins the agent certificate. A fresh challenge binds the teacher proof to device, version and server certificate. | Verify both fingerprints out of band. Isolate the lab network. Lost enrollment files require an administrator. |
| Shared classroom passphrase | A classroom challenge alone does not grant commands. The agent reads the controller role assigned to its pinned public certificate. | A compromised teacher device can issue commands within its role. Revoke it on every agent, rotate credentials and retain evidence. |
| Local user and teacher | Windows uses DPAPI and ACLs. Linux uses a systemd credential, private service state and an independently encrypted per-teacher identity. | A local administrator, root or unlocked authorized profile remains trusted. Avoid command-line secrets. |
| Desktop claims | Windows requests links only from an enrolled active console session. Linux compares peer UID with logind seat0. The services never launch browsers under their own service credentials. | A process in the same account may claim delivery. Shell reports do not prove display contents, attention or successful loading. |
| Temporary policy | Owner and operation ID, journal before application, five-second renewals, monotonic and absolute deadlines. A restart discards temporary state. | Physical loss, blocked I/O, an unavailable service or OS policy errors may prevent verified restoration. Check actual baseline and mark the PC Unverified until it is checked. |
| Application guidance and exams | Windows rechecks allowlisted paths, signatures and file digest. A dedicated exam WebView accepts approved HTTPS destinations and reports blocked top-level navigation. | Signature checks use cached trust. A permitted page can expose its own external content. No system-wide network, clipboard, process, hardware or AI isolation. Do not treat the exam window as a kiosk. |
| Logs | Signed agent mutation records include actor and operation ID. The local teacher journal and CSV are separate, unsigned views. | Independent row signatures cannot prove completeness or prevent file deletion. Export to an access-controlled school archive and apply retention. |
| Assessment records | Student status contains metadata only. The service owns admission, marking and retry. The teacher saves SQLite snapshots and PDFs before acknowledging. | Enrollment and account assignment determine who can start a test. Protect teacher backups and reports. Disable optional third-party notifications unless specifically approved. |
| Supply chain | No production key in source. Version-tag workflow checks builds, tests role setup and generates hashes. | Hashes cannot authenticate the publisher. Use an approved signing service and verify the final binaries before school rollout. |

## Recovery priorities

Stop the affected session, preserve student work, restore the prior policy, check the physical device and preserve only necessary evidence. If an authorization issue is suspected, suspend the affected teacher account and remove its public trust record. When a screen state is unknown, use local support. Never infer misconduct from a timeout. No automatic update, tamper attestation, protected boot or uninstall guarantee is provided.
