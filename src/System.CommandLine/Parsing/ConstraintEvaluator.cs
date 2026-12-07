// Copyright (c) .NET Foundation and contributors. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Generic;
using System.Linq;

namespace System.CommandLine.Parsing
{
    internal static class ConstraintEvaluator
    {
        internal static bool IsSpecified(SymbolResultTree tree, Symbol symbol) => symbol switch
        {
            Option option => tree.GetResult(option) is { Implicit: false },
            Argument argument => tree.TryGetValue(argument, out SymbolResult? result) && IsSpecified(result),
            Command command => tree.ContainsKey(command),
            _ => false
        };

        private static bool IsSpecified(SymbolResult result) => result switch
        {
            OptionResult optionResult => !optionResult.Implicit,
            ArgumentResult argumentResult => argumentResult.Parent is CommandResult && argumentResult.Tokens.Count > 0 && !argumentResult.Implicit,
            CommandResult => true,
            _ => false
        };

        internal static string GetDisplayName(SymbolResultTree tree, Symbol symbol) => symbol switch
        {
            Option option when tree.GetResult(option) is { Implicit: false, IdentifierToken: { } token } => token.Value,
            Argument argument => $"<{argument.Name}>",
            Command command when tree.GetResult(command) is { } commandResult => commandResult.IdentifierToken.Value,
            _ => symbol.Name
        };

