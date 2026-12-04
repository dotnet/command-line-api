// Copyright (c) .NET Foundation and contributors. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.IO;
using System.Linq;
using FluentAssertions;
using Xunit;

namespace System.CommandLine.Tests;

public class ConstraintTests
{
    private enum Verbosity
    {
        Quiet,
        Normal,
        Detailed
    }

    private static string[] Messages(ParseResult result) => result.Errors.Select(e => e.Message).ToArray();

    public class Presence
    {
        [Theory]
        [InlineData("--json --yaml", true)]
        [InlineData("--json", false)]
        [InlineData("--yaml", false)]
        [InlineData("", false)]
        public void ConflictsWith_reports_only_when_both_are_specified(string commandLine, bool expectError)
        {
            var json = new Flag("--json");
            var yaml = new Flag("--yaml");
            json.ConflictsWith(yaml);

            var result = new RootCommand { json, yaml }.Parse(commandLine);

            if (expectError)
            {
                Messages(result).Should().Equal("'--json' cannot be used with '--yaml'.");
            }
            else
            {
                result.Errors.Should().BeEmpty();
            }
        }

        [Fact]
        public void Conflict_is_reported_when_target_is_typed_before_owner()
        {
            var json = new Flag("--json");
            var yaml = new Flag("--yaml");
            json.ConflictsWith(yaml);

            var result = new RootCommand { json, yaml }.Parse("--yaml --json");

            Messages(result).Should().Equal("'--json' cannot be used with '--yaml'.");
            result.Errors[0].SymbolResult.Should().BeSameAs(result.GetResult(json));
        }

        [Fact]
        public void Typed_alias_is_used_in_message()
        {
            var json = new Flag("--json", "-j");
            var yaml = new Flag("--yaml", "-y");
            json.ConflictsWith(yaml);

            var result = new RootCommand { json, yaml }.Parse("-j -y");

            Messages(result).Should().Equal("'-j' cannot be used with '-y'.");
        }

        [Fact]
        public void Default_value_does_not_count_as_present()
        {
            var level = new Option<int>("--level") { DefaultValueFactory = _ => 3 };
            var quiet = new Flag("--quiet");
            level.ConflictsWith(quiet);

            var result = new RootCommand { level, quiet }.Parse("--quiet");

            result.Errors.Should().BeEmpty();
        }

        [Fact]
        public void Explicit_value_equal_to_default_counts_as_present()
        {
            var level = new Option<int>("--level") { DefaultValueFactory = _ => 0 };
            var quiet = new Flag("--quiet");
            level.ConflictsWith(quiet);

            var result = new RootCommand { level, quiet }.Parse("--level 0 --quiet");

            Messages(result).Should().Equal("'--level' cannot be used with '--quiet'.");
        }

        [Fact]
        public void Negated_flag_counts_as_present()
        {
            var color = new Flag("--color").AddNegatedAlias();
            var plain = new Flag("--plain");
            color.ConflictsWith(plain);

            var result = new RootCommand { color, plain }.Parse("--no-color --plain");

            Messages(result).Should().Equal("'--no-color' cannot be used with '--plain'.");
        }

        [Fact]
        public void Flag_with_true_default_that_is_not_given_is_not_present()
        {
            var color = new Flag("--color") { DefaultValue = true };
            var plain = new Flag("--plain");
            color.ConflictsWith(plain);

            var result = new RootCommand { color, plain }.Parse("--plain");

            result.Errors.Should().BeEmpty();
        }

        [Theory]
        [InlineData("--quiet", false)]
        [InlineData("-v --quiet", true)]
        [InlineData("-vvv --quiet", true)]
        public void Counting_flag_is_present_only_when_given(string commandLine, bool expectError)
        {
            var verbose = new CountingFlag("--verbose", "-v");
            var quiet = new Flag("--quiet");
            verbose.ConflictsWith(quiet);

            var result = new RootCommand { verbose, quiet }.Parse(commandLine);

            result.Errors.Should().HaveCount(expectError ? 1 : 0);
        }

        [Fact]
        public void Repeated_option_does_not_conflict_with_itself()
        {
            var color = new Flag("--color").AddNegatedAlias();
            var other = new Flag("--other");
            var root = new RootCommand { color, other };
            root.MutuallyExclusive(color, other);

            var result = root.Parse("--color --no-color");

            result.Errors.Should().BeEmpty();
        }

