// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.CodeDom.Compiler;
using System.CommandLine.Completions;
using System.CommandLine.StaticCompletions.Resources;

namespace System.CommandLine.StaticCompletions.Shells;

public class BashShellProvider : IShellProvider
{
    public string ArgumentName => ShellNames.Bash;

    public string Extension => "sh";

    public string HelpDescription => Strings.BashShellProvider_HelpDescription;

    // override the ToString method to return the argument name so that CLI help is cleaner for 'default' values
    public override string ToString() => ArgumentName;

    public string GenerateCompletions(Command command)
    {
        var initialFunctionName = command.FunctionName().MakeSafeFunctionName();
        using var textWriter = new StringWriter { NewLine = "\n" };
        using var writer = new IndentedTextWriter(textWriter);
        writer.WriteLine("#!/usr/bin/env bash");
        writer.WriteLine();
        GenerateCommandsCompletions([], command, isNestedCommand: false, writer);
        writer.WriteLine();
        writer.WriteLine();
        // register the root function as the completion function (-F) for the binary name
        writer.Write($"complete -F {initialFunctionName} {command.Name}");
        writer.Flush();
        return textWriter.ToScript();
    }

    private void GenerateCommandsCompletions(
        string[] parentCommandNames,
        Command command,
        bool isNestedCommand,
        IndentedTextWriter writer)
    {
        var functionName = command.FunctionName(parentCommandNames).MakeSafeFunctionName();

        // Each nested function receives the index in COMP_WORDS of its own command word as $1.
        // dollarOne is that index, and subcommandArgument is the index passed to a subcommand's function.
        var dollarOne = !isNestedCommand ? "1" : "$1";
        var subcommandArgument = !isNestedCommand ? "2" : "$(($1+1))";

        // generate the words for options and subcommands
        var visibleSubcommands = command.Subcommands.Where(c => !c.Hidden).ToArray();
        var completionWords = new List<string>();
        foreach (var subcommand in visibleSubcommands)
        {
            completionWords.Add(subcommand.Name);
        }
        // notably, do not generate completions for all option aliases - since a user is tab-completing we can use the longest forms
        foreach (var option in command.HierarchicalOptions())
        {
            completionWords.Add(option.Name);
        }
        var hasDynamicArguments = false;
        foreach (var argument in command.Arguments)
        {
            if (argument.Hidden)
            {
                continue;
            }

            if (argument.IsDynamic)
            {
                hasDynamicArguments = true;
                continue;
            }

            foreach (var completion in argument.GetCompletions(CompletionContext.Empty))
            {
                completionWords.Add(completion.InsertText ?? completion.Label);
            }
        }

        // write the overall completion function shell
        writer.WriteLine($"{functionName}() {{");
        writer.WriteLine();
        writer.Indent++;

        WriteState(writer);
        writer.WriteLine();

        // fill in a set of completions for all of the subcommands and flag options for the top-level command
        writer.Write("opts=");
        WriteStaticWordList(writer, completionWords);
        writer.WriteLine();
        writer.WriteLine();

        // emit a short-circuit for when the first argument index (COMP_CWORD) is 1 (the top-level command word)
        // in this short-circuit we'll just use the choices we set up above in $opts
        writer.WriteLine($"""if [[ $COMP_CWORD == "{dollarOne}" ]]; then""");
        writer.Indent++;
        writer.WriteLine(OptsChoicesPrompt);
        if (hasDynamicArguments)
        {
            writer.WriteLine(DynamicChoicesPrompt);
        }
        writer.WriteLine(DeduplicatePrompt);
        writer.WriteLine("return");
        writer.Indent--;
        writer.WriteLine("fi");
        writer.WriteLine();

        // generate how to handle completions for options or flags
        WriteOptionHandlers(command, writer);

        // finally subcommand completions - these are going to emit calls to subcommand completion functions that we'll emit at the end of this method
        if (visibleSubcommands.Length > 0)
        {
            writer.WriteLine($"case ${{COMP_WORDS[{dollarOne}]}} in");
            writer.Indent++;
            foreach (var subcommand in visibleSubcommands)
            {
                writer.WriteLine($"({subcommand.Name})");
                writer.Indent++;
                writer.WriteLine($"{functionName}_{subcommand.Name} {subcommandArgument}");
                writer.WriteLine("return");
                writer.WriteLine(";;");
                writer.WriteLine();
                writer.Indent--;
            }
            writer.Indent--;
            writer.WriteLine("esac");
            writer.WriteLine();
        }

        // write the final trailer for the overall completion script
        writer.WriteLine(OptsChoicesPrompt);
        if (hasDynamicArguments)
        {
            writer.WriteLine(DynamicChoicesPrompt);
        }
        writer.WriteLine(DeduplicatePrompt);
        writer.Indent--;
        writer.WriteLine("}");
        writer.WriteLine();

        // annnnd flush!
        string[] parentCommandNamesForSubcommands = [.. parentCommandNames, command.Name];
        foreach (var subcommand in visibleSubcommands)
        {
            GenerateCommandsCompletions(parentCommandNamesForSubcommands, subcommand, isNestedCommand: true, writer);
        }
    }

    /// <summary>
    /// Initializes the completion state at the start of each completion function:
    /// <c>cur</c> is the word being completed, <c>prev</c> is the word before it (used to find the option whose
    /// value is being completed), and <c>COMPREPLY</c>, the array bash reads the candidates from, starts empty.
    /// </summary>
    private static void WriteState(IndentedTextWriter writer)
    {
        // each line is written separately so that IndentedTextWriter indents every line
        writer.WriteLine("""cur="${COMP_WORDS[COMP_CWORD]}" """);
        writer.WriteLine("""prev="${COMP_WORDS[COMP_CWORD-1]}" """);
        writer.WriteLine("COMPREPLY=()");
    }

