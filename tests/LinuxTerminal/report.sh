#!/bin/bash
# An HTML report made on the command line, with no display, carries the logo and Trash Polka's window ink, as one saved from the
# window does. It scans only this computer. Run it on Linux or in WSL with a built app:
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
grep -q "<span id='logo' class='logo' style='display:none'><svg" "$work/report.html" && grep -qF 'style="fill:var(--lg0)"' "$work/report.html" &&
    grep -qF 'flood-opacity:var(--lg1)' "$work/report.html" && grep -qF 'style="fill:var(--lg2,#080808);stroke:var(--lg0);stroke-width:var(--lg3,0)' "$work/report.html"
check "the report has the logo, with its color slots" $?

# Both pictures have to be drawn, not only be there: an empty one has a single color.
python3 - "$work/report.html" <<'EOF'
import base64, re, struct, sys, zlib
page = open(sys.argv[1], encoding="utf-8").read()
for name in ("tpink", "tpmask"):
    found = re.search(r"--%s:url\(data:image/png;base64,([^)]+)\)" % name, page)
    if not found: sys.exit(f"     {name} is not in the report")
    png = base64.b64decode(found.group(1))
    size = struct.unpack(">II", png[16:24])
    at, data = 8, b""
    while at < len(png):
        length, kind = struct.unpack(">I4s", png[at:at + 8])
        if kind == b"IDAT": data += png[at + 8:at + 8 + length]
        at += length + 12
    colors = len(set(zlib.decompress(data)))
    if size != (1920, 1080) or colors < 10: sys.exit(f"     {name} is {size} with {colors} colors")
EOF
check "the report has Trash Polka's ink and its accent mask" $?

[ $failed = 0 ] && echo PASS
exit $failed
