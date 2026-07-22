#!/usr/bin/env bash
_mycommand() {

    cur="${COMP_WORDS[COMP_CWORD]}" 
    prev="${COMP_WORDS[COMP_CWORD-1]}" 
    COMPREPLY=()
    
    opts="--option" 
    opts="$opts ($(command) $variable back\slash display ' " $ ` \ double"quote semi;pipe|amp&parens()brackets[]colon:glob*? single'quote value with spaces `command`)" 
    
    if [[ $COMP_CWORD == "1" ]]; then
        COMPREPLY=( $(compgen -W "$opts" -- "$cur") )
        return
    fi
    
    case $prev in
        --option)
            COMPREPLY=( $(compgen -W "$(command) $variable back\slash display ' " $ ` \ double"quote semi;pipe|amp&parens()brackets[]colon:glob*? single'quote value with spaces `command`" -- "$cur") )
            return
        ;;
    esac
    
    COMPREPLY=( $(compgen -W "$opts" -- "$cur") )
}



complete -F _mycommand mycommand