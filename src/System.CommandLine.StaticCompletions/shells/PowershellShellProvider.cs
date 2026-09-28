// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.CommandLine.StaticCompletions.Shells;

using System.CodeDom.Compiler;
using System.CommandLine;
using System.CommandLine.Completions;
using System.CommandLine.StaticCompletions.Resources;

public class PowerShellShellProvider : IShellProvider
{
    public string ArgumentName => ShellNames.PowerShell;

    public string Extension => "ps1";

    public string HelpDescription => Strings.PowershellShellProvider_HelpDescription;

    // override the ToString method to return the argument name so that CLI help is cleaner for 'default' values
    public override string ToString() => ArgumentName;

    public string GenerateCompletions(Command command)
    {
        var binaryName = command.Name;

        using var textWriter = new StringWriter { NewLine = "\n" };
        using var writer = new IndentedTextWriter(textWriter);
        WriteCompleterPreamble(binaryName, writer);
        writer.WriteLine();
        writer.Indent++;

        writer.WriteLine("$completions = @()");
        writer.WriteLine("switch ($command) {");
        writer.Indent++;
        GenerateSubcommandCompletions([], writer, command);

        writer.Indent--;
        writer.WriteLine("}");
        WriteFilterAndSort(writer);

        writer.Indent--;
        writer.WriteLine("}");
        writer.Flush();
        return textWriter.ToScript();
    }

    /// <summary>
    /// Writes the start of the argument completer and the code that finds the subcommand path.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item><c>Register-ArgumentCompleter -Native</c> registers a script block for a native (non-PowerShell) command.
    /// PowerShell passes it the word being completed, the syntax tree of the command, and the cursor position.</item>
    /// <item>The loop collects the command elements that are bare words, up to the first option, quoted or
    /// expression element, or the word being completed. They are joined with <c>;</c> into <c>$command</c>, for
    /// example <c>tool;sub;leaf</c>, which the <c>switch</c> written by <see cref="GenerateStaticCompletionsForCommand"/>
    /// compares with each command path. Only elements that PowerShell has already parsed as bare-word constants are used,
    /// so the user's input is never evaluated.</item>
    /// </list>
    /// </remarks>
    private static void WriteCompleterPreamble(string binaryName, IndentedTextWriter writer)
    {
        writer.WriteLine(
$$$"""
using namespace System.Management.Automation
using namespace System.Management.Automation.Language

Register-ArgumentCompleter -Native -CommandName '{{{binaryName}}}' -ScriptBlock {
    param($wordToComplete, $commandAst, $cursorPosition)

    $commandElements = $commandAst.CommandElements
    $command = @(
        '{{{binaryName}}}'
        for ($i = 1; $i -lt $commandElements.Count; $i++) {
            $element = $commandElements[$i]
            if ($element -isnot [StringConstantExpressionAst] -or
                $element.StringConstantType -ne [StringConstantType]::BareWord -or
                $element.Value.StartsWith('-') -or
                $element.Value -eq $wordToComplete) {
                break
            }
            $element.Value
        }) -join ';'
""");
    }

    /// <summary>
    /// Returns the completions that start with the word being completed, sorted by their display text.
    /// <c>[WildcardPattern]::Escape</c> makes wildcard characters in the typed word (<c>*</c>, <c>?</c>, <c>[</c>, and <c>]</c>)
    /// match literally in the <c>-like</c> comparison.
    /// </summary>
    private static void WriteFilterAndSort(IndentedTextWriter writer)
    {
        writer.WriteLine("$escapedWordToComplete = [WildcardPattern]::Escape($wordToComplete)");
        writer.WriteLine("$completions | Where-Object -FilterScript { $_.CompletionText -like \"$escapedWordToComplete*\" } | Sort-Object -Property ListItemText");
    }

    /// <summary>
    /// Writes one <c>[CompletionResult]::new(completionText, listItemText, resultType, toolTip)</c> entry.
    /// <paramref name="value"/> is the text that PowerShell inserts, <paramref name="name"/> is the text in the
    /// completion list, and every string is a single-quoted PowerShell literal, so no value is evaluated.
    /// </summary>
    private static void WriteCompletionResult(IndentedTextWriter writer, string name, string value, string type, string? helpText)
    {
        writer.Write("[CompletionResult]::new(");
        WritePowerShellQuoted(writer, value);
        writer.Write(", ");
        WritePowerShellQuoted(writer, name);
        writer.Write(", [CompletionResultType]::");
        writer.Write(type);
        writer.Write(", ");
        WritePowerShellQuoted(writer, helpText ?? value);
        writer.WriteLine(')');
    }

    private static void WritePowerShellQuoted(IndentedTextWriter writer, string value)
    {
        writer.Write('\'');
        writer.WriteEscaped<PowerShellSingleQuotedEscaper>(value);
        writer.Write('\'');
    }

