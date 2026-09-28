// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Buffers;
using System.CodeDom.Compiler;
using System.CommandLine.Completions;
using System.Text;
using System.CommandLine.StaticCompletions.Resources;

namespace System.CommandLine.StaticCompletions.Shells;

public class ZshShellProvider : IShellProvider
{
    public string ArgumentName => ShellNames.Zsh;

    public string Extension => "zsh";

    public string HelpDescription => Strings.ZshShellProvider_HelpDescription;

    // override the ToString method to return the argument name so that CLI help is cleaner for 'default' values
    public override string ToString() => ArgumentName;

    private const string StateName = "suggest";

    public string GenerateCompletions(Command command)
    {
        var binaryName = command.Name;
        using var textWriter = new StringWriter { NewLine = "\n" };
        using var writer = new IndentedTextWriter(textWriter);
        string[] pathToCurrentCommand = [command.Name];


        writer.WriteLine($"#compdef {binaryName}");
        writer.WriteLine();
        writer.WriteLine("autoload -U is-at-least");
        writer.WriteLine();
        // TODO: if the CLI grammar doesn't support option bundling, remove -s from these options. -s is the bundling option for _arguments
        writer.WriteLine($$"""
_{{binaryName}}() {
    typeset -A opt_args
    typeset -a _arguments_options
    local ret=1

    if is-at-least 5.2; then
        _arguments_options=(-s -S -C)
    else
        _arguments_options=(-s -C)
    fi

    local context curcontext="$curcontext" state state_descr line
""");

        writer.Indent++;
        writer.WriteLine(ArgumentsHandler());
        writer.Indent++;
        GenerateOptionsAndArgumentsForCommand(binaryName, pathToCurrentCommand, command, writer);
        writer.Indent--;

        // tiny hack here - for dynamic completions we need to know what the entire command line is,
        // so we stash it in a variable and then use it in the dynamic completion handlers
        writer.WriteLine($$"""local original_args="{{binaryName}} ${line[@]}" """);

        writer.Indent--;
        writer.Indent++;
        GenerateSubcommandList(binaryName, pathToCurrentCommand, command, writer);
        writer.Indent--;
        writer.WriteLine("}");
        writer.WriteLine();

        GenerateSubcommandHandlers(pathToCurrentCommand, command, writer);
        writer.Indent--;
        writer.WriteLine($$"""
if [ "$funcstack[1]" = "_{{binaryName}}" ]; then
    _{{binaryName}} "$@"
else
    compdef _{{binaryName}} {{binaryName}}
fi
""");
        writer.Flush();
        return textWriter.ToString();
    }

    private static void GenerateOptionsAndArgumentsForCommand(string binaryName, string[] commandPathForThisCommand, Command command, IndentedTextWriter writer)
    {
        var shouldWriteDynamicCompleter = false;
        foreach (var option in command.HierarchicalOptions())
        {
            var optionNames = option.Names();
            if (!optionNames.Any(IsZshOptionName))
            {
                continue;
            }

            var multiplicity = option.Arity.MaximumNumberOfValues > 1 ? "*" : "";
            var helpText = SanitizeHelp(option.Description);
            if (option.IsFlag())
            {
                foreach (var name in optionNames)
                {
                    if (!IsZshOptionName(name))
                    {
                        continue;
                    }

                    writer.Write('\'');
                    writer.Write(multiplicity);
                    writer.Write(name);
                    writer.Write('[');
                    writer.Write(helpText);
                    writer.WriteLine("]' \\");
                }
            }
            else
            {
                if (option.IsDynamic)
                {
                    shouldWriteDynamicCompleter = true;
                }
                var argumentName = option.HelpName ?? " ";
                var staticCompletions = option.IsDynamic ? null : option.GetCompletions(Completions.CompletionContext.Empty).ToArray();
                foreach (var name in optionNames)
                {
                    if (!IsZshOptionName(name))
                    {
                        continue;
                    }

                    writer.Write('\'');
                    writer.Write(multiplicity);
                    writer.Write(name);
                    writer.Write("=[");
                    writer.Write(helpText);
                    writer.Write("]:");
                    writer.Write(argumentName);
                    WriteValueExpression(writer, option, option.IsDynamic, staticCompletions);
                }
            }
        }

        var catch_all_emitted = false;
        foreach (var arg in command.Arguments)
        {
            if (arg.Hidden)
            {
                continue;
            }

            var isMultiValued = arg.Arity.MaximumNumberOfValues > 1;
            if (catch_all_emitted && isMultiValued)
            {
                continue;
            }

            string cardinality = "";
            if (isMultiValued && command.Subcommands.Count == 0)
            {
                catch_all_emitted = true;
                cardinality = "*:";
            }
            else if (arg.Arity.MinimumNumberOfValues == 0)
            {
                cardinality = ":";
            }

            if (arg.IsDynamic)
            {
                shouldWriteDynamicCompleter = true;
            }
            writer.Write('\'');
            writer.Write(cardinality);
            writer.Write(':');
            writer.Write(arg.Name);
            if (arg.Description is string description)
            {
                writer.Write(" -- ");
                writer.Write(SanitizeHelp(description));
            }
            var staticCompletions = arg.IsDynamic ? null : arg.GetCompletions(Completions.CompletionContext.Empty).ToArray();
            WriteValueExpression(writer, arg, arg.IsDynamic, staticCompletions);
        }

        if (command.Subcommands.Any(c => !c.Hidden))
        {
            writer.Write("\":: :_");
            WriteJoined(writer, commandPathForThisCommand, "__");
            writer.WriteLine("_commands\" \\");
            writer.Write("\"*::: :->");
            writer.Write(command.Name);
            writer.WriteLine("\" \\");
        }

        writer.WriteLine("&& ret=0");

        if (shouldWriteDynamicCompleter)
        {
            writer.WriteLine("case $state in");
            writer.Indent++;
            GenerateDynamicCompleter(binaryName, writer);
            writer.Indent--;
            writer.WriteLine("esac");
        }
    }

