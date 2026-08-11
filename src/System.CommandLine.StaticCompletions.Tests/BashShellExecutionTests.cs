// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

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
            """;

        var result = await RunShell(bash.Path, ["--noprofile", "--norc", "-c", script], fixture.DirectoryPath);

        result.ExitCode.Should().Be(0, result.StandardError);
        ParseRecords(result.StandardOutput).Should().BeEquivalentTo(
            ExpectedStaticCandidates(fixture.SideEffectPath)
                .Concat(ExpectedDynamicCandidates(fixture.SideEffectPath))
                .Distinct());
        File.Exists(fixture.SideEffectPath).Should().BeFalse();
    }
}
