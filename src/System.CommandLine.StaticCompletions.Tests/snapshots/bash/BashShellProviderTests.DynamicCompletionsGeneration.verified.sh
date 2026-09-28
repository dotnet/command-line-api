#!/usr/bin/env bash

_mycommand() {

    cur="${COMP_WORDS[COMP_CWORD]}" 
    prev="${COMP_WORDS[COMP_CWORD-1]}" 
    COMPREPLY=()
    
    opts=''\''--name'\'''
    
    if [[ $COMP_CWORD == "1" ]]; then
        while IFS= read -r completion; do COMPREPLY+=("$completion"); done < <(compgen -W "$opts" -- "$cur")
        while IFS= read -r completion; do [[ $completion == "$cur"* ]] && COMPREPLY+=("$completion"); done < <(${COMP_WORDS[0]} "[suggest:${COMP_POINT}]" "${COMP_LINE}" 2>/dev/null)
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
        --name)
            while IFS= read -r completion; do [[ $completion == "$cur"* ]] && COMPREPLY+=("$completion"); done < <(${COMP_WORDS[0]} "[suggest:${COMP_POINT}]" "${COMP_LINE}" 2>/dev/null)
            return
        ;;
    esac
    
    while IFS= read -r completion; do COMPREPLY+=("$completion"); done < <(compgen -W "$opts" -- "$cur")
    while IFS= read -r completion; do [[ $completion == "$cur"* ]] && COMPREPLY+=("$completion"); done < <(${COMP_WORDS[0]} "[suggest:${COMP_POINT}]" "${COMP_LINE}" 2>/dev/null)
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