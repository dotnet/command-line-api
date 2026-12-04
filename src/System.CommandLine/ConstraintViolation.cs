// Copyright (c) .NET Foundation and contributors. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Generic;
using System.CommandLine.Parsing;

namespace System.CommandLine
{
    /// <summary>
    /// Describes a violated <see cref="System.CommandLine.Constraint"/>. It is passed to <see cref="Constraint.ErrorMessageFactory"/>.
    /// </summary>
    public sealed class ConstraintViolation
    {
        private readonly SymbolResultTree _tree;

        internal ConstraintViolation(
            Constraint constraint,
            SymbolResultTree tree,
            IReadOnlyList<Symbol> specifiedSymbols,
            IReadOnlyList<Symbol> missingSymbols,
            IReadOnlyList<Symbol> conflictingSymbols)
        {
            Constraint = constraint;
            _tree = tree;
            SpecifiedSymbols = specifiedSymbols;
            MissingSymbols = missingSymbols;
            ConflictingSymbols = conflictingSymbols;
        }

        /// <summary>
        /// Gets the violated constraint.
        /// </summary>
        public Constraint Constraint { get; }

        /// <summary>
        /// Gets the owner and referenced symbols that the user specified.
        /// </summary>
        public IReadOnlyList<Symbol> SpecifiedSymbols { get; }

        /// <summary>
        /// Gets the required symbols that the user did not specify.
        /// </summary>
        public IReadOnlyList<Symbol> MissingSymbols { get; }

        /// <summary>
        /// Gets the specified symbols that cannot be used together.
        /// </summary>
        public IReadOnlyList<Symbol> ConflictingSymbols { get; }

        /// <summary>
        /// Gets the text the user typed for <paramref name="symbol"/>, for example <c>-v</c> or <c>--no-color</c>.
        /// For a symbol that was not specified, gets its name. Arguments are shown as <c>&lt;name&gt;</c>.
        /// </summary>
        /// <param name="symbol">An option, argument, or command.</param>
        public string GetTypedAlias(Symbol symbol) => ConstraintEvaluator.GetDisplayName(_tree, symbol);
    }
}
