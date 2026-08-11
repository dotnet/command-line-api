// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.CommandLine.StaticCompletions.Shells;

namespace System.CommandLine.StaticCompletions.Tests;

public class FishShellExecutionTests(FishTool fish) : ShellExecutionTestBase, IClassFixture<FishTool>
{
    [FishFact]
    public async Task Preserves_static_and_dynamic_candidates_without_evaluation()
    {
        using var fixture = new CompletionExecutable();
        var generatedScript = new FishShellProvider().GenerateCompletions(CreateCommand(fixture.SideEffectPath));
        var script = $$"""
            {{generatedScript}}
            complete -C 'completion-test-command ' |
                while read -l candidate
                    printf '%s\x1e' "$candidate"
                end
            """;

        var result = await RunShell(fish.Path, ["--no-config", "-c", script], fixture.DirectoryPath);

        result.ExitCode.Should().Be(0, result.StandardError);
        ParseRecords(result.StandardOutput).Should().BeEquivalentTo(
            ExpectedStaticCandidates(fixture.SideEffectPath)
                .Concat(ExpectedDynamicCandidates(fixture.SideEffectPath))
                .Distinct());
        File.Exists(fixture.SideEffectPath).Should().BeFalse();
    }
}
