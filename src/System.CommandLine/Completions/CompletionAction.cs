// Copyright (c) .NET Foundation and contributors. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.CommandLine.Invocation;
using System.Linq;
#if NET
using System.Buffers;
#endif

namespace System.CommandLine.Completions;

/// <summary>
/// Implements the action for the <c>[suggest]</c> directive, which when specified on the command line will short circuit normal command handling and display a diagram explaining the parse result for the command line input.
/// </summary>
internal sealed class CompletionAction : SynchronousCommandLineAction
{
    private readonly SuggestDirective _directive;

    internal CompletionAction(SuggestDirective suggestDirective) => _directive = suggestDirective;

    /// <inheritdoc />
    public override int Invoke(ParseResult parseResult)
    {
        string? parsedValues = parseResult.GetResult(_directive)!.Values.SingleOrDefault();
        string? rawInput = parseResult.CommandLineText;

        int position = !string.IsNullOrEmpty(parsedValues) ? int.Parse(parsedValues) : rawInput?.Length ?? 0;

        var commandLineToComplete = CompletionContext.LastNonDirectiveToken(parseResult)?.Value ?? "";

        var completionParseResult = parseResult.RootCommandResult.Command.Parse(commandLineToComplete, parseResult.Configuration);

        var completions = completionParseResult.GetCompletions(position);

        var output = parseResult.InvocationConfiguration.Output;

        foreach (var completion in completions)
        {
            WriteNormalizedLine(output, completion.InsertText ?? completion.Label);
        }

        return 0;
    }

#if NET
    private static readonly SearchValues<char> s_recordSeparators = SearchValues.Create("\r\n\t");
#else
    private static readonly char[] s_recordSeparators = ['\r', '\n', '\t'];
#endif

    /// <summary>
    /// Writes one completion per line. Line breaks and tabs inside the value are record separators for shell
    /// completion protocols, so each CRLF, CR, LF, or tab is written as a single space.
    /// </summary>
    private static void WriteNormalizedLine(IO.TextWriter output, string value)
    {
        // most values contain no separators; IndexOfAny is vectorized and lets them be written as-is
        var next = FindNextRecordSeparator(value, 0);
        if (next < 0)
        {
            output.WriteLine(value);
            return;
        }

        var start = 0;
        while (next >= 0)
        {
            WriteSegment(output, value, start, next - start);
            output.Write(' ');
            start = value[next] == '\r' && next + 1 < value.Length && value[next + 1] == '\n' ? next + 2 : next + 1;
            next = start < value.Length ? FindNextRecordSeparator(value, start) : -1;
        }

        WriteSegment(output, value, start, value.Length - start);
        output.WriteLine();
    }

    private static int FindNextRecordSeparator(string value, int start)
    {
#if NET
        var index = value.AsSpan(start).IndexOfAny(s_recordSeparators);
        return index < 0 ? -1 : start + index;
#else
        return value.IndexOfAny(s_recordSeparators, start);
#endif
    }

    private static void WriteSegment(IO.TextWriter output, string value, int start, int length)
    {
        if (length == 0)
        {
            return;
        }
#if NET
        output.Write(value.AsSpan(start, length));
#else
        output.Write(value.Substring(start, length));
#endif
    }

    public override bool ClearsParseErrors => true;
}