        [Fact]
        public void Values_from_response_files_count_as_present()
        {
            var json = new Flag("--json");
            var yaml = new Flag("--yaml");
            json.ConflictsWith(yaml);
            var responseFile = Path.GetTempFileName();
            File.WriteAllText(responseFile, "--yaml");

            try
            {
                var result = new RootCommand { json, yaml }.Parse($"--json @{responseFile}");

                Messages(result).Should().Equal("'--json' cannot be used with '--yaml'.");
            }
            finally
            {
                File.Delete(responseFile);
            }
        }

        [Theory]
        [InlineData("--name x", false)]
        [InlineData("--name x file.txt", true)]
        public void Positional_argument_is_present_when_it_has_tokens(string commandLine, bool expectError)
        {
            var name = new Option<string>("--name");
            var file = new Argument<string>("file") { Arity = ArgumentArity.ZeroOrOne };
            name.ConflictsWith(file);

            var result = new RootCommand { name, file }.Parse(commandLine);

            if (expectError)
            {
                Messages(result).Should().Equal("'--name' cannot be used with '<file>'.");
            }
            else
            {
                result.Errors.Should().BeEmpty();
            }
        }
    }

    public class Kinds
    {
        [Theory]
        [InlineData("--out x", false)]
        [InlineData("--format f", true)]
        [InlineData("--format f --out x", false)]
        [InlineData("", false)]
        public void Requires(string commandLine, bool expectError)
        {
            var format = new Option<string>("--format");
            var output = new Option<string>("--out");
            format.Requires(output);

            var result = new RootCommand { format, output }.Parse(commandLine);

            if (expectError)
            {
                Messages(result).Should().Equal("'--format' requires: '--out'.");
                result.Errors[0].SymbolResult.Should().BeSameAs(result.GetResult(format));
            }
            else
            {
                result.Errors.Should().BeEmpty();
            }
        }

        [Theory]
        [InlineData("--user u", true)]
        [InlineData("--user u --password p", false)]
        [InlineData("--user u --token t", false)]
        public void RequiresAny(string commandLine, bool expectError)
        {
            var user = new Option<string>("--user");
            var password = new Option<string>("--password");
            var token = new Option<string>("--token");
            user.RequiresAny(password, token);

            var result = new RootCommand { user, password, token }.Parse(commandLine);

            if (expectError)
            {
                Messages(result).Should().Equal("'--user' requires one of: '--password', '--token'.");
            }
            else
            {
                result.Errors.Should().BeEmpty();
            }
        }

        [Theory]
        [InlineData("--list", false)]
        [InlineData("--list --name x", true)]
        [InlineData("--list file.txt", true)]
        [InlineData("--list sub", true)]
        public void Exclusive(string commandLine, bool expectError)
        {
            var list = new Flag("--list");
            list.Exclusive();
            var root = WithAction(new RootCommand
            {
                list,
                new Option<string>("--name"),
                new Argument<string>("file") { Arity = ArgumentArity.ZeroOrOne },
                new Command("sub")
            });

            var result = root.Parse(commandLine);

            if (expectError)
            {
                Messages(result).Should().Equal("'--list' cannot be combined with other options or arguments.");
            }
            else
            {
                result.Errors.Should().BeEmpty();
            }
        }

        [Theory]
        [InlineData("", null)]
        [InlineData("--a", null)]
        [InlineData("--a --b", "The following cannot be used together: '--a', '--b'.")]
        [InlineData("--a --b --c", "The following cannot be used together: '--a', '--b', '--c'.")]
        public void MutuallyExclusive(string commandLine, string? expected)
        {
            var (root, a, b, c) = CreateGroupCommand();
            root.MutuallyExclusive(a, b, c);

            AssertSingleError(root.Parse(commandLine), expected);
        }

        [Theory]
        [InlineData("", "Exactly one of the following is required: '--a', '--b', '--c'.")]
        [InlineData("--a", null)]
        [InlineData("--a --b", "The following cannot be used together: '--a', '--b'.")]
        public void ExactlyOne(string commandLine, string? expected)
        {
            var (root, a, b, c) = CreateGroupCommand();
            root.ExactlyOne(a, b, c);

            AssertSingleError(root.Parse(commandLine), expected);
        }

