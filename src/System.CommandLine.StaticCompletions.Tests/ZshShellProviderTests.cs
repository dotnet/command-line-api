// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

namespace System.CommandLine.StaticCompletions.Tests;

using System.CommandLine.Help;
using System.CommandLine.StaticCompletions.Shells;

public class ZshShellProviderTests(ITestOutputHelper log)
{
    private IShellProvider _provider = new ZshShellProvider();

    [Fact]
    public async Task GenericCompletions()
    {
        Command command = new Command("my-app") {
            new Option<bool>("-c") {
                Arity = ArgumentArity.Zero,
                Recursive = true
            },
            new Option<bool>("-v") {
                Arity = ArgumentArity.Zero
            },
            new HelpOption(),
            new Command("test", "Subcommand\nwith a second line") {
                new Option<bool>("--debug", "-d")
                {
                    Arity = ArgumentArity.Zero
                }
            },
            new Command("help", "Print this message or the help of the given subcommand(s)") {
                new Command("test")
            }
        };
        await _provider.Verify(command, log);
    }

    [Fact]
    public async Task DynamicCompletionsGeneration()
    {
        var staticOption = new Option<int>("--static")
        {
            IsDynamic = true
        };
        staticOption.AcceptOnlyFromAmong("1", "2", "3");
        var dynamicArg = new Argument<int>("--dynamic")
        {
            IsDynamic = true
        };
        dynamicArg.CompletionSources.Add((context) =>
        {
            return [
                new ("4"),
                new ("5"),
                new ("6")
            ];
        });
        Command command = new Command("my-app")
        {
            staticOption,
            dynamicArg
        };
        await _provider.Verify(command, log);
    }

    [Fact]
    public async Task CustomStaticCompletionsGeneration()
    {
        var staticOption = new Option<int>("--static");
        staticOption.AcceptOnlyFromAmong("1", "2", "3");
        var dynamicArg = new Argument<int>("--dynamic");
        dynamicArg.CompletionSources.Add((context) =>
        {
            return [
                new ("4"),
                new ("5"),
                new ("6")
            ];
        });
        Command command = new Command("my-app")
        {
            staticOption,
            dynamicArg
        };
        await _provider.Verify(command, log);
    }

    [Fact]
    public async Task ConstrainedOptions()
    {
        var json = new Flag("--json", "-j");
        var yaml = new Flag("--yaml");
        var raw = new Flag("--raw");
        var format = new Option<string>("--format");
        var output = new Option<string>("--output");
        raw.ConflictsWith(json);
        format.ConflictsWith(raw).When("file");
        var command = new Command("mycommand") { json, yaml, raw, format, output };
        command.MutuallyExclusive(json, yaml);
        await _provider.Verify(command, log);
    }

    [Fact]
    public async Task SubcommandConflicts()
    {
        var all = new Flag("--all", "-a") { Recursive = true };
        var keep = new Flag("--keep") { Recursive = true };
        var sub = new Command("sub", "Conflicts with --all.");
        var other = new Command("other", "No conflicts.");
        sub.ConflictsWith(all);
        var command = new Command("mycommand") { all, keep, sub, other };
        await _provider.Verify(command, log);
    }

    [Fact]
    public async Task OptionsConflictWithSubcommands()
    {
        var all = new Flag("--all") { Recursive = true };
        var verbose = new Flag("--verbose") { Recursive = true, AllowWithSubcommands = true };
        var command = new Command("mycommand") { all, verbose, new Command("sub", "A subcommand.") };
        command.OptionsConflictWithSubcommands = true;
        await _provider.Verify(command, log);
    }

    [Fact]
    public async Task SubcommandConflictsEscapeGlobCharacters()
    {
        var plus = new Option<string>("--c++", "-?");
        var sub = new Command("sub", "Conflicts with --c++.");
        sub.ConflictsWith(plus);
        await _provider.Verify(new Command("mycommand") { plus, sub }, log);
    }
}