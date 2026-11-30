// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Buffers;

namespace System.CommandLine.StaticCompletions;

/// <summary>
/// Defines how one shell quoting context escapes special characters.
/// </summary>
/// <remarks>
/// Implementations only describe the characters that are special in their context.
/// <see cref="ShellText.WriteEscaped{TEscaper}(TextWriter, string?)"/> always normalizes the record separators
/// (CRLF, CR, LF, and tab) to one space before the escaper sees any character, so no context can forget them.
/// </remarks>
internal interface IShellEscaper
{
    /// <summary>
    /// The characters that <see cref="WriteEscaped"/> handles, not including the record separators.
    /// </summary>
    static abstract string SpecialCharacters { get; }

    /// <summary>
    /// Writes the escaped form of one character from <see cref="SpecialCharacters"/>.
    /// </summary>
    static abstract void WriteEscaped(TextWriter writer, char character);
}

/// <summary>
/// Writes generated shell text while applying shared completion-record rules and shell-specific escaping.
/// </summary>
internal static class ShellText
{
    /// <summary>
    /// Record and field separators that must be normalized so one completion remains one record.
    /// </summary>
    internal const string RecordSeparators = "\r\n\t";

    /// <summary>
    /// Writes <paramref name="value"/> for the quoting context described by <typeparamref name="TEscaper"/>.
    /// Each CRLF, CR, LF, or tab is written as one space, and every other special character is passed to the escaper.
    /// Text between special characters is written in one call, and text without special characters is written as-is.
    /// The caller writes any surrounding quotes.
    /// </summary>
    internal static void WriteEscaped<TEscaper>(this TextWriter writer, string? value)
        where TEscaper : IShellEscaper
    {
        var remaining = value.AsSpan();
        int next;
        while ((next = remaining.IndexOfAny(SpecialCharacters<TEscaper>.Values)) >= 0)
        {
            if (next > 0)
            {
                writer.Write(remaining[..next]);
            }

            var character = remaining[next];
            switch (character)
            {
                case '\r':
                    writer.Write(' ');
                    if (next + 1 < remaining.Length && remaining[next + 1] == '\n')
                    {
                        next++;
                    }
                    break;
                case '\n':
                case '\t':
                    writer.Write(' ');
                    break;
                default:
                    TEscaper.WriteEscaped(writer, character);
                    break;
            }

            remaining = remaining[(next + 1)..];
        }

        if (!remaining.IsEmpty)
        {
            writer.Write(remaining);
        }
    }

    /// <summary>
    /// Writes <paramref name="value"/> as a single-quoted shell word that is itself embedded in an outer
    /// single-quoted word, so the text survives two rounds of shell word parsing (for example <c>compgen -W</c>
    /// in bash or <c>_arguments</c> actions in zsh). The caller writes the outer quotes.
    /// </summary>
    internal static void WriteDoublySingleQuoted(this TextWriter writer, string value)
    {
        writer.Write(DoublySingleQuotedEscaper.OuterQuote);
        writer.WriteEscaped<DoublySingleQuotedEscaper>(value);
        writer.Write(DoublySingleQuotedEscaper.OuterQuote);
    }

    /// <summary>
    /// Writes already-encoded <paramref name="values"/> with <paramref name="separator"/> between them.
    /// </summary>
    /// <remarks>This writes each value directly so the caller does not need to allocate a joined string.</remarks>
    internal static void WriteJoined(this TextWriter writer, string[] values, string separator)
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

    private static class SpecialCharacters<TEscaper>
        where TEscaper : IShellEscaper
    {
        internal static readonly SearchValues<char> Values = SearchValues.Create(RecordSeparators + TEscaper.SpecialCharacters);
    }

    private readonly struct DoublySingleQuotedEscaper : IShellEscaper
    {
        // a single quote inside the outer single-quoted word
        internal const string OuterQuote = """'\''""";

        public static string SpecialCharacters => "'";

        public static void WriteEscaped(TextWriter writer, char character)
        {
            // the inner word's '\'' escape, itself escaped for the outer quotes
            writer.Write(OuterQuote);
            writer.Write('\\');
            writer.Write(OuterQuote);
            writer.Write(OuterQuote);
        }
    }
}
