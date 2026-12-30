// Copyright (c) .NET Foundation and contributors. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Generic;
using System.CommandLine.Parsing;
using System.CommandLine.Tests.Utility;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using FluentAssertions;
using Xunit;

namespace System.CommandLine.Tests;

public class CustomParsingTests
{
    [Fact]
    public void HasDefaultValue_can_be_set_to_true()
    {
        var argument = new Argument<FileSystemInfo>("arg")
        {
            DefaultValueFactory = result => null
        };

        argument.HasDefaultValue
                .Should()
                .BeTrue();
    }

    [Fact]
    public void HasDefaultValue_can_be_set_to_false()
    {
        var argument = new Argument<FileSystemInfo>("arg")
        {
            DefaultValueFactory = null
        };

        argument.HasDefaultValue
                .Should()
                .BeFalse();
    }

    [Fact]
    public void GetDefaultValue_returns_specified_value()
    {
        var argument = new Argument<string>("arg")
        {
            DefaultValueFactory = result => "the-default"
        };

        argument.GetDefaultValue()
                .Should()
                .Be("the-default");
    }

    [Fact]
    public void GetDefaultValue_returns_null_when_custom_parser_returns_true_without_setting_a_value()
    {
        var argument = new Argument<string>("arg")
        {
            DefaultValueFactory = result => null
        };

        argument.GetDefaultValue()
                .Should()
                .BeNull();
    }

    [Fact]
    public void GetDefaultValue_can_return_null()
    {
        var argument = new Argument<string>("arg")
        {
            DefaultValueFactory = result => null
        };

        argument.GetDefaultValue()
                .Should()
                .BeNull();
    }

    [Fact]
    public void Validation_failure_message_can_be_specified_when_parsing_tokens()
    {
        var argument = new Argument<FileSystemInfo>("arg")
        {
            CustomParser = result =>
            {
                result.AddError("oops!");
                return null;
            }
        };

        new RootCommand { argument }.Parse("x")
                                       .Errors
                                       .Should()
                                       .ContainSingle(e => ((ArgumentResult)e.SymbolResult).Argument == argument)
                                       .Which
                                       .Message
                                       .Should()
                                       .Be("oops!");
    }

    [Fact]
    public void Validation_failure_message_can_be_specified_when_evaluating_default_argument_value()
    {
        var argument = new Argument<FileSystemInfo>("arg")
        {
            DefaultValueFactory = result =>
            {
                result.AddError("oops!");
                return null;
            }
        };

        new RootCommand { argument }.Parse("")
                                       .Errors
                                       .Should()
                                       .ContainSingle(e => ((ArgumentResult)e.SymbolResult).Argument == argument)
                                       .Which
                                       .Message
                                       .Should()
                                       .Be("oops!");
    }

    [Fact]
    public void Validation_failure_message_can_be_specified_when_evaluating_default_option_value()
    {
        var option = new Option<FileSystemInfo>("-x")
        {
            DefaultValueFactory = result =>
            {
                result.AddError("oops!");
                return null;
            }
        };

        new RootCommand { option }.Parse("")
                                     .Errors
                                     .Should()
                                     .ContainSingle()
                                     .Which
                                     .Message
                                     .Should()
                                     .Be("oops!");
    }

    [Fact]
    public void custom_parsing_of_scalar_value_from_an_argument_with_one_token()
    {
        var argument = new Argument<int>("arg")
        {
            CustomParser = result => int.Parse(result.Tokens.Single().Value)
        };

        new RootCommand { argument }.Parse("123")
                                       .GetValue(argument)
                                       .Should()
                                       .Be(123);
    }

    [Fact]
    public void custom_parsing_of_sequence_value_from_an_argument_with_one_token()
    {
        var argument = new Argument<IEnumerable<int>>("arg")
        {
            CustomParser = result => result.Tokens.Single().Value.Split(',').Select(int.Parse)
        };

        new RootCommand { argument }.Parse("1,2,3")
                                       .GetValue(argument)
                                       .Should()
                                       .BeEquivalentTo(new[] { 1, 2, 3 });
    }

    [Fact]
    public void custom_parsing_of_sequence_value_from_an_argument_with_multiple_tokens()
    {
        var argument = new Argument<IEnumerable<int>>("arg")
        {
            CustomParser = result => result.Tokens.Select(t => int.Parse(t.Value)).ToArray()
        };

        new RootCommand { argument }.Parse("1 2 3")
                                       .GetValue(argument)
                                       .Should()
                                       .BeEquivalentTo(new[] { 1, 2, 3 });
    }

    [Fact]
    public void custom_parsing_of_scalar_value_from_an_argument_with_multiple_tokens()
    {
        var argument = new Argument<int>("arg")
        {
            CustomParser = result => result.Tokens.Select(t => int.Parse(t.Value)).Sum(),
            Arity = ArgumentArity.ZeroOrMore
        };

        new RootCommand { argument }.Parse("1 2 3")
                                       .GetValue(argument)
                                       .Should()
                                       .Be(6);
    }

    [Fact]
    public void Option_ArgumentResult_Parent_is_set_correctly_when_token_is_implicit()
    {
        ArgumentResult argumentResult = null;

        var command = new Command("the-command")
        {
            new Option<string>("-x")
            {
                DefaultValueFactory = argResult =>
                {
                    argumentResult = argResult;
                    return null;
                }
            }
        };

        command.Parse("");

        argumentResult
            .Parent
            .Should()
            .BeOfType<OptionResult>()
            .Which
            .Option
            .Should()
            .Be(command.Options.Single());
    }

    [Fact]
    public void Option_ArgumentResult_parentage_to_root_symbol_is_set_correctly_when_token_is_implicit()
    {
        ArgumentResult argumentResult = null;

        var command = new Command("the-command")
        {
            new Option<string>("-x")
            {
                DefaultValueFactory = argResult =>
                {
                    argumentResult = argResult;
                    return null;
                }
            }
        };

        command.Parse("");

        argumentResult
            .Parent
            .Parent
            .Should()
            .BeOfType<CommandResult>()
            .Which
            .Command
            .Should()
            .BeSameAs(command);
    }
            