    /// <summary>
    /// Adds the candidates that the application's <c>[suggest]</c> directive returns for dynamic completions.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item><c>${COMP_WORDS[0]}</c> runs the binary as the user typed it, so the call works for any install location.</item>
    /// <item><c>[suggest:${COMP_POINT}]</c> passes the cursor position, and <c>${COMP_LINE}</c> passes the whole command line as one argument.</item>
    /// <item>Each output line is one candidate. <c>IFS= read -r</c> keeps spaces and backslashes, and the
    /// <c>while</c> loop adds candidates to <c>COMPREPLY</c> as data, never through word splitting or <c>eval</c>.</item>
    /// <item>Only candidates that start with <c>$cur</c> are kept, because bash does not filter <c>COMPREPLY</c> itself.</item>
    /// <item><c>2&gt;/dev/null</c> keeps application errors out of the terminal while the user types.</item>
    /// </list>
    /// </remarks>
    private const string DynamicChoicesPrompt =
        """while IFS= read -r completion; do [[ $completion == "$cur"* ]] && COMPREPLY+=("$completion"); done < <(${COMP_WORDS[0]} "[suggest:${COMP_POINT}]" "${COMP_LINE}" 2>/dev/null)""";

    /// <summary>
    /// Adds the static words in <c>$opts</c> (subcommands, options, and static argument values) that start with <c>$cur</c>.
    /// </summary>
    /// <remarks>
    /// <c>compgen -W</c> parses <c>$opts</c> as shell words, so each word in <c>$opts</c> is single-quoted
    /// (see <see cref="WriteStaticWordList"/>). <c>compgen</c> prints one match per line, and the <c>read</c> loop adds
    /// each line to <c>COMPREPLY</c> unchanged, so a match that contains spaces stays one candidate.
    /// </remarks>
    private const string OptsChoicesPrompt =
        """while IFS= read -r completion; do COMPREPLY+=("$completion"); done < <(compgen -W "$opts" -- "$cur")""";

    /// <summary>
    /// The text before the word list of an option-value completion. It works like <see cref="OptsChoicesPrompt"/>,
    /// but the option's static values are written inline instead of read from <c>$opts</c>.
    /// </summary>
    private const string StaticChoicesPromptStart =
        """while IFS= read -r completion; do COMPREPLY+=("$completion"); done < <(compgen -W """;

    /// <summary>
    /// The text after the word list of an option-value completion: it keeps only the values that start with <c>$cur</c>.
    /// </summary>
    private const string StaticChoicesPromptEnd =
        """ -- "$cur")""";

    /// <summary>
    /// Removes duplicate candidates from <c>COMPREPLY</c> and keeps the first occurrence of each.
    /// Static and dynamic sources can return the same value, and bash would otherwise show it twice.
    /// The comparison is a quoted string comparison, so candidates are never treated as patterns.
    /// </summary>
    private const string DeduplicatePrompt =
        """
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
        """;

    /// <summary>
    /// Writes a <c>case $prev in</c> block with completion handlers for the command's options.
    /// Nothing is written when no option has completions.
    /// </summary>
    private static void WriteOptionHandlers(Command command, IndentedTextWriter writer)
    {
        var wroteHeader = false;
        List<string>? staticCompletions = null;

        foreach (var option in command.Options)
        {
            if (option.Hidden)
            {
                continue;
            }

            var isDynamic = option.IsDynamic;
            if (!isDynamic)
            {
                // do not generate completions for flags-style options - the only completion is the option's _name_
                if (option.Arity.MaximumNumberOfValues == 0)
                {
                    continue;
                }

                (staticCompletions ??= new()).Clear();
                foreach (var completion in option.GetCompletions(CompletionContext.Empty))
                {
                    staticCompletions.Add(completion.InsertText ?? completion.Label);
                }

                // if no static completions are available, then don't emit anything
                if (staticCompletions.Count == 0)
                {
                    continue;
                }
            }

            if (!wroteHeader)
            {
                writer.WriteLine("case $prev in");
                writer.Indent++;
                wroteHeader = true;
            }

            // unlike the completion-options generation, for actually implementing suggestions we should be able to handle all of the options' aliases.
            // this ensures if the user manually enters an alias we can support that usage.
            writer.Write(option.Name);
            if (option.Aliases.Count > 0)
            {
                foreach (var alias in option.Names().AsSpan(1))
                {
                    writer.Write('|');
                    writer.Write(alias);
                }
            }
            writer.WriteLine(')');
            writer.Indent++;
            if (isDynamic)
            {
                // dynamic options require a call into the app for completions
                writer.WriteLine(DynamicChoicesPrompt);
            }
            else
            {
                writer.Write(StaticChoicesPromptStart);
                WriteStaticWordList(writer, staticCompletions!);
                writer.WriteLine(StaticChoicesPromptEnd);
            }
            writer.WriteLine("return");
            writer.Indent--;
            writer.WriteLine(";;");
        }

        if (wroteHeader)
        {
            writer.Indent--;
            writer.WriteLine("esac");
            writer.WriteLine();
        }
    }

    /// <summary>
    /// Writes a single-quoted bash word containing a space-separated list of individually single-quoted words.
    /// The result is suitable for <c>compgen -W</c>, which performs another round of shell word parsing.
    /// </summary>
    private static void WriteStaticWordList(IndentedTextWriter writer, List<string> words)
    {
        writer.Write('\'');
        for (var index = 0; index < words.Count; index++)
        {
            if (index > 0)
            {
                writer.Write(' ');
            }
            writer.WriteEncoded<ShellText.DoublySingleQuotedEscaper>(words[index]);
        }
        writer.Write('\'');
    }
}