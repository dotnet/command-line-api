// Copyright (c) .NET Foundation and contributors. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.CommandLine.Completions;
using System.IO;
using System.Linq;
using FluentAssertions;
using Xunit;

namespace System.CommandLine.Tests;

public class FlagTests
{
    [Theory]
    [InlineData("", false, 0)]
    [InlineData("--verbose", true, 1)]
    [InlineData("-v", true, 1)]
    [InlineData("--verbose -v --verbose", true, 3)]
    [InlineData("-vvv", true, 3)]
    public void Value_depends_only_on_presence(string commandLine, bool expected, int count)
    {
        var flag = new Flag("--verbose", "-v");
        var result = new RootCommand { flag }.Parse(commandLine);

        result.Errors.Should().BeEmpty();
        result.GetValue(flag).Should().Be(expected);
        result.GetRequiredValue(flag).Should().Be(expected);
        result.GetValue<bool>(flag.Name).Should().Be(expected);
        result.CommandResult.GetValue(flag).Should().Be(expected);
        result.GetResult(flag).IdentifierTokenCount.Should().Be(count);
    }

    [Theory]
    [InlineData("true")]
    [InlineData("false")]
    [InlineData("True")]
    public void Following_boolean_text_remains_positional(string text)
    {
        var flag = new Flag("--verbose", "-v");
        var files = new Argument<string[]>("files");
        var result = new RootCommand { flag, files }.Parse($"--verbose {text} a.txt");

        result.Errors.Should().BeEmpty();
        result.GetValue(flag).Should().BeTrue();
        result.GetValue(files).Should().Equal(text, "a.txt");
        result.GetResult(flag).Tokens.Should().BeEmpty();
    }

    [Theory]
    [InlineData("--verbose=true")]
    [InlineData("--verbose=false")]
    [InlineData("--verbose:True")]
    [InlineData("--verbose:false")]
    [InlineData("--verbose=")]
    [InlineData("--verbose:")]
    [InlineData("-v=false")]
    [InlineData("-v:true")]
    [InlineData("-v=")]
    [InlineData("-qv=false")]
    [InlineData("-qv:")]
    [InlineData("-vv=false")]
    [InlineData("-vfalse")]
    public void Attached_values_are_errors_not_positionals(string token)
    {
        var flag = new Flag("--verbose", "-v");
        var files = new Argument<string[]>("files");
        var root = new RootCommand { flag, new Flag("-q"), files };

        var result = root.Parse($"{token} a.txt");

        result.Errors.Should().ContainSingle()
              .Which.Message.Should().BeOneOf(
                  LocalizationResources.FlagDoesNotAcceptArgument(flag.Name),
                  LocalizationResources.FlagDoesNotAcceptArgument("-v"));
        result.GetValue(files).Should().Equal("a.txt");
    }

    [Fact]
    public void Attached_values_are_errors_even_when_unmatched_tokens_are_allowed()
    {
        var root = new RootCommand { new Flag("--verbose") };
        root.TreatUnmatchedTokensAsErrors = false;

        root.Parse("--verbose=false").Errors.Should().ContainSingle();
    }

    [Fact]
    public void Other_options_in_a_bundle_keep_their_arguments()
    {
        var verbose = new Flag("-v");
        var quiet = new Flag("-q");
        var output = new Option<string>("-o");
        var root = new RootCommand { verbose, quiet, output };

        var result = root.Parse("-vqo=a.txt");

        result.Errors.Should().BeEmpty();
        result.GetValue(verbose).Should().BeTrue();
        result.GetValue(quiet).Should().BeTrue();
        result.GetValue(output).Should().Be("a.txt");
    }

    [Fact]
    public void Double_dash_preserves_flag_syntax_as_positional_text()
    {
        var flag = new Flag("--verbose", "-v");
        var files = new Argument<string[]>("files");
        var result = new RootCommand { flag, files }.Parse("-- --verbose=false -vvv");

        result.Errors.Should().BeEmpty();
        result.GetValue(flag).Should().BeFalse();
        result.GetValue(files).Should().Equal("--verbose=false", "-vvv");
    }

