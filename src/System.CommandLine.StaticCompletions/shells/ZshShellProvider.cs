// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.CodeDom.Compiler;
using System.CommandLine.Completions;
using System.CommandLine.StaticCompletions.Resources;

namespace System.CommandLine.StaticCompletions.Shells;

public class ZshShellProvider : IShellProvider
{
    public string ArgumentName => ShellNames.Zsh;

    public string Extension => "zsh";

    public string HelpDescription => Strings.ZshShellProvider_HelpDescription;

    // override the ToString method to return the argument name so that CLI help is cleaner for 'default' values
    public override string ToString() => ArgumentName;

    /// <summary>
    /// The <c>_arguments</c> state name for dynamic values. A spec whose action is <c>-&gt;suggest</c> makes
    /// <c>_arguments</c> set <c>$state</c> to this name, and the <c>case $state</c> block that
    /// <see cref="GenerateDynamicCompleter"/> writes then asks the application for candidates.
    /// </summary>
    private const string StateName = "suggest";

    public string GenerateCompletions(Command command)
    {
        var binaryName = command.Name;
        using var textWriter = new StringWriter { NewLine = "\n" };
        using var writer = new IndentedTextWriter(textWriter);
        string[] pathToCurrentCommand = [command.Name];


        WriteFunctionPreamble(binaryName, writer);

        writer.Indent++;
        writer.WriteLine(ArgumentsHandler);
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
        WriteEntryPoint(binaryName, writer);
        writer.Flush();
        return textWriter.ToScript();
    }

    /// <summary>
    /// Writes the <c>#compdef</c> header and the start of the root completion function.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item><c>#compdef</c> tells <c>compinit</c> which command the file completes when it is on <c>$fpath</c>.</item>
    /// <item><c>is-at-least</c> selects the <c>_arguments</c> flags: <c>-s</c> allows bundled single-letter options,
    /// <c>-S</c> (zsh 5.2 and later) stops option parsing at <c>--</c>, and <c>-C</c> lets actions set
    /// <c>$curcontext</c> so that <c>-&gt;state</c> actions work.</item>
    /// <item>The <c>local</c> declarations keep the variables that <c>_arguments</c> sets
    /// (<c>state</c>, <c>line</c>, <c>opt_args</c>, and others) inside this function.</item>
    /// </list>
    /// </remarks>
    private static void WriteFunctionPreamble(string binaryName, IndentedTextWriter writer)
    {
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
    }

    /// <summary>
    /// Writes the code that runs when zsh loads the file. When <c>compinit</c> autoloads the file as the
    /// <c>_binary</c> function, <c>$funcstack[1]</c> is that function, so the completion runs at once.
    /// When the user sources the file directly, <c>compdef</c> registers the function for the binary instead.
    /// </summary>
    private static void WriteEntryPoint(string binaryName, IndentedTextWriter writer)
    {
        writer.WriteLine($$"""
if [ "$funcstack[1]" = "_{{binaryName}}" ]; then
    _{{binaryName}} "$@"
else
    compdef _{{binaryName}} {{binaryName}}
fi
""");
    }

