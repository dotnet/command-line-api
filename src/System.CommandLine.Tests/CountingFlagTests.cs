// Copyright (c) .NET Foundation and contributors. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.CommandLine.Completions;
using System.Globalization;
using System.IO;
using System.Linq;
using FluentAssertions;
using Xunit;

namespace System.CommandLine.Tests;

public class CountingFlagTests
{
    [Theory]
    [InlineData("", 0)]
    [InlineData("-v", 1)]
    [InlineData("-vvv", 3)]
    [InlineData("-v -v -v", 3)]
    [InlineData("--verbose -v --verbose", 3)]
    [InlineData("-vv --verbose -v", 4)]
    public void Value_is_the_number_of_occurrences(string commandLine, int expected)
    {
        var verbose = new CountingFlag("--verbose", "-v");
        var result = new RootCommand { verbose }.Parse(commandLine);

        result.Errors.Should().BeEmpty();
        result.GetValue(verbose).Should().Be(expected);
        result.GetRequiredValue(verbose).Should().Be(expected);
        result.GetValue<int>(verbose.Name).Should().Be(expected);
        result.CommandResult.GetValue(verbose).Should().Be(expected);
        result.GetResult(verbose).GetValueOrDefault<int>().Should().Be(expected);
        result.GetResult(verbose).IdentifierTokenCount.Should().Be(expected);
        result.GetResult(verbose).Tokens.Should().BeEmpty();
    }

    [Theory]
    [InlineData("", Verbosity.Normal)]
    [InlineData("-v", Verbosity.Detailed)]
    [InlineData("-vv", Verbosity.Diagnostic)]
    [InlineData("-vvv", Verbosity.Trace)]
    [InlineData("--verbose -v --verbose", Verbosity.Trace)]
    public void Counts_convert_to_defined_enum_values(string commandLine, Verbosity expected)
    {
        var verbose = new CountingFlag<Verbosity>("--verbose", "-v");
        var result = new RootCommand { verbose }.Parse(commandLine);

        result.Errors.Should().BeEmpty();
        result.GetValue(verbose).Should().Be(expected);
        result.GetRequiredValue(verbose).Should().Be(expected);
        result.GetValue<Verbosity>(verbose.Name).Should().Be(expected);
    }