    [Fact]
    public void Recursive_flags_preserve_subcommand_positionals()
    {
        var flag = new Flag("--verbose", "-v") { Recursive = true };
        var files = new Argument<string[]>("files");
        var root = new RootCommand { flag, new Command("run") { files } };

        var result = root.Parse("run -v false a.txt");

        result.Errors.Should().BeEmpty();
        result.GetValue(flag).Should().BeTrue();
        result.GetValue(files).Should().Equal("false", "a.txt");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Arity_cannot_be_changed_through_base_references(bool useBaseReference)
    {
        var flag = new Flag("--verbose");
        Action change = useBaseReference
            ? () => ((Option)flag).Arity = ArgumentArity.ZeroOrOne
            : () => flag.Arity = ArgumentArity.ExactlyOne;

        change.Should().Throw<ArgumentException>();
        flag.Arity.Should().Be(ArgumentArity.Zero);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Value_factories_cannot_be_changed_through_base_references(bool useBaseReference)
    {
        var flag = new Flag("--verbose");
        Option<bool> option = flag;
        Action changeDefault = useBaseReference
            ? () => option.DefaultValueFactory = _ => true
            : () => flag.DefaultValueFactory = _ => true;
        Action changeParser = useBaseReference
            ? () => option.CustomParser = _ => false
            : () => flag.CustomParser = _ => false;

        changeDefault.Should().Throw<ArgumentException>();
        changeParser.Should().Throw<ArgumentException>();
        var root = new RootCommand { flag };
        root.Parse("").GetValue(flag).Should().BeFalse();
        root.Parse("--verbose").GetValue(flag).Should().BeTrue();
    }

    [Fact]
    public void Resetting_properties_preserves_zero_arity_and_presence_semantics()
    {
        var flag = new Flag("--verbose");
        Option<bool> option = flag;
        option.Arity = default;
        option.DefaultValueFactory = null;
        option.CustomParser = null;
        var files = new Argument<string[]>("files");
        var root = new RootCommand { flag, files };

        option.Arity.Should().Be(ArgumentArity.Zero);
        root.Parse("").GetValue(flag).Should().BeFalse();
        var result = root.Parse("--verbose false");
        result.Errors.Should().BeEmpty();
        result.GetValue(flag).Should().BeTrue();
        result.GetValue(files).Should().Equal("false");
    }

    [Fact]
    public void Required_flags_keep_existing_boolean_default_value_behavior()
    {
        var flag = new Flag("--verbose") { Required = true };
        var option = new Option<bool>("--quiet") { Required = true };
        var root = new RootCommand { flag, option };

        var result = root.Parse("");

        result.Errors.Should().BeEmpty();
        result.GetValue(flag).Should().BeFalse();
        result.GetValue(option).Should().BeFalse();
        root.Parse("--verbose").Errors.Should().BeEmpty();
    }

    [Fact]
    public void Negated_alias_is_the_same_logical_option_and_sets_false()
    {
        var color = new Flag("--color") { NegatedAliases = { "--no-color" } };
        var root = new RootCommand { color };

        var positive = root.Parse("--color");
        var negative = root.Parse("--no-color");

        positive.Errors.Should().BeEmpty();
        negative.Errors.Should().BeEmpty();
        positive.GetValue(color).Should().BeTrue();
        negative.GetValue(color).Should().BeFalse();
        negative.GetValue<bool>("--color").Should().BeFalse();
        negative.GetResult(color).IdentifierToken.Value.Should().Be("--no-color");
        root.Options.OfType<Flag>().Should().ContainSingle().Which.Should().BeSameAs(color);
    }

    [Theory]
    [InlineData("--color --no-color", false)]
    [InlineData("--no-color --color", true)]
    [InlineData("--color --no-color --color", true)]
    public void Last_positive_or_negative_occurrence_wins(string commandLine, bool expected)
    {
        var color = new Flag("--color") { NegatedAliases = { "--no-color" } };
        var result = new RootCommand { color }.Parse(commandLine);

        result.Errors.Should().BeEmpty();
        result.GetValue(color).Should().Be(expected);
        result.GetResult(color).IdentifierTokenCount.Should().Be(commandLine.Split(' ').Length);
    }

    [Theory]
    [InlineData(false, "", false)]
    [InlineData(true, "", true)]
    [InlineData(true, "--color", true)]
    [InlineData(true, "--no-color", false)]
    [InlineData(false, "--no-color --color", true)]
    public void Configured_default_is_used_when_no_alias_sets_a_value(bool defaultValue, string commandLine, bool expected)
    {
        var color = new Flag("--color") { DefaultValue = defaultValue, NegatedAliases = { "--no-color" } };
        var result = new RootCommand { color }.Parse(commandLine);

        result.Errors.Should().BeEmpty();
        result.GetValue(color).Should().Be(expected);
    }

    [Fact]
    public void Negated_alias_is_shown_with_positive_alias_and_suggested_in_completions()
    {
        var color = new Flag("--color").AddNegatedAlias();
        var root = new RootCommand { color };
        var output = new StringWriter();

        root.Parse("--help").Invoke(new() { Output = output });

        output.ToString().Should().Contain("--color, --no-color");
        root.Parse("--no-").GetCompletions().Select(item => item.Label)
            .Should().Contain("--no-color");
    }

    [Theory]
    [InlineData("--color", "--no-color")]
    [InlineData("-c", "--no-c")]
    [InlineData("/color", "--no-color")]
    [InlineData("color", "--no-color")]
    public void Generated_negated_alias_uses_the_primary_name_without_its_prefix(string name, string alias)
    {
        var flag = new Flag(name);

        var configured = flag.AddNegatedAlias();
        var result = new RootCommand { flag }.Parse(alias);

        configured.Should().BeSameAs(flag);
        flag.NegatedAliases.Should().ContainSingle().Which.Should().Be(alias);
        result.Errors.Should().BeEmpty();
        result.GetValue(flag).Should().BeFalse();
    }

    [Fact]
    public void Adding_the_generated_alias_is_idempotent_and_preserves_other_aliases()
    {
        var flag = new Flag("--color", "-c") { NegatedAliases = { "--without-color" } };

        flag.AddNegatedAlias().AddNegatedAlias();

        flag.NegatedAliases.Should().BeEquivalentTo("--without-color", "--no-color");
        var root = new RootCommand { flag };
        var result = root.Parse("-c");
        result.Errors.Should().BeEmpty();
        result.GetValue(flag).Should().BeTrue();
        root.Parse("--without-color").GetValue(flag).Should().BeFalse();
    }

    [Fact]
    public void Generated_negated_alias_cannot_reinterpret_an_existing_positive_alias()
    {
        var flag = new Flag("--color", "--no-color");
        Action configure = () => flag.AddNegatedAlias();

        configure.Should().Throw<ArgumentException>();
        flag.NegatedAliases.Should().BeEmpty();
        var result = new RootCommand { flag }.Parse("--no-color");
        result.Errors.Should().BeEmpty();
        result.GetValue(flag).Should().BeTrue();
    }

    [Theory]
    [InlineData("--")]
    [InlineData("/")]
    public void Generating_a_negated_alias_requires_a_name_beyond_the_prefix(string name)
    {
        var flag = new Flag(name);
        Action configure = () => flag.AddNegatedAlias();

        configure.Should().Throw<InvalidOperationException>();
        flag.NegatedAliases.Should().BeEmpty();
    }

    [Fact]
    public void Negated_alias_rejects_attached_values()
    {
        var color = new Flag("--color") { NegatedAliases = { "--no-color" } };
        var result = new RootCommand { color }.Parse("--no-color=false");

        result.Errors.Should().ContainSingle();
        result.GetValue(color).Should().BeFalse();
    }

    [Fact]
    public void Negated_aliases_cannot_duplicate_positive_names()
    {
        var color = new Flag("--color", "-c");

        Action addName = () => color.NegatedAliases.Add("--color");
        Action addAlias = () => color.NegatedAliases.Add("-c");
        Action addDuplicate = () =>
        {
            color.NegatedAliases.Add("--no-color");
            color.NegatedAliases.Add("--no-color");
        };

        addName.Should().Throw<ArgumentException>();
        addAlias.Should().Throw<ArgumentException>();
        addDuplicate.Should().NotThrow();
        color.NegatedAliases.Should().ContainSingle().Which.Should().Be("--no-color");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("value")]
    public void Help_and_completions_do_not_advertise_values(string helpName)
    {
        var flag = new Flag("--verbose", "-v") { Description = "Enable verbose output", HelpName = helpName };
        var root = new RootCommand { flag };
        var output = new StringWriter();

        root.Parse("--help").Invoke(new() { Output = output });

        output.ToString().Should().Contain("--verbose").And.Contain("-v")
            .And.NotContain("<verbose>").And.NotContain("<value>");
        flag.GetCompletions(CompletionContext.Empty).Should().BeEmpty();
        root.Parse("--verbose ").GetCompletions().Select(item => item.Label)
            .Should().NotContain("True").And.NotContain("False");
    }

    [Theory]
    [InlineData("--verbose true a.txt", true)]
    [InlineData("--verbose=false a.txt", false)]
    [InlineData("--verbose:false a.txt", false)]
    public void Ordinary_boolean_options_keep_accepting_values(string commandLine, bool expected)
    {
        var option = new Option<bool>("--verbose");
        var files = new Argument<string[]>("files");
        var result = new RootCommand { option, files }.Parse(commandLine);

        result.Errors.Should().BeEmpty();
        result.GetValue(option).Should().Be(expected);
        result.GetValue(files).Should().Equal("a.txt");
    }
}
