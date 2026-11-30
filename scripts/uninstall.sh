#!/usr/bin/env bash
# Stops using the Forza Tuning Agent: stops it and removes its systemd user service.
# The agent is portable, so this folder is all there is left: delete it to remove the
# agent completely. It never uses sudo.
set -euo pipefail

binary="ForzaTuningAgent"
unit_dir="${XDG_CONFIG_HOME:-${HOME}/.config}/systemd/user"
unit="forza-tuning-agent.service"
here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"

echo "Forza Tuning Agent - uninstall"

if command -v systemctl >/dev/null 2>&1 && systemctl --user show-environment >/dev/null 2>&1; then
  systemctl --user disable --now "${unit}" >/dev/null 2>&1 || true
  rm -f "${unit_dir}/${unit}"
  systemctl --user daemon-reload
else
  pkill -u "$(id -u)" -f "^${here}/${binary}" >/dev/null 2>&1 || true
  rm -f "${unit_dir}/${unit}"
fi

echo "The agent was stopped and no longer starts with your session."
echo "To remove it completely, delete this folder: ${here}"
