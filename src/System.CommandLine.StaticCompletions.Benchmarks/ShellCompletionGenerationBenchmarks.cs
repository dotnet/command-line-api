// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.CommandLine.Completions;
using System.CommandLine.StaticCompletions.Shells;
using BenchmarkDotNet.Attributes;

namespace System.CommandLine.StaticCompletions.Benchmarks;

/// <summary>
/// Measures each built-in shell provider while it generates a script for the same medium-sized command tree.
/// </summary>
/// <remarks>
/// The global setup builds the command tree once, so each benchmark measures generation rather than setup.
/// Use the memory diagnoser to compare allocation changes between providers.
/// </remarks>
[MemoryDiagnoser]
public class ShellCompletionGenerationBenchmarks
{
    private readonly BashShellProvider _bash = new();
    private readonly FishShellProvider _fish = new();
    private readonly NushellShellProvider _nushell = new();
    private readonly PowerShellShellProvider _powershell = new();
    private readonly ZshShellProvider _zsh = new();

    private Command _command = null!;

    [GlobalSetup]
    public void Setup()
    {
        _command = new Command("sample-cli", "A medium-sized command line interface used for shell completion benchmarks.");
        AddSymbols(_command);

        for (var groupIndex = 0; groupIndex < 4; groupIndex++)
        {
            var group = new Command($"group-{groupIndex}", $"Commands for workload group {groupIndex}.");
            AddSymbols(group);
            _command.Subcommands.Add(group);

            for (var commandIndex = 0; commandIndex < 3; commandIndex++)
            {
                var command = new Command(
                    $"command-{commandIndex}",
                    $"Performs operation {commandIndex} in group {groupIndex}.");
                AddSymbols(command);
                group.Subcommands.Add(command);
            }
        }
    }

    [Benchmark]
    public string Bash() => _bash.GenerateCompletions(_command);

    [Benchmark]
    public string Fish() => _fish.GenerateCompletions(_command);

    [Benchmark]
    public string Nushell() => _nushell.GenerateCompletions(_command);

    [Benchmark]
    public string PowerShell() => _powershell.GenerateCompletions(_command);

    [Benchmark]
    public string Zsh() => _zsh.GenerateCompletions(_command);

    private static void AddSymbols(Command command)
    {
        var staticCompletions = new[]
        {
            new CompletionItem("json", documentation: "Write output in JSON format."),
            new CompletionItem("yaml", documentation: "Write output in YAML format."),
            new CompletionItem("text", documentation: "Write output in plain text format.")
        };

        var format = new Option<string>("--format") { Description = "The output format.", Aliases = { "-f" } };
        format.CompletionSources.Add(_ => staticCompletions);
        command.Options.Add(format);

        command.Options.Add(new Option<string>("--output") { Description = "The output file path.", Aliases = { "-o" } });
        command.Options.Add(new Option<bool>("--verbose") { Description = "Enable verbose logging.", Aliases = { "-v" } });

        var mode = new Option<string>("--mode") { Description = "The execution mode.", Aliases = { "-m" } };
        mode.CompletionSources.Add(_ => staticCompletions);
        command.Options.Add(mode);

        command.Options.Add(new Option<bool>("--recursive") { Description = "Include nested items.", Aliases = { "-r" } });

        var target = new Argument<string>("target") { Description = "The target to process." };
        target.CompletionSources.Add(_ => staticCompletions);
        command.Arguments.Add(target);
    }
}
