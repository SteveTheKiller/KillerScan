#!/bin/bash
# The Linux terminal colors what the network commands print as the Windows one does (Terminal/TerminalNetworkColors.cs): addresses
# with their zone cyan, ports green, a traceroute step without an answer red, hardware addresses and times yellow. Nothing is
# sent: sample lines go through the coloring alone. Run it on Linux or in WSL:
#   bash tests/LinuxTerminal/colors.sh
here=$(cd "$(dirname "$0")" && pwd)
eval "$(tr -d '\r' < "$here/../../Linux/Terminal/start.bash" | sed -n '/^__ks_net()/,/^)$/p')"
failed=0

# $1 a line with <c>cyan</>, <g>green</>, <r>red</> and <y>yellow</> parts. Its plain text has to come out colored like that.
colors() {
    local plain got
    plain=$(sed -E 's:<(/|[cgry])>::g' <<< "$1")
    got=$(__ks_net <<< "$plain" | sed -E 's/\x1b\[36m/<c>/g; s/\x1b\[32m/<g>/g; s/\x1b\[31m/<r>/g; s/\x1b\[33m/<y>/g; s/\x1b\[0m/<\/>/g')
    if [ "$got" = "$1" ]; then echo "ok   $plain"; else echo "FAIL $plain"; echo "     $got"; echo "     instead of"; echo "     $1"; failed=1; fi
}

colors 'tcp        0      0 <c>192.0.2.10</>:<g>54321</>      <c>1.1.1.1</>:<g>443</>             ESTABLISHED'
colors 'tcp        0      0 <c>0.0.0.0</>:<g>22</>              <c>0.0.0.0</>:<g>*</>               LISTEN'
colors 'tcp6       0      0 <c>::</>:<g>22</>                   <c>::</>:<g>*</>                    LISTEN'
colors 'tcp6       0      0 <c>::1</>:<g>631</>                 <c>::</>:<g>*</>                    LISTEN'
colors 'udp6       0      0 <c>fe80::1:2</>:<g>546</>           <c>::</>:<g>*</>'
colors 'connected to <c>[2001:db8::5]</>:<g>443</>'
colors 'connected to <c>[fe80::1%eth0]</>:<g>22</>'
colors 'listening on <c>*</>:<g>68</>'

colors ' 5  <r>*</> <r>*</> <r>*</>'
colors ' 6  router.example (<c>192.0.2.1</>)  <y>12.1 ms</> *  <y>11.8 ms</>'

colors 'inet6 <c>fe80::1%eth0</> scope link'
colors 'PING <c>fe80::1%eth0.100</> (<c>fe80::1%eth0.100</>) 56 data bytes'
colors '<c>2001:db8:0:1:2:3:4:5%wlan0</> is up'

# These were right before and stay right.
colors '? (<c>192.0.2.1</>) at <y>00:00:5e:00:53:01</> [ether] on eth0'
colors '4 packets transmitted, 4 received, <g>0%</> packet loss'
colors '4 packets transmitted, 3 received, <r>25%</> packet loss'
colors 'default via <c>192.0.2.1</> dev eth0'
colors 'Ready at 12:34:56, 3 * 4 = 12'

[ $failed = 0 ] && echo PASS
exit $failed
