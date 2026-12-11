// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.CommandLine.StaticCompletions.Shells;
using System.Text.Json;

namespace System.CommandLine.StaticCompletions.Tests;

public class NushellShellExecutionTests(NushellTool nushell) : ShellExecutionTestBase, IClassFixture<NushellTool>
{
    [NushellFact]
    public async Task Preserves_dynamic_candidates_without_evaluation()
    {
        using var fixture = new CompletionExecutable();
        var generatedScript = new NushellShellProvider().GenerateCompletions(CreateCommand(fixture.SideEffectPath));
        var script = $$"""
            {{generatedScript}}
            nu-complete completion-test-command "" | to json --raw
            """;

        var result = await RunShell(nushell.Path, ["--no-config-file", "-c", script], fixture.DirectoryPath);

        result.ExitCode.Should().Be(0, result.StandardError);
        JsonSerializer.Deserialize<string[]>(result.StandardOutput).Should().BeEquivalentTo(
            ExpectedDynamicCandidates(fixture.SideEffectPath),
            options => options.WithStrictOrdering());
        File.Exists(fixture.SideEffectPath).Should().BeFalse();
    }
}