    [Theory]
    [InlineData("-x value-x -y value-y")]
    [InlineData("-y value-y -x value-x")]
    public void Symbol_can_be_found_without_explicitly_traversing_result_tree(string commandLine)
    {
        SymbolResult resultForOptionX = null;
        var optionX = new Option<string>("-x")
        {
            CustomParser = _ => string.Empty
        };
                
        var optionY = new Option<string>("-y")
        {
            CustomParser = argResult =>
            {
                resultForOptionX = argResult.GetResult(optionX);
                return string.Empty;
            }
        };
            
        var command = new Command("the-command")
        {
            optionX,
            optionY,
        };
            
        command.Parse(commandLine);

        resultForOptionX
            .Should()
            .BeOfType<OptionResult>()
            .Which
            .Option
            .Should()
            .BeSameAs(optionX);
    }

    [Fact]
    public void Command_ArgumentResult_Parent_is_set_correctly_when_token_is_implicit()
    {
        ArgumentResult argumentResult = null;

        var command = new Command("the-command")
        {
            new Argument<string>("arg")
            {
                DefaultValueFactory = argResult =>
                {
                    argumentResult = argResult;
                    return null;
                }
            }
        };

        command.Parse("");

        argumentResult
            .Parent
            .Should()
            .BeOfType<CommandResult>()
            .Which
            .Command
            .Should()
            .BeSameAs(command);
    }

    [Fact]
    public async Task Custom_argument_parser_is_only_called_once()
    {
        var callCount = 0;
        var handlerWasCalled = false;

        var option = new Option<int>("--value")
        {
            CustomParser = result =>
            {
                callCount++;
                return int.Parse(result.Tokens.Single().Value);
            }
        };

        var command = new RootCommand();
        command.SetAction((ctx) => handlerWasCalled = true);
        command.Options.Add(option);

        await command.Parse("--value 42").InvokeAsync();

        callCount.Should().Be(1);
        handlerWasCalled.Should().BeTrue();
    }

    [Fact]
    public void Default_value_and_custom_argument_parser_can_be_used_together()
    {
        var argument = new Argument<int>("arg")
        {
            CustomParser = _ => 789,
            DefaultValueFactory = _ => 123
        };

        var result = new RootCommand { argument }.Parse("");

        result.GetValue(argument)
              .Should()
              .Be(123);
    }

    [Fact]
    public void Multiple_arguments_can_have_custom_parsers()
    {
        var root = new RootCommand
        {
            new Argument<FileInfo[]>("from")
            {
                CustomParser = argumentResult =>
                {
                    argumentResult.AddError("nope");
                    return null;
                },
                Arity = new ArgumentArity(0, 2)
            },
            new Argument<DirectoryInfo>("to")
            {
                CustomParser = argumentResult =>
                {
                    argumentResult.AddError("UH UH");
                    return null;
                },
                Arity = ArgumentArity.ExactlyOne
            }
        };

        var result = root.Parse("a.txt b.txt /path/to/dir");

        result.Errors
              .Select(e => e.Message)
              .Should()
              .Contain("nope");

        result.Errors
              .Select(e => e.Message)
              .Should()
              .Contain("UH UH");
    }

    [Theory]
    // The two different examples verify that the relative order of the symbols doesn't matter.
    [InlineData("--option-with-error 123 --depends-on-option-with-error")]
    [InlineData("--depends-on-option-with-error --option-with-error 123")]
    public void Custom_parser_can_check_another_option_result_for_custom_errors(string commandLine)
    {
        var optionWithError = new Option<string>("--option-with-error")
        {
            CustomParser = r =>
            {
                r.AddError("one");
                return r.Tokens[0].Value;
            }
        };

        var optionThatDependsOnOptionWithError = new Option<bool>("--depends-on-option-with-error")
        {
            CustomParser = result =>
            {
                if (result.GetResult(optionWithError) is { } optionWithErrorResult)
                {
                    var otherOptionError = optionWithErrorResult.Errors.SingleOrDefault()?.Message;

                    result.AddError(otherOptionError + " " + "two");
                }

                return false;
            }
        };

        var command = new Command("cmd")
        {
            optionWithError,
            optionThatDependsOnOptionWithError
        };

        var parseResult = command.Parse(commandLine);

        parseResult.Errors
                   .Single(e => e.SymbolResult is OptionResult optResult &&
                                optResult.Option == optionThatDependsOnOptionWithError)
                   .Message
                   .Should()
                   .Be("one two");
    }

    [Fact]
    public void Validation_reports_all_parse_errors()
    {
        Option<string> firstOptionWithError = new("--first-option-with-error");
        firstOptionWithError.Validators.Add(optionResult => optionResult.AddError("first error"));
        Option<string> secondOptionWithError = new("--second-option-with-error")
        {
            CustomParser = r =>
            {
                r.AddError("second error");
                return r.Tokens[0].Value;
            }
        };

        Command command = new ("cmd")
        {
            firstOptionWithError,
            secondOptionWithError
        };

        ParseResult parseResult = command.Parse("cmd --first-option-with-error value1 --second-option-with-error value2");

        OptionResult firstOptionResult = parseResult.GetResult(firstOptionWithError);
        firstOptionResult.Errors.Single().Message.Should().Be("first error");

        OptionResult secondOptionResult = parseResult.GetResult(secondOptionWithError);
        secondOptionResult.Errors.Single().Message.Should().Be("second error");

        parseResult.Errors.Should().Contain(error => error.SymbolResult == firstOptionResult);
        parseResult.Errors.Should().Contain(error => error.SymbolResult == secondOptionResult);
    }

    [Fact]
    public void When_custom_conversion_fails_then_an_option_does_not_accept_further_arguments()
    {
        var command = new Command("the-command")
        {
            new Argument<string>("arg"),
            new Option<string>("-x")
            {
                CustomParser = argResult =>
                {
                    argResult.AddError("nope");
                    return default;
                }
            }
        };

        var result = command.Parse("the-command -x nope yep");

        result.CommandResult.Tokens.Count.Should().Be(1);
    }
            
