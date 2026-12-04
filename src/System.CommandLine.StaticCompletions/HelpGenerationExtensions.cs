// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.CommandLine.StaticCompletions;

using System.CommandLine;

public static class HelpExtensions
{
    /// <summary>
    /// Create a unique shell function name for a command - these names should be
    /// * distinct from the 'root' command's name (i.e. we should not generate the function name 'dotnet' for the binary 'dotnet')
    /// * distinct based on 'path' to get to this function (hence the parentCommandNames)
    /// </summary>
    /// <param name="command"></param>
    /// <param name="parentCommandNames">The chain of commands to get to this command</param>
    /// <returns></returns>
    public static string FunctionName(this Command command, string[]? parentCommandNames = null) => parentCommandNames switch
    {
        null => "_" + command.Name,
        [] => "_" + command.Name,
        var names => "_" + string.Join('_', names) + "_" + command.Name
    };

    /// <summary>
    /// Sanitizes a function name to be safe for bash
    /// </summary>
    /// <param name="functionName"></param>
    /// <returns></returns>
    public static string MakeSafeFunctionName(this string functionName) => functionName.Replace('-', '_');

    /// <summary>
    /// Get all names for an option, including the primary name and all aliases
    /// </summary>
    /// <param name="option"></param>
    /// <returns></returns>
    public static string[] Names(this Option option)
    {
        var (primary, aliases) = PrimaryNameAndAliases(option);
        return aliases is null ? [primary] : [primary, .. aliases];
    }

    public static (string primary, string[]? aliases) PrimaryNameAndAliases(this Option option)
    {
        if (option.Aliases.Count == 0)
        {
            return (option.Name, null);
        }
        else if (option is System.CommandLine.Help.HelpOption) // some of the help aliases are truly horrible
        {
            return ("--help", ["-h"]);
        }
        else
        {
            return (option.Name, [.. option.Aliases]);
        }
    }

    /// <summary>
    /// Get all names for a command, including the primary name and all aliases
    /// </summary>
    /// <param name="command"></param>
    /// <returns></returns>
    public static string[] Names(this Command command)
    {
        if (command.Aliases.Count == 0)
        {
            return [command.Name];
        }
        else
        {
            return [command.Name, .. command.Aliases];
        }
    }

    public static IEnumerable<Option> HierarchicalOptions(this Command c)
    {
        // don't include hidden options, because hidden shouldn't be shown in completions at all.
        var myOptions = c.Options.Where(o => !o.Hidden);
        if (c.Parents.Count() == 0)
        {
            return myOptions;
        }
        else
        {
            // the parents could return the same logical option, so we need to dedupe them in order to not crowd the completion lists.
            // recursive options that cannot be used with this command are left out.
            var inherited = c.Parents.OfType<Command>()
                .SelectMany(OptionsForParent)
                .Where(pair => !IsUnavailableIn(pair.option, pair.owner, c))
                .Select(pair => pair.option);
            return myOptions.Concat(inherited).DistinctBy(o => o.Name);
        }
    }

    private static IEnumerable<(Command owner, Option option)> OptionsForParent(Command c)
    {
        foreach (var o in c.Options)
        {
            if (o.Recursive && !o.Hidden)
            {
                yield return (c, o);
            }
        }
        foreach (var p in c.Parents.OfType<Command>())
        {
            foreach (var pair in OptionsForParent(p))
            {
                yield return pair;
            }
        }
    }

    private static bool ConflictsWithSubcommands(Option option, Command owner)
        => owner.OptionsConflictWithSubcommands && !option.AllowWithSubcommands && option is not System.CommandLine.Help.HelpOption and not VersionOption;

    private static bool ConflictsUnconditionally(Symbol owner, Symbol member)
        => owner.Constraints.Any(c => c.Kind == ConstraintKind.ConflictsWith && !c.Hidden && c.ConditionDisplay is null && c.Symbols.Contains(member));

