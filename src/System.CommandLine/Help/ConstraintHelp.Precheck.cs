// Copyright (c) .NET Foundation and contributors. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace System.CommandLine.Help
{
    internal static partial class ConstraintHelp
    {
        // Uses internal members so that it does not allocate. It may return true when every constraint found is hidden.
        private static partial bool MayHaveApplicableConstraints(Command command)
        {
            if (command.HasConstraints || command.OptionsConflictWithSubcommands)
            {
                return true;
            }

            if (command.HasSubcommands)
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
                    if (option.HasConstraints)
                    {
                        return true;
                    }
                }
            }

            if (command.HasArguments)
            {
                foreach (Argument argument in command.Arguments)
                {
                    if (argument.HasConstraints)
                    {
                        return true;
                    }
                }
            }

            return AncestorsHaveRecursiveConstraints(command, depth: 0);

            static bool AncestorsHaveRecursiveConstraints(Symbol symbol, int depth)
            {
                // Guard against cycles in a malformed tree; the full walk handles them.
                if (depth > 64)
                {
                    return true;
                }

                for (SymbolNode? node = symbol.FirstParent; node is not null; node = node.Next)
                {
                    if (node.Symbol is not Command parent)
                    {
                        continue;
                    }

                    if (parent.HasOptions)
                    {
                        foreach (Option option in parent.Options)
                        {
                            if (option.Recursive && option.HasConstraints)
                            {
                                return true;
                            }
                        }
                    }

                    if (AncestorsHaveRecursiveConstraints(parent, depth + 1))
                    {
                        return true;
                    }
                }

                return false;
            }
        }
    }
}