    /// <summary>
    /// PowerShell treats the typographic single quotes as quote delimiters too, so every quote-like character
    /// is escaped by doubling it.
    /// </summary>
    private readonly struct PowerShellSingleQuotedEscaper : IShellEscaper
    {
        // U+0027 apostrophe, U+2018 left, U+2019 right, U+201A low-9, and U+201B high-reversed-9 single quotation marks
        public static string SpecialCharacters => "'\u2018\u2019\u201A\u201B";

        public static void WriteEscaped(TextWriter writer, char character)
        {
            writer.Write(character);
            writer.Write(character);
        }
    }
    /// <summary>
    /// Generates completion-list items for the names of the given option. Typically used by commands/subcommands for static lookup lists.
    /// </summary>
    private static void WriteOptionNameCompletions(IndentedTextWriter writer, Option o)
    {
        if (o.Hidden)
        {
            return;
        }

        var verboseName = o.Name;
        var helpText = o.Description;

        // generate a completion recognizer for each alias, but have it's 'commit' value
        // be the longest/most verbose for clarity
        foreach (var name in o.Names())
        {
            // differentiate casing for single character flags because powershell doesn't do case-sensitivity
            var completionValue = name.IsUpperCaseSingleCharacterFlag() ? $"{verboseName} " : verboseName;
            WriteCompletionResult(writer, name, completionValue, "ParameterName", helpText);
        }
    }

    /// <summary>
    /// Generate completions for the statically-known arguments
    /// </summary>
    private static void WriteArgumentCompletions(IndentedTextWriter writer, Argument argument)
    {
        if (argument.Hidden)
        {
            return;
        }

        if (argument.IsDynamic)
        {
            // if the argument is a not-static-friendly argument, the generated script calls into the app for completions
            return;
        }

        foreach (var completion in argument.GetCompletions(CompletionContext.Empty))
        {
            WriteCompletionResult(writer, completion.Label, completion.InsertText ?? completion.Label, "ParameterValue", completion.Documentation ?? completion.Detail ?? completion.Label);
        }
    }

    /// <summary>
    /// Generate completions for the subcommands of a given command. Each subcommand generates a list of switches for the staticly-known flags and arguments.
    /// </summary>
    internal static void GenerateSubcommandCompletions(string[] parentCommandNames, IndentedTextWriter writer, Command command)
    {
        string[] commandNameList = parentCommandNames switch
        {
            null => [command.Name],
            [] => [command.Name],
            var names => [.. names, command.Name]
        };

        GenerateStaticCompletionsForCommand(commandNameList, command, writer);

        foreach (var subcommand in command.Subcommands)
        {
            if (subcommand.Hidden)
            {
                continue;
            }
            GenerateSubcommandCompletions(commandNameList, writer, subcommand);
        }
    }

    /// <summary>
    /// Generate completions for the statically-known options, arguments, and subcommands of a given command.
    /// </summary>
    private static void GenerateStaticCompletionsForCommand(string[] commandPath, Command command, IndentedTextWriter writer)
    {
        // the switch case label is the ';'-joined command path that WriteCompleterPreamble computes
        writer.Write('\'');
        writer.WriteJoined(commandPath, ";");
        writer.WriteLine("' {");

        writer.Indent++;
        writer.WriteLine("$staticCompletions = @(");
        writer.Indent++;

        foreach (var option in command.HierarchicalOptions())
        {
            WriteOptionNameCompletions(writer, option);
        }

        var hasDynamicArguments = false;
        foreach (var argument in command.Arguments)
        {
            hasDynamicArguments |= argument.IsDynamic;
            WriteArgumentCompletions(writer, argument);
        }

        foreach (var subcommand in command.Subcommands)
        {
            if (subcommand.Hidden)
            {
                continue;
            }
            var longName = subcommand.Name;
            var description = subcommand.Description;
            foreach (var subcommandName in subcommand.Names())
            {
                WriteCompletionResult(writer, subcommandName, longName, "ParameterValue", description);
            }
        }

        writer.Indent--;
        writer.WriteLine(")");

        writer.WriteLine("$completions += $staticCompletions");

        if (hasDynamicArguments)
        {
            GenerateDynamicCompletionsCall(commandPath[0], writer);
        }

        // stop the switch at the first matching command path
        writer.WriteLine("break");
        writer.Indent--;
        writer.WriteLine("}");
    }

    /// <summary>
    /// Generate a call that invokes the application's <c>[suggest]</c> directive to produce dynamic argument completions,
    /// then binds the returned values as CompletionResults.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item><c>&amp; 'binary'</c> runs the binary with the call operator. The directive and the command text
    /// (<c>$commandAst.ToString()</c>) are passed as arguments, so the user's input is not evaluated.</item>
    /// <item><c>$cursorPosition</c> is the cursor offset that PowerShell gives the completer.</item>
    /// <item>Each output line is one candidate. Lines that start with <c>-</c> or <c>/</c> are options,
    /// which the static completions already contain, so they are removed.</item>
    /// <item>Each candidate becomes a <c>CompletionResult</c> object, so it is data, never script text.</item>
    /// </list>
    /// </remarks>
    private static void GenerateDynamicCompletionsCall(string binaryName, IndentedTextWriter writer)
    {
        writer.WriteLine("$text = $commandAst.ToString()");
        writer.WriteLine($"$suggestResults = @(& '{binaryName}' \"[suggest:$cursorPosition]\" $text) | Where-Object {{ $_ -NotMatch \"^-|^/\" }}");
        writer.WriteLine("$dynamicCompletions = $suggestResults | Foreach-Object { [CompletionResult]::new($_, $_, [CompletionResultType]::ParameterValue, $_) }");
        writer.WriteLine("$completions += $dynamicCompletions");
    }
}
