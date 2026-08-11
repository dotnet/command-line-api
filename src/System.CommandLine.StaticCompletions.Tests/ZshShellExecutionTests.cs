// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.CommandLine.StaticCompletions.Shells;
using System.CommandLine.Completions;

namespace System.CommandLine.StaticCompletions.Tests;

public class ZshShellExecutionTests(ZshTool zsh, ExpectTool expect)
    : ShellExecutionTestBase, IClassFixture<ZshTool>, IClassFixture<ExpectTool>
{
    [ZshExpectFact]
    public async Task Preserves_dynamic_candidates_without_evaluation()
    {
        using var fixture = new CompletionExecutable();
        var command = new Command("completion-test-command")
        {
            new Argument<string>("dynamic") { IsDynamic = true }
        };
        var generatedScript = new ZshShellProvider().GenerateCompletions(command);
        var generatedScriptPath = fixture.WriteFile("completion.zsh", generatedScript);
        var capturedCompletionsPath = Path.Combine(fixture.DirectoryPath, "zsh-completions");
        var script = $$$"""
            set timeout 10
            spawn -noecho {{{zsh.Path}}} -f
            expect "% "
            send -- {PS1=$(printf '\035')}
            send "\r"
            expect "\035"
            send -- {autoload -Uz compinit; compinit -D}
            send "\r"
            expect "\035"
            send -- {source {{{generatedScriptPath}}}}
            send "\r"
            expect "\035"
            send -- {_describe() { printf '%s\x1e' "${(@)argv[2,-1]}" > {{{capturedCompletionsPath}}}; }}
            send "\r"
            expect "\035"
            send -- {completion-test-command }
            send "\t"
            for {set attempt 0} {$attempt < 100} {incr attempt} {
                if {[file exists {{{capturedCompletionsPath}}}]} {
                    break
                }
                after 10
            }
            send "\003"
            send -- {exit}
            send "\r"
            expect eof
            """;

        var result = await RunShell(expect.Path, ["-c", script], fixture.DirectoryPath);

        result.ExitCode.Should().Be(0, result.StandardError);
        File.Exists(capturedCompletionsPath).Should().BeTrue(result.StandardOutput);
        ParseRecords(File.ReadAllText(capturedCompletionsPath)).Should().BeEquivalentTo(
            ExpectedDynamicCandidates(fixture.SideEffectPath),
            options => options.WithStrictOrdering());
        File.Exists(fixture.SideEffectPath).Should().BeFalse();
    }

    [ZshFact]
    public async Task Preserves_static_candidates_without_evaluation()
    {
        using var fixture = new CompletionExecutable();
        var argument = new Argument<string>("static");
        argument.CompletionSources.Add(_ =>
        [
            new CompletionItem(
                label: $"$(touch {fixture.SideEffectPath})",
                documentation: "description ' \" $ ` \\ \n second line")
        ]);
        var command = new Command("completion-test-command") { argument };
        var generatedScript = new ZshShellProvider().GenerateCompletions(command);
        var script = $$"""
            autoload -Uz compinit
            compinit -D
            {{generatedScript}}
            compadd() {
                for candidate in "$@"; do
                    case "$candidate" in
                        *'$('*)
                            printf '%s\x1e' "$candidate"
                            ;;
                    esac
                done
            }
            words=(completion-test-command "")
            CURRENT=2
            _completion_test_command
            """;

        var result = await RunShell(zsh.Path, ["-f", "-c", script], fixture.DirectoryPath);

        result.ExitCode.Should().Be(0, result.StandardError);
        ParseRecords(result.StandardOutput).Should().Contain($"$(touch {fixture.SideEffectPath})");
        File.Exists(fixture.SideEffectPath).Should().BeFalse();
    }
}