        [Theory]
        [InlineData("", "At least one of the following is required: '--a', '--b', '--c'.")]
        [InlineData("--a", null)]
        [InlineData("--a --b --c", null)]
        public void AtLeastOne(string commandLine, string? expected)
        {
            var (root, a, b, c) = CreateGroupCommand();
            root.AtLeastOne(a, b, c);

            AssertSingleError(root.Parse(commandLine), expected);
        }

        [Theory]
        [InlineData("", null)]
        [InlineData("--a --b --c", null)]
        [InlineData("--a", "'--a' must be used together with: '--b', '--c'.")]
        [InlineData("--c --a", "'--a', '--c' must be used together with: '--b'.")]
        public void AllOrNone(string commandLine, string? expected)
        {
            var (root, a, b, c) = CreateGroupCommand();
            root.AllOrNone(a, b, c);

            AssertSingleError(root.Parse(commandLine), expected);
        }

        [Theory]
        [InlineData("--deploy", "Exactly one of the following is required: '--prod', '--staging'.")]
        [InlineData("--deploy --prod", null)]
        [InlineData("", null)]
        public void Group_owned_by_option_applies_only_when_owner_is_specified(string commandLine, string? expected)
        {
            var deploy = new Flag("--deploy");
            var prod = new Flag("--prod");
            var staging = new Flag("--staging");
            deploy.Constraints.Add(Constraint.ExactlyOne(prod, staging));

            AssertSingleError(new RootCommand { deploy, prod, staging }.Parse(commandLine), expected);
        }

        [Fact]
        public void Argument_can_own_a_constraint()
        {
            var file = new Argument<string>("file") { Arity = ArgumentArity.ZeroOrOne };
            var stdin = new Flag("--stdin");
            file.ConflictsWith(stdin);

            var result = new RootCommand { file, stdin }.Parse("x.txt --stdin");

            Messages(result).Should().Equal("'<file>' cannot be used with '--stdin'.");
        }

        [Fact]
        public void Subcommand_can_conflict_with_parent_option()
        {
            var all = new Flag("--all");
            var sub = new Command("sub");
            sub.ConflictsWith(all);
            var root = WithAction(new RootCommand { all, sub });

            root.Parse("sub").Errors.Should().BeEmpty();
            root.Parse("--all").Errors.Should().BeEmpty();
            Messages(root.Parse("--all sub")).Should().Equal("The subcommand 'sub' cannot be used with '--all'.");
        }

        [Fact]
        public void Option_can_conflict_with_subcommand()
        {
            var all = new Flag("--all");
            var sub = new Command("sub");
            all.ConflictsWith(sub);
            var root = WithAction(new RootCommand { all, sub });

            Messages(root.Parse("--all sub")).Should().Equal("The subcommand 'sub' cannot be used with '--all'.");
        }

        [Fact]
        public void Same_conflict_declared_in_both_directions_is_reported_once()
        {
            var json = new Flag("--json");
            var yaml = new Flag("--yaml");
            json.ConflictsWith(yaml);
            yaml.ConflictsWith(json);

            var result = new RootCommand { json, yaml }.Parse("--json --yaml");

            result.Errors.Should().ContainSingle();
        }

        [Fact]
        public void Every_violated_constraint_is_reported()
        {
            var (root, a, b, c) = CreateGroupCommand();
            var d = new Flag("--d");
            root.Options.Add(d);
            a.ConflictsWith(b);
            c.Requires(d);

            var result = root.Parse("--a --b --c");

            Messages(result).Should().BeEquivalentTo(
                "'--a' cannot be used with '--b'.",
                "'--c' requires: '--d'.");
        }

        [Fact]
        public void Shared_option_constraint_is_evaluated_once()
        {
            var verbose = new Flag("--verbose") { Recursive = true };
            var quiet = new Flag("--quiet") { Recursive = true };
            verbose.ConflictsWith(quiet);
            var root = WithAction(new RootCommand { verbose, quiet, new Command("sub") });

            root.Parse("--verbose sub --quiet").Errors.Should().ContainSingle();
        }
    }

