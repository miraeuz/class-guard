#!/usr/bin/env bash
set -euo pipefail
umask 077
role='' code='' config=/etc/classroomguard home=/opt/classroomguard
service=classroomguard-agent.service
for arg in "$@"; do
  case "$arg" in
    --role=teacher|--role=student) role=${arg#*=} ;;
    --code=*) code=${arg#*=} ;;
    --code-stdin) IFS= read -r code ;;
    --uninstall) role=remove ;;
    --help) echo "sudo bash install.sh [--role=teacher|student] [--code-stdin | --code=...] [--uninstall]"; exit ;;
    *) echo "Invalid option. Use --help." >&2;exit 2 ;;
  esac
done
[[ $EUID == 0 && $(uname -m) == x86_64 ]] || { echo "Administrator access and x86_64 required." >&2;exit 2; }
if [[ -z $role ]]; then
  if [[ -f $config/role ]]; then role=$(cat "$config/role")
  else read -rp 'Install as Teacher or Student [teacher/student] ' role; role=${role,,};fi
fi
desktop=/usr/share/applications/classroomguard.desktop
autostart=/etc/xdg/autostart/classroomguard-student.desktop
unit=/etc/systemd/system/$service
if [[ $role == remove ]]; then
  [[ -f $config/role ]] || exit 0
  if [[ -f $unit ]]; then systemctl disable --now "$service"; rm -f "$unit";systemctl daemon-reload;fi
  rm -f "$desktop" "$autostart" "$config/role"
  rm -rf -- "$home"
  echo "Removed program files. Enrollment, operator records and logs retained."
  exit 0
fi
[[ $role == student || $role == teacher ]] || { echo "Choose teacher or student." >&2;exit 2; }
if [[ -e $home && ! -f $config/role ]]; then echo "Unknown existing installation. Inspect /opt/classroomguard first." >&2;exit 1;fi
if [[ -f $config/role && $(cat "$config/role") != "$role" ]];then
  echo "Remove the previous role before switching." >&2;exit 1
fi
install -d -m 755 "$config"
for d in /opt /usr/share/applications;do [[ -d $d ]] || install -d -m 755 "$d";done
work=$(mktemp -d /opt/.classroomguard-install.XXXXXXXX)
previous=0 switched=0 newkey=0
finish_install(){
  local rc=$?
  trap - EXIT
  set +e
  if ((rc != 0 && switched));then
    if [[ $role == student ]];then systemctl disable --now "$service";fi
    rm -rf -- "$home";rm -f "$desktop" "$autostart" "$unit"
    for item in "$desktop" "$autostart" "$unit";do
      [[ ! -f $work/$(basename "$item") ]] || cp -p "$work/$(basename "$item")" "$item"
    done
    if ((previous)); then
      mv "$work/old" "$home" || { echo "Previous installation retained at $work/old";exit 1; }
      if [[ $role == student ]];then systemctl daemon-reload;systemctl enable --now "$service";fi
    else rm -f "$config/role";fi
  fi
  if ((rc!=0 && newkey));then rm -f "$config/classroom.key";fi
  rm -rf -- "$work"
  exit "$rc"
}
trap finish_install EXIT
if [[ $role == student ]]; then
  [[ -d /run/systemd/system && -x /usr/bin/loginctl ]] || { echo "systemd with logind required." >&2;exit 1; }
  echo "Student messages and browser links are visible. Screen viewing is off."
  if [[ ! -s $config/classroom.key ]];then
    if [[ -z $code ]]; then read -rsp "Classroom passphrase: " code;echo;fi
    [[ ${#code} -ge 8 ]] || { echo 'Enter at least eight characters.' >&2;exit 1; }
    printf '%s' "$code" | python3 -c 'import sys,base64,hashlib; print(base64.b64encode(hashlib.pbkdf2_hmac("sha256",sys.stdin.buffer.read(),b"ClassroomGuard/classroom-key/v1",600000,32)).decode())' > "$work/key"
    install -m 600 "$work/key" "$config/classroom.key";newkey=1
  elif [[ -n $code ]]; then echo 'Using existing enrollment. Passphrase unchanged.';fi
  unset code
  install -d -m 755 "$config/controllers"
  [[ -d /etc/xdg/autostart ]] || install -d -m 755 /etc/xdg/autostart
fi
payload=$(awk '/^__CLASSROOMGUARD_PAYLOAD__$/ {print NR+1;exit}' "$0")
[[ -n $payload ]] || { echo "Run the packaged installer." >&2;exit 1; }
mkdir "$work/release"
tail -n +"$payload" "$0" | tar --no-same-owner -xzf - -C "$work/release" "$role"
some="$work/release/$role"
if [[ $role == student ]];then
  executable=shell/ClassroomGuard.StudentShell.Linux
  "$some/agent/ClassroomGuard.Agent.Linux" --check
else
  executable=admin/ClassroomGuard.Admin.Linux
fi
test -x "$some/$executable"
chmod -R go+rX "$some"
for item in "$desktop" "$autostart" "$unit"; do
  if [[ -f $item ]]; then cp -p "$item" "$work/";fi
done
if [[ -d $home ]];then
  if [[ $role == student ]];then systemctl stop "$service";fi
  mv "$home" "$work/old";previous=1
fi
switched=1
mv "$some" "$home"
printf '%s\n' "$role" >"$config/role"
cat > "$work/launcher" <<EOF
[Desktop Entry]
Type=Application
Name=ClassroomGuard ${role^}
Exec=$home/$executable
Terminal=false
Categories=Education;
EOF
install -m 644 "$work/launcher" "$desktop"
if [[ $role == student ]];then
  install -m 644 "$work/launcher" "$autostart"
  install -m 644 "$home/$service" "$unit"
  systemctl daemon-reload
  systemctl enable "$service"
  systemctl restart "$service"
  sleep 3
  systemctl is-active --quiet "$service"
  test -s /var/lib/classroomguard/device-enrollment.json
  echo "Enroll a verified teacher public certificate with $home/enroll.sh. Start the student app in the local desktop session."
fi
echo "ClassroomGuard ${role^} installed."
exit 0
__CLASSROOMGUARD_PAYLOAD__
