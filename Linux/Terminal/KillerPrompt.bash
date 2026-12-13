# ============================================================================
#  KillerScan prompt for bash
#
#  This is YOUR copy. KillerScan unpacked it once and will never overwrite an
#  edited one; a later version drops its own beside it as
#  KillerPrompt.default.bash.
#
#  It is loaded after your .bashrc, only in terminals KillerScan opens. Your
#  .bashrc is never changed.
#
#    restore-prompt     put your own prompt back, right now
#    KS_PROMPT=0        set before starting KillerScan to skip this entirely
# ============================================================================

__kf_saved_ps1=$PS1
restore-prompt() {
    PS1=$__kf_saved_ps1 PS0=
    __kf_prompt() { :; }
    echo 'Your prompt is back. Open a new terminal for the KillerScan one.'
}

__kf_mark=$'❯'      # heavy right angle
__kf_sep=$''       # powerline right arrow
__kf_branch=$''    # powerline branch
__kf_keep=3              # folders shown in full; the ones above shrink to a letter
__kf_slow=2000           # milliseconds before a command's time is shown
__kf_first=1

# KillerScan writes its colors to $KS_STATE and rewrites them when the theme
# changes, so an open terminal follows at its next prompt.
__kf_colors() {
    local key value
    while IFS='=' read -r key value; do
        [[ $value =~ ^#[0-9A-Fa-f]{6}$ ]] || continue
        printf -v "__kf_$key" '%d;%d;%d' "0x${value:1:2}" "0x${value:3:2}" "0x${value:5:2}"
    done 2>/dev/null < "$KS_STATE"
}
__kf_ACCENT='232;72;90' __kf_FG='255;253;232' __kf_DIM='226;181;138' __kf_OK='92;184;92' __kf_WARN='232;180;92'

__kf_path() {
    local path=$PWD parts i last
    [[ $path == "$HOME" || $path == "$HOME"/* ]] && path="~${path#"$HOME"}"
    IFS=/ read -ra parts <<< "${path//[[:cntrl:]]/}"
    last=${#parts[@]}
    if ((last > __kf_keep + 1)); then
        for ((i = 0; i < last - __kf_keep; i++)); do parts[i]=${parts[i]:0:1}; done
    fi
    path=$(IFS=/; echo "${parts[*]}")
    __kf_text=${path:-/}
}

# A repository only being looked at must not run its own code: no hooks, no
# file watcher, no lock, and no status at all where its own config brings a
# filter or an include.
__kf_git() {
    local dir=$PWD line head= dirty= ahead= behind=
    __kf_text=
    while [[ -n $dir && ! -e $dir/.git ]]; do dir=${dir%/*}; done
    [[ -n $dir ]] || return
    git config --list --show-scope --includes --name-only 2>/dev/null | grep -qE '^(local|worktree)[[:space:]]+(filter|include|includeif)\.' && return
    while IFS= read -r line; do
        if [[ -z $head ]]; then head=$line; else dirty=1; break; fi
    done < <(git -c core.fsmonitor=false -c core.hooksPath=/dev/null --no-optional-locks status --porcelain=v1 --branch --untracked-files=normal --ignore-submodules=all 2>/dev/null)
    [[ -n $head ]] || return
    [[ $head =~ ahead\ ([0-9]+) ]] && ahead=${BASH_REMATCH[1]}
    [[ $head =~ behind\ ([0-9]+) ]] && behind=${BASH_REMATCH[1]}
    head=${head#'## '}; head=${head%%...*}; head=${head%% \[*}
    [[ $head == HEAD* ]] && head=detached
    local color=$__kf_OK; [[ -n $dirty ]] && color=$__kf_WARN
    __kf_text=$' \e[38;2;'"$color"'m'"$__kf_branch ${head//[[:cntrl:]]/}${dirty:+ ±}"
    [[ -n $ahead$behind ]] && __kf_text+=$'\e[38;2;'"$__kf_DIM"'m'"${ahead:+ ↑$ahead}${behind:+ ↓$behind}"
    __kf_text+=$'\e[0m'
}

__kf_prompt() {
    local code=$? line ms took=
    if [[ -n $__kf_t0 ]]; then
        ms=$(((${EPOCHREALTIME/[.,]/} - __kf_t0) / 1000)) __kf_t0=
        if ((ms >= 60000)); then printf -v took '  %dm%02ds' $((ms / 60000)) $((ms % 60000 / 1000))
        elif ((ms >= __kf_slow)); then printf -v took '  %d.%ds' $((ms / 1000)) $((ms % 1000 / 100)); fi
    fi
    __kf_colors
    __kf_path
    line=$'\e[48;2;'"$__kf_ACCENT"$'m\e[38;2;'"$__kf_FG"'m '"$__kf_text"$' \e[0m\e[38;2;'"$__kf_ACCENT"'m'"$__kf_sep"$'\e[0m'
    __kf_git
    line+=$__kf_text
    [[ -n $took ]] && line+=$'\e[38;2;'"$__kf_DIM"'m'"$took"$'\e[0m'
    ((EUID == 0)) && line+=$'\e[38;2;'"$__kf_ACCENT"$'m  [ROOT]\e[0m'
    # Two lines, so what you type always starts in the same column.
    [[ -n $__kf_first ]] && __kf_first= || echo
    printf '%s\n' "$line"
    local mark=$__kf_ACCENT; ((code)) && mark=$__kf_WARN
    PS1='\[\e[38;2;'$mark'm\]'$__kf_mark'\[\e[0m\] '
}

if ((BASH_VERSINFO[0] >= 5)); then
    __kf_none=0   # the time is kept while this is cut down to nothing, which bash skips for an empty one
    PS0='${__kf_none:$((__kf_t0=${EPOCHREALTIME/[.,]/},0)):0}'
fi
if ((BASH_VERSINFO[0] * 100 + BASH_VERSINFO[1] >= 501)); then PROMPT_COMMAND+=(__kf_prompt)
else PROMPT_COMMAND="${PROMPT_COMMAND:+$PROMPT_COMMAND;}__kf_prompt"; fi