        /// <summary>
        /// Evaluates every active constraint and adds an error for each violated constraint.
        /// </summary>
        /// <returns><see langword="true"/> if any constraint error was added.</returns>
        internal static bool Evaluate(SymbolResultTree tree, CommandResult innermostCommandResult)
        {
            List<ActiveConstraint>? active = null;
            HashSet<Constraint>? seen = null;
            List<(Option Option, CommandResult Subcommand)>? subcommandConflicts = null;

            CommandResult? child = null;
            for (CommandResult? commandResult = innermostCommandResult; commandResult is not null; child = commandResult, commandResult = commandResult.Parent as CommandResult)
            {
                Command command = commandResult.Command;
                if (command.HasConstraints)
                {
                    AddActive(command, commandResult, commandResult, ReferenceEquals(commandResult, innermostCommandResult));
                }

                if (child is not null && command.OptionsConflictWithSubcommands && command.HasOptions)
                {
                    foreach (Option option in command.Options)
                    {
                        if (option.ConflictsWithSubcommandsOf(command) && IsSpecified(tree, option))
                        {
                            (subcommandConflicts ??= new()).Add((option, child));
                        }
                    }
                }
            }

            foreach (KeyValuePair<Symbol, SymbolResult> pair in tree)
            {
                SymbolResult result = pair.Value;
                Symbol? owner = result switch
                {
                    OptionResult optionResult => optionResult.Option,
                    ArgumentResult argumentResult => argumentResult.Argument,
                    _ => null
                };

                if (owner is { HasConstraints: true } && IsSpecified(result) && GetCommandResult(result) is { } context)
                {
                    AddActive(owner, result, context, isInnermostContext: true);
                }
            }

            if (active is null && subcommandConflicts is null)
            {
                return false;
            }

            List<HashSet<Symbol>>? reportedConflicts = null;
            bool hadErrors = false;

            if (active is not null)
            {
                for (var i = 0; i < active.Count; i++)
                {
                    hadErrors |= EvaluateOne(active[i]);
                }
            }

            if (subcommandConflicts is not null)
            {
                foreach ((Option option, CommandResult subcommand) in subcommandConflicts)
                {
                    var involved = new List<Symbol> { option, subcommand.Command };
                    if (TryMarkReported(involved))
                    {
                        string message = LocalizationResources.ConstraintSubcommandConflictsWith(
                            Quote(GetDisplayName(tree, subcommand.Command)),
                            Quote(GetDisplayName(tree, option)));
                        tree.AddError(new ParseError(message, GetLatestResult(involved)));
                        hadErrors = true;
                    }
                }
            }

            return hadErrors;

            bool TryMarkReported(List<Symbol> involved)
            {
                var key = new HashSet<Symbol>(involved);
                reportedConflicts ??= new();
                for (var i = 0; i < reportedConflicts.Count; i++)
                {
                    if (reportedConflicts[i].SetEquals(key))
                    {
                        return false;
                    }
                }

                reportedConflicts.Add(key);
                return true;
            }

            static bool IsSubcommand(Symbol symbol) => symbol is Command && symbol.Parents.Any(p => p is Command);

            string QuoteList(List<Symbol> symbols) => string.Join(", ", symbols.Select(s => Quote(GetDisplayName(tree, s))));

            void AddActive(Symbol owner, SymbolResult ownerResult, CommandResult context, bool isInnermostContext)
            {
                foreach (Constraint constraint in owner.Constraints)
                {
                    if ((seen ??= new()).Add(constraint))
                    {
                        (active ??= new()).Add(new ActiveConstraint(constraint, ownerResult, context, isInnermostContext));
                    }
                }
            }

            bool EvaluateOne(ActiveConstraint item)
            {
                Constraint constraint = item.Constraint;
                Symbol owner = constraint.Owner!;

                ThrowIfUnreachable(constraint, item.Context);

                if (!constraint.IsConditionMet(item.OwnerResult))
                {
                    return false;
                }

                IReadOnlyList<Symbol> members = constraint.Symbols;
                var present = new List<Symbol>();
                var missing = new List<Symbol>();
                for (var i = 0; i < members.Count; i++)
                {
                    (IsSpecified(tree, members[i]) ? present : missing).Add(members[i]);
                }

                bool requirementsApply = item.IsInnermostContext || owner is not Command || members.All(m => m is Option { Recursive: true });
                bool ownerSpecified = owner is not Command;
                string? conditionDisplay = constraint.ConditionDisplay;
                string ownerName = Quote(GetDisplayName(tree, owner));

                switch (constraint.Kind)
                {
                    case ConstraintKind.ConflictsWith when present.Count > 0:
                    {
                        if (IsSubcommand(owner))
                        {
                            return ReportConflict(constraint, WithOwner(present), present,
                                LocalizationResources.ConstraintSubcommandConflictsWith(ownerName, QuoteList(present)));
                        }

                        var subcommands = present.Where(IsSubcommand).ToList();
                        var others = subcommands.Count == 0 ? present : present.Where(s => !IsSubcommand(s)).ToList();
                        bool reported = false;

                        if (others.Count > 0)
                        {
                            string message = conditionDisplay is null
                                ? LocalizationResources.ConstraintConflictsWith(ownerName, QuoteList(others))
                                : LocalizationResources.ConstraintConflictsWhen(QuoteList(others), ownerName, conditionDisplay);
                            reported |= ReportConflict(constraint, WithOwner(others), others, message);
                        }

                        if (subcommands.Count > 0)
                        {
                            string message = conditionDisplay is null
                                ? LocalizationResources.ConstraintSubcommandConflictsWith(QuoteList(subcommands), ownerName)
                                : LocalizationResources.ConstraintSubcommandConflictsWhen(QuoteList(subcommands), ownerName, conditionDisplay);
                            reported |= ReportConflict(constraint, WithOwner(subcommands), subcommands, message);
                        }

                        return reported;
                    }

                    case ConstraintKind.Requires when requirementsApply && missing.Count > 0:
                    {
                        string message = conditionDisplay is null
                            ? LocalizationResources.ConstraintRequires(ownerName, QuoteList(missing))
                            : LocalizationResources.ConstraintRequiresWhen(QuoteList(missing), ownerName, conditionDisplay);
                        return ReportMissing(item, present, missing, message);
                    }

                    case ConstraintKind.RequiresAny when requirementsApply && present.Count == 0:
                    {
                        string message = conditionDisplay is null
                            ? LocalizationResources.ConstraintRequiresAny(ownerName, QuoteList(missing))
                            : LocalizationResources.ConstraintRequiresAnyWhen(QuoteList(missing), ownerName, conditionDisplay);
                        return ReportMissing(item, present, missing, message);
                    }

                    case ConstraintKind.Exclusive:
                    {
                        List<Symbol> others = GetOtherSpecifiedSymbols(item);
                        if (others.Count == 0)
                        {
                            return false;
                        }

                        var violation = new ConstraintViolation(constraint, tree, new[] { owner }, Array.Empty<Symbol>(), others);
                        AddError(constraint, violation, LocalizationResources.ConstraintExclusive(ownerName), item.OwnerResult);
                        return true;
                    }

                    case ConstraintKind.MutuallyExclusive or ConstraintKind.ExactlyOne when present.Count > 1:
                        return ReportConflict(constraint, present, present, LocalizationResources.ConstraintMutuallyExclusive(QuoteList(present)));

                    case ConstraintKind.ExactlyOne when requirementsApply && present.Count == 0:
                        return ReportMissing(item, present, missing, LocalizationResources.ConstraintExactlyOneMissing(QuoteList(missing)));

                    case ConstraintKind.AtLeastOne when requirementsApply && present.Count == 0:
                        return ReportMissing(item, present, missing, LocalizationResources.ConstraintAtLeastOneMissing(QuoteList(missing)));

                    case ConstraintKind.AllOrNone when present.Count > 0 && missing.Count > 0:
                        return ReportMissing(item, present, missing, LocalizationResources.ConstraintAllOrNone(QuoteList(present), QuoteList(missing)));
                }

                return false;

                List<Symbol> WithOwner(List<Symbol> symbols)
                {
                    var involved = new List<Symbol>(symbols.Count + 1) { owner };
                    involved.AddRange(symbols);
                    return involved;
                }

                bool ReportConflict(Constraint c, List<Symbol> involved, List<Symbol> conflicting, string defaultMessage)
                {
                    if (!TryMarkReported(involved))
                    {
                        return false;
                    }

                    var specified = new List<Symbol>(involved.Count);
                    if (ownerSpecified && !involved.Contains(owner))
                    {
                        specified.Add(owner);
                    }
                    specified.AddRange(involved.Where(s => s is not Command || tree.ContainsKey(s)));

                    var violation = new ConstraintViolation(c, tree, specified, Array.Empty<Symbol>(), conflicting);
                    AddError(c, violation, defaultMessage, GetLatestResult(involved));
                    return true;
                }

                bool ReportMissing(ActiveConstraint a, List<Symbol> specifiedMembers, List<Symbol> missingMembers, string defaultMessage)
                {
                    var specified = new List<Symbol>(specifiedMembers.Count + 1);
                    if (ownerSpecified)
                    {
                        specified.Add(owner);
                    }
                    specified.AddRange(specifiedMembers);

                    var violation = new ConstraintViolation(a.Constraint, tree, specified, missingMembers, Array.Empty<Symbol>());
                    SymbolResult target = owner is Command ? innermostCommandResult : a.OwnerResult;
                    AddError(a.Constraint, violation, defaultMessage, target);
                    return true;
                }
            }

            void AddError(Constraint constraint, ConstraintViolation violation, string defaultMessage, SymbolResult target)
            {
                string message = constraint.ErrorMessageFactory?.Invoke(violation) ?? constraint.ErrorMessage ?? defaultMessage;
                tree.AddError(new ParseError(message, target));
            }

            SymbolResult GetLatestResult(List<Symbol> symbols)
            {
                SymbolResult? latest = null;
                int latestPosition = int.MinValue;
                for (var i = 0; i < symbols.Count; i++)
                {
                    if (tree.TryGetValue(symbols[i], out SymbolResult? result))
                    {
                        int position = GetPosition(result);
                        if (latest is null || position > latestPosition)
                        {
                            latest = result;
                            latestPosition = position;
                        }
                    }
                }

                return latest ?? innermostCommandResult;
            }

            List<Symbol> GetOtherSpecifiedSymbols(ActiveConstraint item)
            {
                var others = new List<Symbol>();
                Symbol owner = item.Constraint.Owner!;
                foreach (KeyValuePair<Symbol, SymbolResult> pair in tree)
                {
                    if (ReferenceEquals(pair.Key, owner))
                    {
                        continue;
                    }

                    switch (pair.Value)
                    {
                        case OptionResult or ArgumentResult when IsSpecified(pair.Value):
                            others.Add(pair.Key);
                            break;
                        case CommandResult commandResult when !IsAncestorOrSelf(commandResult, item.Context):
                            others.Add(pair.Key);
                            break;
                    }
                }

                return others;
            }
        }

