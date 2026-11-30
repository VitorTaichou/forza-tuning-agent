#!/usr/bin/env bash
# Updates the Forza Tuning Agent in the folder this script is in: downloads the archive of
# the latest release from GitHub, checks its SHA-256 against the published SHA256SUMS and
# replaces the files of this folder. It never uses sudo.
#
# The agent never runs this by itself. It only happens when you start this script.
set -euo pipefail

# Everything is inside a function, so that bash has read the whole file before the file
# is replaced by the new version.
main() {
  local repo="VitorTaichou/forza-tuning-agent"
  local asset="ForzaTuningAgent-linux-x64.tar.gz"
  local folder="ForzaTuningAgent-linux-x64"
  local binary="ForzaTuningAgent"
  local base="https://github.com/${repo}/releases/latest/download"
  local unit="forza-tuning-agent.service"
  local unit_file="${XDG_CONFIG_HOME:-${HOME}/.config}/systemd/user/${unit}"
  local here work
  here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"

  if [ "$(id -u)" -eq 0 ]; then
    echo "Run this script as your own user, not as root." >&2
    exit 1
  fi

  work="$(mktemp -d)"
  # shellcheck disable=SC2064
  trap "rm -rf '${work}'" EXIT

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

  echo "Forza Tuning Agent - update"
  echo "Folder: ${here}"
  echo "Downloading the latest release from github.com/${repo} ..."
  fetch "${base}/${asset}" "${work}/${asset}"
  fetch "${base}/SHA256SUMS" "${work}/SHA256SUMS"

  # --ignore-missing passes when the file is not listed at all, so require the entry too.
  if ! grep -q "  ${asset}\$" "${work}/SHA256SUMS" ||
    ! (cd "${work}" && sha256sum --check --ignore-missing --strict --status SHA256SUMS); then
    echo "The downloaded file does not match its published SHA-256. Nothing was changed." >&2
    exit 1
  fi
  echo "Checksum verified."

  tar -xzf "${work}/${asset}" -C "${work}"

  if cmp -s "${here}/${binary}" "${work}/${folder}/${binary}"; then
    echo "The agent is already up to date."
    exit 0
  fi

  local managed=false
  if [ -f "${unit_file}" ] && command -v systemctl >/dev/null 2>&1; then
    managed=true
    systemctl --user stop "${unit}" >/dev/null 2>&1 || true
  fi

  cp -f "${work}/${folder}"/* "${here}/"
  chmod 755 "${here}/${binary}" "${here}"/*.sh
  echo "Updated."

  # Set up as a service: let the new install.sh refresh it. Otherwise start it yourself.
  if [ "${managed}" = true ]; then
    bash "${here}/install.sh" >/dev/null
    echo "The agent is running again from ${here}"
  else
    echo "Start the agent again with ${here}/${binary}"
  fi
  exit 0
}

main "$@"
