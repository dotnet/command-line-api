// Copyright (c) .NET Foundation and contributors. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.CommandLine.Completions;
using FluentAssertions;
using Xunit;

namespace System.CommandLine.Tests
{
    public class CompletionContextTests
    {
        [Fact]
        public void CommandLineText_preserves_command_line_prior_to_splitting_when_complete_command_line_is_parsed()
        {
            var command = new RootCommand
            {
                new Command("verb")
                {
                    new Option<int>("-x")
                }
            };

            var commandLine = "verb -x 123";

            var parseResult = command.Parse(commandLine);

            parseResult.GetCompletionContext()
                       .Should()
                       .BeOfType<TextCompletionContext>()
                       .Which
                       .CommandLineText
                       .Should()
                       .Be(commandLine);
        }

        [Fact]
        public void CommandLineText_is_preserved_when_adjusting_position()
        {
            var command = new RootCommand
            {
                new Command("verb")
                {
                    new Option<int>("-x")
                }
            };

            var commandLine = "verb -x 123";

            var completionContext1 = (TextCompletionContext)command.Parse(commandLine).GetCompletionContext();

            var completionContext2 = completionContext1.AtCursorPosition(4);

            completionContext2.CommandLineText.Should().Be(commandLine);
        }

        [Fact]
        public void CommandLineText_is_unavailable_when_string_array_is_parsed()
        {
            var command = new RootCommand
            {
                new Command("verb")
                {
                    new Option<int>("-x")
                }
            };

            var parseResult = command.Parse(new[] { "verb", "-x", "123" });

            parseResult.GetCompletionContext()
                       .Should()
                       .BeOfType<CompletionContext>();
        }

        [Fact]
        public void When_position_is_unspecified_in_string_command_line_not_ending_with_a_space_then_it_returns_final_token()
        {
            var command = new Command("the-command")
            {
                new Option<string>("--option1"),
                new Option<string>("--option2")
            };

            string textToMatch = command.Parse("the-command t")
                                        .GetCompletionContext()
                                        .WordToComplete;

            textToMatch.Should().Be("t");
        }

        [Fact]
        public void When_position_is_unspecified_in_string_command_line_ending_with_a_space_then_it_returns_empty()
        {
            var command = new Command("the-command")
            {
                new Option<string>("--option1"),
                new Option<string>("--option2")
            };

            var commandLine = "the-command t";
            string textToMatch = command.Parse(commandLine)
                                        .GetCompletionContext()
                                        .As<TextCompletionContext>()
                                        .AtCursorPosition(commandLine.Length + 1)
                                        .WordToComplete;

            textToMatch.Should().Be("");
        }

        [Fact]
        public void When_position_is_greater_than_input_length_in_a_string_command_line_then_it_returns_empty()
        {
            Option<string> option1 = new ("--option1");
            option1.AcceptOnlyFromAmong("apple", "banana", "cherry", "durian");

            var command = new Command("the-command")
            {
                new Argument<string>("arg"),
                option1,
                new Option<string>("--option2")
            };

            var textToMatch = command.Parse("the-command --option1 a")
                                     .GetCompletionContext()
                                     .As<TextCompletionContext>()
                                     .AtCursorPosition(1000)
                                     .WordToComplete;

            textToMatch.Should().Be("");
        }

        [Fact]
        public void When_position_is_unspecified_in_array_command_line_and_final_token_is_unmatched_then_it_returns_final_token()
        {
            var command = new Command("the-command")
            {
                new Option<string>("--option1"),
                new Option<string>("--option2")
            };

            string textToMatch = command.Parse(new[] { "the-command", "opt" })
                                        .GetCompletionContext()
                                        .WordToComplete;

            textToMatch.Should().Be("opt");
        }

        [Fact]
        public void When_position_is_unspecified_in_array_command_line_and_final_token_matches_an_command_then_it_returns_empty()
        {
            var command = new Command("the-command")
            {
                new Option<string>("--option1"),
                new Option<string>("--option2")
            };

            string textToMatch = command.Parse(new[] { "the-command" })
                                        .GetCompletionContext()
                                        .WordToComplete;

            textToMatch.Should().Be("");
        }

        [Fact]
        public void When_position_is_unspecified_in_array_command_line_and_final_token_matches_an_option_then_it_returns_empty()
        {
            var command = new Command("the-command")
            {
                new Option<string>("--option1"),
                new Option<string>("--option2")
            };

            string textToMatch = command.Parse(new[] { "the-command", "--option1" })
                                        .GetCompletionContext()
                                        .WordToComplete;

            textToMatch.Should().Be("");
        }

        [Fact]
        public void When_position_is_unspecified_in_array_command_line_and_final_token_matches_an_argument_then_it_returns_the_argument_value()
        {
            Option<string> option1 = new("--option1");
            option1.AcceptOnlyFromAmong("apple", "banana", "cherry", "durian");

            var command = new Command("the-command")
            {
                option1,
                new Option<string>("--option2"),
                new Argument<string>("arg")
            };

            string textToMatch = command.Parse(new[] { "the-command", "--option1", "a" })
                                        .GetCompletionContext()
                                        .WordToComplete;

            textToMatch.Should().Be("a");
        }

        [Theory]
        [InlineData(" ")]
        [InlineData("\t")]
        [InlineData("\r")]
        [InlineData("\n")]
        [InlineData("\r\n")]
        [InlineData("\u00a0")]
        public void WordToComplete_uses_the_parsers_whitespace_boundaries(string separator)
        {
            var command = new Command("the-command")
            {
                new Argument<string>("arg"),
                new Option<bool>("--two")
            };
            var commandLine = $"the-command{separator}one{separator}--two";
            var parseResult = command.Parse(commandLine);
            parseResult.Errors.Should().BeEmpty();

            var context = (TextCompletionContext)parseResult.GetCompletionContext();
            var position = "the-command".Length + separator.Length + 1;

            context.AtCursorPosition(position).WordToComplete.Should().Be("one");
        }

        [Theory]
        [InlineData(" ")]
        [InlineData("\t")]
        [InlineData("\r")]
        [InlineData("\n")]
        [InlineData("\r\n")]
        [InlineData("\u00a0")]
        public void WordToComplete_is_empty_after_trailing_parser_whitespace(string separator)
        {
            var command = new Command("the-command")
            {
                new Argument<string>("arg")
            };
            var parseResult = command.Parse($"the-command{separator}one{separator}");
            parseResult.Errors.Should().BeEmpty();

            parseResult.GetCompletionContext().WordToComplete.Should().BeEmpty();
        }

        [Theory]
        [InlineData("the-command $one --two", "one")]
        [InlineData("the-command one$ --two", "one")]
        [InlineData("the-command on$e --two ", "one")]
        [InlineData(" the-command  $one --two ", "one")]
        [InlineData(" the-command  one$ --two ", "one")]
        [InlineData(" the-command  on$e --two ", "one")]
        public void When_position_is_specified_in_string_command_line_then_it_returns_argument_at_cursor_position(
            string commandLine,
            string expected)
        {
            var command =
                new Command("the-command")
                {
                    new Argument<string[]>("arg")
                };

            var position = commandLine.IndexOf("$", StringComparison.Ordinal);

            var textToMatch = command.Parse(commandLine.Replace("$", ""))
                                     .GetCompletionContext()
                                     .As<TextCompletionContext>()
                                     .AtCursorPosition(position)
                                     .WordToComplete;

            textToMatch.Should().Be(expected);
        }
    }
}
