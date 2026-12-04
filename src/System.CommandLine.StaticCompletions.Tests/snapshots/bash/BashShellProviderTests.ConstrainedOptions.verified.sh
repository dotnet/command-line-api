#!/usr/bin/env bash
_mycommand() {

    cur="${COMP_WORDS[COMP_CWORD]}" 
    prev="${COMP_WORDS[COMP_CWORD-1]}" 
    COMPREPLY=()
    
    opts="--format --output" 
    [[ " ${COMP_WORDS[*]} " == *" --yaml"[\ =:]* || " ${COMP_WORDS[*]} " == *" --raw"[\ =:]* ]] || opts="$opts --json" 
    [[ " ${COMP_WORDS[*]} " == *" --json"[\ =:]* || " ${COMP_WORDS[*]} " == *" -j"[\ =:]* ]] || opts="$opts --yaml" 
    [[ " ${COMP_WORDS[*]} " == *" --json"[\ =:]* || " ${COMP_WORDS[*]} " == *" -j"[\ =:]* ]] || opts="$opts --raw" 
    
    if [[ $COMP_CWORD == "1" ]]; then
        COMPREPLY=( $(compgen -W "$opts" -- "$cur") )
        return
    fi
    
    COMPREPLY=( $(compgen -W "$opts" -- "$cur") )
}



complete -F _mycommand mycommand