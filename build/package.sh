#!/usr/bin/env bash
# Assembles the release files from the two published binaries:
#
#   ForzaTuningAgent-win-x64.zip        the program and its .bat scripts, in one folder
#   ForzaTuningAgent-linux-x64.tar.gz   the program and its .sh scripts, in one folder
#   SHA256SUMS                          of the two archives; update.bat and update.sh check it
#
# Usage: build/package.sh <publish dir> <output dir>
# <publish dir> holds win-x64/ForzaTuningAgent.exe and linux-x64/ForzaTuningAgent.
set -euo pipefail

publish="$(cd "${1:?publish dir}" && pwd)"
mkdir -p "${2:?output dir}"
out="$(cd "$2" && pwd)"
root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
work="$(mktemp -d)"
trap 'rm -rf "${work}"' EXIT

win="ForzaTuningAgent-win-x64"
linux="ForzaTuningAgent-linux-x64"

mkdir "${work}/${win}" "${work}/${linux}"

cp "${publish}/win-x64/ForzaTuningAgent.exe" "${work}/${win}/"
cp "${root}"/scripts/*.bat "${work}/${win}/"
# Windows line endings, whatever the checkout produced: cmd.exe needs them in .bat files.
sed -i 's/\r$//; s/$/\r/' "${work}/${win}"/*.bat
printf '%s\r\n' \
  'Forza Tuning Agent' \
  '' \
  'Run install.bat. It needs no administrator rights.' \
  'Afterwards you can delete this folder: to update or remove the agent,' \
  'search the Start menu for "Forza Tuning Agent".' \
  '' \
  'enable-loopback.bat is only for the Microsoft Store / Xbox app version of the game.' \
  '' \
  'More: https://github.com/VitorTaichou/forza-tuning-agent' \
  > "${work}/${win}/README.txt"

cp "${publish}/linux-x64/ForzaTuningAgent" "${work}/${linux}/"
cp "${root}"/scripts/*.sh "${work}/${linux}/"
sed -i 's/\r$//' "${work}/${linux}"/*.sh
chmod 755 "${work}/${linux}/ForzaTuningAgent" "${work}/${linux}"/*.sh
printf '%s\n' \
  'Forza Tuning Agent' \
  '' \
  'Run ./install.sh as your own user. It never uses sudo.' \
  'Afterwards you can delete this folder.' \
  '' \
  'More: https://github.com/VitorTaichou/forza-tuning-agent' \
  > "${work}/${linux}/README.txt"

rm -f "${out}/${win}.zip" "${out}/${linux}.tar.gz" "${out}/SHA256SUMS"
(cd "${work}" && zip -q -r -X "${out}/${win}.zip" "${win}")
tar -czf "${out}/${linux}.tar.gz" -C "${work}" "${linux}"
(cd "${out}" && sha256sum "${win}.zip" "${linux}.tar.gz" | sed 's/ \*/  /' > SHA256SUMS)

ls -l "${out}"
cat "${out}/SHA256SUMS"
