// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable enable

using Xunit;
using System.Collections.Concurrent;

namespace System.CommandLine.StaticCompletions.Tests;

/// <summary>
/// Runs a shell test only when the operating system and required shell tools are available.
/// </summary>
/// <remarks>
/// Use a shell-specific derived attribute on each test instead of checking tool availability inside the test body.
/// </remarks>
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

/// <summary>
/// Marks a test that requires Bash on a supported Unix platform.
/// </summary>
internal sealed class BashFactAttribute() : ShellFactAttribute("bash");

/// <summary>
/// Marks a test that requires Fish on a supported Unix platform.
/// </summary>
internal sealed class FishFactAttribute() : ShellFactAttribute("fish");

/// <summary>
/// Marks a test that requires Nushell on a supported Unix platform.
/// </summary>
internal sealed class NushellFactAttribute() : ShellFactAttribute("nu");

/// <summary>
/// Marks a test that requires PowerShell on a supported Unix platform.
/// </summary>
internal sealed class PowerShellFactAttribute() : ShellFactAttribute("pwsh");

/// <summary>
/// Marks a test that requires Zsh on a supported Unix platform.
/// </summary>
internal sealed class ZshFactAttribute() : ShellFactAttribute("zsh");

/// <summary>
/// Marks a test that requires both Zsh and Expect on a supported Unix platform.
/// </summary>
internal sealed class ZshExpectFactAttribute() : ShellFactAttribute("zsh", "expect");

/// <summary>
/// Resolves shell executables once so test attributes and fixtures use the same tool path.
/// </summary>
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

/// <summary>
/// Supplies the Bash executable path to xUnit shell test fixtures.
/// </summary>
public sealed class BashTool
{
    public string Path => ShellTools.Resolve("bash");
}

/// <summary>
/// Supplies the Fish executable path to xUnit shell test fixtures.
/// </summary>
public sealed class FishTool
{
    public string Path => ShellTools.Resolve("fish");
}

/// <summary>
/// Supplies the Nushell executable path to xUnit shell test fixtures.
/// </summary>
public sealed class NushellTool
{
    public string Path => ShellTools.Resolve("nu");
}

/// <summary>
/// Supplies the PowerShell executable path to xUnit shell test fixtures.
/// </summary>
public sealed class PowerShellTool
{
    public string Path => ShellTools.Resolve("pwsh");
}

/// <summary>
/// Supplies the Zsh executable path to xUnit shell test fixtures.
/// </summary>
public sealed class ZshTool
{
    public string Path => ShellTools.Resolve("zsh");
}

/// <summary>
/// Supplies the Expect executable path to xUnit tests that drive interactive Zsh.
/// </summary>
public sealed class ExpectTool
{
    public string Path => ShellTools.Resolve("expect");
}