    public class Conditions
    {
        [Theory]
        [InlineData("--format file", true)]
        [InlineData("--format file --out x", false)]
        [InlineData("--format json", false)]
        public void Typed_When_value(string commandLine, bool expectError)
        {
            var format = new Option<string>("--format");
            var output = new Option<string>("--out");
            format.Requires(output).When("file");

            var result = new RootCommand { format, output }.Parse(commandLine);

            if (expectError)
            {
                Messages(result).Should().Equal("'--out' is required when '--format' is 'file'.");
            }
            else
            {
                result.Errors.Should().BeEmpty();
            }
        }

        [Theory]
        [InlineData("-v", false)]
        [InlineData("-vv", true)]
        [InlineData("-vv --log x", false)]
        public void Predicate_on_counting_flag(string commandLine, bool expectError)
        {
            var verbose = new CountingFlag("--verbose", "-v");
            var log = new Option<string>("--log");
            verbose.Requires(log).When(c => c >= 2, "-vv");

            var result = new RootCommand { verbose, log }.Parse(commandLine);

            if (expectError)
            {
                Messages(result).Should().Equal("'--log' is required when '-v' is -vv.");
            }
            else
            {
                result.Errors.Should().BeEmpty();
            }
        }

        [Theory]
        [InlineData("--color --plain", true)]
        [InlineData("--no-color --plain", false)]
        public void Flag_When_true_ignores_negated_alias(string commandLine, bool expectError)
        {
            var color = new Flag("--color").AddNegatedAlias();
            var plain = new Flag("--plain");
            color.ConflictsWith(plain).When(true);

            var result = new RootCommand { color, plain }.Parse(commandLine);

            if (expectError)
            {
                Messages(result).Should().Equal("'--plain' cannot be used when '--color' is true.");
            }
            else
            {
                result.Errors.Should().BeEmpty();
            }
        }

        [Fact]
        public void Enum_counting_flag_condition()
        {
            var verbosity = new CountingFlag<Verbosity>("-v");
            var log = new Option<string>("--log");
            verbosity.Requires(log).When(Verbosity.Detailed);
            var root = new RootCommand { verbosity, log };

            root.Parse("-v").Errors.Should().BeEmpty();
            Messages(root.Parse("-vv")).Should().Equal("'--log' is required when '-v' is Detailed.");
        }

        [Fact]
        public void Untyped_When_is_checked_against_the_owner_type()
        {
            var level = new Option<int>("--level");
            var output = new Option<string>("--out");

            Action add = () => level.Constraints.Add(Constraint.Requires(output).When("high"));

            add.Should().Throw<InvalidOperationException>();
        }

        [Fact]
        public void Untyped_When_works_with_matching_type()
        {
            var level = new Option<int>("--level");
            var output = new Option<string>("--out");
            level.Constraints.Add(Constraint.Requires(output).When(5));
            var root = new RootCommand { level, output };

            root.Parse("--level 4").Errors.Should().BeEmpty();
            root.Parse("--level 5").Errors.Should().ContainSingle();
        }

        [Fact]
        public void Condition_is_skipped_when_owner_value_fails_conversion()
        {
            var level = new Option<int>("--level");
            var output = new Option<string>("--out");
            level.Requires(output).When(5);

            var result = new RootCommand { level, output }.Parse("--level abc");

            result.Errors.Should().ContainSingle()
                  .Which.Message.Should().Contain("abc");
        }
    }

    public class Scope
    {
        [Theory]
        [InlineData("-v run -q")]
        [InlineData("run -v -q")]
        [InlineData("-q -v run")]
        public void Recursive_options_conflict_across_levels(string commandLine)
        {
            var verbose = new Flag("-v") { Recursive = true };
            var quiet = new Flag("-q") { Recursive = true };
            verbose.ConflictsWith(quiet);
            var root = WithAction(new RootCommand { verbose, quiet, new Command("run") });

            root.Parse(commandLine).Errors.Should().ContainSingle();
        }

        [Fact]
        public void Ancestor_requirement_is_waived_by_subcommand()
        {
            var a = new Flag("--a");
            var b = new Flag("--b");
            var root = WithAction(new RootCommand { a, b, new Command("sub") });
            root.ExactlyOne(a, b);

            root.Parse("").Errors.Should().ContainSingle();
            root.Parse("sub").Errors.Should().BeEmpty();
        }

