// Copyright (c) .NET Foundation and contributors. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.CommandLine.Parsing;

namespace System.CommandLine
{
    /// <summary>
    /// An option that is true when present and false when absent, and accepts no argument values.
    /// </summary>
    /// <remarks>
    /// Repeated occurrences have the same value as a single occurrence.
    /// Attached values, such as <c>--flag=false</c>, are not accepted.
    /// </remarks>
    public sealed class Flag : Option<bool>
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="Flag"/> class.
        /// </summary>
        /// <param name="name">The name used during parsing and displayed in help.</param>
        /// <param name="aliases">Optional aliases for the flag.</param>
        public Flag(string name, params string[] aliases) : base(name, aliases)
        {
            base.Arity = ArgumentArity.Zero;
            CompletionSources.Clear();
        }

        /// <summary>
        /// Gets or sets the arity, which must be zero.
        /// </summary>
        /// <exception cref="ArgumentException">The assigned arity is not zero.</exception>
        public override ArgumentArity Arity
        {
            get => base.Arity;
            set
            {
                if (value.MinimumNumberOfValues != 0 || value.MaximumNumberOfValues != 0)
                {
                    throw new ArgumentException("A flag must have zero arity.", nameof(value));
                }

                base.Arity = ArgumentArity.Zero;
            }
        }

        /// <summary>
        /// Gets the default factory, which returns false. Only a null assignment is accepted to restore the default.
        /// </summary>
        /// <exception cref="ArgumentException">A non-null factory is assigned.</exception>
        public override Func<ArgumentResult, bool>? DefaultValueFactory
        {
            get => base.DefaultValueFactory;
            set
            {
                if (value is not null)
                {
                    throw new ArgumentException("A flag cannot have a custom default value factory.", nameof(value));
                }

                base.DefaultValueFactory = null;
            }
        }

        /// <summary>
        /// Gets or sets the custom parser, which must be null.
        /// </summary>
        /// <exception cref="ArgumentException">A non-null parser is assigned.</exception>
        public override Func<ArgumentResult, bool>? CustomParser
        {
            get => base.CustomParser;
            set
            {
                if (value is not null)
                {
                    throw new ArgumentException("A flag cannot have a custom parser.", nameof(value));
                }

                base.CustomParser = null;
            }
        }
    }
}
