#!/usr/bin/env bash
# Removes the Forza Tuning Agent of the current user. It never uses sudo.
set -euo pipefail

bin="${HOME}/.local/bin/forza-tuning-agent"
share_dir="${XDG_DATA_HOME:-${HOME}/.local/share}/forza-tuning-agent"
unit_dir="${XDG_CONFIG_HOME:-${HOME}/.config}/systemd/user"
unit="forza-tuning-agent.service"

echo "Forza Tuning Agent - uninstall"

if command -v systemctl >/dev/null 2>&1 && systemctl --user show-environment >/dev/null 2>&1; then
  systemctl --user disable --now "${unit}" >/dev/null 2>&1 || true
  rm -f "${unit_dir}/${unit}"
  systemctl --user daemon-reload
else
  pkill -u "$(id -u)" -f "^${bin}" >/dev/null 2>&1 || true
  rm -f "${unit_dir}/${unit}"
fi

rm -f "${bin}" "${HOME}/.local/bin/forza-tuning-agent.json"
rm -rf "${share_dir}"
echo "The agent was removed."
