#!/usr/bin/env bash
# Installs the Forza Tuning Agent for the current user (experimental on Linux).
# It never uses sudo and writes only to:
#   ~/.local/bin/forza-tuning-agent                        the program
#   ~/.config/systemd/user/forza-tuning-agent.service      start with the session
#
# If ForzaTuningAgent-linux-x64 is next to this script, that file is installed.
# Otherwise the latest release is downloaded from GitHub and its SHA-256 is checked.
set -euo pipefail

repo="VitorTaichou/forza-tuning-agent"
asset="ForzaTuningAgent-linux-x64"
base="https://github.com/${repo}/releases/latest/download"
bin_dir="${HOME}/.local/bin"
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

work="$(mktemp -d)"
trap 'rm -rf "${work}"' EXIT

fetch() {
  if command -v curl >/dev/null 2>&1; then
    curl --fail --silent --show-error --location --proto '=https' --tlsv1.2 -o "$2" "$1"
  elif command -v wget >/dev/null 2>&1; then
    wget --quiet --https-only -O "$2" "$1"
  else
    echo "curl or wget is required to download the release." >&2
    return 1
  fi
}

echo "Forza Tuning Agent - install"

if [ -f "${source_dir}/${asset}" ]; then
  echo "Using the ${asset} found next to this script."
  cp "${source_dir}/${asset}" "${work}/${asset}"
  if [ -f "${source_dir}/SHA256SUMS" ]; then
    cp "${source_dir}/SHA256SUMS" "${work}/SHA256SUMS"
  fi
else
  echo "Downloading the latest release from github.com/${repo} ..."
  fetch "${base}/${asset}" "${work}/${asset}"
  fetch "${base}/SHA256SUMS" "${work}/SHA256SUMS"
fi

if [ -f "${work}/SHA256SUMS" ]; then
  (cd "${work}" && sha256sum --check --ignore-missing --strict --status SHA256SUMS) || {
    echo "The file does not match its published SHA-256. Nothing was installed." >&2
    exit 1
  }
  # --ignore-missing passes when the file is not listed at all, so require the entry.
  grep -q "  ${asset}\$" "${work}/SHA256SUMS" || {
    echo "SHA256SUMS has no entry for ${asset}. Nothing was installed." >&2
    exit 1
  }
  echo "Checksum verified."
else
  echo "No SHA256SUMS next to the script: the checksum was not verified."
fi

has_systemd=false
if command -v systemctl >/dev/null 2>&1 && systemctl --user show-environment >/dev/null 2>&1; then
  has_systemd=true
fi

if [ "${has_systemd}" = true ]; then
  systemctl --user stop "${unit}" >/dev/null 2>&1 || true
fi

mkdir -p "${bin_dir}"
install -m 755 "${work}/${asset}" "${bin_dir}/forza-tuning-agent"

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

echo
echo "Next: in the game, turn Data Out on with IP 127.0.0.1 and port 9999,"
echo "then open https://forza-tuning.vercel.app and go to Telemetry."