    [Theory]
    [InlineData("", false)]
    [InlineData("-vvvv", false)]
    [InlineData("-vvvv", true)]
    public void Undefined_enum_counts_are_parse_errors(string commandLine, bool nullable)
    {
        var verbose = new CountingFlag<Verbosity>("--verbose", "-v");
        var nullableVerbose = new CountingFlag<Verbosity?>("--verbose", "-v");
        var missingZero = new CountingFlag<Nonzero>("--verbose", "-v");
        Option option = commandLine.Length == 0 ? missingZero : nullable ? nullableVerbose : verbose;

        var result = new RootCommand { option }.Parse(commandLine);

        result.Errors.Should().ContainSingle()
            .Which.Message.Should().Contain("--verbose");
        Action readValue = () => result.GetResult(option).GetValueOrDefault<object>();
        readValue.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Sparse_enum_counts_are_not_clamped_or_treated_as_ordinal_positions()
    {
        var verbose = new CountingFlag<Sparse>("--verbose", "-v");
        var root = new RootCommand { verbose };

        root.Parse("-v").Errors.Should().ContainSingle();
        var result = root.Parse("-vv");
        result.Errors.Should().BeEmpty();
        result.GetValue(verbose).Should().Be(Sparse.Detailed);
    }

    [Fact]
    public void Nullable_enum_counts_use_the_same_conversion()
    {
        var verbose = new CountingFlag<Verbosity?>("-v");
        var result = new RootCommand { verbose }.Parse("-vvv");

        result.Errors.Should().BeEmpty();
        result.GetValue(verbose).Should().Be(Verbosity.Trace);
    }

    [Fact]
    public void Other_scalar_types_use_the_existing_conversion_pipeline()
    {
        var longCount = new CountingFlag<long>("-v");
        var textCount = new CountingFlag<string>("-q");
        var result = new RootCommand { longCount, textCount }.Parse("-vvv -qq");

        result.Errors.Should().BeEmpty();
        result.GetValue(longCount).Should().Be(3L);
        result.GetValue(textCount).Should().Be("2");
    }

    [Fact]
    public void Numeric_and_enum_overflow_are_parse_errors_not_exceptions()
    {
        var count = new CountingFlag<byte>("-v");
        var enumCount = new CountingFlag<ByteCount>("-q");
        var result = new RootCommand { count, enumCount }.Parse(
            "-" + new string('v', 256) + " -" + new string('q', 256));

        result.Errors.Should().HaveCount(2);
        result.Errors.Select(error => error.Message).Should()
            .OnlyContain(message => message.Contains("256"));
    }

    [Fact]
    public void Failed_conversion_prevents_action_invocation()
    {
        var verbose = new CountingFlag<Verbosity>("-v");
        var root = new RootCommand { verbose };
        bool invoked = false;
        root.SetAction(_ => invoked = true);
        var error = new StringWriter();

        int exitCode = root.Parse("-vvvv").Invoke(new() { Error = error });

        exitCode.Should().NotBe(0);
        invoked.Should().BeFalse();
        error.ToString().Should().Contain("4");
    }

    [Fact]
    public void Validators_observe_the_final_converted_count()
    {
        var verbose = new CountingFlag<Verbosity>("-v");
        Verbosity? observed = null;
        verbose.Validators.Add(result => observed = result.GetValueOrDefault<Verbosity>());

        var result = new RootCommand { verbose }.Parse("-v -vv");

        result.Errors.Should().BeEmpty();
        observed.Should().Be(Verbosity.Trace);
    }

    [Theory]
    [InlineData("true")]
    [InlineData("3")]
    [InlineData("Trace")]
    public void Following_values_remain_positional(string text)
    {
        var verbose = new CountingFlag("-v");
        var files = new Argument<string[]>("files");
        var result = new RootCommand { verbose, files }.Parse($"-vvv {text} a.txt");

        result.Errors.Should().BeEmpty();
        result.GetValue(verbose).Should().Be(3);
        result.GetValue(files).Should().Equal(text, "a.txt");
    }

    [Theory]
    [InlineData("--verbose=3")]
    [InlineData("--verbose:3")]
    [InlineData("--verbose=")]
    [InlineData("--verbose:")]
    [InlineData("-v=3")]
    [InlineData("-v:3")]
    [InlineData("-vvv=3")]
    [InlineData("-vvv:")]
    [InlineData("-v3")]
    public void Attached_values_are_rejected_even_with_positionals(string token)
    {
        var verbose = new CountingFlag("--verbose", "-v");
        var files = new Argument<string[]>("files");
        var result = new RootCommand { verbose, files }.Parse($"{token} a.txt");

        result.Errors.Should().ContainSingle();
        result.GetValue(files).Should().Equal("a.txt");
    }

    [Fact]
    public void Bundles_can_mix_counting_boolean_and_value_options()
    {
        var verbose = new CountingFlag("-v");
        var quiet = new Flag("-q");
        var output = new Option<string>("-o");
        var result = new RootCommand { verbose, quiet, output }.Parse("-vqvvo=a.txt");

        result.Errors.Should().BeEmpty();
        result.GetValue(verbose).Should().Be(3);
        result.GetValue(quiet).Should().BeTrue();
        result.GetValue(output).Should().Be("a.txt");
    }

    [Fact]
    public void Recursive_counts_include_occurrences_before_and_after_subcommand()
    {
        var verbose = new CountingFlag("--verbose", "-v") { Recursive = true };
        var files = new Argument<string[]>("files");
        var root = new RootCommand { verbose, new Command("run") { files } };

        var result = root.Parse("-v run -vv true a.txt");

        result.Errors.Should().BeEmpty();
        result.GetValue(verbose).Should().Be(3);
        result.GetValue(files).Should().Equal("true", "a.txt");
    }

    [Fact]
    public void Double_dash_stops_counting()
    {
        var verbose = new CountingFlag("-v");
        var files = new Argument<string[]>("files");
        var result = new RootCommand { verbose, files }.Parse("-v -- -vvv");

        result.Errors.Should().BeEmpty();
        result.GetValue(verbose).Should().Be(1);
        result.GetValue(files).Should().Equal("-vvv");
    }

    [Fact]
    public void Base_references_cannot_override_counting_or_zero_arity()
    {
        Option<int> verbose = new CountingFlag("-v");
        Action changeArity = () => ((Option)verbose).Arity = ArgumentArity.ZeroOrOne;
        Action changeParser = () => verbose.CustomParser = _ => 42;
        Action changeDefault = () => verbose.DefaultValueFactory = _ => 42;

        changeArity.Should().Throw<ArgumentException>();
        changeParser.Should().Throw<ArgumentException>();
        changeDefault.Should().Throw<ArgumentException>();

        verbose.Arity = default;
        verbose.CustomParser = null;
        verbose.DefaultValueFactory = null;
        var root = new RootCommand { verbose };
        root.Parse("").GetValue(verbose).Should().Be(0);
        root.Parse("-vvv").GetValue(verbose).Should().Be(3);
    }

    [Fact]
    public void Help_and_completions_do_not_advertise_count_or_enum_arguments()
    {
        var verbose = new CountingFlag<Verbosity>("--verbose", "-v")
        {
            HelpName = "value",
            Description = "Increase verbosity"
        };
        var root = new RootCommand { verbose };
        var output = new StringWriter(CultureInfo.InvariantCulture);

        root.Parse("--help").Invoke(new() { Output = output });

        output.ToString().Should().Contain("--verbose").And.Contain("-v")
            .And.NotContain("<verbose>").And.NotContain("<value>");
        verbose.GetCompletions(CompletionContext.Empty).Should().BeEmpty();
        root.Parse("-v ").GetCompletions().Select(item => item.Label)
            .Should().NotContain("Trace").And.NotContain("Normal");
        new CountingFlag("-v").GetDefaultValue().Should().Be(0);
        verbose.GetDefaultValue().Should().Be(Verbosity.Normal);
    }

    public enum Verbosity
    {
        Normal,
        Detailed,
        Diagnostic,
        Trace
    }

    public enum Nonzero
    {
        Detailed = 1
    }

    public enum Sparse
    {
        Normal = 0,
        Detailed = 2,
        Trace = 4
    }

    public enum ByteCount : byte
    {
        Zero = 0
    }
}
