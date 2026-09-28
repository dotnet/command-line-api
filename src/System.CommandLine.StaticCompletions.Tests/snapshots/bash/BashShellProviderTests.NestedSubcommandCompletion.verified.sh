#!/usr/bin/env bash

_mycommand() {

    cur="${COMP_WORDS[COMP_CWORD]}" 
    prev="${COMP_WORDS[COMP_CWORD-1]}" 
    COMPREPLY=()
    
    opts=''\''subcommand'\'''
    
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
    
    case ${COMP_WORDS[1]} in
        (subcommand)
            _mycommand_subcommand 2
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

_mycommand_subcommand() {

    cur="${COMP_WORDS[COMP_CWORD]}" 
    prev="${COMP_WORDS[COMP_CWORD-1]}" 
    COMPREPLY=()
    
    opts=''\''nested'\'''
    
    if [[ $COMP_CWORD == "$1" ]]; then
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
    
    case ${COMP_WORDS[$1]} in
        (nested)
            _mycommand_subcommand_nested $(($1+1))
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

_mycommand_subcommand_nested() {

    cur="${COMP_WORDS[COMP_CWORD]}" 
    prev="${COMP_WORDS[COMP_CWORD-1]}" 
    COMPREPLY=()
    
    opts=''
    
    if [[ $COMP_CWORD == "$1" ]]; then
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