    [Fact]
    public void When_argument_cannot_be_parsed_as_the_specified_type_then_getting_value_throws()
    {
        var option = new Option<int>("--one", "-o")
        {
            CustomParser = argumentResult =>
            {
                if (int.TryParse(argumentResult.Tokens.Select(t => t.Value).Single(), out var value))
                {
                    return value;
                }

                argumentResult.AddError($"'{argumentResult.Tokens.Single().Value}' is not an integer");

                return default;
            }
        };

        var command = new Command("the-command")
        {
            option
        };

        var result = command.Parse("the-command -o not-an-int");

        Action getValue = () => 
            result.GetValue(option);

        getValue.Should()
                .Throw<InvalidOperationException>()
                .Which
                .Message
                .Should()
                .Be("'not-an-int' is not an integer");
    }

    [Fact]
    public void Custom_parser_is_called_once_per_parse_operation_when_input_is_provided()
    {
        var i = 0;

        var command = new RootCommand
        {
            new Option<int>("-x")
            {
                CustomParser = result => ++i,
            }
        };

        command.Parse("-x 123");
        command.Parse("-x 123");

        i.Should().Be(2);
    }

    [Fact] // https://github.com/dotnet/command-line-api/issues/2743
    public void Setting_CustomParser_to_null_reverts_to_default_parsing()
    {
        Argument<int> argument = new("int")
        {
            CustomParser = (_) => 0
        };

        argument.CustomParser = null;

        var command = new RootCommand { argument };

        var result = command.Parse("123");

        result.GetValue(argument).Should().Be(123);
    }

    [Fact]
    public void Default_value_factory_is_called_once_per_parse_operation_when_no_input_is_provided()
    {
        var i = 0;

        var command = new RootCommand
        {
            new Option<int>("-x")
            {
                DefaultValueFactory = result => ++i,
            }
        };

        command.Parse("");
        command.Parse("");

        i.Should().Be(2);
    }

    [Theory] // https://github.com/dotnet/command-line-api/issues/1294
    [InlineData("", "option-is-implicit")]
    [InlineData("--bananas", "argument-is-implicit")]
    [InlineData("--bananas argument-is-specified", "argument-is-specified")]
    public void Custom_parser_when_configured_as_default_value_factory_is_called_when_Option_Arity_allows_zero_tokens(string commandLine, string expectedValue)
    {
        Func<ArgumentResult, string> both = (result) =>
        {
            if (result.Tokens.Count == 0)
            {
                if (result.Parent is OptionResult { Implicit: true })
                {
                    return "option-is-implicit";
                }

                return "argument-is-implicit";
            }
            else
            {
                return result.Tokens[0].Value;
            }
        };

        var opt = new Option<string>("--bananas")
        {
            DefaultValueFactory = both,
            CustomParser = both,
            Arity = ArgumentArity.ZeroOrOne
        };

        var rootCommand = new RootCommand
        {
            opt
        };

        rootCommand.Parse(commandLine).GetValue(opt).Should().Be(expectedValue);
    }

    [Theory]
    [InlineData("1 2 3 4 5 6 7 8")]
    [InlineData("-o 999 1 2 3 4 5 6 7 8")]
    [InlineData("1 2 3 -o 999 4 5 6 7 8")]
    public void Custom_parser_can_pass_on_remaining_tokens(string commandLine)
    {
        var argument1 = new Argument<int[]>("one")
        {
            CustomParser = result =>
            {
                result.OnlyTake(3);

                return new[]
                {
                    int.Parse(result.Tokens[0].Value),
                    int.Parse(result.Tokens[1].Value),
                    int.Parse(result.Tokens[2].Value)
                };
            }
        };
        var argument2 = new Argument<int[]>("two")
        {
            CustomParser = result => result.Tokens.Select(t => t.Value).Select(int.Parse).ToArray()
        };
        var command = new RootCommand
        {
            argument1,
            argument2,
            new Option<int>("-o")
        };

        var parseResult = command.Parse(commandLine);

        parseResult.GetResult(argument1)
                   .GetValueOrDefault<int[]>()
                   .Should()
                   .BeEquivalentTo(new[] { 1, 2, 3 },
                                   options => options.WithStrictOrdering());

        parseResult.GetResult(argument2)
                   .GetValueOrDefault<int[]>()
                   .Should()
                   .BeEquivalentTo(new[] { 4, 5, 6, 7, 8 },
                                   options => options.WithStrictOrdering());
    }

    [Fact]
    public void Custom_parser_can_return_null()
    {
        Option<IPAddress> option = new("-ip")
        {
            CustomParser = (argumentResult) =>
            {
                string value = argumentResult.Tokens.Last().Value;
                if (IPAddress.TryParse(value, out var address))
                {
                    return address;
                }

                argumentResult.AddError($"'{value}' is not a valid value");
                return null;
            }
        };

        ParseResult parseResult = new RootCommand() { option }.Parse("-ip a.b.c.d");

        parseResult.Errors.Should().Contain(error => error.Message == "'a.b.c.d' is not a valid value");
    }

    [Fact]
    public void When_tokens_are_passed_on_by_custom_parser_on_last_argument_then_they_become_unmatched_tokens()
    {

        var argument1 = new Argument<int[]>("one")
        {
            CustomParser = result =>
            {
                result.OnlyTake(3);

                return new[]
                {
                    int.Parse(result.Tokens[0].Value),
                    int.Parse(result.Tokens[1].Value),
                    int.Parse(result.Tokens[2].Value)
                };
            }
        };
             
        var command = new RootCommand
        {
            argument1
        };

        var parseResult = command.Parse("1 2 3 4 5 6 7 8");

        parseResult.UnmatchedTokens
                   .Should()
                   .BeEquivalentTo(new[] { "4", "5", "6", "7", "8" },
                                   options => options.WithStrictOrdering());
    }

