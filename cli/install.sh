#!/bin/sh
# Installs the Yuzuy CLI on Linux or macOS:
#   curl -fsSL https://github.com/chelomama-dev/yuzuy/releases/download/cli-v<version>/install.sh | sh
# YUZUY_INSTALL_DIR changes where (default: ~/.local/bin).
# The release workflow replaces the version below, so the script and the binary it installs always match.
set -eu

version='@VERSION@'
base="${YUZUY_DOWNLOAD_BASE:-https://github.com/chelomama-dev/yuzuy/releases/download/cli-v$version}"
install_dir="${YUZUY_INSTALL_DIR:-$HOME/.local/bin}"

fail() {
  echo "yuzuy: $1" >&2
  exit 1
}

# Everything is in a function, so a download cut in half runs nothing.
main() {
  case "$(uname -s)" in
    Linux) os=linux ;;
    Darwin) os=osx ;;
    *) fail "there is no build for $(uname -s). On Windows, download the .zip from the releases page." ;;
  esac
  case "$(uname -m)" in
    x86_64 | amd64) arch=x64 ;;
    arm64 | aarch64) arch=arm64 ;;
    *) fail "there is no build for $(uname -m)." ;;
  esac
  if [ "$os" = linux ] && ldd --version 2>&1 | grep -qi musl; then
    fail "Alpine and other musl systems are not supported."
  fi

  archive="yuzuy-$os-$arch.tar.gz"
  tmp=$(mktemp -d)
  trap 'rm -rf "$tmp"' EXIT
  curl -fsSL "$base/$archive" -o "$tmp/$archive" || fail "could not download $base/$archive"
  curl -fsSL "$base/SHA256SUMS" -o "$tmp/SHA256SUMS" || fail "could not download the checksums"

  expected=$(awk -v file="$archive" '$2 == file { print $1 }' "$tmp/SHA256SUMS")
  if command -v sha256sum >/dev/null; then
    actual=$(sha256sum "$tmp/$archive" | cut -d ' ' -f 1)
  else
    actual=$(shasum -a 256 "$tmp/$archive" | cut -d ' ' -f 1)
  fi
  [ -n "$expected" ] && [ "$expected" = "$actual" ] || fail "the checksum of $archive does not match"

  tar -xzf "$tmp/$archive" -C "$tmp" yuzuy
  mkdir -p "$install_dir"
  # Moved, not copied over: replacing a running binary in place fails.
  mv -f "$tmp/yuzuy" "$install_dir/.yuzuy.new"
  mv -f "$install_dir/.yuzuy.new" "$install_dir/yuzuy"
  echo "Installed yuzuy $version in $install_dir"
  case ":$PATH:" in
    *":$install_dir:"*) ;;
    *) echo "Add it to your PATH: export PATH=\"$install_dir:\$PATH\"" ;;
  esac
}

main
