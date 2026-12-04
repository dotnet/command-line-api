# fish completions for mycommand

function _mycommand
    set -l tokens (commandline -opc)
    
    set -l state 0
    set -l i 2
    while test $i -le (count $tokens)
        set -l word $tokens[$i]
        switch $state
            case 0
                switch $word
                    case sub
                        set state 1
                    case other
                        set state 2
                end
        end
        set i (math $i + 1)
    end
    
    switch $state
        case 0
            if not contains -- '--all' $tokens; and not contains -- '-a' $tokens
                printf '%s\t%s\n' 'sub' 'Conflicts with --all.'
            end
            printf '%s\t%s\n' 'other' 'No conflicts.'
            printf '%s\n' '--all'
            printf '%s\n' '-a'
            printf '%s\n' '--keep'
        case 1
            printf '%s\n' '--keep'
        case 2
            printf '%s\n' '--all'
            printf '%s\n' '-a'
            printf '%s\n' '--keep'
    end
end

complete -c mycommand -f -a '(_mycommand)'