    [Fact]
    public void When_custom_parser_passes_on_tokens_the_argument_result_tokens_reflect_the_change()
    {
        var argument1 = new Argument<int[]>("one")
        {
            CustomParser = result =>
            {
                result.OnlyTake(3);

                return new[]
                {
                    int.Parse(result.Tokens[0].Value),
                    int.Parse(result.Tokens[1].Value),
                    int.Parse(result.Tokens[2].Value)
                };
            }
        };
        var argument2 = new Argument<int[]>("two")
        {
            CustomParser = result => result.Tokens.Select(t => t.Value).Select(int.Parse).ToArray()
        };
        var command = new RootCommand
        {
            argument1,
            argument2
        };

        var parseResult = command.Parse("1 2 3 4 5 6 7 8");

        parseResult.GetResult(argument1)
                   .Tokens
                   .Select(t => t.Value)
                   .Should()
                   .BeEquivalentTo(new[] { "1", "2", "3" },
                                   options => options.WithStrictOrdering());

        parseResult.GetResult(argument2)
                   .Tokens
                   .Select(t => t.Value)
                   .Should()
                   .BeEquivalentTo(new[] { "4", "5", "6", "7", "8" },
                                   options => options.WithStrictOrdering());
    }

    [Fact] // https://github.com/dotnet/command-line-api/issues/2734
    public void Successive_arguments_using_OnlyTake_receive_tokens_in_command_line_order()
    {
        static string TakeTwo(ArgumentResult result)
        {
            result.OnlyTake(2);
            return string.Join(" ", result.Tokens.Select(t => t.Value));
        }

        var first = new Argument<string>("first") { Arity = new(1, 15), CustomParser = TakeTwo };
        var second = new Argument<string>("second") { Arity = new(1, 3), CustomParser = TakeTwo };
        var third = new Argument<string>("third") { Arity = new(1, 3), CustomParser = TakeTwo };
        var rest = new Argument<string[]>("rest") { Arity = new(1, 20) };

        var command = new RootCommand { first, second, third, rest };

        var parseResult = command.Parse("1 2 3 4 5 6 7 8 9 10 11 12 13 14 15 16 17 18 19 20");

        parseResult.Errors.Should().BeEmpty();
        parseResult.GetValue(first).Should().Be("1 2");
        parseResult.GetValue(second).Should().Be("3 4");
        parseResult.GetValue(third).Should().Be("5 6");
        parseResult.GetValue(rest).Should().BeEquivalentSequenceTo(
            Enumerable.Range(7, 14).Select(i => i.ToString()).ToArray());
    }

    [Fact] // https://github.com/dotnet/command-line-api/issues/2734
    public void Tokens_passed_on_by_OnlyTake_are_placed_before_tokens_the_next_argument_already_has()
    {
        var first = new Argument<string[]>("first")
        {
            Arity = new(1, 3),
            CustomParser = result =>
            {
                result.OnlyTake(1);
                return result.Tokens.Select(t => t.Value).ToArray();
            }
        };
        var second = new Argument<string[]>("second") { Arity = new(1, 2) };
        var third = new Argument<string[]>("third") { Arity = new(0, 2) };

        var command = new RootCommand { first, second, third };
        command.TreatUnmatchedTokensAsErrors = false;

        var parseResult = command.Parse("1 2 3 4 5 6");

        parseResult.GetValue(first).Should().BeEquivalentSequenceTo("1");
        parseResult.GetValue(second).Should().BeEquivalentSequenceTo("2", "3");
        parseResult.GetValue(third).Should().BeEquivalentSequenceTo("4", "5");
        parseResult.UnmatchedTokens.Should().BeEquivalentSequenceTo("6");
    }

    [Fact] // https://github.com/dotnet/command-line-api/issues/2734
    public void Value_of_next_argument_read_before_OnlyTake_is_converted_again_with_the_passed_on_tokens()
    {
        static string[] Take(ArgumentResult result, int count)
        {
            result.OnlyTake(count);
            return result.Tokens.Select(t => t.Value).ToArray();
        }

        var second = new Argument<string[]>("second") { Arity = new(1, 3), CustomParser = result => Take(result, 2) };
        var third = new Argument<string[]>("third") { Arity = new(1, 3) };
        var first = new Argument<string[]>("first")
        {
            Arity = new(1, 3),
            CustomParser = result =>
            {
                result.GetValue(second);
                return Take(result, 1);
            }
        };

        var command = new RootCommand { first, second, third };

        var parseResult = command.Parse("1 2 3 4 5 6");

        parseResult.Errors.Should().BeEmpty();
        parseResult.GetValue(first).Should().BeEquivalentSequenceTo("1");
        parseResult.GetValue(second).Should().BeEquivalentSequenceTo("2", "3");
        parseResult.GetValue(third).Should().BeEquivalentSequenceTo("4", "5", "6");
    }

    [Fact] // https://github.com/dotnet/command-line-api/issues/2734
    public void AcceptOnlyFromAmong_checks_tokens_passed_on_by_OnlyTake()
    {
        var numbers = new Argument<int[]>("numbers") { Arity = new(0, 3) };
        var mode = new Argument<string>("mode");
        mode.AcceptOnlyFromAmong("fast", "slow");
        var rest = new Argument<string>("rest") { Arity = new(0, 1) };

        var command = new RootCommand { numbers, mode, rest };

        command.Parse("1 2 fast x").Errors.Should().BeEmpty();
        command.Parse("1 2 wrong x").Errors.Should().ContainSingle()
               .Which.Message.Should().Contain("'wrong'");
        command.Parse("1 2 wrong").Errors.Should().ContainSingle()
               .Which.Message.Should().Contain("'wrong'");
    }

