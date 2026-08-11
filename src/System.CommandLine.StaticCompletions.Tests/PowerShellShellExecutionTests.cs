// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.CommandLine.StaticCompletions.Shells;

namespace System.CommandLine.StaticCompletions.Tests;

public class PowerShellShellExecutionTests(PowerShellTool powershell)
    : ShellExecutionTestBase, IClassFixture<PowerShellTool>
{
    [PowerShellFact]
    public async Task Preserves_candidates_and_treats_wildcard_prefixes_literally()
    {
        using var fixture = new CompletionExecutable();
        var generatedScript = new PowerShellShellProvider().GenerateCompletions(CreateCommand(fixture.SideEffectPath));
        var cursorPosition = "completion-test-command ".Length;
        var script = $$"""
            {{generatedScript}}
            $completion = [System.Management.Automation.CommandCompletion]::CompleteInput(
                'completion-test-command ',
                {{cursorPosition}},
                $null)
            foreach ($match in $completion.CompletionMatches) {
                [Console]::Out.Write($match.CompletionText)
                [Console]::Out.Write([char]0x1e)
            }
            $literalPrefixMatches = [System.Management.Automation.CommandCompletion]::CompleteInput(
                'completion-test-command [',
                {{cursorPosition + 1}},
                $null).CompletionMatches
            if ($literalPrefixMatches.Count -ne 1 -or
                $literalPrefixMatches[0].CompletionText -ne '[literal') {
                throw 'PowerShell did not treat the completion prefix as literal text.'
            }
            """;

        var result = await RunShell(
            powershell.Path,
            ["-NoProfile", "-NonInteractive", "-Command", script],
            fixture.DirectoryPath);

        result.ExitCode.Should().Be(0, result.StandardError);
        ParseRecords(result.StandardOutput).Should().BeEquivalentTo(
            ExpectedStaticCandidates(fixture.SideEffectPath).Concat(ExpectedDynamicCandidates(fixture.SideEffectPath)));
        File.Exists(fixture.SideEffectPath).Should().BeFalse();
    }
}