    /// <summary>
    /// Writes one <c>_arguments</c> spec per option name and argument of the command.
    /// </summary>
    /// <remarks>
    /// An option spec is <c>'[*]name[description]'</c> for a flag, and <c>'[*]name=[description]:helpname:action'</c>
    /// for an option that takes a value; the leading <c>*</c> allows the option more than once. An argument spec is
    /// <c>'[:|*:]:name -- description:action'</c>, where <c>:</c> marks an optional argument and <c>*:</c> a
    /// rest argument. Each spec is single-quoted, so descriptions and values are escaped for both the quotes
    /// and the <c>_arguments</c> parser (see <see cref="WriteHelp"/> and <see cref="WriteValue"/>).
    /// </remarks>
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
                    WriteHelp(writer, option.Description);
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
                    WriteHelp(writer, option.Description);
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
                WriteHelp(writer, description);
            }
            var staticCompletions = arg.IsDynamic ? null : arg.GetCompletions(Completions.CompletionContext.Empty).ToArray();
            WriteValueExpression(writer, arg, arg.IsDynamic, staticCompletions);
        }

        if (command.Subcommands.Any(c => !c.Hidden))
        {
            // the first remaining word is completed from the subcommand list, and the words after it
            // set $state to the command name so that GenerateSubcommandList can complete them
            writer.Write("\":: :_");
            writer.WriteJoined(commandPathForThisCommand, "__");
            writer.WriteLine("_commands\" \\");
            writer.Write("\"*::: :->");
            writer.Write(command.Name);
            writer.WriteLine("\" \\");
        }

        // ret=0 tells the completion system that candidates were added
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
    /// <remarks>
    /// <list type="bullet">
    /// <item><c>:-&gt;suggest</c> hands dynamic values to <see cref="GenerateDynamicCompleter"/>.</item>
    /// <item><c>:_files</c> and <c>:_urls</c> use the zsh completion functions for file and URL values.</item>
    /// <item><c>:((value\:"description" ...))</c> lists static values with descriptions.</item>
    /// <item><c>:(value ...)</c> lists static values without descriptions.</item>
    /// <item><c>: </c> offers no values but still tells <c>_arguments</c> that a value is expected.</item>
    /// </list>
    /// </remarks>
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
                WriteHelp(writer, completion.Documentation ?? completion.Detail ?? completion.Label);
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


    /// <summary>
    /// Writes the <c>case $state</c> block that completes the words after a subcommand name.
    /// </summary>
    /// <remarks>
    /// The <c>*::: :-&gt;command</c> spec sets <c>$state</c> to the command name and leaves the remaining words in
    /// <c>$line</c>. The block then shifts the subcommand word back into <c>$words</c>, increments <c>CURRENT</c>
    /// to match, and extends <c>curcontext</c>, so the nested <c>_arguments</c> call sees the subcommand as its
    /// command word. A <c>case</c> on the subcommand word selects the specs for that subcommand.
    /// </remarks>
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
            writer.WriteLine(ArgumentsHandler);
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

    /// <summary>
    /// Writes the <c>case</c> branch for <see cref="StateName"/>, which asks the application for dynamic candidates.
    /// </summary>
    /// <remarks>
    /// The binary receives <c>[suggest:N]</c>, where N is the length of <c>$original_args</c> (the cursor is at
    /// the end of the line), and the command line as one argument. <c>${(f)result}</c> splits the output into one
    /// candidate per line, and <c>_describe</c> offers them. Candidates are only stored in an array and passed as
    /// data, never evaluated. <c>2&gt;/dev/null</c> keeps application errors out of the terminal.
    /// </remarks>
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

    /// <summary>
    /// Writes a <c>_&lt;path&gt;_commands</c> function for each command, which offers the command's subcommands and
    /// their descriptions through <c>_describe</c>. The <c>(( $+functions[...] )) ||</c> guard keeps a function that
    /// is already defined, so the user can override it. Each entry is a single-quoted <c>name:description</c> pair.
    /// </summary>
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
                WriteHelp(writer, subcommand.Description);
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

    /// <summary>
    /// Writes help text for an option, argument, or subcommand description. The text sits inside square brackets or
    /// after a colon in a single-quoted spec that <c>_arguments</c> and <c>_describe</c> parse again, so the characters
    /// that are special to those parsers are escaped with a backslash, and single quotes close and reopen the spec.
    /// </summary>
    private static void WriteHelp(IndentedTextWriter writer, string? value) =>
        writer.WriteEscaped<ZshHelpEscaper>(value);

    private readonly struct ZshHelpEscaper : IShellEscaper
    {
        public static string SpecialCharacters => "\\\"'[]:$`";

        public static void WriteEscaped(TextWriter writer, char character)
        {
            if (character == '\'')
            {
                writer.Write("'\\''");
                return;
            }

            writer.Write('\\');
            writer.Write(character);
        }
    }
    /// <summary>
    /// Writes a value for an <c>_arguments</c> action. <c>_arguments</c> evaluates value expressions a second time,
    /// so the value is single-quoted for that evaluation, and those quotes are escaped for the outer single-quoted spec.
    /// </summary>
    private static void WriteValue(IndentedTextWriter writer, string value) =>
        writer.WriteDoublySingleQuoted(value);

    /// <summary>
    /// Starts an <c>_arguments</c> call with the flags chosen in <see cref="WriteFunctionPreamble"/>.
    /// The <c>:</c> ends the <c>_arguments</c> flags, so a spec that starts with <c>-</c> is not read as a flag,
    /// and the trailing backslash continues the call on the next line, where the specs follow.
    /// </summary>
    private const string ArgumentsHandler = "_arguments \"${_arguments_options[@]}\" : \\";

    private static string[] AppendCommandToPath(string[] path, Command command) =>
        path.Length == 0 ? [command.Name] : [.. path, command.Name];
}