        [Fact]
        public void Ancestor_requirement_on_recursive_options_still_applies()
        {
            var a = new Flag("--a") { Recursive = true };
            var b = new Flag("--b") { Recursive = true };
            var root = WithAction(new RootCommand { a, b, new Command("sub") });
            root.AtLeastOne(a, b);

            root.Parse("sub").Errors.Should().ContainSingle();
            root.Parse("sub --a").Errors.Should().BeEmpty();
        }

        [Fact]
        public void Ancestor_conflict_still_applies_under_subcommand()
        {
            var a = new Flag("--a");
            var b = new Flag("--b");
            var root = WithAction(new RootCommand { a, b, new Command("sub") });
            root.MutuallyExclusive(a, b);

            root.Parse("--a --b sub").Errors.Should().ContainSingle();
        }

        [Fact]
        public void Constraint_referencing_option_of_uninvoked_subcommand_does_not_throw()
        {
            var all = new Flag("--all");
            var subOption = new Flag("--x");
            all.ConflictsWith(subOption);
            var root = WithAction(new RootCommand { all, new Command("sub") { subOption } });

            root.Parse("--all").Errors.Should().BeEmpty();
            root.Parse("--all sub --x").Errors.Should().ContainSingle();
        }
    }

    public class Pipeline
    {
        [Fact]
        public void Command_validators_are_skipped_when_constraints_fail()
        {
            var (root, a, b, _) = CreateGroupCommand();
            root.MutuallyExclusive(a, b);
            var validatorRan = false;
            root.Validators.Add(_ => validatorRan = true);

            root.Parse("--a --b");

            validatorRan.Should().BeFalse();
        }

        [Fact]
        public void Command_validators_run_when_constraints_pass()
        {
            var (root, a, b, _) = CreateGroupCommand();
            root.MutuallyExclusive(a, b);
            var validatorRan = false;
            root.Validators.Add(_ => validatorRan = true);

            root.Parse("--a");

            validatorRan.Should().BeTrue();
        }

        [Fact]
        public void Conversion_errors_are_still_reported()
        {
            var level = new Option<int>("--level");
            var quiet = new Flag("--quiet");
            level.ConflictsWith(quiet);

            var result = new RootCommand { level, quiet }.Parse("--level abc --quiet");

            result.Errors.Should().HaveCount(2);
        }

        [Fact]
        public void Help_clears_constraint_errors()
        {
            var (root, a, b, _) = CreateGroupCommand();
            root.ExactlyOne(a, b);

            root.Parse("--help").Errors.Should().BeEmpty();
        }

        [Fact]
        public void ErrorMessage_overrides_default()
        {
            var json = new Flag("--json");
            var yaml = new Flag("--yaml");
            json.ConflictsWith(yaml).ErrorMessage = "Pick one format.";

            Messages(new RootCommand { json, yaml }.Parse("--json --yaml")).Should().Equal("Pick one format.");
        }

        [Fact]
        public void ErrorMessageFactory_takes_precedence()
        {
            var json = new Flag("--json", "-j");
            var yaml = new Flag("--yaml");
            var constraint = json.ConflictsWith(yaml);
            constraint.ErrorMessage = "unused";
            constraint.ErrorMessageFactory = v =>
                $"{v.GetTypedAlias(v.Constraint.Owner!)} vs {string.Join(",", v.ConflictingSymbols.Select(v.GetTypedAlias))}";

            Messages(new RootCommand { json, yaml }.Parse("-j --yaml")).Should().Equal("-j vs --yaml");
        }

        [Fact]
        public void Violation_lists_missing_symbols()
        {
            var (root, a, b, c) = CreateGroupCommand();
            ConstraintViolation? captured = null;
            root.AllOrNone(a, b, c).ErrorMessageFactory = v =>
            {
                captured = v;
                return "x";
            };

            root.Parse("--b");

            captured!.SpecifiedSymbols.Should().Equal(b);
            captured.MissingSymbols.Should().Equal(a, c);
        }

        [Fact]
        public void Version_option_keeps_existing_message()
        {
            var root = new RootCommand { new Option<string>("--name") };

            Messages(root.Parse("--version --name x")).Should().Equal("--version option cannot be combined with other arguments.");
        }
    }

