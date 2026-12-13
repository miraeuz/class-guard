#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
version=${VERSION:-1.3.0}
[[ $version =~ ^[0-9]+\.[0-9]+\.[0-9]+$ ]] || exit 2
out=${CG_OUT:-"$PWD/dist/linux"}
mkdir -p "$out"
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
bundle=$work/package
payload=$work/payload
mkdir -p "$bundle/DEBIAN" "$bundle/usr/lib/classroomguard" "$bundle/usr/sbin"
publish_role(){
  local args=(-c Release -o "$payload/$2" -m:1 -p:UseSharedCompilation=false)
  if [[ ${CG_LOCAL_FDD:-0} == 1 ]];then args+=(--no-build --no-restore)
  else args+=(-r linux-x64 --self-contained true);fi
  dotnet publish "src/$1.Linux" "${args[@]}"
}
publish_role Admin teacher/admin
publish_role Agent student/agent
publish_role StudentShell student/shell
cp installer/linux/{classroomguard-agent.service,enroll.sh} "$payload/student/"
chmod 755 "$payload/student/enroll.sh"
cp installer/linux/install.sh "$out/install.sh"
tar -C "$payload" -czf - teacher student >>"$out/install.sh"
chmod 755 "$out/install.sh"
install -m 755 "$out/install.sh" "$bundle/usr/lib/classroomguard/install.sh"
ln -s ../lib/classroomguard/install.sh "$bundle/usr/sbin/classroomguard-setup"
cat >"$bundle/DEBIAN/control" <<EOF
Package: classroomguard
Version: $version
Architecture: amd64
Maintainer: Muhammadiev Jahongirxon <classroomguard@example.invalid>
Section: education
Priority: optional
Depends: bash, python3, systemd (>= 247), openssl, xdg-utils, libicu-dev, libfontconfig1, libx11-6, libice6, libsm6, libxext6, libxrender1, libxrandr2, libxi6, libxcursor1
Description: ClassroomGuard teacher or student setup
 One installer for the selected classroom role. Run classroomguard-setup to configure.
EOF
cat >"$bundle/DEBIAN/postinst" <<'POST'
#!/bin/bash
set -e
if [[ -s /etc/classroomguard/role || -t 0 ]]; then
  /usr/sbin/classroomguard-setup
else
  echo 'Run sudo classroomguard-setup --role=teacher or --role=student --code-stdin to finish enrollment.'
fi
POST
cat >"$bundle/DEBIAN/prerm" <<'PRE'
#!/bin/bash
if [[ $1 == remove && -f /etc/classroomguard/role ]];then
  /usr/sbin/classroomguard-setup --uninstall
fi
PRE
chmod 755 "$bundle"/DEBIAN/{postinst,prerm}
dpkg-deb -Znone --root-owner-group --build "$bundle" "$out/classroomguard_${version}_amd64.deb"
"$out/install.sh" --help
dpkg-deb --info "$out/classroomguard_${version}_amd64.deb"
offset=$(awk '/^__CLASSROOMGUARD_PAYLOAD__$/ {print NR+1;exit}' "$out/install.sh")
tail -n +"$offset" "$out/install.sh" | tar -tzf - >"$work/contents"
for expected in teacher/admin/ClassroomGuard.Admin.Linux student/shell/ClassroomGuard.StudentShell.Linux student/agent/ClassroomGuard.Agent.Linux; do
  grep -Fx "$expected" "$work/contents"
done
