// Copyright (c) .NET Foundation and contributors. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Generic;
using System.Linq;

namespace System.CommandLine.Help
{
    internal static partial class ConstraintHelp
    {
        /// <summary>
        /// Gets the visible constraints that apply when <paramref name="command"/> is the command being used.
        /// </summary>
        internal static List<Constraint> GetApplicableConstraints(Command command)
        {
            if (!MayHaveApplicableConstraints(command))
            {
                return new List<Constraint>(0);
            }

            var constraints = new List<Constraint>();
            var seen = new HashSet<Constraint>();

            Add(command);

            foreach (Option option in command.Options)
            {
                Add(option);
            }

            foreach (Argument argument in command.Arguments)
            {
                Add(argument);
            }

            var visited = new HashSet<Command> { command };
            var pending = new Queue<Command>(command.Parents.OfType<Command>());
            while (pending.Count > 0)
            {
                Command ancestor = pending.Dequeue();
                if (!visited.Add(ancestor))
                {
                    continue;
                }

                foreach (Option option in ancestor.Options)
                {
                    if (option.Recursive)
                    {
                        Add(option);
                    }
                }

                foreach (Command parent in ancestor.Parents.OfType<Command>())
                {
                    pending.Enqueue(parent);
                }
            }

            return constraints;

            void Add(Symbol owner)
            {
                if (owner.Hidden || owner.Constraints.Count == 0)
                {
                    return;
                }

                foreach (Constraint constraint in owner.Constraints)
                {
                    if (!constraint.Hidden && !constraint.Symbols.Any(s => s.Hidden) && seen.Add(constraint))
                    {
                        constraints.Add(constraint);
                    }
                }
            }
        }

        // Returns false only when no constraint can apply, so that help for apps without constraints does no extra work.
        private static partial bool MayHaveApplicableConstraints(Command command);

        internal static IEnumerable<string> GetSynopses(Command command)
        {
            foreach (Constraint constraint in GetApplicableConstraints(command))
            {
                if (GetSynopsis(constraint) is { } synopsis)
                {
                    yield return synopsis;
                }
            }
        }

        private static string? GetSynopsis(Constraint constraint)
        {
            Symbol owner = constraint.Owner!;
            string? ownerPart = owner is Command ? null : GetOwnerFragment(constraint);
            IReadOnlyList<Symbol> symbols = constraint.Symbols;

            string? body = constraint.Kind switch
            {
                ConstraintKind.Requires => string.Join(" ", symbols.Select(GetFragment)),
                ConstraintKind.RequiresAny => $"({Alternatives(symbols)})",
                ConstraintKind.ExactlyOne => $"({Alternatives(symbols)})",
                ConstraintKind.MutuallyExclusive => $"[{Alternatives(symbols)}]",
                ConstraintKind.AtLeastOne => $"({Alternatives(symbols)})...",
                ConstraintKind.AllOrNone => $"[{string.Join(" ", symbols.Select(GetFragment))}]",
                ConstraintKind.Exclusive => string.Empty,
                _ => null
            };

            if (body is null)
            {
                return null;
            }

            return string.Join(" ", new[] { ownerPart, body }.Where(p => !string.IsNullOrEmpty(p)));

            static string Alternatives(IReadOnlyList<Symbol> symbols) => string.Join(" | ", symbols.Select(GetFragment));
        }

        private static string GetOwnerFragment(Constraint constraint)
        {
            Symbol owner = constraint.Owner!;

            if (constraint.ConditionDisplay is not { } condition)
            {
                return GetFragment(owner);
            }

            return owner is Option ? $"{owner.Name} {condition}" : condition;
        }

        private static string GetFragment(Symbol symbol)
        {
            if (symbol is Option option)
            {
                string label = HelpBuilder.Default.GetArgumentUsageLabel(option);
                return string.IsNullOrWhiteSpace(label) ? option.Name : $"{option.Name} {label}";
            }

            return GetName(symbol);
        }

        private static string GetName(Symbol symbol) => symbol switch
        {
            Argument argument => $"<{argument.Name}>",
            _ => symbol.Name
        };

        private static string NameList(IEnumerable<Symbol> symbols) => string.Join(", ", symbols.Select(GetName));

        internal static string GetDescription(Symbol symbol, Command command)
        {
            if (!MayHaveApplicableConstraints(command))
            {
                return string.Empty;
            }

            List<string>? sentences = null;

            foreach (Constraint constraint in GetApplicableConstraints(command))
            {
                if (GetSentence(constraint, symbol) is { } sentence)
                {
                    (sentences ??= new()).Add(sentence);
                }
            }

            return sentences is null ? string.Empty : string.Join(" ", sentences);
        }

        private static string? GetSentence(Constraint constraint, Symbol symbol)
        {
            Symbol owner = constraint.Owner!;
            IReadOnlyList<Symbol> members = constraint.Symbols;
            bool isOwner = ReferenceEquals(owner, symbol);
            bool isMember = members.Contains(symbol);

            if (!isOwner && !isMember)
            {
                return null;
            }

            string? condition = constraint.ConditionDisplay;
            string ownerName = GetName(owner);

            switch (constraint.Kind)
            {
                case ConstraintKind.ConflictsWith when isOwner:
                    return condition is null
                        ? LocalizationResources.HelpConstraintConflictsWith(NameList(members))
                        : LocalizationResources.HelpConstraintConflictsWithWhen(NameList(members), condition);

                case ConstraintKind.ConflictsWith:
                    return condition is null
                        ? LocalizationResources.HelpConstraintConflictsWith(ownerName)
                        : LocalizationResources.HelpConstraintConflictsWithWhen(ownerName, condition);

                case ConstraintKind.Requires when isOwner:
                    return condition is null
                        ? LocalizationResources.HelpConstraintRequires(NameList(members))
                        : LocalizationResources.HelpConstraintRequiresWhen(NameList(members), condition);

                case ConstraintKind.Requires:
                    return condition is null
                        ? LocalizationResources.HelpConstraintRequiredBy(ownerName)
                        : LocalizationResources.HelpConstraintRequiredByWhen(ownerName, condition);

                case ConstraintKind.RequiresAny when isOwner:
                    return condition is null
                        ? LocalizationResources.HelpConstraintRequiresAny(NameList(members))
                        : LocalizationResources.HelpConstraintRequiresAnyWhen(NameList(members), condition);

                case ConstraintKind.RequiresAny:
                    return condition is null
                        ? LocalizationResources.HelpConstraintOneOfRequiredBy(NameList(members), ownerName)
                        : LocalizationResources.HelpConstraintOneOfRequiredByWhen(NameList(members), ownerName, condition);

                case ConstraintKind.Exclusive:
                    return LocalizationResources.HelpConstraintExclusive();
            }

            string group = constraint.Kind switch
            {
                ConstraintKind.MutuallyExclusive => LocalizationResources.HelpConstraintMutuallyExclusive(NameList(members)),
                ConstraintKind.ExactlyOne => LocalizationResources.HelpConstraintExactlyOne(NameList(members)),
                ConstraintKind.AtLeastOne => LocalizationResources.HelpConstraintAtLeastOne(NameList(members)),
                _ => LocalizationResources.HelpConstraintAllOrNone(NameList(members)),
            };

            if (owner is Command)
            {
                return group;
            }

            string trigger = condition is null ? ownerName : $"{ownerName} {condition}";
            return LocalizationResources.HelpConstraintWhenUsed(trigger, group);
        }
    }
}