    [Fact] // https://github.com/dotnet/command-line-api/issues/2734
    public void OnlyTake_can_pass_tokens_to_an_argument_whose_parser_is_enumerating_its_tokens()
    {
        var first = new Argument<string[]>("first")
        {
            Arity = new(1, 3),
            CustomParser = result =>
            {
                result.OnlyTake(1);
                return result.Tokens.Select(t => t.Value).ToArray();
            }
        };
        var second = new Argument<string[]>("second")
        {
            Arity = new(1, 3),
            CustomParser = result =>
            {
                foreach (var _ in result.Tokens)
                {
                    result.GetValue(first);
                }

                return result.Tokens.Select(t => t.Value).ToArray();
            }
        };

        var command = new RootCommand { first, second, new Command("subcommand") };
        command.TreatUnmatchedTokensAsErrors = false;

        var parseResult = command.Parse("1 2 3 4 5 6 subcommand");

        parseResult.GetValue(second).Should().BeEquivalentSequenceTo("2", "3", "4");
    }

    [Fact] // https://github.com/dotnet/command-line-api/issues/2734
    public void Default_value_of_next_argument_is_replaced_by_tokens_passed_on_by_OnlyTake()
    {
        var first = new Argument<string[]>("first")
        {
            Arity = new(0, 3),
            CustomParser = result =>
            {
                result.OnlyTake(1);
                return result.Tokens.Select(t => t.Value).ToArray();
            }
        };
        var second = new Argument<string[]>("second") { Arity = new(0, 3), DefaultValueFactory = _ => new[] { "default" } };
        var third = new Argument<string[]>("third") { Arity = new(0, 3) };

        // Arguments of a parent command are not converted while parsing unless they have a default value.
        var command = new RootCommand { first, second, third, new Command("subcommand") };

        var parseResult = command.Parse("1 2 3 subcommand");

        parseResult.GetValue(first).Should().BeEquivalentSequenceTo("1");
        parseResult.GetValue(second).Should().BeEquivalentSequenceTo("2", "3");
        parseResult.GetResult(second).Implicit.Should().BeFalse();
        parseResult.GetResult(third).Should().BeNull();
    }

    [Fact] // https://github.com/dotnet/command-line-api/issues/2734
    public void Error_added_to_the_next_argument_before_OnlyTake_is_kept()
    {
        var second = new Argument<int>("second") { Arity = new(1, 1) };
        var third = new Argument<string[]>("third") { Arity = new(0, 3) };
        var first = new Argument<string[]>("first")
        {
            Arity = new(1, 3),
            CustomParser = result =>
            {
                result.GetValue(second);
                result.GetResult(second).AddError("not allowed");
                result.OnlyTake(1);
                return result.Tokens.Select(t => t.Value).ToArray();
            }
        };

        var command = new RootCommand { first, second, third };

        var parseResult = command.Parse("1 2 3 4");

        parseResult.Errors.Select(e => e.Message).Should().Contain("not allowed");
    }

    [Fact] // https://github.com/dotnet/command-line-api/issues/2734
    public void Validators_of_next_argument_are_run_again_for_tokens_passed_on_by_OnlyTake()
    {
        var validated = new List<string>();
        var first = new Argument<string[]>("first")
        {
            Arity = new(0, 3),
            CustomParser = result =>
            {
                result.OnlyTake(1);
                return result.Tokens.Select(t => t.Value).ToArray();
            }
        };
        var second = new Argument<string[]>("second") { Arity = new(0, 3), DefaultValueFactory = _ => new[] { "default" } };
        second.Validators.Add(result => validated.Add(string.Join(" ", result.Tokens.Select(t => t.Value))));

        var command = new RootCommand { first, second, new Command("subcommand") };

        var parseResult = command.Parse("1 2 3 subcommand");

        parseResult.GetValue(first).Should().BeEquivalentSequenceTo("1");
        parseResult.GetValue(second).Should().BeEquivalentSequenceTo("2", "3");
        parseResult.Diagram(); // converts every argument, which runs the validators
        validated.Should().BeEquivalentSequenceTo("", "2 3");
    }

    [Theory] // https://github.com/dotnet/command-line-api/issues/2734
    [InlineData("1 2 3 4 5 6", "4 5 6")]
    [InlineData("1 2 3 4 5 6 7 8 9", "4 5 6 7 8 9")]
    public void Unmatched_tokens_are_in_command_line_order_when_several_arguments_use_OnlyTake(string commandLine, string unmatched)
    {
        static string[] TakeOne(ArgumentResult result)
        {
            result.OnlyTake(1);
            return result.Tokens.Select(t => t.Value).ToArray();
        }

        var second = new Argument<string[]>("second") { Arity = new(1, 3), CustomParser = TakeOne };
        var third = new Argument<string>("third") { Arity = new(1, 1) };
        var first = new Argument<string[]>("first")
        {
            Arity = new(1, 3),
            CustomParser = result =>
            {
                result.GetValue(second);
                return TakeOne(result);
            }
        };

        var command = new RootCommand { first, second, third };
        command.TreatUnmatchedTokensAsErrors = false;

        var parseResult = command.Parse(commandLine);

        parseResult.GetValue(first).Should().BeEquivalentSequenceTo("1");
        parseResult.GetValue(second).Should().BeEquivalentSequenceTo("2");
        parseResult.GetValue(third).Should().Be("3");
        parseResult.UnmatchedTokens.Should().BeEquivalentSequenceTo(unmatched.Split(' '));
    }

    [Fact] // https://github.com/dotnet/command-line-api/issues/2734
    public void Next_argument_is_converted_again_when_its_own_validator_causes_OnlyTake_to_pass_it_tokens()
    {
        var first = new Argument<string[]>("first")
        {
            Arity = new(1, 3),
            CustomParser = result =>
            {
                result.OnlyTake(1);
                return result.Tokens.Select(t => t.Value).ToArray();
            }
        };
        var second = new Argument<int>("second") { Arity = new(0, 1), DefaultValueFactory = _ => 0 };
        second.Validators.Add(result => result.GetValue(first));
        var third = new Argument<string[]>("third") { Arity = new(0, 3) };

        // The subcommand is validated before the arguments of its parent, so second is read before its validators run.
        var subcommand = new Command("subcommand");
        subcommand.Validators.Add(result => result.GetValue(second));

        var command = new RootCommand { first, second, third, subcommand };

        var parseResult = command.Parse("1 x 3 4 subcommand");

        parseResult.Errors.Should().ContainSingle()
                   .Which.Message.Should().Contain("'x'");
    }

