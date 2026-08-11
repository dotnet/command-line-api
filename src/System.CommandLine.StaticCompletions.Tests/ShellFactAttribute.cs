// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable enable

using Xunit;
using System.Collections.Concurrent;

namespace System.CommandLine.StaticCompletions.Tests;

[AttributeUsage(AttributeTargets.Method)]
internal class ShellFactAttribute : FactAttribute
{
    protected ShellFactAttribute(params string[] executables)
    {
        if (OperatingSystem.IsWindows())
        {
            Skip = "Shell execution tests require Unix shell tooling.";
            return;
        }

        foreach (var executable in executables)
        {
            if (ShellTools.TryResolve(executable) is null)
            {
                Skip = $"The '{executable}' executable is not installed.";
                return;
            }
        }

    }
}

internal sealed class BashFactAttribute() : ShellFactAttribute("bash");

internal sealed class FishFactAttribute() : ShellFactAttribute("fish");

internal sealed class NushellFactAttribute() : ShellFactAttribute("nu");

internal sealed class PowerShellFactAttribute() : ShellFactAttribute("pwsh");

internal sealed class ZshFactAttribute() : ShellFactAttribute("zsh");

internal sealed class ZshExpectFactAttribute() : ShellFactAttribute("zsh", "expect");

internal static class ShellTools
{
    private static readonly ConcurrentDictionary<string, Lazy<string?>> ResolvedExecutables = new(StringComparer.Ordinal);

    internal static string Resolve(string name) =>
        TryResolve(name) ?? throw new InvalidOperationException($"The '{name}' executable is not installed.");

    internal static string? TryResolve(string name) =>
        ResolvedExecutables
            .GetOrAdd(name, static executable => new(() => FindExecutable(executable)))
            .Value;

    private static string? FindExecutable(string name)
    {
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

public sealed class BashTool
{
    public string Path => ShellTools.Resolve("bash");
}

public sealed class FishTool
{
    public string Path => ShellTools.Resolve("fish");
}

public sealed class NushellTool
{
    public string Path => ShellTools.Resolve("nu");
}

public sealed class PowerShellTool
{
    public string Path => ShellTools.Resolve("pwsh");
}

public sealed class ZshTool
{
    public string Path => ShellTools.Resolve("zsh");
}

public sealed class ExpectTool
{
    public string Path => ShellTools.Resolve("expect");
}