    /// <summary>
    /// Writes the value action of an <c>_arguments</c> spec, followed by the spec's closing quote and line continuation.
    /// </summary>
    private static void WriteValueExpression(IndentedTextWriter writer, Symbol symbol, bool isDynamic, CompletionItem[]? staticCompletions)
    {
        if (isDynamic)
        {
            writer.Write(":->");
            writer.Write(StateName);
        }
        else if (staticCompletions is null || staticCompletions.Length == 0)
        {
            //TODO: attempt to do zsh helpers here
            if (symbol is Option<FileInfo> || symbol is Argument<FileInfo>)
            {
                writer.Write(":_files");
            }
            else if (symbol is Option<Uri> || symbol is Argument<Uri>)
            {
                writer.Write(":_urls");
            }
            else
            {
                writer.Write(": ");
            }
        }
        else if (staticCompletions.Any(c => c.InsertText is not null || c.Detail is not null || c.Documentation is not null))
        {
            // since any item had 'help', we use the help form of value completions.
            // note the double parens - this ensures that the descriptions are parsed and not treated as part of the value
            // syntax here is value\:"helptext"
            writer.Write(":((");
            for (var index = 0; index < staticCompletions.Length; index++)
            {
                var completion = staticCompletions[index];
                WriteValue(writer, completion.InsertText ?? completion.Label);
                writer.Write("\\:\"");
                writer.Write(SanitizeHelp(completion.Documentation ?? completion.Detail ?? completion.Label));
                writer.Write('"');
                writer.Write(' ');
            }
            writer.Write("))");
        }
        else
        {
            // since none have help, we use the raw form
            writer.Write(":(");
            for (var index = 0; index < staticCompletions.Length; index++)
            {
                if (index > 0)
                {
                    writer.Write(' ');
                }
                WriteValue(writer, staticCompletions[index].InsertText ?? staticCompletions[index].Label);
            }
            writer.Write(')');
        }
        writer.WriteLine("' \\");
    }

    private static void WriteJoined(IndentedTextWriter writer, string[] values, string separator)
    {
        for (var index = 0; index < values.Length; index++)
        {
            if (index > 0)
            {
                writer.Write(separator);
            }
            writer.Write(values[index]);
        }
    }
    private static void GenerateSubcommandList(string binaryName, string[] pathToCurrentCommand, Command command, IndentedTextWriter writer)
    {
        if (command.Subcommands.Count == 0)
        {
            return;
        }

        writer.WriteLine("case $state in");
        writer.Indent++;
        writer.WriteLine($"({command.Name})");
        writer.Indent++;
        // skip hidden arguments and any arguments inherited from parent commands when computing the
        // position of this subcommand's word on the line - those don't show up as positional slots
        // that the user actually types, but they would throw off the counting if included.
        var parentArguments = command.Parents.OfType<Command>().SelectMany(parent => parent.Arguments).Select(arg => arg.Name).ToHashSet();
        var pos = command.Arguments.Where(a => !parentArguments.Contains(a.Name) && !a.Hidden).Count() + 1;
        writer.WriteLine($$"""words=($line[{{pos}}] "${words[@]}")""");
        writer.WriteLine("(( CURRENT += 1 ))");
        writer.WriteLine($"curcontext=\"${{curcontext%:*:*}}:{string.Join('-', pathToCurrentCommand)}-command-$line[{pos}]:\"");
        writer.WriteLine($"case $line[{pos}] in");
        writer.Indent++;

        foreach (var subcommand in command.Subcommands.Where(c => !c.Hidden))
        {
            var pathToSubcommand = AppendCommandToPath(pathToCurrentCommand, subcommand);
            // generate help stubs for this subcommand
            writer.WriteLine($"({subcommand.Name})");
            writer.Indent++;
            writer.WriteLine(ArgumentsHandler());
            writer.Indent++;
            GenerateOptionsAndArgumentsForCommand(binaryName, pathToSubcommand, subcommand, writer);
            GenerateSubcommandList(binaryName, pathToSubcommand, subcommand, writer);
            writer.Indent--;
            writer.WriteLine(";;");
            writer.Indent--;
        }
        writer.Indent--;
        writer.WriteLine("esac");
        writer.Indent--;
        writer.WriteLine(";;");
        writer.Indent--;
        writer.WriteLine("esac");
    }

