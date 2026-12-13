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
openssl rand -hex 24 | sudo /usr/sbin/classroomguard-setup --role=student --code-stdin
test -x /opt/classroomguard/shell/ClassroomGuard.StudentShell.Linux
test ! -e /opt/classroomguard/admin
sudo test -s /var/lib/classroomguard/device-enrollment.json
test "$(sudo stat -c %a /etc/classroomguard/classroom.key)" = 600
sudo systemctl is-active classroomguard-agent.service
before=$(sudo sha256sum /var/lib/classroomguard/device-enrollment.json)
sudo /usr/sbin/classroomguard-setup --role=student
test "$before" = "$(sudo sha256sum /var/lib/classroomguard/device-enrollment.json)"
sudo dpkg --remove classroomguard
test ! -d /opt/classroomguard
sudo test -s /etc/classroomguard/classroom.key
