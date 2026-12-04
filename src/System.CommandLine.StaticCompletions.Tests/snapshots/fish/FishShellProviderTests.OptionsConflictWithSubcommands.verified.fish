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
                end
        end
        set i (math $i + 1)
    end
    
    switch $state
        case 0
            if not string match -qr -- '^(?:--all)(?:[=:].*)?$' $tokens
                printf '%s\t%s\n' 'sub' 'A subcommand.'
            end
            printf '%s\n' '--all'
            printf '%s\n' '--verbose'
        case 1
            printf '%s\n' '--verbose'
    end
end

complete -c mycommand -f -a '(_mycommand)'