    private static void GenerateDynamicCompleter(string binaryName, IndentedTextWriter writer)
    {
        writer.WriteLine($"({StateName})");
        writer.Indent++;
        writer.WriteLine("local completions=()");
        writer.WriteLine($"local result=$({binaryName} \"[{StateName}:${{#original_args}}]\" \"${{original_args}}\" 2>/dev/null)");
        writer.WriteLine("for line in ${(f)result}; do");
        writer.Indent++;
        writer.WriteLine("""completions+=("$line")""");
        writer.Indent--;
        writer.WriteLine("done");
        writer.WriteLine("_describe 'completions' $completions && ret=0");
        writer.Indent--;
        writer.WriteLine(";;");
    }

    private static void GenerateSubcommandHandlers(string[] pathToThisCommand, Command command, IndentedTextWriter writer)
    {

        var unique_command_name = string.Join("__", pathToThisCommand);

        writer.WriteLine($"(( $+functions[_{unique_command_name}_commands] )) ||");
        writer.WriteLine($"_{unique_command_name}_commands() {{");
        writer.Indent++;
        writer.Write("local commands; ");
        if (command.Subcommands.Where(s => !s.Hidden).Count() > 0)
        {
            writer.WriteLine("commands=(");
            writer.Indent++;
            foreach (var subcommand in command.Subcommands.Where(s => !s.Hidden))
            {
                writer.Write('\'');
                writer.Write(subcommand.Name);
                writer.Write(':');
                writer.Write(SanitizeHelp(subcommand.Description));
                writer.WriteLine("' \\");
            }
            writer.Indent--;
            writer.WriteLine(")");
        }
        else
        {
            writer.WriteLine("commands=()");
        }
        writer.WriteLine($"_describe -t commands '{string.Join(' ', pathToThisCommand)} commands' commands \"$@\"");
        writer.Indent--;
        writer.WriteLine("}");
        writer.WriteLine();


        foreach (var subcommand in command.Subcommands.Where(c => !c.Hidden))
        {
            var pathToSubcommand = AppendCommandToPath(pathToThisCommand, subcommand);
            GenerateSubcommandHandlers(pathToSubcommand, subcommand, writer);
        }
    }

    private static bool IsZshOptionName(string name) => name.StartsWith("-", StringComparison.Ordinal);

    private static readonly SearchValues<char> s_helpSpecialCharacters = SearchValues.Create("\\\"'[]:$`\r\n\t");

    private static string SanitizeHelp(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return value ?? "";
        }

        var firstSpecial = value.AsSpan().IndexOfAny(s_helpSpecialCharacters);
        if (firstSpecial < 0)
        {
            return value;
        }

        var sanitized = new StringBuilder(value.Length + 8).Append(value.AsSpan(0, firstSpecial));

        for (var index = firstSpecial; index < value.Length; index++)
        {
            var character = value[index];
            var replacement = character switch
            {
                '\\' => "\\\\",
                '"' => "\\\"",
                '\'' => "'\\''",
                '[' => "\\[",
                ']' => "\\]",
                ':' => "\\:",
                '$' => "\\$",
                '`' => "\\`",
                '\r' or '\n' or '\t' => " ",
                _ => null
            };

            if (replacement is null)
            {
                sanitized.Append(character);
                continue;
            }

            sanitized.Append(replacement);

            if (character == '\r' && index + 1 < value.Length && value[index + 1] == '\n')
            {
                index++;
            }
        }

        return sanitized.ToString();
    }

    /// <summary>
    /// Writes a value for an <c>_arguments</c> action. <c>_arguments</c> evaluates value expressions a second time,
    /// so the value is single-quoted for that evaluation, and those quotes are escaped for the outer single-quoted spec.
    /// </summary>
    private static void WriteValue(IndentedTextWriter writer, string value) =>
        writer.WriteDoublySingleQuoted(value);
    private static string ArgumentsHandler() => "_arguments \"${_arguments_options[@]}\" : \\";

    private static string[] AppendCommandToPath(string[] path, Command command) =>
        path.Length == 0 ? [command.Name] : [.. path, command.Name];
}
