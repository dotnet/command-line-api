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
                    case --option
                        set i (math $i + 1)
                end
        end
        set i (math $i + 1)
    end
    
    set -l opt_index 0
    if test (count $tokens) -ge 2
        for j in (seq (count $tokens) -1 2)
            if string match -q -- '-*' $tokens[$j]
                set opt_index $j
                break
            end
        end
    end
    
    if test $opt_index -gt 0
        set -l opt $tokens[$opt_index]
        set -l values_after (math (count $tokens) - $opt_index)
        switch $state
            case 0
                switch $opt
                    case --option
                        if test $values_after -lt 1
                            printf '%s\n' '$(command)'
                            printf '%s\n' '$variable'
                            printf '%s\n' 'back\\slash'
                            printf '%s\t%s\n' 'insert \' " $ ` \\' 'documentation \' " $ ` \\ second line'
                            printf '%s\n' 'double"quote'
                            printf '%s\n' 'line break'
                            printf '%s\n' 'semi;pipe|amp&parens()brackets[]colon:glob*?'
                            printf '%s\n' 'single\'quote'
                            printf '%s\n' 'tab value'
                            printf '%s\n' 'typographic‘single’quotes‚and‛more'
                            printf '%s\n' 'value with spaces'
                            printf '%s\n' '`command`'
                            return
                        end
                end
        end
    end
    
    switch $state
        case 0
            printf '%s\n' '--option'
            printf '%s\n' '$(command)'
            printf '%s\n' '$variable'
            printf '%s\n' 'back\\slash'
            printf '%s\t%s\n' 'insert \' " $ ` \\' 'documentation \' " $ ` \\ second line'
            printf '%s\n' 'double"quote'
            printf '%s\n' 'line break'
            printf '%s\n' 'semi;pipe|amp&parens()brackets[]colon:glob*?'
            printf '%s\n' 'single\'quote'
            printf '%s\n' 'tab value'
            printf '%s\n' 'typographic‘single’quotes‚and‛more'
            printf '%s\n' 'value with spaces'
            printf '%s\n' '`command`'
    end
end

complete -c mycommand -f -a '(_mycommand)'
