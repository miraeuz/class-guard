# Installation and IT deployment

Trial builds are unsigned. Test on isolated school-owned devices with synthetic records. Preserve ACLs in an encrypted backup of ProgramData and each teacher's AppData before migrating. Do not distribute classroom secrets through source control, chat, build logs or screenshots. Tell students what is active. This build has no screen stream.

## Windows 10 or 11 x64

Run ClassroomGuard-Setup.exe as administrator. Inno Setup retains the existing role selector, application ID and upgrade path. It uses the self-contained .NET 8 payloads. The WebView2 bootstrapper may need internet access. In offline labs provision the Evergreen Runtime beforehand. Choose the same classroom passphrase on both endpoints. A passphrase is long-lived key material, not a one-time pairing PIN.

1. On Teacher, launch the console as the intended non-administrator. Go to Qurilmalar. Verify the displayed certificate fingerprint independently. The public certificate is in the teacher's roaming ClassroomGuard profile. Do not distribute controller.identity.
2. On Student, choose a dedicated standard account. For existing accounts, leave the two Windows password fields empty. Interactive setup can create one new standard account with a separate 12–127 character Windows password. Supply a different recovery password of at least 12 characters. Silent setup requires a pre-provisioned local account. Existing credentials are preserved. Review accounts created by older builds for blank passwords and secure them in Windows before use. Check the student can sign in.
3. Enroll the teacher public certificate with the [administrator procedure](SAFETY-ROLLOUT.md). Transfer the student public device-enrollment.json to Teacher. In Sozlamalar import it only after checking its SHA-256 device pin. Configure a 30–300 second timeout. Check status from Qurilmalar before attempting any restriction. Administrator is needed to replace permanent policies and test assignments.
4. Windows firewall rules cover local-subnet TCP 8787 on the student and UDP 8788 on the teacher on private/domain profiles. A UDP announcement is just a candidate. Never forward the management service from the internet.

For a disposable lab, use placeholders as follows. Quote arguments containing spaces.

```powershell
.\ClassroomGuard-Setup.exe /VERYSILENT /NORESTART /ROLE=teacher /CODE="<classroom-passphrase>"
.\ClassroomGuard-Setup.exe /VERYSILENT /NORESTART /ROLE=student /CODE="<classroom-passphrase>" /TEACHERPASS="<separate-recovery-password>" /STUDENTUSER="<standard-account>"
```

**Credential exposure risk**. Command-line arguments can be recorded in telemetry and process listings. Prefer the interactive wizard. Do not put passwords into a GPO, Intune detection rule or public package. The previous /TYPE and /CLASSPASS options remain available. Do not combine conflicting selectors. Use a protected deployment system and a separate administrative certificate enrollment task. No MSI is included. For an Intune Win32 package detect the Teacher Admin executable or the Student ClassroomGuardAgent service and shell file, then verify the installed version. A service alone does not verify the interactive session. For GPO stage the installer with computer policy, arrange administrator configuration and test in a separate organizational unit.

Remove via Windows Installed Apps with administrator credentials. Test emergency recovery on a lab machine before deployment. Do not assume the teacher credential blocks removal by local administrators. A failed Windows setup can leave service files or accounts behind. Preserve data, review ProgramData setup errors, use the recovery scripts and restore a complete backup if necessary. Switch roles by first uninstalling the previous role.

For signing, keep a code-signing key in a protected Windows store or hardware token. Use scripts/sign-release.ps1 for the staged payload. Compile Setup against the signed payload, sign the final installer, verify it, then regenerate the checksums. Never commit a PFX or distribute the signing key.

```powershell
signtool sign /sha1 "<certificate-thumbprint>" /fd SHA256 /tr "<timestamp-server>" /td SHA256 dist\ClassroomGuard-Setup.exe
signtool verify /pa /v dist\ClassroomGuard-Setup.exe
Get-FileHash dist\ClassroomGuard-Setup.exe -Algorithm SHA256
```

## Linux x86-64

Use a graphical Debian or Ubuntu host with systemd 247+, logind, Python 3, openssl, X11 or XWayland, xdg-utils, ICU and fontconfig. Use one installation format. Both carry two compressed payloads. Only the selected application components are activated and extracted into /opt/classroomguard. The Debian package keeps its setup archive for updates.

```bash
sudo apt install ./classroomguard_1.3.0_amd64.deb
# Only when the package did not prompt or automatically upgrade an existing role
sudo classroomguard-setup --role=teacher
# On the separate Student PC with the package installed
sudo classroomguard-setup --role=student
```

For the alternative standalone installation use the **built** install.sh from the Linux artifacts. The repository contains the header without application binaries.

```bash
sudo bash install.sh --role=teacher
# Separate Student PC with a protected passphrase supplied on stdin
sudo bash install.sh --role=student --code-stdin < /root/classroom-passphrase
```

Run the input redirection from a root shell with a root-only single-line passphrase file. The interactive prompt and --code= option are also supported. On Linux Teacher, enter the classroom passphrase in the desktop app and choose a distinct personal passphrase to unlock the signing identity. The teacher passphrase is never persisted by the Linux installer. Protect the teacher profile directory with mode 0700. Transfer only the public certificate shown there.

```bash
sudo /opt/classroomguard/enroll.sh /media/teacher.cer '<independently-verified-sha256>' Teacher
sudo systemctl status classroomguard-agent
sudo cat /var/lib/classroomguard/device-enrollment.json
```

Allow TCP 8787 only from authorized teacher addresses in the school's firewall. Allow UDP 8788 on the teacher LAN if using discovery. No Linux firewall changes are made by setup. Open the Student desktop application or sign in again. The student app uses the local active seat. It must remain open for resource delivery. In Linux Teacher enter the enrolled IPv4, machine ID, pin and label separated by vertical bars. Click Tekshirish, select the verified PC and send a sample message. The Linux teacher roster is currently session-only.

Repeat installation with the same role for an upgrade. The installer keeps the existing classroom key and device identity. It attempts to restore prior payloads and launchers after an activation failure. Keep backups of /etc/classroomguard, /var/lib/classroomguard and operator profiles. If you use the Debian package remove it with sudo apt remove classroomguard. For the standalone installation run sudo bash install.sh --uninstall. Enrollment and audit files are retained for authorized recovery. Follow school retention procedures for secure disposal.

## Troubleshooting

| Symptom | Check first | Recovery |
|---|---|---|
| No student devices | Correct VLAN, firewall profile and discovery port | Check that the service is running, then refresh |
| Unverified | Agent version, controller role, pin, certificate expiry and time | Recheck both public fingerprints. Never disable certificate verification |
| Saved cover, no display | Active desktop and current student shell | Stop the session and verify the cover has actually closed |
| Link expired or unsupported | Current enrolled session, browser and policy | Recheck the device before intentionally sending a new operation |
| Web exam cannot load | WebView2 and approved dependencies | Check the exact HTTPS resource with the URL tester. Do not blanket-allow domains |
| Missing PDF | Pending result count and teacher profile write access | Restore access, reconnect, verify submission ID before deleting any record |
| Linux service failed | systemctl status and journalctl -u classroomguard-agent | Check systemd credentials, student login and root-owned config. Share only redacted diagnostics |
