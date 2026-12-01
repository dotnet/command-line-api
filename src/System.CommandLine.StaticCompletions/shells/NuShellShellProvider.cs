// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.CommandLine.StaticCompletions.Resources;

namespace System.CommandLine.StaticCompletions.Shells;

public class NushellShellProvider : IShellProvider
{
    public string ArgumentName => ShellNames.Nushell;

    public string Extension => "nu";

    public string HelpDescription => Strings.NuShellShellProvider_HelpDescription;

    // override the ToString method to return the argument name so that CLI help is cleaner for 'default' values
    public override string ToString() => ArgumentName;

    /// <summary>
    /// Generates a Nushell module that sends all completion to the application's <c>[suggest]</c> directive.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item><c>def "nu-complete binary"</c> is a custom completer. Nushell passes it the command line up to the cursor as
    /// <c>$context</c>, and the completer runs the binary (<c>^</c> forces the external command) with
    /// <c>[suggest:N]</c>, where N is the length of the context, and the context as one argument.
    /// <c>lines</c> turns each output line into one candidate, which Nushell treats as data.</item>
    /// <item><c>export extern</c> declares the binary's signature. Its single rest parameter,
    /// <c>...command: string@"nu-complete binary"</c>, uses the completer for every word.</item>
    /// </list>
    /// </remarks>
    public string GenerateCompletions(System.CommandLine.Command command)
    {
        var binary = command.Name;
        return
            $$"""
            # nushell completions for {{binary}}
            # save this file and `source` it from your nushell config

            def "nu-complete {{binary}}" [context: string] {
                ^{{binary}} $"[suggest:($context | str length)]" $context | lines
            }

            export extern "{{binary}}" [
                ...command: string@"nu-complete {{binary}}"
            ]
            """.ReplaceLineEndings("\n");
    }
}
