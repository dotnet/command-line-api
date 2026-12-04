// Copyright (c) .NET Foundation and contributors. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.CommandLine.Help;
using System.IO;
using FluentAssertions;
using Xunit;

namespace System.CommandLine.Tests.Help;

public class HelpBuilderConstraintTests
{
    private static string GetHelp(Command command)
    {
        var writer = new StringWriter();
        new HelpBuilder(500).Write(command, writer);
        return writer.ToString();
    }

    [Fact]
    public void Each_constraint_kind_gets_a_usage_line()
    {
        var json = new Flag("--json");
        var yaml = new Flag("--yaml");
        var a = new Flag("--a");
        var b = new Flag("--b");
        var c = new Flag("--c");
        var d = new Flag("--d");
        var format = new Option<string>("--format");
        var output = new Option<string>("--output");
        var user = new Option<string>("--user");
        var password = new Option<string>("--password");
        var token = new Option<string>("--token");
        var list = new Flag("--list");
        var export = new Command("export") { json, yaml, a, b, c, d, format, output, user, password, token, list };
        export.ExactlyOne(json, yaml);
        export.MutuallyExclusive(a, b);
        export.AtLeastOne(c, d);
        export.AllOrNone(a, c);
        format.Requires(output).When("file");
        user.RequiresAny(password, token);
        list.Exclusive();
        json.ConflictsWith(list);
        _ = new RootCommand { export };

        var help = GetHelp(export);

        var indent = "  ";
        var usage = $"{indent}{RootCommand.ExecutableName} export";
        help.Should().Contain($"{usage} [options]{Environment.NewLine}");
        help.Should().Contain($"{usage} (--json | --yaml){Environment.NewLine}");
        help.Should().Contain($"{usage} [--a | --b]{Environment.NewLine}");
        help.Should().Contain($"{usage} (--c | --d)...{Environment.NewLine}");
        help.Should().Contain($"{usage} [--a --c]{Environment.NewLine}");
        help.Should().Contain($"{usage} --format 'file' --output <output>{Environment.NewLine}");
        help.Should().Contain($"{usage} --user <user> (--password <password> | --token <token>){Environment.NewLine}");
        help.Should().Contain($"{usage} --list{Environment.NewLine}");
        help.Should().NotContain($"{usage} --json --list");
    }

    [Fact]
    public void Option_rows_describe_constraints_that_involve_them()
    {
        var json = new Flag("--json") { Description = "Write JSON." };
        var yaml = new Flag("--yaml");
        var format = new Option<string>("--format");
        var output = new Option<string>("--output");
        var raw = new Flag("--raw");
        var command = new RootCommand { json, yaml, format, output, raw };
        command.ExactlyOne(json, yaml);
        format.Requires(output).When("file");
        raw.ConflictsWith(json);

        var help = GetHelp(command);

        help.Should().Contain("Write JSON. Exactly one of --json, --yaml is required. Cannot be used with --raw.");
        help.Should().Contain("Requires --output when 'file'.");
        help.Should().Contain("Required by --format when 'file'.");
        help.Should().Contain("Cannot be used with --json.");
    }

    [Fact]
    public void Option_owned_group_is_described_with_its_trigger()
    {
        var deploy = new Flag("--deploy");
        var prod = new Flag("--prod");
        var staging = new Flag("--staging");
        deploy.Constraints.Add(Constraint.ExactlyOne(prod, staging));
        var command = new RootCommand { deploy, prod, staging };

        var help = GetHelp(command);

        help.Should().Contain("When --deploy is used: Exactly one of --prod, --staging is required.");
        help.Should().Contain("--deploy (--prod | --staging)");
    }

    [Fact]
    public void Argument_rows_describe_constraints()
    {
        var file = new Argument<string>("file") { Arity = ArgumentArity.ZeroOrOne };
        var stdin = new Flag("--stdin");
        file.ConflictsWith(stdin);
        var command = new RootCommand { file, stdin };

        var help = GetHelp(command);

        help.Should().Contain("Cannot be used with --stdin.");
        help.Should().Contain("Cannot be used with <file>.");
    }

    [Fact]
    public void Hidden_constraints_and_constraints_on_hidden_symbols_are_not_shown()
    {
        var a = new Flag("--a");
        var b = new Flag("--b");
        var secret = new Flag("--secret") { Hidden = true };
        var command = new RootCommand { a, b, secret };
        command.ExactlyOne(a, b).Hidden = true;
        a.ConflictsWith(secret);

        var help = GetHelp(command);

        help.Should().NotContain("(--a | --b)");
        help.Should().NotContain("Exactly one");
        help.Should().NotContain("Cannot be used");
    }

    [Fact]
    public void Recursive_option_constraints_are_shown_in_subcommand_help()
    {
        var verbose = new Flag("--verbose") { Recursive = true };
        var quiet = new Flag("--quiet") { Recursive = true };
        verbose.ConflictsWith(quiet);
        var sub = new Command("sub");
        _ = new RootCommand { verbose, quiet, sub };

        var help = GetHelp(sub);

        help.Should().Contain("Cannot be used with --quiet.");
        help.Should().Contain("Cannot be used with --verbose.");
    }

    [Fact]
    public void Version_option_exclusive_constraint_is_not_shown()
    {
        var help = GetHelp(new RootCommand());

        help.Should().NotContain("Cannot be combined");
    }

    [Fact]
    public void Subcommand_and_option_rows_describe_subcommand_conflicts()
    {
        var all = new Flag("--all");
        var sub = new Command("sub") { Description = "Do sub." };
        sub.ConflictsWith(all);
        var command = new RootCommand { all, sub };

        var help = GetHelp(command);

        help.Should().Contain("Do sub. Cannot be used with --all.");
        help.Should().Contain("Cannot be used with sub.");
    }

    [Fact]
    public void Bulk_flag_is_described_on_option_rows()
    {
        var all = new Flag("--all") { Description = "All." };
        var verbose = new Flag("--verbose") { Description = "Verbose.", AllowWithSubcommands = true };
        var command = new RootCommand { all, verbose, new Command("sub") };
        command.OptionsConflictWithSubcommands = true;

        var help = GetHelp(command);

        help.Should().Contain("All. Cannot be used with a subcommand.");
        help.Should().NotContain("Verbose. Cannot be used with a subcommand.");
    }

    [Fact]
    public void Recursive_options_that_conflict_with_a_subcommand_are_hidden_in_its_help()
    {
        var all = new Flag("--all") { Recursive = true };
        var keep = new Flag("--keep") { Recursive = true };
        var sub = new Command("sub");
        var other = new Command("other");
        all.ConflictsWith(sub);
        var root = new RootCommand { all, keep, sub, other };

        GetHelp(sub).Should().NotContain("--all").And.Contain("--keep");
        GetHelp(other).Should().Contain("--all");
    }

    [Fact]
    public void Recursive_options_are_hidden_in_subcommand_help_when_the_bulk_flag_is_set()
    {
        var all = new Flag("--all") { Recursive = true };
        var sub = new Command("sub");
        var root = new RootCommand { all, sub };
        root.OptionsConflictWithSubcommands = true;

        var help = GetHelp(sub);

        help.Should().NotContain("--all").And.Contain("--help");
    }
}