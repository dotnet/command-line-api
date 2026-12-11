_dotnet_bash_complete()
{
    local fullpath=$(type -p "${COMP_WORDS[0]}")
    local completions=$(dotnet-suggest get --executable "${fullpath}" --position "${COMP_POINT}" -- "${COMP_LINE}")

    local word="${COMP_WORDS[COMP_CWORD]}"
    local completion escaped
    COMPREPLY=()

    # compgen -W evaluates shell expansions in its word list. Treat each record as data instead.
    while IFS= read -r completion; do
        if [[ -n $completion && $completion == "$word"* ]]; then
            printf -v escaped '%q' "$completion"
            COMPREPLY+=("$escaped")
        fi
    done <<< "$completions"
}

_dotnet_bash_register_complete()
{
    if command -v dotnet-suggest &>/dev/null; then
        local IFS=$'\n'
        complete -F _dotnet_bash_complete $(dotnet-suggest list)
    fi
}

_dotnet_bash_register_complete
export DOTNET_SUGGEST_SCRIPT_VERSION="1.0.4"
