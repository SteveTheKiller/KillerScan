#!/bin/bash
# The Linux terminal's short commands start KillerScan with the arguments as they were typed and hand on its exit code. Linux's
# own watch still answers for everything but an address, and somebody's own alias or function of the same name stays theirs.
# Nothing is scanned: a stand-in for the app prints what it was given. Run it on Linux or in WSL:
#   bash tests/LinuxTerminal/commands.sh
here=$(cd "$(dirname "$0")" && pwd)
work=$(mktemp -d); trap 'rm -rf "$work"' EXIT
mkdir "$work/Killer Scan" "$work/bin" "$work/home"
printf '#!/bin/bash\nprintf app; printf " [%%s]" "$@"; echo; exit 3\n' > "$work/Killer Scan/KillerScan"
printf '#!/bin/bash\necho "Linux watch $*"\n' > "$work/bin/watch"
printf 'alias trace="echo my own trace"\nprobe() { echo my own probe "$@"; }\n' > "$work/home/.bashrc"
chmod +x "$work/Killer Scan/KillerScan" "$work/bin/watch"
cp "$here/../../Linux/Terminal/start.bash" "$work/start.bash"
failed=0

# $1 what is typed, $2 what comes out
says() {
    # In a session of its own: an interactive bash wants the terminal to itself, and stops when the test's shell has it.
    local got; got=$(HOME=$work/home PATH=$work/bin:$PATH KS_EXE="$work/Killer Scan/KillerScan" KS_TOKEN=t KS_PROMPT=0 \
        setsid -w bash --rcfile "$work/start.bash" -ic "$1" 2>/dev/null </dev/null)
    if [ "$got" = "$2" ]; then echo "ok   $1"; else echo "FAIL $1: \"$got\" instead of \"$2\""; failed=1; fi
}

says 'scan' 'app [scan]'
says 'scan 10.0.0.0/24 --location "Head office" --quick' 'app [scan] [10.0.0.0/24] [--location] [Head office] [--quick]'
says 'vendor 00:00:5E:00:53:01' 'app [vendor] [00:00:5E:00:53:01]'
says 'netinfo' 'app [network]'
says 'places --json' 'app [places] [--json]'
says 'locations --json' 'app [locations] [--json]'
says 'scanhistory 1 --compare' 'app [history] [1] [--compare]'
says 'pinghost 10.0.0.1 --count 2' 'app [ping] [10.0.0.1] [--count] [2]'
says 'diagnose 10.0.0.1' 'app [diagnose] [10.0.0.1]'
says 'watch 10.0.0.1 10.0.0.2 --count 2' 'app [watch] [10.0.0.1] [10.0.0.2] [--count] [2]'
says 'watch -n 1 ping 10.0.0.1' 'Linux watch -n 1 ping 10.0.0.1'
says 'scan > /dev/null; echo $?' '3'
says 'trace 10.0.0.1' 'my own trace 10.0.0.1'
says 'probe 10.0.0.1' 'my own probe 10.0.0.1'
rm "$work/home/.bashrc"
says 'trace 10.0.0.1' 'app [trace] [10.0.0.1]'
says 'probe 10.0.0.1' 'app [probe] [10.0.0.1]'

[ $failed = 0 ] && echo PASS
exit $failed
