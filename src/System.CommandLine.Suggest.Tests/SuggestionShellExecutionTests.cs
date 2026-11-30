// Copyright (c) .NET Foundation and contributors. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#nullable enable

using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Xunit;

namespace System.CommandLine.Suggest.Tests
{
    /// <summary>
    /// Verifies that the installed shell shims pass completion records to their shells as literal values.
    /// </summary>
    public class SuggestionShellExecutionTests
    {
        [ShellToolFact("bash")]
        public async Task Bash_preserves_records_without_evaluating_them()
        {
            var shim = await GetShim("bash");
            var script = $$"""
                dotnet-suggest() {
                    if [[ $1 == get ]]; then
                        printf '%s\n' 'plain space' "plain'quote" 'plain\backslash' 'plain[bracket]' '$(printf EXECUTED >&2)' '-leading'
                    else
                        printf '%s\n' echo
                    fi
                }
                {{shim}}
                COMP_WORDS=(echo "")
                COMP_CWORD=1
                COMP_LINE='echo '
                COMP_POINT=${#COMP_LINE}
                _dotnet_bash_complete
                expected=()
                for value in 'plain space' "plain'quote" 'plain\backslash' 'plain[bracket]' '$(printf EXECUTED >&2)' '-leading'; do
                    printf -v escaped '%q' "$value"
                    expected+=("$escaped")
                done
                [[ ${#COMPREPLY[@]} == ${#expected[@]} ]] || exit 1
                for i in "${!expected[@]}"; do
                    [[ ${COMPREPLY[i]} == "${expected[i]}" ]] || exit 2
                done
                COMP_WORDS=(echo 'plain[')
                _dotnet_bash_complete
                printf -v escaped '%q' 'plain[bracket]'
                [[ ${#COMPREPLY[@]} == 1 && ${COMPREPLY[0]} == "$escaped" ]] || exit 3
                printf OK
                """;

            var result = await RunShell("bash", "--noprofile", "--norc", "-c", script);

            result.ExitCode.Should().Be(0, result.Error);
            result.Output.Should().Be("OK");
            result.Error.Should().NotContain("EXECUTED");
        }

        [ShellToolFact("zsh")]
        public async Task Zsh_passes_records_to_compadd_without_interpreting_value_specs()
        {
            var shim = await GetShim("zsh");
            var script = $$"""
                dotnet-suggest() {
                    if [[ $1 == get ]]; then
                        printf '%s\n' 'plain space' "plain'quote" 'plain\backslash' 'value:description' '$(printf EXECUTED >&2)' '-leading'
                    else
                        printf '%s\n' echo
                    fi
                }
                which() { printf '%s\n' /bin/echo; }
                compdef() { :; }
                compadd() {
                    [[ $1 == -- ]] || return 1
                    shift
                    printf '%s\x1e' "$@"
                }
                {{shim}}
                words=(echo "")
                _dotnet_zsh_complete
                """;

            var result = await RunShell("zsh", "-f", "-c", script);

            result.ExitCode.Should().Be(0, result.Error);
            result.Output.Split('\u001e', StringSplitOptions.RemoveEmptyEntries).Should().Equal(
                "plain space", "plain'quote", @"plain\backslash", "value:description",
                "$(printf EXECUTED >&2)", "-leading");
            result.Error.Should().NotContain("EXECUTED");
        }

        [ShellToolFact("pwsh")]
        public async Task PowerShell_quotes_completion_text_as_a_single_literal()
        {
            var shim = await GetShim("powershell");
            var script = $$"""
                function dotnet-suggest {
                    if ($args[0] -eq 'list') { 'echo' }
                    else { 'plain space'; 'plain''quote'; 'value:description'; '$([Console]::Error.Write(''EXECUTED''))'; '-leading'; "smart$([char]0x2019)quote" }
                }
                {{shim}}
                foreach ($inputText in @('echo ', 'echo val', "echo 'val", 'echo "val')) {
                    $completion = [System.Management.Automation.CommandCompletion]::CompleteInput($inputText, $inputText.Length, $null)
                    foreach ($match in $completion.CompletionMatches) {
                        $candidateLine = $inputText.Substring(0, $completion.ReplacementIndex) +
                            $match.CompletionText +
                            $inputText.Substring($completion.ReplacementIndex + $completion.ReplacementLength)
                        $tokens = $null
                        $errors = $null
                        $parsed = [System.Management.Automation.Language.Parser]::ParseInput(
                            $candidateLine, [ref]$tokens, [ref]$errors)
                        $command = $parsed.Find({ param($node) $node -is [System.Management.Automation.Language.CommandAst] }, $true)
                        if ($errors.Count -ne 0 -or $command.CommandElements.Count -ne 2 -or
                            $command.CommandElements[1] -isnot [System.Management.Automation.Language.StringConstantExpressionAst] -or
                            $command.CommandElements[1].Value -cne $match.ListItemText) {
                            throw 'Completion text did not parse as one literal argument.'
                        }
                        if ($inputText -eq 'echo ') {
                            [Console]::Out.Write($match.ListItemText)
                            [Console]::Out.Write([char]0x1e)
                        }
                    }
                }
                """;

            var result = await RunShell("pwsh", "-NoProfile", "-NonInteractive", "-Command", script);

            result.ExitCode.Should().Be(0, result.Error);
            result.Output.Split('\u001e', StringSplitOptions.RemoveEmptyEntries).Should().Equal(
                "plain space", "plain'quote", "value:description", "$([Console]::Error.Write('EXECUTED'))",
                "-leading", "smart\u2019quote");
            result.Error.Should().NotContain("EXECUTED");
        }

        private static async Task<string> GetShim(string shell)
        {
            var output = new StringWriter();
            var root = new SuggestionDispatcher(new TestSuggestionRegistration()).RootCommand;
            await root.Parse($"script {shell}").InvokeAsync(new() { Output = output }, CancellationToken.None);
            return output.ToString();
        }

        private static async Task<(int ExitCode, string Output, string Error)> RunShell(string executable, params string[] arguments)
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = ShellToolFactAttribute.FindExecutable(executable) ??
                    throw new InvalidOperationException($"The '{executable}' executable is not installed."),
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false
            };
            foreach (var argument in arguments)
            {
                startInfo.ArgumentList.Add(argument);
            }

            using var process = Process.Start(startInfo) ??
                throw new InvalidOperationException($"Could not start '{executable}'.");
            var output = process.StandardOutput.ReadToEndAsync();
            var error = process.StandardError.ReadToEndAsync();
            await process.WaitForExitAsync();
            return (process.ExitCode, await output, await error);
        }
    }

    /// <summary>
    /// Skips a shim test when its shell executable is not installed.
    /// </summary>
    internal sealed class ShellToolFactAttribute : FactAttribute
    {
        public ShellToolFactAttribute(string executable)
        {
            if (FindExecutable(executable) is null)
            {
                Skip = $"The '{executable}' executable is not installed.";
            }
        }

        internal static string? FindExecutable(string executable)
        {
            var name = OperatingSystem.IsWindows() ? executable + ".exe" : executable;
            foreach (var directory in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator))
            {
                var path = Path.Combine(directory, name);
                if (File.Exists(path))
                {
                    return path;
                }
            }

            return null;
        }
    }
}
