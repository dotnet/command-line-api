// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Buffers;
using System.Runtime.CompilerServices;

namespace System.CommandLine.StaticCompletions;

/// <summary>
/// Defines how one shell quoting context quotes a value and escapes its special characters.
/// </summary>
/// <remarks>
/// Implementations only describe the quotes and the characters that are special in their context.
/// <see cref="ShellText.WriteEncoded{TEscaper}(TextWriter, string?)"/> always normalizes the record separators
/// (CRLF, CR, LF, and tab) to one space before the escaper sees any character, so no context can forget them.
/// </remarks>
internal interface IShellEscaper
{
    /// <summary>
    /// The text written before and after each encoded value.
    /// This is empty when the value sits inside quotes that the surrounding script template writes.
    /// </summary>
    static abstract string Quote { get; }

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
    /// Writes <paramref name="value"/> as one complete value in the quoting context described by
    /// <typeparamref name="TEscaper"/>, including the context's <see cref="IShellEscaper.Quote"/>.
    /// </summary>
    internal static void WriteEncoded<TEscaper>(this TextWriter writer, string? value)
        where TEscaper : IShellEscaper
    {
        writer.Write(TEscaper.Quote);
        writer.WriteEscaped<TEscaper>(value);
        writer.Write(TEscaper.Quote);
    }

    /// <summary>
    /// Writes a script fragment in which strings and lists of strings are encoded with <typeparamref name="TEscaper"/>.
    /// </summary>
    /// <remarks>
    /// The literal parts of the interpolated string are script text. Each string or list hole is data,
    /// and each list item is encoded separately. A list hole uses a space between items by default.
    /// Use <see cref="Separated"/> to specify a different separator.
    /// Use <see cref="Trusted"/> for an author-controlled hole that is script text,
    /// and <see cref="Encode{TOther}"/> for a hole in a different quoting context.
    /// <example>
    /// <code>
    /// writer.WriteTemplate&lt;PowerShellSingleQuotedEscaper&gt;($"[CompletionResult]::new({value}, {name})");
    /// </code>
    /// </example>
    /// </remarks>
    internal static void WriteTemplate<TEscaper>(
        this TextWriter writer,
        [InterpolatedStringHandlerArgument(nameof(writer))] ref ShellTemplateHandler<TEscaper> template)
        where TEscaper : IShellEscaper
    {
    }

    /// <summary>
    /// Writes a script fragment like <see cref="WriteTemplate{TEscaper}"/>, then a line terminator.
    /// </summary>
    internal static void WriteTemplateLine<TEscaper>(
        this TextWriter writer,
        [InterpolatedStringHandlerArgument(nameof(writer))] ref ShellTemplateHandler<TEscaper> template)
        where TEscaper : IShellEscaper =>
        writer.WriteLine();

    /// <summary>
    /// Marks author-controlled <paramref name="value"/> as script text, so a template writes it without encoding.
    /// </summary>
    /// <remarks>
    /// Use this only for values inside the trust boundary in <c>ShellEscapingDesign.md</c>, such as symbol names
    /// and fixed syntax that the provider chooses. Never use it for completion candidates or descriptions.
    /// </remarks>
    internal static TrustedShellText Trusted(string value) => new(value);

    /// <summary>
    /// Marks <paramref name="value"/> for <typeparamref name="TEscaper"/>, so a template can encode one hole for a
    /// different quoting context than the template's default context.
    /// </summary>
    internal static EncodedShellText<TEscaper> Encode<TEscaper>(string? value)
        where TEscaper : IShellEscaper => new(value);

    /// <summary>
    /// Marks <paramref name="values"/> for separate encoding with trusted script text between the items.
    /// </summary>
    /// <remarks>Use <see cref="Trusted"/> for the separator. Do not use completion data as the separator.</remarks>
    internal static SeparatedShellValues Separated(IReadOnlyList<string> values, TrustedShellText separator) =>
        new(values, separator);

    /// <summary>
    /// Writes <paramref name="value"/> for the quoting context described by <typeparamref name="TEscaper"/>.
    /// Each CRLF, CR, LF, or tab is written as one space, and every other special character is passed to the escaper.
    /// Text between special characters is written in one call, and text without special characters is written as-is.
    /// The caller writes any surrounding quotes.
    /// </summary>
    private static void WriteEscaped<TEscaper>(this TextWriter writer, string? value)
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

    /// <summary>
    /// Encodes a value as a single-quoted shell word that is itself embedded in an outer single-quoted word, so the
    /// text survives two rounds of shell word parsing (for example <c>compgen -W</c> in bash or <c>_arguments</c>
    /// actions in zsh). The template writes the outer quotes.
    /// </summary>
    internal readonly struct DoublySingleQuotedEscaper : IShellEscaper
    {
        // a single quote inside the outer single-quoted word
        private const string OuterQuote = """'\''""";

        public static string Quote => OuterQuote;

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
