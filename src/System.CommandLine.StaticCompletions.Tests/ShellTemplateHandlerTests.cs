// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using static System.CommandLine.StaticCompletions.ShellText;

namespace System.CommandLine.StaticCompletions.Tests;

public class ShellTemplateHandlerTests
{
    [Fact]
    public void List_items_are_encoded_with_the_default_separator()
    {
        IReadOnlyList<string> values = ["two words", "a'b", "line\r\nbreak", "tab\tvalue"];
        using var writer = new StringWriter();

        writer.WriteTemplate<SingleQuotedEscaper>($"[{values}]");

        writer.ToString().Should().Be("['two words' 'a''b' 'line break' 'tab value']");
    }

    [Fact]
    public void List_items_are_encoded_with_the_requested_separator()
    {
        string[] values = ["one,two", "a'b", "line\r\nbreak"];
        using var writer = new StringWriter();

        writer.WriteTemplate<SingleQuotedEscaper>(
            $"[{Separated(values, Trusted(", "))}] [{Separated(values, Trusted("|"))}] [{Separated(values, Trusted(""))}]");

        writer.ToString().Should().Be(
            "['one,two', 'a''b', 'line break'] ['one,two'|'a''b'|'line break'] ['one,two''a''b''line break']");
    }

    [Fact]
    public void Empty_and_single_item_lists_do_not_write_a_separator()
    {
        string[] empty = [];
        string[] single = ["a'b"];
        using var writer = new StringWriter();

        writer.WriteTemplate<SingleQuotedEscaper>(
            $"[{empty}][{single}][{Separated(empty, Trusted("|"))}][{Separated(single, Trusted("|"))}]");

        writer.ToString().Should().Be("[]['a''b'][]['a''b']");
    }

    /// <summary>
    /// Uses doubled apostrophes to make each encoded item distinct in the test output.
    /// </summary>
    private readonly struct SingleQuotedEscaper : IShellEscaper
    {
        public static string Quote => "'";

        public static string SpecialCharacters => "'";

        public static void WriteEscaped(TextWriter writer, char character)
        {
            writer.Write(character);
            writer.Write(character);
        }
    }
}
