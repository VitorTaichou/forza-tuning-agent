#!/usr/bin/env bash
# Updates the Forza Tuning Agent to the latest release: downloads the release archive
# from GitHub, checks its SHA-256 against the published SHA256SUMS, and runs the
# install.sh that comes inside it. It never uses sudo.
#
# The agent never runs this by itself. It only happens when you start this script.
set -euo pipefail

repo="VitorTaichou/forza-tuning-agent"
asset="ForzaTuningAgent-linux-x64.tar.gz"
folder="ForzaTuningAgent-linux-x64"
base="https://github.com/${repo}/releases/latest/download"
installed="${HOME}/.local/bin/forza-tuning-agent"

if [ "$(id -u)" -eq 0 ]; then
  echo "Run this script as your own user, not as root." >&2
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

echo "Forza Tuning Agent - update"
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

if [ -f "${installed}" ] && cmp -s "${installed}" "${work}/${folder}/ForzaTuningAgent"; then
  echo "The agent is already up to date."
  exit 0
fi

bash "${work}/${folder}/install.sh"