    [Theory] // https://github.com/dotnet/command-line-api/issues/2734
    [InlineData(false)]
    [InlineData(true)]
    public void Validators_run_once_when_one_of_them_causes_OnlyTake_to_pass_tokens_to_their_argument(bool readBeforeValidation)
    {
        var first = new Argument<string[]>("first")
        {
            Arity = new(1, 3),
            CustomParser = result =>
            {
                result.OnlyTake(1);
                return result.Tokens.Select(t => t.Value).ToArray();
            }
        };
        var second = new Argument<string[]>("second") { Arity = new(0, 3), DefaultValueFactory = _ => new[] { "a" } };
        var validatorCalls = 0;
        second.AcceptOnlyFromAmong("a", "b");
        second.Validators.Add(result =>
        {
            validatorCalls++;
            result.GetValue(first);
        });

        // The subcommand is validated before the arguments of its parent, so it can read second before its validators run.
        var subcommand = new Command("subcommand");
        if (readBeforeValidation)
        {
            subcommand.Validators.Add(result => result.GetValue(second));
        }

        var command = new RootCommand { first, second, subcommand };

        var parseResult = command.Parse("1 a b wrong subcommand");
        parseResult.Diagram(); // converts every argument, which must not run the validators again

        parseResult.Errors.Should().ContainSingle()
                   .Which.Message.Should().Contain("'wrong'");
        validatorCalls.Should().Be(1);
    }

    [Theory] // https://github.com/dotnet/command-line-api/issues/2734
    [InlineData(false)]
    [InlineData(true)]
    public void Validator_can_call_OnlyTake_after_its_argument_was_passed_tokens(bool readBeforeValidation)
    {
        var first = new Argument<string[]>("first")
        {
            Arity = new(1, 3),
            CustomParser = result =>
            {
                result.OnlyTake(1);
                return result.Tokens.Select(t => t.Value).ToArray();
            }
        };
        var second = new Argument<string[]>("second") { Arity = new(0, 3), DefaultValueFactory = _ => new[] { "default" } };
        second.Validators.Add(result =>
        {
            result.GetValue(first);
            result.OnlyTake(1);
        });
        var third = new Argument<string[]>("third") { Arity = new(0, 5) };

        var subcommand = new Command("subcommand");
        if (readBeforeValidation)
        {
            subcommand.Validators.Add(result => result.GetValue(second));
        }

        var command = new RootCommand { first, second, third, subcommand };

        var parseResult = command.Parse("1 2 3 4 subcommand");

        parseResult.Errors.Should().BeEmpty();
        parseResult.GetValue(first).Should().BeEquivalentSequenceTo("1");
        parseResult.GetValue(second).Should().BeEquivalentSequenceTo("2");
        parseResult.GetValue(third).Should().BeEquivalentSequenceTo("3", "4");
    }

    [Theory] // https://github.com/dotnet/command-line-api/issues/2734
    [InlineData(true)]
    [InlineData(false)]
    public void OnlyTake_throws_when_called_twice_even_if_tokens_are_passed_on_between_the_calls(bool callFromValidator)
    {
        var first = new Argument<string[]>("first")
        {
            Arity = new(1, 3),
            CustomParser = result =>
            {
                result.OnlyTake(1);
                return result.Tokens.Select(t => t.Value).ToArray();
            }
        };
        var second = new Argument<string[]>("second") { Arity = new(0, 3), DefaultValueFactory = _ => new[] { "default" } };
        var subcommand = new Command("subcommand");

        if (callFromValidator)
        {
            second.Validators.Add(CallOnlyTakeTwice);
        }
        else
        {
            second.CustomParser = result =>
            {
                CallOnlyTakeTwice(result);
                return result.Tokens.Select(t => t.Value).ToArray();
            };
            subcommand.Validators.Add(result => result.GetValue(second));
        }

        var command = new RootCommand { first, second, new Argument<string[]>("third") { Arity = new(0, 5) }, subcommand };

        var parse = () => command.Parse("1 2 3 4 5 subcommand");

        parse.Should()
             .Throw<InvalidOperationException>()
             .Which
             .Message
             .Should()
             .Be("OnlyTake can only be called once.");

        void CallOnlyTakeTwice(ArgumentResult result)
        {
            result.OnlyTake(1);
            result.GetValue(first);
            result.OnlyTake(1);
        }
    }

    [Fact] // https://github.com/dotnet/command-line-api/issues/2734
    public void OnlyTake_can_be_called_again_after_a_nested_conversion_that_called_it_has_finished()
    {
        Argument<string[]> second = null;
        var first = new Argument<string[]>("first")
        {
            Arity = new(1, 3),
            CustomParser = result =>
            {
                result.GetValue(second);
                result.OnlyTake(1);
                return result.Tokens.Select(t => t.Value).ToArray();
            }
        };
        second = new Argument<string[]>("second")
        {
            Arity = new(0, 3),
            DefaultValueFactory = _ => new[] { "default" },
            CustomParser = result =>
            {
                result.OnlyTake(1);
                return result.Tokens.Select(t => t.Value).ToArray();
            }
        };
        second.Validators.Add(result => result.GetValue(first));
        var third = new Argument<string[]>("third") { Arity = new(0, 5) };

        var command = new RootCommand { first, second, third, new Command("subcommand") };

        var parseResult = command.Parse("1 2 3 4 5 subcommand");

        parseResult.Errors.Should().BeEmpty();
        parseResult.GetValue(first).Should().BeEquivalentSequenceTo("1");
        parseResult.GetValue(second).Should().BeEquivalentSequenceTo("2");
        parseResult.GetValue(third).Should().BeEquivalentSequenceTo("3", "4", "5");
    }

