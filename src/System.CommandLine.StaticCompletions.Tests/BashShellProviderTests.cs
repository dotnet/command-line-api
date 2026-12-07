// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

namespace System.CommandLine.StaticCompletions.Tests;

using System.CommandLine.StaticCompletions.Shells;

public class BashShellProviderTests(ITestOutputHelper log)
{
    private IShellProvider provider = new BashShellProvider();
    [Fact]
    public async Task GenericCompletions()
    {
        await provider.Verify(new("mycommand"), log);
    }

    [Fact]
    public async Task SimpleOptionCompletion()
    {
        await provider.Verify(new("mycommand") {
            new Option<string>("--name")
        }, log);
    }

    [Fact]
    public async Task SubcommandAndOptionInTopLevelList()
    {
        await provider.Verify(new("mycommand") {
                new Option<string>("--name"),
                new Command("subcommand")
            }, log);
    }

    [Fact]
    public async Task NestedSubcommandCompletion()
    {
        await provider.Verify(new("mycommand") {
            new Command("subcommand") {
                new Command("nested")
            }
        }, log);
    }

    [Fact]
    public async Task DynamicCompletionsGeneration()
    {
        var dynamicOption = new Option<string>("--name") { IsDynamic = true };
        var dynamicArg = new Argument<string>("target") { IsDynamic = true };
        await provider.Verify(new("mycommand") { dynamicOption, dynamicArg }, log);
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
        await provider.Verify(command, log);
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
        await provider.Verify(command, log);
    }

    [Fact]
    public async Task OptionsConflictWithSubcommands()
    {
        var all = new Flag("--all") { Recursive = true };
        var verbose = new Flag("--verbose") { Recursive = true, AllowWithSubcommands = true };
        var command = new Command("mycommand") { all, verbose, new Command("sub", "A subcommand.") };
        command.OptionsConflictWithSubcommands = true;
        await provider.Verify(command, log);
    }
}