    public class AuthoringErrors
    {
        [Fact]
        public void Group_needs_two_members()
        {
            var a = new Flag("--a");
            Action create = () => Constraint.MutuallyExclusive(a);

            create.Should().Throw<ArgumentException>();
        }

        [Fact]
        public void Duplicate_members_are_rejected()
        {
            var a = new Flag("--a");
            Action create = () => Constraint.MutuallyExclusive(a, a);

            create.Should().Throw<ArgumentException>();
        }

        [Fact]
        public void Self_reference_is_rejected()
        {
            var a = new Flag("--a");
            Action add = () => a.Requires(a);

            add.Should().Throw<ArgumentException>();
        }

        [Fact]
        public void Constraint_cannot_have_two_owners()
        {
            var a = new Flag("--a");
            var b = new Flag("--b");
            var c = new Flag("--c");
            var constraint = Constraint.ConflictsWith(c);
            a.Constraints.Add(constraint);

            Action add = () => b.Constraints.Add(constraint);

            add.Should().Throw<InvalidOperationException>();
        }

        [Fact]
        public void Constraint_can_move_after_removal()
        {
            var a = new Flag("--a");
            var b = new Flag("--b");
            var c = new Flag("--c");
            var constraint = Constraint.ConflictsWith(c);
            a.Constraints.Add(constraint);
            a.Constraints.Remove(constraint);

            b.Constraints.Add(constraint);

            constraint.Owner.Should().BeSameAs(b);
        }

        [Fact]
        public void Command_members_are_only_allowed_in_ConflictsWith()
        {
            var a = new Flag("--a");
            var sub = new Command("sub");
            Action create = () => Constraint.Requires(sub);

            create.Should().Throw<ArgumentException>();
        }

        [Fact]
        public void When_on_command_owner_is_rejected()
        {
            var a = new Flag("--a");
            var root = new RootCommand { a };
            Action add = () => root.Constraints.Add(Constraint.Requires(a).When(true));

            add.Should().Throw<ArgumentException>();
        }

        [Fact]
        public void Unreachable_reference_throws_when_evaluated()
        {
            var a = new Flag("--a");
            var orphan = new Flag("--orphan");
            a.Requires(orphan);
            var root = new RootCommand { a };

            Action parse = () => root.Parse("--a");

            parse.Should().Throw<InvalidOperationException>().Which.Message.Should().Contain("--orphan");
        }

        [Fact]
        public void ValidateConstraints_reports_every_unreachable_reference()
        {
            var a = new Flag("--a");
            var b = new Flag("--b");
            var orphan1 = new Flag("--orphan1");
            var orphan2 = new Flag("--orphan2");
            a.Requires(orphan1);
            b.ConflictsWith(orphan2);
            var root = WithAction(new RootCommand { a, new Command("sub") { b } });

            Action validate = () => root.ValidateConstraints();

            validate.Should().Throw<InvalidOperationException>()
                    .Which.Message.Should().Contain("--orphan1").And.Contain("--orphan2");
        }

        [Fact]
        public void ValidateConstraints_passes_for_valid_tree()
        {
            var (root, a, b, c) = CreateGroupCommand();
            root.ExactlyOne(a, b);
            c.ConflictsWith(a);

            root.Invoking(r => r.ValidateConstraints()).Should().NotThrow();
        }
    }

    public class SubcommandConflicts
    {
        [Theory]
        [InlineData("--all sub")]
        [InlineData("sub --all")]
        public void Recursive_option_conflicting_with_subcommand_is_reported_in_any_position(string commandLine)
        {
            var all = new Flag("--all") { Recursive = true };
            var sub = WithAction(new Command("sub"));
            all.ConflictsWith(sub);
            var root = WithAction(new RootCommand { all, sub });

            Messages(root.Parse(commandLine)).Should().Equal("The subcommand 'sub' cannot be used with '--all'.");
        }

        [Fact]
        public void Mixed_option_and_subcommand_members_use_matching_wording()
        {
            var all = new Flag("--all");
            var other = new Flag("--other");
            var sub = WithAction(new Command("sub"));
            all.ConflictsWith(other, sub);
            var root = WithAction(new RootCommand { all, other, sub });

            Messages(root.Parse("--all --other")).Should().Equal("'--all' cannot be used with '--other'.");
            Messages(root.Parse("--all sub")).Should().Equal("The subcommand 'sub' cannot be used with '--all'.");
        }

