// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable enable

using System.Diagnostics;
using System.Text;
using System.CommandLine.Completions;

namespace System.CommandLine.StaticCompletions.Tests;

public abstract class ShellExecutionTestBase
{
    protected const char RecordSeparator = '\u001e';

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

    protected static string[] ExpectedStaticCandidates(string sideEffectPath) =>
    [
        "static space",
        "static 'quote'",
        $"$(touch {sideEffectPath})",
        // PowerShell treats typographic single quotes as string delimiters
        $"static\u2019 + (New-Item {sideEffectPath}) + \u2018quote",
        @"static*?[abc]\value"
    ];

    protected static IEnumerable<string> ExpectedDynamicCandidates(string sideEffectPath) =>
        CompletionExecutable.DynamicCandidates.Append($"$(touch {sideEffectPath})");

    protected static string[] ParseRecords(string output) =>
        output.Split(RecordSeparator, StringSplitOptions.RemoveEmptyEntries);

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

    protected sealed record ShellResult(int ExitCode, string StandardOutput, string StandardError);
}