    [Fact] // https://github.com/dotnet/command-line-api/issues/2734
    public void Parser_can_call_OnlyTake_for_tokens_that_are_passed_on_after_a_validator_called_it()
    {
        Argument<string[]> second = null;
        var first = new Argument<string[]>("first")
        {
            Arity = new(0, 3),
            CustomParser = result =>
            {
                result.GetValue(second);
                result.OnlyTake(0);
                return result.Tokens.Select(t => t.Value).ToArray();
            }
        };
        second = new Argument<string[]>("second")
        {
            Arity = new(0, 3),
            DefaultValueFactory = _ => new[] { "default" },
            CustomParser = result =>
            {
                result.OnlyTake(1);
                return result.Tokens.Select(t => t.Value).ToArray();
            }
        };
        second.Validators.Add(result =>
        {
            result.OnlyTake(0);
            result.GetValue(first);
        });

        var command = new RootCommand { first, second, new Command("subcommand") };

        var parseResult = command.Parse("1 subcommand");

        parseResult.Errors.Should().BeEmpty();
        parseResult.GetValue(first).Should().BeEmpty();
        parseResult.GetValue(second).Should().BeEquivalentSequenceTo("1");
    }

    [Fact] // https://github.com/dotnet/command-line-api/issues/2734
    public void Validator_and_parser_can_both_call_OnlyTake_for_tokens_that_were_passed_on()
    {
        static string[] Take(ArgumentResult result, int count)
        {
            result.OnlyTake(count);
            return result.Tokens.Select(t => t.Value).ToArray();
        }

        var first = new Argument<string[]>("first") { Arity = new(0, 3), CustomParser = result => Take(result, 1) };
        var second = new Argument<string[]>("second") { Arity = new(0, 3), CustomParser = result => Take(result, 1) };
        second.Validators.Add(result => result.OnlyTake(2));
        var third = new Argument<string[]>("third") { Arity = new(0, 5) };

        var command = new RootCommand { first, second, third };

        var parseResult = command.Parse("1 2 3 4 5");

        parseResult.Errors.Should().BeEmpty();
        parseResult.GetValue(first).Should().BeEquivalentSequenceTo("1");
        parseResult.GetValue(second).Should().BeEquivalentSequenceTo("2");
        parseResult.GetValue(third).Should().BeEquivalentSequenceTo("3", "4", "5");
    }

    [Theory] // https://github.com/dotnet/command-line-api/issues/2734
    [InlineData(false)]
    [InlineData(true)]
    public void ToString_does_not_throw_when_several_callbacks_call_OnlyTake_for_tokens_that_were_passed_on(bool callFromTwoValidators)
    {
        static string[] Take(ArgumentResult result, int count)
        {
            result.OnlyTake(count);
            return result.Tokens.Select(t => t.Value).ToArray();
        }

        var first = new Argument<string[]>("first") { Arity = new(0, 1), CustomParser = result => Take(result, 0) };
        var second = new Argument<string[]>("second") { Arity = new(0, 2), DefaultValueFactory = _ => new[] { "default" } };
        second.Validators.Add(result => result.OnlyTake(1));

        if (callFromTwoValidators)
        {
            second.Validators.Add(result => result.OnlyTake(1));
        }
        else
        {
            second.CustomParser = result => Take(result, 1);
        }

        var command = new RootCommand { first, second, new Command("subcommand") };

        var parseResult = command.Parse("1 subcommand");
        parseResult.ToString(); // converts every argument

        parseResult.GetValue(first).Should().BeEmpty();
        parseResult.GetValue(second).Should().BeEquivalentSequenceTo("1");
    }

    [Fact] // https://github.com/dotnet/command-line-api/issues/2734
    public void OnlyTake_throws_when_called_twice_after_parsing_even_if_tokens_are_passed_on_between_the_calls()
    {
        var first = new Argument<string[]>("first")
        {
            Arity = new(1, 3),
            CustomParser = result =>
            {
                result.OnlyTake(1);
                return result.Tokens.Select(t => t.Value).ToArray();
            }
        };
        var second = new Argument<string[]>("second") { Arity = new(0, 3) };

        // Arguments of a parent command are not converted while parsing.
        var command = new RootCommand { first, second, new Command("subcommand") };

        var parseResult = command.Parse("1 2 3 4 subcommand");
        var secondResult = parseResult.GetResult(second);

        secondResult.OnlyTake(1);
        parseResult.GetValue(first).Should().BeEquivalentSequenceTo("1");

        var callAgain = () => secondResult.OnlyTake(1);

        callAgain.Should()
                 .Throw<InvalidOperationException>()
                 .Which
                 .Message
                 .Should()
                 .Be("OnlyTake can only be called once.");
    }

    [Fact] // https://github.com/dotnet/command-line-api/issues/2734
    public void OnlyTake_does_not_change_an_argument_that_takes_no_values()
    {
        var defaultValueCount = 0;
        var first = new Argument<string[]>("first")
        {
            Arity = new(1, 3),
            CustomParser = result =>
            {
                result.OnlyTake(1);
                return result.Tokens.Select(t => t.Value).ToArray();
            }
        };
        var none = new Argument<string>("none")
        {
            Arity = ArgumentArity.Zero,
            DefaultValueFactory = _ =>
            {
                defaultValueCount++;
                return "default";
            }
        };
        var last = new Argument<string[]>("last") { Arity = new(0, 3) };

        var command = new RootCommand { first, none, last, new Command("subcommand") };

        var parseResult = command.Parse("1 2 3 4 subcommand");

        parseResult.GetValue(none).Should().Be("default");
        parseResult.GetValue(first).Should().BeEquivalentSequenceTo("1");
        parseResult.GetValue(none).Should().Be("default");
        parseResult.GetValue(last).Should().BeEquivalentSequenceTo("2", "3", "4");
        parseResult.GetResult(none).Implicit.Should().BeTrue();
        defaultValueCount.Should().Be(1);
    }

    [Fact] // https://github.com/dotnet/command-line-api/issues/2734
    public void Diagram_can_be_created_when_OnlyTake_passes_tokens_to_an_argument_without_a_result()
    {
        var first = new Argument<string[]>("first")
        {
            Arity = new(0, 3),
            CustomParser = result =>
            {
                result.OnlyTake(1);
                return result.Tokens.Select(t => t.Value).ToArray();
            }
        };
        var second = new Argument<string[]>("second") { Arity = new(0, 3) };

        // Arguments of a parent command are not converted while parsing, so creating the diagram converts them.
        var command = new RootCommand { first, second, new Command("subcommand") };

        var parseResult = command.Parse("1 2 subcommand");

        parseResult.Diagram().Should().Contain("[ first <1> ]").And.Contain("[ second <2> ]");
    }

