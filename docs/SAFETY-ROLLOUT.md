# Safety rollout and recovery

This branch is for a disposable lab first. Use matching controller and agent versions. Protocol 2 rejects older peers. No SQLite schema change. Save ACL-preserving, encrypted backups of the two ProgramData ClassroomGuard directories and the teacher's AppData ClassroomGuard profile before upgrading. Keep recovery credentials offline.

## Pairing on Windows

1. Install Teacher and Student with the same classroom passphrase on separate computers. Launch Teacher under the intended teacher account. If IT installed it under a different account, authorize that specific user to read the protected teacher key. Do not grant Users access.
2. Get the public file and independently verify its digest with the teacher in person.

```powershell
Get-FileHash "$env:APPDATA\ClassroomGuard\teacher.cer" -Algorithm SHA256
```

3. Transfer only teacher.cer to the student computer. From elevated PowerShell run the following command, replacing the placeholders. The school administrator chooses the role. Never share controller.identity, classroom.key or the agent PFX.

```powershell
& "$env:ProgramFiles\ClassroomGuard\Recovery\enroll-controller.ps1" -Certificate "D:\teacher.cer" -Fingerprint "<verified SHA256>" -Role Teacher
```

4. Import the student computer's device-enrollment.json into Settings on Teacher after checking the device identity. An announcement alone grants no access. Observer permits redacted status and ping. Teacher permits temporary sessions, help and test report collection. Administrator additionally permits permanent policy or test replacement and remote recovery. Use Revoke with the same public file to remove trust. Renew the controller before one year by enrolling a new identity and revoking the old one. Do not delete an existing identity during an active session.

## Release checklist

- Test a clean install and an upgrade in a lab. In the teacher and service configuration check migration from raw keys to DPAPI. Confirm the original pin still verifies after restart. Wrong account, wrong pin, missing certificate and an old client must fail.
- Select two PCs, exclude one, then change selection while a request is pending. Compare the operation IDs in daily signed-audit JSONL files with the local teacher activity. Each signature covers the original decoded body bytes, SHA-256 with RSA PKCS1. Missing rows or files require external log retention to detect.
- Verify the notice and countdown under a second monitor and after switching users. Confirm saved cover is distinct from visible cover. Stop the shell and check for stale evidence. With a visible cover stop the service, verify cover closes after ten seconds without a reply. Restart the service and check the previous screen, lesson and pause are released.
- With an unsaved sample document start a conflicting lesson. Require save and close or a failed preflight. No document process should be killed. The app filter reports conflicts. It cannot enforce a secure desktop.
- Drop the controller link during screen, lesson, pause and teacher permit sessions. Verify release after the configured lease plus one supervisor interval (default 90 + 5 seconds). Check OS policy against the prior baseline. Test a power cycle and a failed application step. Record baseline, result, OS and time to restore. Keep a device Unverified if any comparison is missing.
- Ubuntu and Windows run the same synthetic journal, clock and authenticated transport tests. Linux currently has no OS policy adapter to certify. Do not infer desktop enforcement from Core tests.

## Rollback

End sessions, disconnect the controller and inspect actual baseline restoration before downgrading. Stop the agent and restore the matching pre-upgrade binaries and ACL-preserving backup on the same machines and accounts. Keep new submissions, PDFs, audit records and SQLite data separately. Older builds cannot read protected keys or authenticate to protocol 2. A source revert alone cannot undo a credential migration.
