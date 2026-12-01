// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable enable

using System.Diagnostics;
using System.Text;
using System.CommandLine.Completions;

namespace System.CommandLine.StaticCompletions.Tests;

/// <summary>
/// Provides shared command fixtures and process helpers for shell completion execution tests.
/// </summary>
/// <remarks>
/// Derive one test class per shell, generate its provider script, and run that script with the supplied shell tool.
/// The fixtures include shell metacharacters and a side-effect path to verify that candidates remain data.
/// </remarks>
public abstract class ShellExecutionTestBase
{
    /// <summary>
    /// Separates captured completion records in test output.
    /// </summary>
    protected const char RecordSeparator = '\u001e';

    /// <summary>
    /// Creates a command with static and dynamic candidates that exercise shell quoting.
    /// </summary>
    /// <param name="sideEffectPath">The path that hostile-looking candidates must not create.</param>
    /// <returns>A command with static and dynamic argument completions.</returns>
    protected static Command CreateCommand(string sideEffectPath)
    {
        var staticArgument = new Argument<string>("static");
        staticArgument.CompletionSources.Add(_ =>
            ExpectedStaticCandidates(sideEffectPath)
                .Select((value, index) => index == 0
                    ? new CompletionItem(
                        label: value,
                        documentation: "description ' \" $ ` \\ \n second line")
                    : new CompletionItem(value)));

        return new("completion-test-command")
        {
            staticArgument,
            new Argument<string>("dynamic") { IsDynamic = true }
        };
    }

    /// <summary>
    /// Gets static candidates that exercise spaces, quotes, shell metacharacters, and line breaks.
    /// </summary>
    /// <param name="sideEffectPath">The path embedded in candidates that must remain literal.</param>
    /// <returns>The static candidates expected from each provider.</returns>
    protected static string[] ExpectedStaticCandidates(string sideEffectPath) =>
    [
        "static space",
        "static 'quote'",
        $"$(touch {sideEffectPath})",
        // PowerShell treats typographic single quotes as string delimiters
        $"static\u2019 + (New-Item {sideEffectPath}) + \u2018quote",
        @"static*?[abc]\value"
    ];

    /// <summary>
    /// Gets dynamic candidates, including a shell expression that must remain literal.
    /// </summary>
    /// <param name="sideEffectPath">The path embedded in the literal candidate.</param>
    /// <returns>The dynamic candidates expected from the generated script.</returns>
    protected static IEnumerable<string> ExpectedDynamicCandidates(string sideEffectPath) =>
        CompletionExecutable.DynamicCandidates.Append($"$(touch {sideEffectPath})");

    /// <summary>
    /// Splits captured shell output into completion records.
    /// </summary>
    /// <param name="output">The output captured from a shell test.</param>
    /// <returns>The records separated by <see cref="RecordSeparator"/>.</returns>
    protected static string[] ParseRecords(string output) =>
        output.Split(RecordSeparator, StringSplitOptions.RemoveEmptyEntries);

    /// <summary>
    /// Runs a shell with the test fixture directory at the start of its search path.
    /// </summary>
    /// <param name="executable">The shell executable path.</param>
    /// <param name="arguments">The shell arguments.</param>
    /// <param name="fixtureDirectory">The directory containing the test command and generated files.</param>
    /// <returns>The process exit code and captured output streams.</returns>
    protected static async Task<ShellResult> RunShell(
        string executable,
        IEnumerable<string> arguments,
        string fixtureDirectory)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = executable,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false
        };
        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }
        startInfo.Environment["PATH"] = fixtureDirectory + Path.PathSeparator + startInfo.Environment["PATH"];

        using var process = Process.Start(startInfo)!;
        var standardOutput = process.StandardOutput.ReadToEndAsync();
        var standardError = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        return new(process.ExitCode, await standardOutput, await standardError);
    }

    /// <summary>
    /// Creates a temporary executable that writes the dynamic candidates used by the shell tests.
    /// </summary>
    /// <remarks>
    /// Dispose the fixture after each test to remove the executable and side-effect sentinel.
    /// </remarks>
    protected sealed class CompletionExecutable : IDisposable
    {
        internal static readonly string[] DynamicCandidates =
        [
            "dynamic space",
            "dynamic 'quote'",
            @"dynamic*?[abc]\value",
            "[literal"
        ];

        internal CompletionExecutable()
        {
            if (OperatingSystem.IsWindows())
            {
                throw new PlatformNotSupportedException();
            }

            DirectoryPath = Path.Combine(Path.GetTempPath(), $"system-commandline-completions-{Guid.NewGuid():N}");
            Directory.CreateDirectory(DirectoryPath);
            SideEffectPath = Path.Combine(DirectoryPath, "side-effect");

            var executablePath = Path.Combine(DirectoryPath, "completion-test-command");
            var content = new StringBuilder("#!/bin/sh\n");
            foreach (var candidate in ExpectedDynamicCandidates(SideEffectPath))
            {
                content.Append("printf '%s\\n' '")
                    .Append(candidate.Replace("'", "'\\''"))
                    .Append("'\n");
            }
            File.WriteAllText(executablePath, content.ToString());
            File.SetUnixFileMode(
                executablePath,
                UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }

        internal string DirectoryPath { get; }

        internal string SideEffectPath { get; }

        internal string WriteFile(string fileName, string content)
        {
            var path = Path.Combine(DirectoryPath, fileName);
            File.WriteAllText(path, content);
            return path;
        }

        public void Dispose() => Directory.Delete(DirectoryPath, recursive: true);
    }

    /// <summary>
    /// Stores the exit code and captured output from a shell process.
    /// </summary>
    /// <param name="ExitCode">The shell process exit code.</param>
    /// <param name="StandardOutput">The captured standard output.</param>
    /// <param name="StandardError">The captured standard error.</param>
    protected sealed record ShellResult(int ExitCode, string StandardOutput, string StandardError);
}
