#!/bin/sh
# Builds libSDL3.so.0 for the Linux x64 release (it ships beside the program, loaded before the system's SDL3) from SDL's source, in an
# Ubuntu 22.04 container, after Darklands Restoration's tools/linux/build_sdl3.sh (the same author's, GPL-3; rewrite/PROVENANCE.md).
# package.ps1 runs it when the build folder has no libSDL3.so.0 yet (Docker needed); by hand, from rewrite/:
#   docker run --rm -v "$PWD:/src:ro" -v "<out folder>:/out" ubuntu:22.04 sh /src/packaging/build_sdl3.sh /out
# The SDL source is the one the Windows SDL3.dll is built from: ppy.SDL3-CS 2026.1002.1 (WW.Host.Sdl.csproj) builds SDL 3.5.0 from its
# External/SDL submodule, libsdl-org/SDL commit ea7a2dab (2026-10-01; SDL has no release-3.5.0 tag). Change COMMIT and SHA256 together
# when ppy.SDL3-CS moves to another SDL (the commit is the submodule's at the package's commit, ppy.sdl3-cs.nuspec's repository line), then
# THIRD-PARTY-NOTICES.md. The library is a build output: the repository holds no binary files (NoGameBytesTests).
# Built on Ubuntu 22.04 (glibc 2.35) so it loads on Ubuntu 22.04 and later, Debian 12 and later and SteamOS; SDL opens its video and sound
# back ends (X11, Wayland, PipeWire, PulseAudio, ALSA, Vulkan) at run time, so a system needs only the ones it uses.
set -eu
COMMIT=ea7a2dabfd1ab6b0a5720568ffd207f5825e47f1
SHA256=fbda1736121eee66a27a2efa959fe9fd98ddda704a125326b9a64fd610d2a131
OUT=${1:?usage: build_sdl3.sh <out folder>}
mkdir -p "$OUT"
OUT=$(cd "$OUT" && pwd)

export DEBIAN_FRONTEND=noninteractive
apt-get update -qq
apt-get install -y -qq --no-install-recommends ca-certificates curl build-essential cmake ninja-build pkg-config \
  libasound2-dev libpulse-dev libpipewire-0.3-dev libx11-dev libxext-dev libxrandr-dev libxcursor-dev libxfixes-dev \
  libxi-dev libxss-dev libxtst-dev libxkbcommon-dev libwayland-dev wayland-protocols libdecor-0-dev libdrm-dev libgbm-dev \
  libegl1-mesa-dev libgl1-mesa-dev libgles2-mesa-dev libdbus-1-dev libudev-dev libibus-1.0-dev >/dev/null

WORK=$(mktemp -d)
cd "$WORK"
# GitHub's archive of the commit; its SHA-256 is checked (GitHub keeps an archive's bytes stable; if it ever changes, check the commit and the new hash)
curl -fsSL -o sdl.tar.gz "https://github.com/libsdl-org/SDL/archive/$COMMIT.tar.gz"
echo "$SHA256  sdl.tar.gz" | sha256sum -c -
tar -xzf sdl.tar.gz
cmake -S "SDL-$COMMIT" -B build -G Ninja -DCMAKE_BUILD_TYPE=Release -DSDL_SHARED=ON -DSDL_STATIC=OFF -DSDL_TESTS=OFF \
  -DSDL_EXAMPLES=OFF -DSDL_INSTALL=OFF -DSDL_RPATH=OFF -DSDL_VULKAN=ON
cmake --build build
# the soname file itself, not the symlink chain; stripped of its symbols for debugging only
cp -L build/libSDL3.so.0 "$OUT/libSDL3.so.0"
strip --strip-unneeded "$OUT/libSDL3.so.0"
chmod 0755 "$OUT/libSDL3.so.0"
sha256sum "$OUT/libSDL3.so.0"
# the newest glibc symbol it needs (the oldest system it loads on), and that it is SDL 3.5.0
objdump -T "$OUT/libSDL3.so.0" | grep -o 'GLIBC_[0-9.]*' | sort -t. -k2,2n -k3,3n -u | tail -1
printf '%s\n' "SDL 3.5.0, libsdl-org/SDL $COMMIT, built on Ubuntu 22.04" > "$OUT/libSDL3.so.0.txt"
