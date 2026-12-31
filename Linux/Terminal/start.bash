# Written by KillerScan before every terminal it opens, so an edit here is lost.
# The prompt you can edit is KillerPrompt.bash, next to this file.

__ks_token=$KS_TOKEN __ks_run=$KS_RUN __ks_exe=${KS_EXE:-killerscan}
unset KS_TOKEN KS_RUN KS_EXE

# Without a UTF-8 locale bash counts the prompt's characters wrong and wraps early.
case ${LC_ALL:-${LC_CTYPE:-$LANG}} in *[Uu][Tt][Ff]*) ;; *) unset LC_ALL; export LC_CTYPE=C.UTF-8 ;; esac

# The short commands the Windows terminal has too, each one KillerScan's own command line: scan 10.0.0.0/24 --quick
# They come before your .bashrc, so your own command of the same name wins. The word function keeps an alias out of it.
for __ks_name in scan probe vendor places locations trace diagnose netinfo:network scanhistory:history pinghost:ping; do
    eval "function ${__ks_name%:*} { \"\$__ks_exe\" ${__ks_name#*:} \"\$@\"; }"
done
unset __ks_name
# Linux has a watch of its own, which runs a command again and again. Only an address is KillerScan's.
function watch { case $1 in [0-9]*.[0-9]*.[0-9]*.[0-9]*) "$__ks_exe" watch "$@" ;; *) command watch "$@" ;; esac; }

[ -f ~/.bashrc ] && . ~/.bashrc
[ "$KS_PROMPT" != 0 ] && [ -f "$KS_PROMPT_FILE" ] && . "$KS_PROMPT_FILE"

# Runs the command this terminal was opened for, once, as though it had been typed.
# It hands on the last command's exit status, which the prompt after it reads as $?.
__ks_first() {
    local status=$? run=$__ks_run
    __ks_run=
    # What it prints stands above the first prompt, so that prompt gets its blank line.
    if [ -n "$run" ]; then __kf_first=; history -s -- "$run"; eval "$run"; return; fi
    return "$status"
}

# Tells the terminal the folder and that the shell is waiting, whichever prompt won.
__ks_mark='\[\e]133;B;'$__ks_token'\a\]'
__ks_ready() {
    printf '\e]9;9;%s\a' "${PWD//[[:cntrl:]]/}"
    case $PS1 in *"$__ks_mark"*) ;; *) PS1=$PS1$__ks_mark ;; esac
}
if ((BASH_VERSINFO[0] * 100 + BASH_VERSINFO[1] >= 501)); then
    PROMPT_COMMAND=(__ks_first "${PROMPT_COMMAND[@]}" __ks_ready)
else
    PROMPT_COMMAND="__ks_first;${PROMPT_COMMAND:+$PROMPT_COMMAND;}__ks_ready"
fi

speedtest() { printf '\e]133;KillerScan;SpeedTest;%s\a' "$__ks_token"; }

# Addresses, times and failures in color, on screen only: a pipe or a file gets the plain text.
# \x02 stands for "back to the line's own color", which is known once the whole line has been read. \x03 is a colon inside a
# hardware address, \x04 the colon before a port, and \x05 the percent sign before an address's zone. netstat writes an IPv6
# address and its port with nothing between them but one more colon, so on its lines the last colon is the port's.
__ks_net() (
    trap '' INT
    exec sed -u -E '
/\x1b/b
s/\b([0-9a-fA-F]{2}):([0-9a-fA-F]{2}):([0-9a-fA-F]{2}):([0-9a-fA-F]{2}):([0-9a-fA-F]{2}):([0-9a-fA-F]{2})\b/\x1b[33m\1\x03\2\x03\3\x03\4\x03\5\x03\6\x02/g
/^(tcp|udp)6? /s/( [0-9a-fA-F:.]*[:.][0-9a-fA-F:.]*):([0-9]+\b|\*)/\1\x04\2/g
s/(\b([0-9]{1,3}\.){3}[0-9]{1,3}|\[[0-9a-fA-F]*:[^] ]*\]):([0-9]+\b|\*)/\1\x04\3/g
s/(^|[^0-9a-fA-F:]):::([0-9]+\b|\*)/\1::\x04\2/g
s/(^|\s)\*:([0-9]+\b|\*)/\1\x1b[36m*\x02\x04\2/g
s/(:[0-9a-fA-F]*)%([0-9a-zA-Z])/\1\x05\2/g
s/\b([0-9a-fA-F]{1,4}:){7}[0-9a-fA-F]{1,4}\b(\x05[0-9a-zA-Z_-]+(\.[0-9a-zA-Z_-]+)*)?/\x1b[36m&\x02/g
s/(\b[0-9a-fA-F]{1,4}(:[0-9a-fA-F]{1,4})*)?::([0-9a-fA-F]{1,4}(:[0-9a-fA-F]{1,4})*\b)?(\x05[0-9a-zA-Z_-]+(\.[0-9a-zA-Z_-]+)*)?/\x1b[36m&\x02/g
s/\[(\x1b\[36m)([^\x02]*)\x02\]\x04/\1[\2]\x02\x04/g
s/\b([0-9]{1,3}\.){3}[0-9]{1,3}\b/\x1b[36m&\x02/g
/^\s*[0-9]+\s+(\*\s+){2}\*/s/\*/\x1b[31m*\x02/g
s/\b[0-9]+([.,][0-9]+)? ?ms\b/\x1b[33m&\x02/g
s/(^|[^0-9.,])(0([.,]0+)?%)/\1\x1b[32m\2\x02/g
s/(^|[^0-9.,m])([0-9]+([.,][0-9]+)?%)/\1\x1b[31m\2\x02/g
s/\x04([0-9]+|\*)/:\x1b[32m\1\x02/g
/unreachable|timed out|not known|failure in name|NXDOMAIN|SERVFAIL|REFUSED/I{s/^/\x1b[31m/;s/\x02/\x1b[31m/g;s/$/\x1b[0m/}
/ttl=|time[=<]/I{s/^/\x1b[32m/;s/\x02/\x1b[32m/g;s/$/\x1b[0m/}
s/\x02/\x1b[0m/g
s/\x03/:/g
s/\x05/%/g'
)
__ks_show() {
    local name=$1; shift
    if [ -t 1 ]; then command "$name" "$@" 2>&1 | __ks_net; return "${PIPESTATUS[0]}"; fi
    command "$name" "$@"
}
for __ks_name in ping traceroute tracepath nslookup host dig arp netstat route; do
    type -P "$__ks_name" >/dev/null && eval "function $__ks_name { __ks_show $__ks_name \"\$@\"; }"
done
unset __ks_name
alias ip='ip -color=auto'
