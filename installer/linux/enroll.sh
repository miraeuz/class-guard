#!/usr/bin/env bash
set -euo pipefail
[[ $EUID == 0 && $# == 3 ]] || { echo 'Usage: sudo enroll.sh teacher.cer VERIFIED_SHA256 Observer|Teacher|Administrator|Revoke';exit 2; }
case "$3" in Teacher|Administrator|Observer|Revoke) ;; *) exit 2;; esac
tmp=$(mktemp)
trap 'rm -f "$tmp"' EXIT
openssl x509 -inform DER -in "$1" -outform DER -out "$tmp"
read -r hash _ < <(sha256sum -- "$tmp")
[[ ${hash^^} == "${2^^}" ]] || { echo 'Fingerprint mismatch.' >&2;exit 1; }
for role in Observer Teacher Administrator; do
  rm -f "/etc/classroomguard/controllers/$role/${hash^^}.cer"
done
if [[ $3 != Revoke ]];then
  install -d -m 755 "/etc/classroomguard/controllers/$3"
  install -m 644 "$tmp" "/etc/classroomguard/controllers/$3/${hash^^}.cer"
fi