        [Fact]
        public void Bulk_flag_applies_to_subcommands_added_later()
        {
            var all = new Flag("--all");
            var root = WithAction(new RootCommand { all });
            root.OptionsConflictWithSubcommands = true;
            var sub = WithAction(new Command("sub"));
            root.Add(sub);

            root.Parse("--all").Errors.Should().BeEmpty();
            root.Parse("sub").Errors.Should().BeEmpty();
            Messages(root.Parse("--all sub")).Should().Equal("The subcommand 'sub' cannot be used with '--all'.");
        }

        [Theory]
        [InlineData("--all sub")]
        [InlineData("sub --all")]
        public void Bulk_flag_applies_to_recursive_options_in_any_position(string commandLine)
        {
            var all = new Flag("--all") { Recursive = true };
            var sub = WithAction(new Command("sub"));
            var root = WithAction(new RootCommand { all, sub });
            root.OptionsConflictWithSubcommands = true;

            Messages(root.Parse(commandLine)).Should().Equal("The subcommand 'sub' cannot be used with '--all'.");
        }

        [Fact]
        public void Bulk_flag_error_names_the_direct_child_subcommand()
        {
            var all = new Flag("--all") { Recursive = true };
            var inner = WithAction(new Command("inner"));
            var outer = new Command("outer") { inner };
            var root = WithAction(new RootCommand { all, outer });
            root.OptionsConflictWithSubcommands = true;

            Messages(root.Parse("outer inner --all")).Should().Equal("The subcommand 'outer' cannot be used with '--all'.");
        }

        [Fact]
        public void Bulk_flag_on_a_subcommand_does_not_affect_its_parent()
        {
            var all = new Flag("--all") { Recursive = true };
            var inner = WithAction(new Command("inner"));
            var outer = WithAction(new Command("outer") { inner });
            outer.OptionsConflictWithSubcommands = true;
            var local = new Flag("--local");
            outer.Add(local);
            var root = WithAction(new RootCommand { all, outer });

            root.Parse("--all outer inner").Errors.Should().BeEmpty();
            Messages(root.Parse("outer --local inner")).Should().Equal("The subcommand 'inner' cannot be used with '--local'.");
        }

        [Fact]
        public void Options_can_opt_out_of_the_bulk_flag()
        {
            var all = new Flag("--all");
            var verbose = new Flag("--verbose") { AllowWithSubcommands = true };
            var sub = WithAction(new Command("sub"));
            var root = WithAction(new RootCommand { all, verbose, sub });
            root.OptionsConflictWithSubcommands = true;

            root.Parse("--verbose sub").Errors.Should().BeEmpty();
            Messages(root.Parse("--all sub")).Should().ContainSingle();
        }

        [Fact]
        public void Help_and_version_are_exempt_from_the_bulk_flag()
        {
            var sub = WithAction(new Command("sub"));
            var root = new RootCommand { sub };
            root.OptionsConflictWithSubcommands = true;

            root.Parse("sub --help").Errors.Should().BeEmpty();
            root.Parse("--version sub").Errors
                .Should().NotContain(e => e.Message.Contains("cannot be used with"));
        }

        [Fact]
        public void Bulk_and_pairwise_conflicts_for_the_same_pair_are_reported_once()
        {
            var all = new Flag("--all");
            var sub = WithAction(new Command("sub"));
            all.ConflictsWith(sub);
            var root = WithAction(new RootCommand { all, sub });
            root.OptionsConflictWithSubcommands = true;

            Messages(root.Parse("--all sub")).Should().ContainSingle();
        }

        [Fact]
        public void Conflicting_subcommand_is_not_completed_after_the_option()
        {
            var all = new Flag("--all");
            var sub = new Command("sub");
            var other = new Command("other");
            sub.ConflictsWith(all);
            var root = new RootCommand { all, sub, other };

            Labels(root, "--all ").Should().NotContain("sub").And.Contain("other");
            Labels(root, "").Should().Contain("sub");
        }

        [Fact]
        public void Bulk_flag_hides_subcommands_from_completions_after_an_option()
        {
            var all = new Flag("--all");
            var verbose = new Flag("--verbose") { AllowWithSubcommands = true };
            var root = new RootCommand { all, verbose, new Command("sub") };
            root.OptionsConflictWithSubcommands = true;

            Labels(root, "--all ").Should().NotContain("sub");
            Labels(root, "--verbose ").Should().Contain("sub");
        }

