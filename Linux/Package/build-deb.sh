#!/bin/bash
# Build KillerScan natively and pack it as killerscan_<version>_amd64.deb, which installs it in /opt/KillerScan.
#   Linux/Package/build-deb.sh <output folder>
# Run it on 64-bit Linux with the .NET 10 SDK, clang, binutils and python3. The package asks for the newest glibc
# version the app uses. Building on a newer system can raise that; Linux/OlderGlibc.c keeps it at what Ubuntu 22.04
# and Debian 12 have, and test-deb.sh refuses a package that needs more.
# It runs no scripts on install or removal; dpkg's own triggers pick up the menu entry and icon.
set -euo pipefail
output=$(realpath -m "${1:?Give the folder for the package.}")
source=$(realpath "$(dirname "$0")/../..")
dotnet=$(command -v dotnet || echo "$HOME/.dotnet/dotnet")
version=$(grep -oP '(?<=<Version>)\d+\.\d+\.\d+(?=</Version>)' "$source/Linux/KillerScan.Linux.csproj")
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
umask 022

python3 "$source/Linux/translate.py" > "$work/translate.log" || { cat "$work/translate.log" >&2; exit 1; }
"$dotnet" publish "$source/Linux/KillerScan.Linux.csproj" -c Release -r linux-x64 -p:KsNative=true -o "$work/published" > "$work/publish.log" 2>&1 \
    || { grep -E 'error|rror\(s\)' "$work/publish.log" >&2 || tail -20 "$work/publish.log" >&2; exit 1; }

root=$work/package
app=$root/opt/KillerScan
doc=$root/usr/share/doc/killerscan
mkdir -p "$app" "$doc" "$root/usr/bin" "$root/DEBIAN"
install -m 755 "$work/published/KillerScan" "$app/KillerScan"
install -m 644 "$work"/published/*.so "$app/"
ln -s /opt/KillerScan/KillerScan "$root/usr/bin/killerscan"
# The window tells the desktop it is "KillerScan", and the menu entry is found by that name.
install -D -m 644 "$source/Linux/Package/KillerScan.desktop" "$root/usr/share/applications/KillerScan.desktop"
install -D -m 644 "$source/Resources/ks-icon.png" "$root/usr/share/icons/hicolor/256x256/apps/killerscan.png"

install -m 644 "$source/LICENSE" "$doc/copyright"
install -m 644 "$source"/Fonts/*OFL.txt "$source"/Fonts/*LICENSE.txt "$doc/"
packages=${NUGET_PACKAGES:-$HOME/.nuget/packages}
for part in skiasharp.nativeassets.linux harfbuzzsharp.nativeassets.linux runtime.linux-x64.microsoft.dotnet.ilcompiler; do
    # A library is listed as "name/version"; the compiler, fetched beside them, as "name": "version".
    used=$(grep -oiP "\"$part(/\K[^\"]+(?=\": *\{)|\": *\"\K[^\"]+)" "$source/Linux/obj/project.assets.json" | head -1 || true)
    # The notices must be the ones of the version that was built, never another cached one.
    [ -n "$used" ] && [ -d "$packages/$part/$used" ] || { echo "The $part version that was built was not found." >&2; exit 1; }
    for notice in "$packages/$part/$used"/LICENSE* "$packages/$part/$used"/THIRD-PARTY-NOTICES*; do
        [ ! -f "$notice" ] || install -m 644 "$notice" "$doc/$part-$(basename "$notice")"
    done
done

# Avalonia's packages name the MIT license without carrying its text, so it is written out with their copyright line.
avalonia_used=$(grep -oiP '"avalonia/\K[^"]+(?=": *\{)' "$source/Linux/obj/project.assets.json" | head -1 || true)
avalonia=$(sed -n 's:.*<copyright>\(.*\)</copyright>.*:\1:p' "$packages/avalonia/$avalonia_used/avalonia.nuspec" 2>/dev/null || true)
[ -n "$avalonia" ] || { echo "Avalonia's copyright line was not found." >&2; exit 1; }
{ printf 'Avalonia\nThe MIT License (MIT)\n%s\n\n' "$avalonia"; sed -n '/^Permission is hereby granted/,$p' "$doc/skiasharp.nativeassets.linux-LICENSE.txt"; } > "$doc/avalonia-LICENSE.txt"

glibc=$(objdump -T "$app"/KillerScan "$app"/*.so | grep -oP 'GLIBC_\K[0-9.]+' | sort -V | tail -1)
# ICU, OpenSSL and the X11 and Wayland libraries are opened by name while it runs, so nothing in the files lists them.
cat > "$root/DEBIAN/control" <<EOF
Package: killerscan
Version: $version
Architecture: amd64
Maintainer: Steve the Killer <steve@thekiller.net>
Section: net
Priority: optional
Homepage: https://killerscan.net
Installed-Size: $(du -sk "$root/opt" "$root/usr" | awk '{ total += $1 } END { print total }')
Depends: libc6 (>= $glibc), libgcc-s1, libstdc++6, ca-certificates, libfontconfig1, libicu78 | libicu77 | libicu76 | libicu74 | libicu72 | libicu70,libssl3t64 | libssl3, libx11-6, libice6, libsm6, libxcursor1, libxext6, libxfixes3, libxi6, libxrandr2, libxkbcommon0, libwayland-client0, libwayland-cursor0
Recommends: fonts-liberation, iputils-ping, openssh-client, xdg-utils
Suggests: freerdp3-x11 | freerdp2-x11
Description: Network scanner with device details, topology and history
 KillerScan finds the devices on a network and shows their addresses, names,
 vendors, types and open ports. It draws the network as a map, watches devices,
 keeps scan history and has ping and SSH terminals.
 .
 The killerscan command scans from a terminal or a script.
EOF
(cd "$root" && find opt usr -type f -print0 | sort -z | xargs -0 md5sum) > "$root/DEBIAN/md5sums"
mkdir -p "$output"
package=killerscan_${version}_amd64.deb
dpkg-deb --root-owner-group -Zxz --build "$root" "$work/$package" > /dev/null
cp --no-preserve=all "$work/$package" "$output/$package"
echo "$output/$package"
