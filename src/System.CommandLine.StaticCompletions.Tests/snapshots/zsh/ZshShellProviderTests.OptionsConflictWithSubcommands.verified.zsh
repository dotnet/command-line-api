#compdef mycommand

autoload -U is-at-least

_mycommand() {
    typeset -A opt_args
    typeset -a _arguments_options
    local ret=1

    if is-at-least 5.2; then
        _arguments_options=(-s -S -C)
    else
        _arguments_options=(-s -C)
    fi

    local context curcontext="$curcontext" state state_descr line
    _arguments "${_arguments_options[@]}" : \
        '--all[]' \
        '--verbose[]' \
        ":: :_mycommand_commands" \
        "*::: :->mycommand" \
        && ret=0
    local original_args="mycommand ${line[@]}" 
    case $state in
        (mycommand)
            words=($line[1] "${words[@]}")
            (( CURRENT += 1 ))
            curcontext="${curcontext%:*:*}:mycommand-command-$line[1]:"
            case $line[1] in
                (sub)
                    _arguments "${_arguments_options[@]}" : \
                        '--verbose[]' \
                        && ret=0
                    ;;
            esac
        ;;
    esac
}

(( $+functions[_mycommand_commands] )) ||
_mycommand_commands() {
    local commands; commands=()
    (( ${words[(I)--all(|[=:]*)]} )) || commands+=('sub:A subcommand.')
    _describe -t commands 'mycommand commands' commands "$@"
}

(( $+functions[_mycommand__sub_commands] )) ||
_mycommand__sub_commands() {
    local commands; commands=()
    _describe -t commands 'mycommand sub commands' commands "$@"
}

if [ "$funcstack[1]" = "_mycommand" ]; then
    _mycommand "$@"
else
    compdef _mycommand mycommand
fi
