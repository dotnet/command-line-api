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
/// <typeparamref name="TEscaper"/>, including its quotes. The handler accepts no other hole types, so a value
/// cannot reach the script without an explicit choice of encoding:
/// </para>
/// <list type="bullet">
/// <item><see cref="ShellText.Trusted"/> writes author-controlled script text as-is.</item>
/// <item><see cref="ShellText.Encode{TOther}"/> encodes a hole for a different quoting context.</item>
/// </list>
/// <para>
/// Use <see cref="ShellText.WriteTemplate{TEscaper}"/> or <see cref="ShellText.WriteTemplateLine{TEscaper}"/>
/// to create this handler. The handler writes each part when the compiler appends it, so it does not allocate.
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
