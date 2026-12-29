#!/bin/bash
# An HTML report made on the command line, with no display, carries the logo, as one saved from the window does. It scans only
# this computer. Run it on Linux or in WSL with a built app:
#   bash tests/LinuxTerminal/report.sh <KillerScan program>
app=$(realpath "$1")
work=$(mktemp -d); trap 'rm -rf "$work"' EXIT
mkdir "$work/home"; cd "$work" || exit 1
failed=0
check() { if [ "$2" = 0 ]; then echo "ok   $1"; else echo "FAIL $1"; failed=1; fi; }

env -i HOME="$work/home" PATH=/usr/bin:/bin LANG=C.UTF-8 DOTNET_ROOT="$DOTNET_ROOT" \
    timeout 120 "$app" scan 127.0.0.1 --quick /export "$work/report.html" /quiet > "$work/out" 2>&1
code=$?
[ $code = 0 ] && [ -s "$work/report.html" ]; check "a report is written (exit $code)" $?
grep -q "<span id='logo' class='logo' style='display:none'><svg" "$work/report.html" && grep -q 'var(--lg3)' "$work/report.html"
check "the report has the logo, with its color slots" $?

[ $failed = 0 ] && echo PASS
exit $failed
