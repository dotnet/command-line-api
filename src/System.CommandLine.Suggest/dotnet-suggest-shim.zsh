_dotnet_zsh_complete()
{
    # Get full path to script because dotnet-suggest needs it
    # NOTE: this requires a command registered with dotnet-suggest be
    # on the PATH
    local full_path=$(which "${words[1]}") # zsh arrays are 1-indexed
    # Get the full line
    # $words array when quoted like this gets expanded out into the full line
    local full_line="$words"

    # Get the completion results, will be newline-delimited
    local completions=$(dotnet-suggest get --executable "$full_path" -- "$full_line")
    [[ -n $completions ]] || return
    local -a candidates
    candidates=("${(@f)completions}")

    # _values parses a specification language. Pass the records directly as completion values.
    compadd -- "${candidates[@]}"
}

# apply this function to each command the dotnet-suggest knows about
compdef _dotnet_zsh_complete $(dotnet-suggest list)

export DOTNET_SUGGEST_SCRIPT_VERSION="1.0.1"
