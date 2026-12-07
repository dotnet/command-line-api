// Copyright (c) .NET Foundation and contributors. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace System.CommandLine
{
    /// <summary>
    /// A constraint owned by an option or argument whose value type is <typeparamref name="T"/>.
    /// </summary>
    /// <typeparam name="T">The value type of the owner.</typeparam>
    public sealed class Constraint<T> : Constraint
    {
        internal Constraint(ConstraintKind kind, Symbol[] symbols) : base(kind, symbols)
        {
        }

        /// <summary>
        /// Applies the constraint only when the owner's value equals <paramref name="value"/>.
        /// </summary>
        /// <param name="value">The value that activates the constraint.</param>
        /// <returns>This constraint.</returns>
        public Constraint<T> When(T value)
        {
            base.When(value);
            return this;
        }

        /// <summary>
        /// Applies the constraint only when <paramref name="predicate"/> returns <see langword="true"/> for the owner's value.
        /// </summary>
        /// <param name="predicate">The condition on the owner's value.</param>
        /// <param name="display">Text that describes the condition in help and error messages.</param>
        /// <returns>This constraint.</returns>
        public Constraint<T> When(Func<T, bool> predicate, string display)
        {
            base.When(predicate, display);
            return this;
        }
    }
}
