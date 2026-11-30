#!/usr/bin/env bash
# Installs the Forza Tuning Agent for the current user (experimental on Linux), from the
# files extracted from the release archive. It downloads nothing and never uses sudo.
# It writes only to:
#   ~/.local/bin/forza-tuning-agent                        the program
#   ~/.local/share/forza-tuning-agent/                     update.sh and uninstall.sh
#   ~/.config/systemd/user/forza-tuning-agent.service      start with the session
set -euo pipefail

binary="ForzaTuningAgent"
bin_dir="${HOME}/.local/bin"
share_dir="${XDG_DATA_HOME:-${HOME}/.local/share}/forza-tuning-agent"
unit_dir="${XDG_CONFIG_HOME:-${HOME}/.config}/systemd/user"
unit="forza-tuning-agent.service"
source_dir="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"

if [ "$(id -u)" -eq 0 ]; then
  echo "Run this script as your own user, not as root." >&2
  exit 1
fi
if [ "$(uname -m)" != "x86_64" ]; then
  echo "Only x86_64 is supported." >&2
  exit 1
fi

echo "Forza Tuning Agent - install"

if [ ! -f "${source_dir}/${binary}" ]; then
  echo "${binary} was not found next to this script." >&2
  echo "Extract the whole archive first, then run install.sh from the extracted folder." >&2
  exit 1
fi

has_systemd=false
if command -v systemctl >/dev/null 2>&1 && systemctl --user show-environment >/dev/null 2>&1; then
  has_systemd=true
fi

if [ "${has_systemd}" = true ]; then
  systemctl --user stop "${unit}" >/dev/null 2>&1 || true
fi

mkdir -p "${bin_dir}"
install -m 755 "${source_dir}/${binary}" "${bin_dir}/forza-tuning-agent"

# Kept with the program, so that it can be updated or removed without the archive.
mkdir -p "${share_dir}"
for script in update.sh uninstall.sh; do
  if [ -f "${source_dir}/${script}" ]; then
    install -m 755 "${source_dir}/${script}" "${share_dir}/${script}"
  fi
done

if [ "${has_systemd}" = true ]; then
  mkdir -p "${unit_dir}"
  cat > "${unit_dir}/${unit}" <<'UNIT'
[Unit]
Description=Forza Tuning Agent (Forza Horizon telemetry relay on 127.0.0.1)

[Service]
ExecStart=%h/.local/bin/forza-tuning-agent
Restart=on-failure
RestartSec=5
NoNewPrivileges=true

[Install]
WantedBy=default.target
UNIT
  systemctl --user daemon-reload
  systemctl --user enable --now "${unit}"
  echo "Installed in ${bin_dir}/forza-tuning-agent and started as the user service ${unit}."
  echo "Log: journalctl --user -u ${unit}"
else
  echo "Installed in ${bin_dir}/forza-tuning-agent."
  echo "systemd user services are not available here: start the agent yourself."
fi

echo "To update or remove it later: ${share_dir}/update.sh and ${share_dir}/uninstall.sh"
echo
echo "Next: in the game, turn Data Out on with IP 127.0.0.1 and port 9999,"
echo "then open https://forza-tuning.vercel.app and go to Telemetry."
