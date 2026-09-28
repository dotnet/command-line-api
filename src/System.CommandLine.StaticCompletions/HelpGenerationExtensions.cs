// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.CommandLine.StaticCompletions;

using System.CommandLine;
using System.Buffers;

public static class HelpExtensions
{
    /// <summary>
    /// Create a unique shell function name for a command - these names should be
    /// * distinct from the 'root' command's name (i.e. we should not generate the function name 'dotnet' for the binary 'dotnet')
    /// * distinct based on 'path' to get to this function (hence the parentCommandNames)
    /// </summary>
    /// <param name="command"></param>
    /// <param name="parentCommandNames">The chain of commands to get to this command</param>
    /// <returns></returns>
    public static string FunctionName(this Command command, string[]? parentCommandNames = null) => parentCommandNames switch
    {
        null => "_" + command.Name,
        [] => "_" + command.Name,
        var names => "_" + string.Join('_', names) + "_" + command.Name
    };

    /// <summary>
    /// Sanitizes a function name to be safe for bash
    /// </summary>
    /// <param name="functionName"></param>
    /// <returns></returns>
    public static string MakeSafeFunctionName(this string functionName) => functionName.Replace('-', '_');

    /// <summary>
    /// Get all names for an option, including the primary name and all aliases
    /// </summary>
    /// <param name="option"></param>
    /// <returns></returns>
    public static string[] Names(this Option option)
    {
        var (primary, aliases) = PrimaryNameAndAliases(option);
        return aliases is null ? [primary] : [primary, .. aliases];
    }

    public static (string primary, string[]? aliases) PrimaryNameAndAliases(this Option option)
    {
        if (option.Aliases.Count == 0)
        {
            return (option.Name, null);
        }
        else if (option is System.CommandLine.Help.HelpOption) // some of the help aliases are truly horrible
        {
            return ("--help", ["-h"]);
        }
        else
        {
            return (option.Name, [.. option.Aliases]);
        }
    }

    /// <summary>
    /// Get all names for a command, including the primary name and all aliases
    /// </summary>
    /// <param name="command"></param>
    /// <returns></returns>
    public static string[] Names(this Command command)
    {
        if (command.Aliases.Count == 0)
        {
            return [command.Name];
        }
        else
        {
            return [command.Name, .. command.Aliases];
        }
    }

    public static IEnumerable<Option> HierarchicalOptions(this Command c)
    {
        // don't include hidden options, because hidden shouldn't be shown in completions at all.
        var myOptions = c.Options.Where(o => !o.Hidden);
        if (c.Parents.Count() == 0)
        {
            return myOptions;
        }
        else
        {
            // the parents could return the same logical option, so we need to dedupe them in order to not crowd the completion lists.
            return myOptions.Concat(c.Parents.OfType<Command>().SelectMany(OptionsForParent)).DistinctBy(o => o.Name);
        }
    }

    private static IEnumerable<Option> OptionsForParent(Command c)
    {
        foreach (var o in c.Options)
        {
            if (o.Recursive && !o.Hidden)
            {
                yield return o;
            }
        }
        foreach (var p in c.Parents.OfType<Command>())
        {
            foreach (var o in OptionsForParent(p))
            {
                yield return o;
            }
        }
    }

    public static bool IsUpperCaseSingleCharacterFlag(this string name) => name.Length == 2 && char.IsUpper(name[1]);

    public static bool IsLongAlias(this string name) => name.Length > 2 && name[0] == '-' && name[1] == '-';
    public static bool IsShortAlias(this string name) => name.Length == 2 && name[0] == '-' && char.IsAsciiLetter(name[1]);

    public static bool IsFlag(this Option option) => option.Arity.Equals(ArgumentArity.Zero);

    private static readonly SearchValues<char> s_controlCharacters = SearchValues.Create("\r\n\t");

    private static readonly SearchValues<char> SingleQuoteOrControlCharacters = SearchValues.Create("'\r\n\t");

    /// <summary>
    /// Writes <paramref name="value"/> as a single-quoted shell word that is itself embedded in an outer
    /// single-quoted word, so the text survives two rounds of shell word parsing (for example <c>compgen -W</c>
    /// in bash or <c>_arguments</c> actions in zsh). Line breaks and tabs are normalized to spaces.
    /// The caller writes the outer quotes.
    /// </summary>
    internal static void WriteDoublySingleQuoted(this TextWriter writer, string value)
    {
        // a single quote inside the outer single-quoted word
        const string OuterQuote = """'\''""";

        writer.Write(OuterQuote);
        if (!value.AsSpan().ContainsAny(SingleQuoteOrControlCharacters))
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
                    case '\'':
                        // the inner word's '\'' escape, itself escaped for the outer quotes
                        writer.Write(OuterQuote);
                        writer.Write('\\');
                        writer.Write(OuterQuote);
                        writer.Write(OuterQuote);
                        break;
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
                    default:
                        writer.Write(character);
                        break;
                }
            }
        }
        writer.Write(OuterQuote);
    }

    /// <summary>
    /// Returns the generated script with LF line endings only.
    /// </summary>
    /// <remarks>
    /// Multi-line raw string literals take the line endings of the source file, so a Windows checkout would
    /// otherwise embed CR characters, which break POSIX shells. Completion text is normalized before it is written,
    /// so every remaining CRLF comes from the script template.
    /// </remarks>
    internal static string ToScript(this StringWriter writer) =>
        writer.GetStringBuilder().Replace("\r\n", "\n").ToString();

    internal static string NormalizeCompletionText(this string value)
    {
        // most completion text needs no normalization; a vectorized search avoids touching a buffer at all
        var firstChange = value.AsSpan().IndexOfAny(s_controlCharacters);
        if (firstChange < 0)
        {
            return value;
        }

        const int MaxStackBufferLength = 256;
        char[]? rentedBuffer = null;
        Span<char> destination = value.Length <= MaxStackBufferLength
            ? stackalloc char[value.Length]
            : rentedBuffer = ArrayPool<char>.Shared.Rent(value.Length);

        try
        {
            var source = value.AsSpan();
            source[..firstChange].CopyTo(destination);
            var destinationLength = firstChange;

            for (var sourceIndex = firstChange; sourceIndex < source.Length; sourceIndex++)
            {
                var character = source[sourceIndex];

                if (character == '\r')
                {
                    destination[destinationLength++] = ' ';

                    if (sourceIndex + 1 < source.Length && source[sourceIndex + 1] == '\n')
                    {
                        sourceIndex++;
                    }
                }
                else if (character is '\n' or '\t')
                {
                    destination[destinationLength++] = ' ';
                }
                else
                {
                    destination[destinationLength++] = character;
                }
            }

            return new string(destination[..destinationLength]);
        }
        finally
        {
            if (rentedBuffer is not null)
            {
                ArrayPool<char>.Shared.Return(rentedBuffer);
            }
        }
    }
}
