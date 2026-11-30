#!/usr/bin/env bash
# Sets the Forza Tuning Agent up to run from the folder this script is in (experimental on
# Linux). The agent is portable: nothing is copied anywhere. This script only registers a
# systemd user service that runs the binary of this folder, and starts it:
#   ~/.config/systemd/user/forza-tuning-agent.service
# It downloads nothing and never uses sudo.
set -euo pipefail

binary="ForzaTuningAgent"
unit_dir="${XDG_CONFIG_HOME:-${HOME}/.config}/systemd/user"
unit="forza-tuning-agent.service"
here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"

if [ "$(id -u)" -eq 0 ]; then
  echo "Run this script as your own user, not as root." >&2
  exit 1
fi
if [ "$(uname -m)" != "x86_64" ]; then
  echo "Only x86_64 is supported." >&2
  exit 1
fi

echo "Forza Tuning Agent - set up in this folder"

if [ ! -f "${here}/${binary}" ]; then
  echo "${binary} was not found next to this script." >&2
  echo "Extract the whole archive first, then run install.sh from the extracted folder." >&2
  exit 1
fi

tmp="${TMPDIR:-/tmp}"
case "${here}/" in
  "${tmp%/}"/*)
    echo "This folder is inside the temporary folder, which gets cleaned up: ${here}" >&2
    echo "Move the whole folder to where you want to keep the agent and run install.sh from there." >&2
    exit 1
    ;;
esac
case "${here}" in
  *'"'* | *'\'* | *$'\n'*)
    echo "This folder has a quote, a backslash or a line break in its path: ${here}" >&2
    echo "Move it to a folder with a simpler path and run install.sh from there." >&2
    exit 1
    ;;
esac

chmod 755 "${here}/${binary}"

if ! command -v systemctl >/dev/null 2>&1 || ! systemctl --user show-environment >/dev/null 2>&1; then
  echo "systemd user services are not available here: start the agent yourself with"
  echo "  ${here}/${binary}"
  exit 0
fi

systemctl --user stop "${unit}" >/dev/null 2>&1 || true

mkdir -p "${unit_dir}"
# In a unit file a percent sign is written twice.
cat > "${unit_dir}/${unit}" <<UNIT
[Unit]
Description=Forza Tuning Agent (Forza Horizon telemetry relay on 127.0.0.1)

[Service]
ExecStart="${here//%/%%}/${binary}"
Restart=on-failure
RestartSec=5
NoNewPrivileges=true

[Install]
WantedBy=default.target
UNIT
systemctl --user daemon-reload
systemctl --user enable --now "${unit}"

# Version 0.1.1 was not portable and kept a copy in these places.
old_bin="${HOME}/.local/bin/forza-tuning-agent"
old_share="${XDG_DATA_HOME:-${HOME}/.local/share}/forza-tuning-agent"
if [ "${old_bin}" != "${here}/${binary}" ]; then
  rm -f "${old_bin}"
fi
if [ "${old_share}" != "${here}" ]; then
  rm -rf "${old_share}"
fi

echo "Done. The agent is running as the user service ${unit}."
echo
echo "  Where:  ${here}"
echo "          The agent runs from this folder. Nothing was copied anywhere else."
echo "          Keep the folder. If you move it, run install.sh again from the new place."
echo "  Log:    journalctl --user -u ${unit}"
echo "  Later:  ./update.sh and ./uninstall.sh in this folder."
echo
echo "Next: in the game, turn Data Out on with IP 127.0.0.1 and port 9999,"
echo "then open https://forza-tuning.vercel.app and go to Telemetry."