    [Fact]
    public void OnlyTake_throws_when_called_with_a_negative_value()
    {
        var argument = new Argument<int[]>("one")
        {
            CustomParser = result =>
            {
                result.OnlyTake(-1);

                return null;
            }
        };

        argument.Invoking(a => new RootCommand { a }.Parse("1 2 3"))
                .Should()
                .Throw<ArgumentOutOfRangeException>()
                .Which
                .Message
                .Should()
                .ContainAll("Value must be at least 1.", "Actual value was -1.");
    }

    [Fact]
    public void OnlyTake_throws_when_called_twice()
    {
        var argument = new Argument<int[]>("one")
        {
            CustomParser = result =>
            {
                result.OnlyTake(1);
                result.OnlyTake(1);

                return null;
            }
        };

        argument.Invoking(a => new RootCommand { a }.Parse("1 2 3"))
                .Should()
                .Throw<InvalidOperationException>()
                .Which
                .Message
                .Should()
                .Be("OnlyTake can only be called once.");
    }

    [Fact]
    public void OnlyTake_can_pass_on_all_tokens_from_one_multiple_arity_argument_to_another()
    {
        var argument1 = new Argument<int[]>("arg1")
        {
            CustomParser = result =>
            {
                result.OnlyTake(0);
                return null;
            }
        };
        var argument2 = new Argument<int[]>("arg2");
        var command = new RootCommand
        {
            argument1,
            argument2
        };

        var result = command.Parse("1 2 3");

        result.GetValue(argument1).Should().BeEmpty();

        result.GetValue(argument2).Should().BeEquivalentSequenceTo(1, 2, 3);
    }

    [Fact] // https://github.com/dotnet/command-line-api/issues/1759 
    public void OnlyTake_can_pass_on_all_tokens_from_a_single_arity_argument_to_another()
    {
        var scalar = new Argument<int?>("arg")
        {
            CustomParser = ctx =>
            {
                ctx.OnlyTake(0);
                return null;
            }
        };
        Argument<int[]> multiple = new("args");

        var command = new RootCommand
        {
            scalar,
            multiple
        };

        var result = command.Parse("1 2 3");

        result.GetValue(scalar).Should().BeNull();

        result.GetValue(multiple).Should().BeEquivalentSequenceTo(1, 2, 3);
    }


    [Fact] //https://github.com/dotnet/command-line-api/issues/1779
    public void OnlyTake_can_pass_on_all_tokens_from_a_single_arity_argument_to_another_that_also_passes_them_all_on()
    {
        var first = new Argument<string>("first")
        {
            CustomParser = ctx =>
            {
                ctx.OnlyTake(0);
                return null;
            },
            Arity = ArgumentArity.ZeroOrOne
        };

        var second = new Argument<string[]>(name: "second")
        {
            CustomParser = ctx =>
            {
                ctx.OnlyTake(0);
                return null;
            },
            Arity = ArgumentArity.ZeroOrMore
        };

        var third = new Argument<string[]>(name: "third")
        {
            CustomParser = ctx =>
            {
                ctx.OnlyTake(3);
                return new[] { "1", "2", "3" };
            },
            Arity = ArgumentArity.ZeroOrMore
        };

        var command = new RootCommand
        {
            first,
            second,
            third
        };

        var result = command.Parse("1 2 3");

        result.GetValue(first).Should().BeNull();
        result.GetValue(second).Should().BeEmpty();
        result.GetValue(third).Should().BeEquivalentSequenceTo("1", "2", "3");
    }

    [Fact]
    public void GetResult_by_name_can_be_used_recursively_within_argument_custom_parsers()
    {
        ArgumentResult firstResult = null;
        ArgumentResult secondResult = null;

        var command = new RootCommand
        {
            new Argument<string>("first")
            {
                CustomParser = ctx =>
                {
                    secondResult = (ArgumentResult)ctx.GetResult("second");

                    return ctx.Tokens.SingleOrDefault()?.Value;
                },
            },

            new Argument<string>("second")
            {
                CustomParser = ctx =>
                {
                    firstResult = (ArgumentResult)ctx.GetResult("first");

                    return ctx.Tokens.SingleOrDefault()?.Value;
                },
            },

            new Argument<string>("third")
        };

        var result = command.Parse("one two three");

        result.GetValue<string>("third").Should().Be("three");
        firstResult.GetValueOrDefault<string>().Should().Be("one");
        secondResult.GetValueOrDefault<string>().Should().Be("two");
    }
    
    [Theory]
    [InlineData("--first one --second two --third three")]
    [InlineData("--third three --second two --first one")]
    public void GetResult_by_name_can_be_used_recursively_within_custom_option_parsers(string commandLine)
    {
        OptionResult firstOptionResult = null;
        OptionResult secondOptionResult = null;

        var command = new RootCommand
        {
            new Option<string>("--first")
            {
                CustomParser = ctx =>
                {
                    secondOptionResult = (OptionResult)ctx.GetResult("--second");

                    return ctx.Tokens.SingleOrDefault()?.Value;
                },
            },

            new Option<string>("--second")
            {
                CustomParser = ctx =>
                {
                    firstOptionResult = (OptionResult)ctx.GetResult("--first");

                    return ctx.Tokens.SingleOrDefault()?.Value;
                },
            },

            new Option<string>("--third")
        };

        var parseResult = command.Parse(commandLine);

        firstOptionResult.GetValueOrDefault<string>().Should().Be("one");
        secondOptionResult.GetValueOrDefault<string>().Should().Be("two");
        parseResult.GetValue<string>("--first").Should().Be("one");
        parseResult.GetValue<string>("--second").Should().Be("two");
        parseResult.GetValue<string>("--third").Should().Be("three");
    }
}