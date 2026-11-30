// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.CommandLine.Completions;
using System.CommandLine.StaticCompletions.Shells;

namespace System.CommandLine.StaticCompletions.Tests;

public class BashShellExecutionTests(BashTool bash) : ShellExecutionTestBase, IClassFixture<BashTool>
{
    [BashFact]
    public async Task Preserves_static_and_dynamic_candidates_without_evaluation()
    {
        using var fixture = new CompletionExecutable();
        var command = CreateCommand(fixture.SideEffectPath);
        var generatedScript = new BashShellProvider().GenerateCompletions(command);
        var script = $$"""
            {{generatedScript}}
            COMP_WORDS=(completion-test-command "")
            COMP_CWORD=1
            COMP_LINE='completion-test-command '
            COMP_POINT=${#COMP_LINE}
            _completion_test_command
            printf '%s\x1e' "${COMPREPLY[@]}"
            """.Replace("\r\n", "\n");

        var result = await RunShell(bash.Path, ["--noprofile", "--norc", "-c", script], fixture.DirectoryPath);

        result.ExitCode.Should().Be(0, result.StandardError);
        result.StandardError.Should().BeEmpty();
        ParseRecords(result.StandardOutput).Should().BeEquivalentTo(
            ExpectedStaticCandidates(fixture.SideEffectPath)
                .Concat(ExpectedDynamicCandidates(fixture.SideEffectPath))
                .Distinct());
        File.Exists(fixture.SideEffectPath).Should().BeFalse();
    }

    [BashFact]
    public async Task Preserves_static_option_candidates_without_evaluation()
    {
        using var fixture = new CompletionExecutable();
        var candidates = ExpectedStaticCandidates(fixture.SideEffectPath)
            .Concat(["line\r\nbreak", "tab\tvalue"])
            .ToArray();
        var option = new Option<string>("--option");
        option.CompletionSources.Add(_ => candidates.Select(value => new CompletionItem(value)));
        var generatedScript = new BashShellProvider().GenerateCompletions(
            new Command("completion-test-command") { option });
        var script = $$"""
            {{generatedScript}}
            COMP_WORDS=(completion-test-command --option "")
            COMP_CWORD=2
            COMP_LINE='completion-test-command --option '
            COMP_POINT=${#COMP_LINE}
            _completion_test_command
            printf '%s\x1e' "${COMPREPLY[@]}"
            """.Replace("\r\n", "\n");

        var result = await RunShell(bash.Path, ["--noprofile", "--norc", "-c", script], fixture.DirectoryPath);

        result.ExitCode.Should().Be(0, result.StandardError);
        result.StandardError.Should().BeEmpty();
        ParseRecords(result.StandardOutput).Should().BeEquivalentTo(
            ExpectedStaticCandidates(fixture.SideEffectPath).Concat(["line break", "tab value"]));
        File.Exists(fixture.SideEffectPath).Should().BeFalse();
    }
}