        [Fact]
        public void Bulk_recursive_option_is_not_completed_inside_a_subcommand()
        {
            var all = new Flag("--all") { Recursive = true };
            var root = new RootCommand { all, new Command("sub") };
            root.OptionsConflictWithSubcommands = true;

            Labels(root, "sub ").Should().NotContain("--all").And.Contain("--help");
        }

        private static string[] Labels(Command command, string commandLine)
            => command.Parse(commandLine).GetCompletions().Select(c => c.Label).ToArray();
    }

    private static T WithAction<T>(T command) where T : Command
    {
        command.SetAction(_ => { });
        return command;
    }

    private static (RootCommand root, Flag a, Flag b, Flag c) CreateGroupCommand()
    {
        var a = new Flag("--a");
        var b = new Flag("--b");
        var c = new Flag("--c");
        return (new RootCommand { a, b, c }, a, b, c);
    }

    private static void AssertSingleError(ParseResult result, string? expected)
    {
        if (expected is null)
        {
            result.Errors.Should().BeEmpty();
        }
        else
        {
            Messages(result).Should().Equal(expected);
        }
    }

    public class Completions
    {
        private static string[] Labels(Command command, string commandLine)
            => command.Parse(commandLine).GetCompletions().Select(c => c.Label).ToArray();

        [Fact]
        public void Mutually_exclusive_members_are_hidden_after_one_is_specified()
        {
            var json = new Flag("--json");
            var yaml = new Flag("--yaml");
            var other = new Flag("--other");
            var command = new RootCommand { json, yaml, other };
            command.ExactlyOne(json, yaml);

            Labels(command, "--json ").Should().NotContain("--yaml").And.Contain("--other");
            Labels(command, "").Should().Contain(new[] { "--json", "--yaml" });
        }

        [Fact]
        public void Conflicting_options_are_hidden_in_both_directions()
        {
            var verbose = new Flag("--verbose");
            var quiet = new Flag("--quiet");
            var command = new RootCommand { verbose, quiet };
            verbose.ConflictsWith(quiet);

            Labels(command, "--verbose ").Should().NotContain("--quiet");
            Labels(command, "--quiet ").Should().NotContain("--verbose");
        }

        [Fact]
        public void Negated_aliases_of_conflicting_flags_are_hidden()
        {
            var color = new Flag("--color").AddNegatedAlias();
            var plain = new Flag("--plain");
            var command = new RootCommand { color, plain };
            plain.ConflictsWith(color);

            Labels(command, "--plain ").Should().NotContain(new[] { "--color", "--no-color" });
        }

        [Fact]
        public void Nothing_is_offered_after_an_exclusive_option()
        {
            var list = new Flag("--list");
            var other = new Flag("--other");
            var command = new RootCommand { list, other };
            list.Exclusive();

            Labels(command, "--list ").Should().BeEmpty();
            Labels(command, "--other ").Should().NotContain("--list");
        }

        [Fact]
        public void Conditional_conflicts_apply_only_when_the_condition_is_met()
        {
            var format = new Option<string>("--format");
            var output = new Option<string>("--output");
            var command = new RootCommand { format, output };
            format.ConflictsWith(output).When("stdout");

            Labels(command, "--format stdout ").Should().NotContain("--output");
            Labels(command, "--format file ").Should().Contain("--output");
        }

        [Fact]
        public void Hidden_constraints_do_not_affect_completions()
        {
            var a = new Flag("--a");
            var b = new Flag("--b");
            var command = new RootCommand { a, b };
            a.ConflictsWith(b).Hidden = true;

            Labels(command, "--a ").Should().Contain("--b");
        }

        [Fact]
        public void Recursive_conflicts_apply_in_subcommands()
        {
            var verbose = new Flag("--verbose") { Recursive = true };
            var quiet = new Flag("--quiet") { Recursive = true };
            verbose.ConflictsWith(quiet);
            var sub = new Command("sub");
            var command = new RootCommand { verbose, quiet, sub };

            Labels(command, "--verbose sub ").Should().NotContain("--quiet");
        }
    }
}
