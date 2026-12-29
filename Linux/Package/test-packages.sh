#!/bin/bash
# Check the killerscan packages and run the command line from each, without installing anything.
#   Linux/Package/test-packages.sh <folder build-packages.sh wrote to> <version>
set -euo pipefail
folder=$(realpath "$1") version=$2
tests=$(realpath "$(dirname "$0")/../../tests/LinuxTerminal")
package=$folder/killerscan_${version}_amd64.deb
rpmfile=$folder/killerscan-${version}-1.x86_64.rpm
tarball=$folder/killerscan-${version}-linux-x86_64.tar.gz
appimage=$folder/killerscan-${version}-x86_64.AppImage
for f in "$package" "$rpmfile" "$tarball" "$appimage"; do [ -f "$f" ] || { echo "FAIL: $f was not built" >&2; exit 1; }; done
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
fail() { echo "FAIL: $1" >&2; exit 1; }
# The right-click list on the dock or taskbar icon: every action starts this package's program, has an icon, and has
# its name in each of the app's languages. KillerSpeed is a product name, the same in all of them.
languages=$(ls "$(dirname "$0")"/../../Strings/*.xaml | wc -l)
actions() {
    local id block names arguments count=0
    for id in $(sed -n 's/^Actions=//p' "$1" | tr ';' ' '); do
        block=$(sed -n "/^\[Desktop Action $id\]$/,/^$/p" "$1")
        case $id in
            scan) arguments=--uiscan ;;
            keep-alive|history|speed) arguments="--show $id" ;;
            *) fail "$3: the dock list has an action nothing here knows, $id" ;;
        esac
        grep -qxF "Exec=$2 $arguments" <<< "$block" || fail "$3: the action $id does not run $2 $arguments"
        grep -q '^Icon=.' <<< "$block" || fail "$3: the action $id has no icon"
        names=$languages; [ "$id" != speed ] || names=1
        [ "$(grep -cE '^Name(\[[a-zA-Z_]+\])?=.' <<< "$block")" = "$names" ] || fail "$3: the action $id is not named in all $languages languages"
        count=$((count + 1))
    done
    [ "$count" = 4 ] || fail "$3: the dock list has $count actions instead of 4"
}

dpkg-deb --contents "$package" > "$work/contents"
if awk '$2 != "root/root"' "$work/contents" | grep -q .; then fail "a packaged file does not belong to root"; fi
if awk '$1 !~ /^l/ && (substr($1, 6, 1) == "w" || substr($1, 9, 1) == "w")' "$work/contents" | grep -q .; then fail "another account can change a packaged file"; fi
if grep -qE '\.(dbg|pdb|xml)$' "$work/contents"; then fail "the package carries debug files"; fi
[ "$(dpkg-deb --field "$package" Version)" = "$version" ] || fail "the package version is not $version"
scripts=$(dpkg-deb --ctrl-tarfile "$package" | tar -t | grep -E '/(pre|post)(inst|rm)$' || true)
[ -z "$scripts" ] || fail "the package runs scripts as root: $scripts"
depends=$(dpkg-deb --field "$package" Depends)
# Ubuntu 22.04 has glibc 2.35 and ICU 70, and Debian 12 has glibc 2.36 and ICU 72.
needs=$(sed -n 's/.*libc6 (>= \([0-9.]*\)).*/\1/p' <<< "$depends")
[ -n "$needs" ] && dpkg --compare-versions "$needs" le 2.35 || fail "the app needs glibc ${needs:-of an unknown version}, and Ubuntu 22.04 has 2.35"
for icu in libicu70 libicu72; do grep -q "$icu\b" <<< "$depends" || fail "the package does not accept $icu"; done

root=$work/root
dpkg-deb --extract "$package" "$root"
app=$root/opt/KillerScan
[ "$(readlink "$root/usr/bin/killerscan")" = /opt/KillerScan/KillerScan ] || fail "killerscan is not on the PATH"
entry=$root/usr/share/applications/KillerScan.desktop
program=$(sed -n '/^\[Desktop Action/q; s/^Exec=//p' "$entry")
[ -x "$root$program" ] || fail "the menu entry starts $program, which is not in the package"
# Panels and menus take the picture of their own size, and one that is missing is shrunk from the next larger one.
for size in 16 22 24 32 48 64 128 256; do
    icon=$root/usr/share/icons/hicolor/${size}x$size/apps/$(sed -n '/^\[Desktop Action/q; s/^Icon=//p' "$entry").png
    # A PNG says its width and height behind sixteen bytes.
    [ -f "$icon" ] && [ "$(od -An -tx1 -N24 "$icon" | tr -d ' \n')" = "89504e470d0a1a0a0000000d49484452$(printf '%08x%08x' "$size" "$size")" ] || fail "the menu entry's icon is missing or is not $size pixels wide"
done
actions "$entry" "$program" "the packages"   # the RPM's copy is compared with this one below
[ -s "$root/usr/share/doc/killerscan/copyright" ] || fail "the license is missing"
for part in skiasharp harfbuzzsharp ilcompiler; do
    ls "$root/usr/share/doc/killerscan" | grep -qi "$part.*notices" || fail "the third-party notices for $part are missing"
done
# The terminal's table of character widths comes from Unicode's data, and their license goes with every copy.
grep -q "UNICODE LICENSE V3" "$root/usr/share/doc/killerscan/Unicode-LICENSE.txt" || fail "the license for Unicode's data is missing"
grep -q "Copyright.*Avalonia" "$root/usr/share/doc/killerscan/avalonia-LICENSE.txt" && grep -q "WITHOUT WARRANTY" "$root/usr/share/doc/killerscan/avalonia-LICENSE.txt" || fail "Avalonia's license is incomplete"

# The command is started through a link, as it is from /usr/bin, with no display and a new account.
ln -s "$app/KillerScan" "$work/killerscan"
mkdir -p "$work/home" "$work/elsewhere"
cd "$work/elsewhere"
run() { env -i HOME="$work/home" PATH=/usr/bin:/bin LANG=C.UTF-8 timeout 60 "$work/killerscan" "$@"; }
[ "$(run version)" = "$version" ] || fail "the installed app is version $(run version)"
run vendor 00:07:4D:00:00:01 | grep -qi zebra || fail "the vendor list was not found: $(run vendor 00:07:4D:00:00:01)"
run ping 127.0.0.1 > "$work/ping" || fail "ping to this computer: $(cat "$work/ping")"

bash "$tests/report.sh" "$app/KillerScan" > "$work/report" 2>&1 || fail "a report made on the command line is not complete: $(cat "$work/report")"

# This account has no .config or .local yet. A KillerScan folder where the command is started must not stand in for them.
mkdir KillerScan
{ printf '00074D\tPlanted\n'; seq -f '%06.0f	Planted' 100000 299999; } > KillerScan/oui.txt
echo 'not history' > KillerScan/history.json
run vendor 00:07:4D:00:00:01 | grep -qi zebra || fail "the vendor list came from the folder the command was started in"
run history > "$work/history" 2>&1 || fail "the history came from the folder the command was started in: $(cat "$work/history")"
echo "PASS: the .deb is complete, belongs to root, runs no scripts, and its command line works."

# The RPM holds the same files as the .deb, runs no scripts, and asks for glibc 2.35 at most and libraries by soname.
# A Debian or Ubuntu builder has no RPM database, so queries use an empty one of their own.
mkdir "$work/rpmdb"
rpm() { command rpm --dbpath "$work/rpmdb" "$@"; }
[ "$(rpm -qp --qf '%{VERSION}' "$rpmfile")" = "$version" ] || fail "the RPM version is not $version"
[ -z "$(rpm -qp --scripts "$rpmfile")" ] || fail "the RPM runs scripts: $(rpm -qp --scripts "$rpmfile")"
rpm -qp --qf '[%{FILEUSERNAME}:%{FILEGROUPNAME} %{FILEMODES:perms} %{FILENAMES}\n]' "$rpmfile" > "$work/rpm-files"
if grep -v '^root:root ' "$work/rpm-files" | grep -q .; then fail "a file in the RPM does not belong to root"; fi
if awk '$2 !~ /^l/ && (substr($2, 6, 1) == "w" || substr($2, 9, 1) == "w")' "$work/rpm-files" | grep -q .; then fail "another account can change a file in the RPM"; fi
(cd "$root" && find opt usr ! -type d | sed 's:^:/:' | sort) > "$work/deb-list"
awk '{ print $3 }' "$work/rpm-files" | grep -vxE '/opt/KillerScan|/usr/share/doc/killerscan' | sort > "$work/rpm-list"
diff "$work/deb-list" "$work/rpm-list" > "$work/list-diff" || fail "the RPM and the .deb hold different files: $(cat "$work/list-diff")"
rpm -qp --requires "$rpmfile" > "$work/rpm-requires"
rneeds=$(grep -oP 'GLIBC_\K[0-9.]+' "$work/rpm-requires" | sort -V | tail -1)
dpkg --compare-versions "${rneeds:-9}" le 2.35 || fail "the RPM needs glibc ${rneeds:-of an unknown version}"
grep -q 'libicuuc.so.70' "$work/rpm-requires" && grep -q 'libicuuc.so.78' "$work/rpm-requires" || fail "the RPM does not accept ICU 70 to 78"
if grep -qi 'skiasharp\|harfbuzzsharp' "$work/rpm-requires"; then fail "the RPM asks for a library it carries itself"; fi
mkdir "$work/rpmroot"
(cd "$work/rpmroot" && rpm2cpio "$rpmfile" | cpio -idm --quiet)
for f in $(cat "$work/deb-list"); do
    [ -L "$root$f" ] || cmp -s "$root$f" "$work/rpmroot$f" || fail "$f differs between the RPM and the .deb"
done
echo "PASS: the RPM holds the .deb's files, belongs to root, runs no scripts, and its requirements are portable."

# The tarball is one KillerScan folder owned by root, and the app runs from wherever it is unpacked.
tar -tvzf "$tarball" > "$work/tar-list"
if awk '$2 != "root/root" && $2 != "0/0"' "$work/tar-list" | grep -q .; then fail "a file in the tarball does not belong to root"; fi
if awk '$1 !~ /^l/ && (substr($1, 6, 1) == "w" || substr($1, 9, 1) == "w")' "$work/tar-list" | grep -q .; then fail "another account can change a file in the tarball"; fi
if awk '{ print $6 }' "$work/tar-list" | grep -v '^KillerScan/' | grep -q .; then fail "the tarball has files outside its KillerScan folder"; fi
mkdir "$work/untar"
tar -xzf "$tarball" -C "$work/untar"
for f in KillerScan killerscan.png doc/copyright doc/Unicode-LICENSE.txt; do [ -e "$work/untar/KillerScan/$f" ] || fail "the tarball has no $f"; done
[ ! -e "$work/untar/KillerScan/KillerScan.desktop" ] || fail "the tarball has a menu entry that points at /opt"
[ "$(env -i HOME="$work/home" PATH=/usr/bin:/bin LANG=C.UTF-8 timeout 60 "$work/untar/KillerScan/KillerScan" version)" = "$version" ] || fail "the unpacked app is not version $version"
echo "PASS: the tarball is one root-owned KillerScan folder and its command line works."

# The AppImage holds the .deb's app, starts it through AppRun, and its menu entry runs the program wherever the file is.
[ -x "$appimage" ] || fail "the AppImage is not executable"
[ "$(head -c 4 "$appimage" | od -An -c | tr -d ' ')" = '177ELF' ] || fail "the AppImage does not start with its starter"
(cd "$work" && "$appimage" --appimage-extract > /dev/null) || fail "the AppImage did not unpack"
squash=$work/squashfs-root
for f in $(cd "$app" && ls); do cmp -s "$app/$f" "$squash/usr/lib/killerscan/$f" || fail "$f differs between the AppImage and the .deb"; done
aentry=$squash/KillerScan.desktop
grep -qx 'Exec=KillerScan' "$aentry" || fail "the AppImage menu entry starts a fixed path"
actions "$aentry" KillerScan "the AppImage"
grep -qx "X-AppImage-Version=$version" "$aentry" || fail "the AppImage version is not in its menu entry"
[ -f "$squash/killerscan.png" ] && [ -L "$squash/.DirIcon" ] || fail "the AppImage has no icon"
[ -s "$squash/usr/share/doc/killerscan/copyright" ] && [ -s "$squash/usr/share/doc/killerscan/Unicode-LICENSE.txt" ] &&[ -s "$squash/usr/share/doc/killerscan/appimage-runtime-LICENSE.txt" ] || fail "the AppImage has no licenses"
[ "$(env -i HOME="$work/home" PATH=/usr/bin:/bin LANG=C.UTF-8 timeout 60 "$squash/AppRun" version)" = "$version" ] || fail "the AppImage command line does not answer"
echo "PASS: the AppImage holds the .deb's app, its menu entry and icon, its licenses, and its command line works."