    // Whether the recursive option declared on owner cannot be used when command, a descendant of owner, is invoked.
    private static bool IsUnavailableIn(Option option, Command owner, Command command)
    {
        if (ReferenceEquals(owner, command))
        {
            return false;
        }

        if (ConflictsWithSubcommands(option, owner))
        {
            return true;
        }

        for (Command? current = command; current is not null && !ReferenceEquals(current, owner); current = current.Parents.OfType<Command>().FirstOrDefault())
        {
            if (ConflictsUnconditionally(option, current) || ConflictsUnconditionally(current, option))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Gets the visible options of <paramref name="command"/> that cannot be used together with its <paramref name="subcommand"/>,
    /// because of a visible constraint that has no value condition or because <see cref="Command.OptionsConflictWithSubcommands"/> is set.
    /// </summary>
    internal static Option[] OptionsConflictingWithSubcommand(this Command command, Command subcommand)
    {
        return command.HierarchicalOptions()
            .Where(o => ConflictsUnconditionally(o, subcommand)
                || ConflictsUnconditionally(subcommand, o)
                || (command.Options.Contains(o) && ConflictsWithSubcommands(o, command)))
            .ToArray();
    }

    public static bool IsUpperCaseSingleCharacterFlag(this string name) => name.Length == 2 && char.IsUpper(name[1]);

    /// <summary>
    /// Builds a regular expression that matches a command-line token naming one of <paramref name="names"/>,
    /// either on its own (<c>--format</c>) or with an attached value (<c>--format=json</c>, <c>--format:json</c>).
    /// </summary>
    internal static string OptionTokenRegex(IEnumerable<string> names)
        => "^(?:" + string.Join("|", names.Select(Text.RegularExpressions.Regex.Escape)) + ")(?:[=:].*)?$";

    public static bool IsLongAlias(this string name) => name.Length > 2 && name[0] == '-' && name[1] == '-';
    public static bool IsShortAlias(this string name) => name.Length == 2 && name[0] == '-' && char.IsAsciiLetter(name[1]);

    public static bool IsFlag(this Option option) => option.Arity.Equals(ArgumentArity.Zero);

    /// <summary>
    /// Gets the visible options of <paramref name="command"/> that cannot be used together with <paramref name="option"/>
    /// because of a visible constraint that has no value condition.
    /// </summary>
    internal static Option[] ConflictingOptions(this Command command, Option option)
    {
        var visible = command.HierarchicalOptions().ToList();
        var conflicts = new List<Option>();

        foreach (var constraint in ApplicableConstraints(command, visible))
        {
            if (constraint.Hidden || constraint.ConditionDisplay is not null || constraint.Owner is not { } owner)
            {
                continue;
            }

            var members = constraint.Symbols;
            switch (constraint.Kind)
            {
                case ConstraintKind.ConflictsWith when ReferenceEquals(owner, option):
                    conflicts.AddRange(members.OfType<Option>());
                    break;
                case ConstraintKind.ConflictsWith when owner is Option ownerOption && members.Contains(option):
                    conflicts.Add(ownerOption);
                    break;
                case ConstraintKind.MutuallyExclusive or ConstraintKind.ExactlyOne when owner is Command && members.Contains(option):
                    conflicts.AddRange(members.OfType<Option>());
                    break;
                case ConstraintKind.Exclusive when ReferenceEquals(owner, option):
                    conflicts.AddRange(visible);
                    break;
                case ConstraintKind.Exclusive when owner is Option ownerOption:
                    conflicts.Add(ownerOption);
                    break;
            }
        }

        return conflicts.Where(o => !ReferenceEquals(o, option) && visible.Contains(o)).Distinct().ToArray();
    }

    private static IEnumerable<Constraint> ApplicableConstraints(Command command, List<Option> visibleOptions)
    {
        var seen = new HashSet<Constraint>();
        var pending = new Queue<Command>();
        var visited = new HashSet<Command>();
        pending.Enqueue(command);
        while (pending.Count > 0)
        {
            var current = pending.Dequeue();
            if (!visited.Add(current))
            {
                continue;
            }

            foreach (var constraint in current.Constraints)
            {
                if (seen.Add(constraint))
                {
                    yield return constraint;
                }
            }

            foreach (var parent in current.Parents.OfType<Command>())
            {
                pending.Enqueue(parent);
            }
        }

        foreach (var option in visibleOptions)
        {
            foreach (var constraint in option.Constraints)
            {
                if (seen.Add(constraint))
                {
                    yield return constraint;
                }
            }
        }
    }
}
