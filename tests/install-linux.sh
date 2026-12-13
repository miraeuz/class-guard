#!/usr/bin/env bash
# Disposable GitHub hosted Ubuntu runners only.
set -euo pipefail
[[ ${GITHUB_ACTIONS:-} == true && ${RUNNER_ENVIRONMENT:-} == github-hosted ]]
[[ ! -e /opt/classroomguard && ! -e /etc/classroomguard && ! -e /var/lib/classroomguard ]]
cd dist/linux
sudo bash install.sh --role=teacher
test -x /opt/classroomguard/admin/ClassroomGuard.Admin.Linux
test ! -e /opt/classroomguard/agent
sudo bash install.sh --uninstall
sudo apt-get install -y ./classroomguard_*_amd64.deb </dev/null
export CG_SAMPLE_PASSPHRASE=$(openssl rand -hex 24)
printf '%s\n' "$CG_SAMPLE_PASSPHRASE" | sudo /usr/sbin/classroomguard-setup --role=student --code-stdin
test -x /opt/classroomguard/shell/ClassroomGuard.StudentShell.Linux
test ! -e /opt/classroomguard/admin
sudo test -s /var/lib/classroomguard/device-enrollment.json
test "$(sudo stat -c %a /etc/classroomguard/classroom.key)" = 600
sudo systemctl is-active classroomguard-agent.service
profile=$(mktemp -d)
trap 'rm -rf -- "$profile"' EXIT
sudo cat /var/lib/classroomguard/device-enrollment.json > "$profile/device.json"
probe(){
  dotnet run --project ../../tests/ClassroomGuard.Tests -c Release -- --linux-service-check "$1" "$profile"
}
probe issue
digest=$(sha256sum "$profile/teacher.cer" | cut -d ' ' -f1)
sudo /opt/classroomguard/enroll.sh "$profile/teacher.cer" "$digest" Teacher
probe status
before=$(sudo sha256sum /var/lib/classroomguard/device-enrollment.json)
sudo /usr/sbin/classroomguard-setup --role=student
test "$before" = "$(sudo sha256sum /var/lib/classroomguard/device-enrollment.json)"
probe status
sudo /opt/classroomguard/enroll.sh "$profile/teacher.cer" "$digest" Revoke
probe revoked
unset CG_SAMPLE_PASSPHRASE
sudo dpkg --remove classroomguard
test ! -d /opt/classroomguard
sudo test -s /etc/classroomguard/classroom.key
