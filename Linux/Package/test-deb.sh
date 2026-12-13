#!/bin/bash
# Check a killerscan package and run the command line from it, without installing anything.
#   Linux/Package/test-deb.sh <package> <version>
set -euo pipefail
package=$(realpath "$1") version=$2
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
fail() { echo "FAIL: $1" >&2; exit 1; }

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
program=$(sed -n 's/^Exec=//p' "$entry")
[ -x "$root$program" ] || fail "the menu entry starts $program, which is not in the package"
[ -f "$root/usr/share/icons/hicolor/256x256/apps/$(sed -n 's/^Icon=//p' "$entry").png" ] || fail "the menu entry's icon is missing"
[ -s "$root/usr/share/doc/killerscan/copyright" ] || fail "the license is missing"
for part in skiasharp harfbuzzsharp ilcompiler; do
    ls "$root/usr/share/doc/killerscan" | grep -qi "$part.*notices" || fail "the third-party notices for $part are missing"
done
grep -q "Copyright.*Avalonia" "$root/usr/share/doc/killerscan/avalonia-LICENSE.txt" && grep -q "WITHOUT WARRANTY" "$root/usr/share/doc/killerscan/avalonia-LICENSE.txt" || fail "Avalonia's license is incomplete"

# The command is started through a link, as it is from /usr/bin, with no display and a new account.
ln -s "$app/KillerScan" "$work/killerscan"
mkdir -p "$work/home" "$work/elsewhere"
cd "$work/elsewhere"
run() { env -i HOME="$work/home" PATH=/usr/bin:/bin LANG=C.UTF-8 timeout 60 "$work/killerscan" "$@"; }
[ "$(run version)" = "$version" ] || fail "the installed app is version $(run version)"
run vendor 00:07:4D:00:00:01 | grep -qi zebra || fail "the vendor list was not found: $(run vendor 00:07:4D:00:00:01)"
run ping 127.0.0.1 > "$work/ping" || fail "ping to this computer: $(cat "$work/ping")"

# This account has no .config or .local yet. A KillerScan folder where the command is started must not stand in for them.
mkdir KillerScan
{ printf '00074D\tPlanted\n'; seq -f '%06.0f	Planted' 100000 299999; } > KillerScan/oui.txt
echo 'not history' > KillerScan/history.json
run vendor 00:07:4D:00:00:01 | grep -qi zebra || fail "the vendor list came from the folder the command was started in"
run history > "$work/history" 2>&1 || fail "the history came from the folder the command was started in: $(cat "$work/history")"
echo "PASS: the package is complete, belongs to root, runs no scripts, and its command line works."
