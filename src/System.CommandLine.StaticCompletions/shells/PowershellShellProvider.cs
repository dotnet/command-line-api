// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.CommandLine.StaticCompletions.Shells;

using System.Buffers;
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
        writer.WriteLine();
        writer.Indent++;

        writer.WriteLine("$completions = @()");
        writer.WriteLine("switch ($command) {");
        writer.Indent++;
        GenerateSubcommandCompletions([], writer, command);

        writer.Indent--;
        writer.WriteLine("}");
        writer.WriteLine("$escapedWordToComplete = [WildcardPattern]::Escape($wordToComplete)");
        writer.WriteLine("$completions | Where-Object -FilterScript { $_.CompletionText -like \"$escapedWordToComplete*\" } | Sort-Object -Property ListItemText");

        writer.Indent--;
        writer.WriteLine("}");
        writer.Flush();
        return textWriter.ToScript();
    }

    private static void WriteCompletionResult(IndentedTextWriter writer, string name, string value, string type, string? helpText)
    {
        var tooltip = SanitizeHelpText(helpText ?? value);
        writer.Write("[CompletionResult]::new(");
        WritePowerShellQuoted(writer, value);
        writer.Write(", ");
        WritePowerShellQuoted(writer, name);
        writer.Write(", [CompletionResultType]::");
        writer.Write(type);
        writer.Write(", ");
        WritePowerShellQuoted(writer, tooltip);
        writer.WriteLine(')');
    }

    private static string? SanitizeHelpDescription(Symbol s) =>
        s.Description is null ? null : SanitizeHelpText(s.Description);

    private static string SanitizeHelpText(string value) =>
        value.ReplaceLineEndings(" ");

    private static void WritePowerShellQuoted(IndentedTextWriter writer, string value)
    {
        writer.Write('\'');
        if (!value.AsSpan().ContainsAny(s_specialCharacters))
        {
            writer.Write(value);
        }
        else
        {
            for (var index = 0; index < value.Length; index++)
            {
                var character = value[index];
                switch (character)
                {
                    case '\r':
                        writer.Write(' ');
                        if (index + 1 < value.Length && value[index + 1] == '\n')
                        {
                            index++;
                        }
                        break;
                    case '\n':
                    case '\t':
                        writer.Write(' ');
                        break;
                    // PowerShell treats the typographic single quotes as quote delimiters too, so every
                    // quote-like character is escaped by doubling it.
                    case '\'':
                    case '\u2018':
                    case '\u2019':
                    case '\u201A':
                    case '\u201B':
                        writer.Write(character);
                        writer.Write(character);
                        break;
                    default:
                        writer.Write(character);
                        break;
                }
            }
        }
        writer.Write('\'');
    }

    // line breaks and tabs are normalized; U+0027 apostrophe, U+2018 left, U+2019 right, U+201A low-9,
    // and U+201B high-reversed-9 single quotation marks are doubled
    private static readonly SearchValues<char> s_specialCharacters = SearchValues.Create("\r\n\t'\u2018\u2019\u201A\u201B");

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
        var helpText = SanitizeHelpDescription(o);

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
        writer.Write('\'');
        for (var index = 0; index < commandPath.Length; index++)
        {
            if (index > 0)
            {
                writer.Write(';');
            }
            writer.Write(commandPath[index]);
        }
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
            var description = SanitizeHelpDescription(subcommand);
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

        writer.WriteLine("break");
        writer.Indent--;
        writer.WriteLine("}");
    }

    /// <summary>
    /// Generate a call that invokes the application's <c>[suggest]</c> directive to produce dynamic argument completions,
    /// then binds the returned values as CompletionResults.
    /// </summary>
    private static void GenerateDynamicCompletionsCall(string binaryName, IndentedTextWriter writer)
    {
        writer.WriteLine("$text = $commandAst.ToString()");
        writer.WriteLine($"$suggestResults = @(& '{binaryName}' \"[suggest:$cursorPosition]\" $text) | Where-Object {{ $_ -NotMatch \"^-|^/\" }}");
        writer.WriteLine("$dynamicCompletions = $suggestResults | Foreach-Object { [CompletionResult]::new($_, $_, [CompletionResultType]::ParameterValue, $_) }");
        writer.WriteLine("$completions += $dynamicCompletions");
    }
}
