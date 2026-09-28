#!/usr/bin/env bash

_mycommand() {

    cur="${COMP_WORDS[COMP_CWORD]}" 
    prev="${COMP_WORDS[COMP_CWORD-1]}" 
    COMPREPLY=()
    
    opts=''\''--option'\'' '\''$(command)'\'' '\''$variable'\'' '\''back\slash'\'' '\''insert '\''\'\'''\'' " $ ` \'\'' '\''double"quote'\'' '\''line break'\'' '\''semi;pipe|amp&parens()brackets[]colon:glob*?'\'' '\''single'\''\'\'''\''quote'\'' '\''tab value'\'' '\''typographic‘single’quotes‚and‛more'\'' '\''value with spaces'\'' '\''`command`'\'''
    
    if [[ $COMP_CWORD == "1" ]]; then
        while IFS= read -r completion; do COMPREPLY+=("$completion"); done < <(compgen -W "$opts" -- "$cur")
        local -a unique_completions=()
for completion in "${COMPREPLY[@]}"; do
    local duplicate=false
    for existing in "${unique_completions[@]}"; do
        if [[ "$existing" == "$completion" ]]; then
            duplicate=true
            break
        fi
    done
    if [[ "$duplicate" == false ]]; then
        unique_completions+=("$completion")
    fi
done
COMPREPLY=("${unique_completions[@]}")
        return
    fi
    
    case $prev in
        --option)
            while IFS= read -r completion; do COMPREPLY+=("$completion"); done < <(compgen -W ''\''$(command)'\'' '\''$variable'\'' '\''back\slash'\'' '\''insert '\''\'\'''\'' " $ ` \'\'' '\''double"quote'\'' '\''line break'\'' '\''semi;pipe|amp&parens()brackets[]colon:glob*?'\'' '\''single'\''\'\'''\''quote'\'' '\''tab value'\'' '\''typographic‘single’quotes‚and‛more'\'' '\''value with spaces'\'' '\''`command`'\''' -- "$cur")
            return
        ;;
    esac
    
    while IFS= read -r completion; do COMPREPLY+=("$completion"); done < <(compgen -W "$opts" -- "$cur")
    local -a unique_completions=()
for completion in "${COMPREPLY[@]}"; do
    local duplicate=false
    for existing in "${unique_completions[@]}"; do
        if [[ "$existing" == "$completion" ]]; then
            duplicate=true
            break
        fi
    done
    if [[ "$duplicate" == false ]]; then
        unique_completions+=("$completion")
    fi
done
COMPREPLY=("${unique_completions[@]}")
}



complete -F _mycommand mycommand