        private static bool AnyConstraintsInScope(SymbolResultTree tree, CommandResult innermostCommandResult)
        {
            bool innermost = true;
            for (CommandResult? commandResult = innermostCommandResult; commandResult is not null; commandResult = commandResult.Parent as CommandResult)
            {
                Command command = commandResult.Command;

                if (command.HasConstraints || command.OptionsConflictWithSubcommands)
                {
                    return true;
                }

                if (innermost && command.HasSubcommands)
                {
                    foreach (Command subcommand in command.Subcommands)
                    {
                        if (subcommand.HasConstraints)
                        {
                            return true;
                        }
                    }
                }

                if (command.HasOptions)
                {
                    foreach (Option option in command.Options)
                    {
                        if (option.HasConstraints && (innermost || option.Recursive))
                        {
                            return true;
                        }
                    }
                }

                innermost = false;
            }

            foreach (KeyValuePair<Symbol, SymbolResult> pair in tree)
            {
                if (pair.Key.HasConstraints)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Gets the option and subcommand names and aliases that completions should leave out because using them would violate a visible constraint.
        /// </summary>
        /// <returns><see langword="null"/> if nothing is excluded.</returns>
        internal static HashSet<string>? GetCompletionExclusions(SymbolResultTree tree, CommandResult innermostCommandResult, out bool excludeAll)
        {
            excludeAll = false;
            HashSet<Option>? blocked = null;
            HashSet<Command>? blockedCommands = null;

            if (!AnyConstraintsInScope(tree, innermostCommandResult))
            {
                return null;
            }

            var specified = new HashSet<Symbol>();
            foreach (KeyValuePair<Symbol, SymbolResult> pair in tree)
            {
                if (pair.Value is OptionResult or ArgumentResult && IsSpecified(pair.Value))
                {
                    specified.Add(pair.Key);
                }
            }

            var candidates = new List<Option>();
            bool innermost = true;
            for (CommandResult? commandResult = innermostCommandResult; commandResult is not null; commandResult = commandResult.Parent as CommandResult)
            {
                Command command = commandResult.Command;

                if (command.HasConstraints)
                {
                    foreach (Constraint constraint in command.Constraints)
                    {
                        ApplyActive(constraint, commandResult);
                    }
                }

                if (command.HasOptions)
                {
                    bool bulk = !innermost && command.OptionsConflictWithSubcommands;
                    foreach (Option option in command.Options)
                    {
                        if (bulk && option.Recursive && option.ConflictsWithSubcommandsOf(command))
                        {
                            (blocked ??= new()).Add(option);
                        }
                        else if (innermost || option.Recursive)
                        {
                            candidates.Add(option);
                        }

                        if (innermost && option.ConflictsWithSubcommandsOf(command) && specified.Contains(option) && command.HasSubcommands)
                        {
                            (blockedCommands ??= new()).UnionWith(command.Subcommands);
                        }
                    }
                }

                innermost = false;
            }

            if (innermostCommandResult.Command.HasSubcommands)
            {
                foreach (Command subcommand in innermostCommandResult.Command.Subcommands)
                {
                    if (!subcommand.HasConstraints)
                    {
                        continue;
                    }

                    foreach (Constraint constraint in subcommand.Constraints)
                    {
                        if (!constraint.Hidden && constraint.Kind == ConstraintKind.ConflictsWith && constraint.Symbols.Any(specified.Contains))
                        {
                            (blockedCommands ??= new()).Add(subcommand);
                        }
                    }
                }
            }

            foreach (Symbol symbol in specified)
            {
                if (symbol.HasConstraints && tree.TryGetValue(symbol, out SymbolResult? ownerResult))
                {
                    foreach (Constraint constraint in symbol.Constraints)
                    {
                        if (constraint.Kind == ConstraintKind.Exclusive && !constraint.Hidden && constraint.IsConditionMet(ownerResult))
                        {
                            excludeAll = true;
                            return null;
                        }

                        ApplyActive(constraint, ownerResult);
                    }
                }
            }

            foreach (Option candidate in candidates)
            {
                if (!candidate.HasConstraints || specified.Contains(candidate))
                {
                    continue;
                }

                foreach (Constraint constraint in candidate.Constraints)
                {
                    if (constraint.Hidden || constraint.ConditionDisplay is not null)
                    {
                        continue;
                    }

                    bool conflicts = constraint.Kind switch
                    {
                        ConstraintKind.ConflictsWith => constraint.Symbols.Any(s => specified.Contains(s) || (s is Command && tree.ContainsKey(s))),
                        ConstraintKind.Exclusive => specified.Count > 0,
                        _ => false
                    };

                    if (conflicts)
                    {
                        (blocked ??= new()).Add(candidate);
                    }
                }
            }

            if (blocked is null && blockedCommands is null)
            {
                return null;
            }

            var names = new HashSet<string>(StringComparer.Ordinal);
            if (blocked is not null)
            {
                foreach (Option option in blocked)
                {
                    names.Add(option.Name);
                    names.UnionWith(option.Aliases);
                    if (option is Flag flag)
                    {
                        names.UnionWith(flag.NegatedAliases);
                    }
                }
            }

            if (blockedCommands is not null)
            {
                foreach (Command command in blockedCommands)
                {
                    if (command.Parents.Contains(innermostCommandResult.Command))
                    {
                        names.Add(command.Name);
                        names.UnionWith(command.Aliases);
                    }
                }
            }

            return names;

            void ApplyActive(Constraint constraint, SymbolResult ownerResult)
            {
                if (constraint.Hidden || !constraint.IsConditionMet(ownerResult))
                {
                    return;
                }

                switch (constraint.Kind)
                {
                    case ConstraintKind.ConflictsWith:
                        Block(constraint.Symbols);
                        break;

                    case ConstraintKind.MutuallyExclusive or ConstraintKind.ExactlyOne when constraint.Symbols.Any(specified.Contains):
                        Block(constraint.Symbols.Where(s => !specified.Contains(s)));
                        break;
                }
            }

            void Block(IEnumerable<Symbol> symbols)
            {
                foreach (Symbol symbol in symbols)
                {
                    if (symbol is Option option)
                    {
                        (blocked ??= new()).Add(option);
                    }
                    else if (symbol is Command command)
                    {
                        (blockedCommands ??= new()).Add(command);
                    }
                }
            }
        }

        private static bool IsAncestorOrSelf(CommandResult candidate, CommandResult commandResult)
        {
            for (CommandResult? current = commandResult; current is not null; current = current.Parent as CommandResult)
            {
                if (ReferenceEquals(current, candidate))
                {
                    return true;
                }
            }

            return false;
        }

        private static int GetPosition(SymbolResult result) => result switch
        {
            OptionResult { IdentifierToken: { } token } => token.Position,
            ArgumentResult { Tokens.Count: > 0 } argumentResult => argumentResult.Tokens[0].Position,
            CommandResult commandResult => commandResult.IdentifierToken.Position,
            _ => int.MinValue
        };

        private static CommandResult? GetCommandResult(SymbolResult result)
        {
            SymbolResult? current = result.Parent;
            while (current is not null and not CommandResult)
            {
                current = current.Parent;
            }

            return current as CommandResult;
        }

        private static string Quote(string value) => $"'{value}'";

        private static void ThrowIfUnreachable(Constraint constraint, CommandResult context)
        {
            var path = new List<Command>();
            for (CommandResult? current = context; current is not null; current = current.Parent as CommandResult)
            {
                path.Add(current.Command);
            }

            if (FindUnreachable(constraint, path, context.Command) is { } unreachable)
            {
                throw new InvalidOperationException(FormatUnreachable(constraint, unreachable, path));
            }
        }

        /// <summary>
        /// Checks every constraint in the command tree and throws if any constraint references a symbol that cannot be reached.
        /// </summary>
        internal static void ValidateTree(Command root)
        {
            var problems = new List<string>();
            var visited = new HashSet<Command>();
            var path = new List<Command>();
            Visit(root);

            if (problems.Count > 0)
            {
                throw new InvalidOperationException(string.Join(Environment.NewLine, problems));
            }

            void Visit(Command command)
            {
                path.Insert(0, command);

                if (visited.Add(command))
                {
                    Check(command);

                    if (command.HasOptions)
                    {
                        foreach (Option option in command.Options)
                        {
                            Check(option);
                        }
                    }

                    if (command.HasArguments)
                    {
                        foreach (Argument argument in command.Arguments)
                        {
                            Check(argument);
                        }
                    }

                    if (command.HasSubcommands)
                    {
                        foreach (Command subcommand in command.Subcommands)
                        {
                            Visit(subcommand);
                        }
                    }
                }

                path.RemoveAt(0);

                void Check(Symbol owner)
                {
                    if (!owner.HasConstraints)
                    {
                        return;
                    }

                    foreach (Constraint constraint in owner.Constraints)
                    {
                        if (FindUnreachable(constraint, path, command) is { } unreachable)
                        {
                            problems.Add(FormatUnreachable(constraint, unreachable, path));
                        }
                    }
                }
            }
        }

        private static Symbol? FindUnreachable(Constraint constraint, List<Command> pathToRoot, Command context)
        {
            IReadOnlyList<Symbol> symbols = constraint.Symbols;
            for (var i = 0; i < symbols.Count; i++)
            {
                if (!IsReachable(symbols[i], pathToRoot, context))
                {
                    return symbols[i];
                }
            }

            return null;
        }

        private static bool IsReachable(Symbol symbol, List<Command> pathToRoot, Command context)
        {
            foreach (Symbol parent in symbol.Parents)
            {
                if (parent is Command parentCommand &&
                    (pathToRoot.Contains(parentCommand) || IsDescendantOf(parentCommand, context)))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsDescendantOf(Command command, Command ancestor)
        {
            var visited = new HashSet<Symbol>();
            var queue = new Queue<Symbol>();
            queue.Enqueue(command);

            while (queue.Count > 0)
            {
                Symbol current = queue.Dequeue();
                if (ReferenceEquals(current, ancestor))
                {
                    return true;
                }

                if (visited.Add(current))
                {
                    foreach (Symbol parent in current.Parents)
                    {
                        queue.Enqueue(parent);
                    }
                }
            }

            return false;
        }

        private static string FormatUnreachable(Constraint constraint, Symbol unreachable, List<Command> pathToRoot)
        {
            string commandPath = string.Join(" ", Enumerable.Reverse(pathToRoot).Select(c => c.Name));
            return $"The {constraint.Kind} constraint on '{constraint.Owner!.Name}' references '{unreachable.Name}', which is not available from the command '{commandPath}'.";
        }

        private readonly struct ActiveConstraint
        {
            public ActiveConstraint(Constraint constraint, SymbolResult ownerResult, CommandResult context, bool isInnermostContext)
            {
                Constraint = constraint;
                OwnerResult = ownerResult;
                Context = context;
                IsInnermostContext = isInnermostContext;
            }

            public Constraint Constraint { get; }
            public SymbolResult OwnerResult { get; }
            public CommandResult Context { get; }
            public bool IsInnermostContext { get; }
        }
    }
}
