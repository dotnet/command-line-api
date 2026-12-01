// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Runtime.CompilerServices;

namespace System.CommandLine.StaticCompletions;

/// <summary>
/// Writes an interpolated script template to a <see cref="TextWriter"/>, encoding each hole as data.
/// </summary>
/// <remarks>
/// <para>
/// The literal parts of the template are script text. A <see cref="string"/> hole is encoded with
/// <typeparamref name="TEscaper"/>, including its quotes. A list of strings encodes each item with the same context
/// and uses a space as its separator. Other supported hole types require an explicit choice:
/// </para>
/// <list type="bullet">
/// <item><see cref="ShellText.Trusted"/> writes author-controlled script text as-is.</item>
/// <item><see cref="ShellText.Encode{TOther}"/> encodes a hole for a different quoting context.</item>
/// <item><see cref="ShellText.Separated"/> encodes a list with a different separator.</item>
/// </list>
/// <para>
/// Use <see cref="ShellText.WriteTemplate{TEscaper}"/> or <see cref="ShellText.WriteTemplateLine{TEscaper}"/>
/// to create this handler. The handler writes each part when the compiler appends it without building an intermediate string.
/// </para>
/// </remarks>
[InterpolatedStringHandler]
internal readonly ref struct ShellTemplateHandler<TEscaper>
    where TEscaper : IShellEscaper
{
    private readonly TextWriter _writer;

    /// <summary>
    /// Creates a handler that writes to <paramref name="writer"/>. The compiler calls this constructor.
    /// </summary>
    public ShellTemplateHandler(int literalLength, int formattedCount, TextWriter writer) => _writer = writer;

    /// <summary>Writes literal script text from the template.</summary>
    public void AppendLiteral(string value) => _writer.Write(value);

    /// <summary>Writes <paramref name="value"/> as data encoded with <typeparamref name="TEscaper"/>.</summary>
    public void AppendFormatted(string? value) => _writer.WriteEncoded<TEscaper>(value);

    /// <summary>
    /// Writes each item with <typeparamref name="TEscaper"/> and separates the items with spaces.
    /// Each item is encoded separately to preserve its boundaries.
    /// </summary>
    public void AppendFormatted(IReadOnlyList<string> values) =>
        AppendFormatted(new SeparatedShellValues(values, new TrustedShellText(" ")));

    /// <summary>
    /// Writes each item with <typeparamref name="TEscaper"/> and separates the items with the supplied script text.
    /// An empty list writes nothing.
    /// </summary>
    public void AppendFormatted(SeparatedShellValues value)
    {
        var values = value.Values;
        var separator = value.Separator.Value;
        ArgumentNullException.ThrowIfNull(values);
        ArgumentNullException.ThrowIfNull(separator);

        for (var index = 0; index < values.Count; index++)
        {
            if (index > 0)
            {
                _writer.Write(separator);
            }

            _writer.WriteEncoded<TEscaper>(values[index]);
        }
    }

    /// <summary>Writes <paramref name="value"/> as data encoded with <typeparamref name="TOther"/>.</summary>
    public void AppendFormatted<TOther>(EncodedShellText<TOther> value)
        where TOther : IShellEscaper =>
        _writer.WriteEncoded<TOther>(value.Value);

    /// <summary>Writes author-controlled script text without encoding.</summary>
    public void AppendFormatted(TrustedShellText value) => _writer.Write(value.Value);
}

/// <summary>
/// Author-controlled text that a <see cref="ShellTemplateHandler{TEscaper}"/> writes as script text.
/// Create it with <see cref="ShellText.Trusted"/>.
/// </summary>
internal readonly record struct TrustedShellText(string Value);

/// <summary>
/// A value that a <see cref="ShellTemplateHandler{TEscaper}"/> encodes with <typeparamref name="TEscaper"/>
/// instead of the template's default context. Create it with <see cref="ShellText.Encode{TEscaper}"/>.
/// </summary>
internal readonly record struct EncodedShellText<TEscaper>(string? Value)
    where TEscaper : IShellEscaper;

/// <summary>
/// A list and trusted script separator for a <see cref="ShellTemplateHandler{TEscaper}"/>.
/// Create it with <see cref="ShellText.Separated"/>.
/// </summary>
/// <param name="Values">The values that the template encodes individually.</param>
/// <param name="Separator">The trusted script text written between values.</param>
internal readonly record struct SeparatedShellValues(IReadOnlyList<string> Values, TrustedShellText Separator);
