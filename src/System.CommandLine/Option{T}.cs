// Copyright (c) .NET Foundation and contributors. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.CommandLine.Parsing;

namespace System.CommandLine
{
    /// <inheritdoc cref="Option" />
    /// <typeparam name="T">The <see cref="System.Type"/> that the option's arguments are expected to be parsed as.</typeparam>
    public class Option<T> : Option
    {
        internal readonly Argument<T> _argument;

        /// <summary>
        /// Initializes a new instance of the <see cref="Option"/> class.
        /// </summary>
        /// <param name="name">The name of the option. This is used during parsing and is displayed in help.</param>
        /// <param name="aliases">Optional aliases by which the option can be specified on the command line.</param>
        public Option(string name, params string[] aliases) 
            : this(name, aliases, new Argument<T>(name))
        {
        }

        private protected Option(string name, string[] aliases, Argument<T> argument)
            : base(name, aliases)
        {
            argument.AddParent(this);
            _argument = argument;
        }

        /// <inheritdoc cref="Argument{T}.DefaultValueFactory" />
        public virtual Func<ArgumentResult, T>? DefaultValueFactory
        {
            get => _argument.DefaultValueFactory;
            set => _argument.DefaultValueFactory = value;
        }

        /// <inheritdoc cref="Argument{T}.CustomParser" />
        public virtual Func<ArgumentResult, T?>? CustomParser
        {
            get => _argument.CustomParser;
            set => _argument.CustomParser = value;
        }
        
        internal sealed override Argument Argument => _argument;

        /// <inheritdoc />
        public override Type ValueType => _argument.ValueType;

        /// <summary>
        /// Adds a constraint stating that none of <paramref name="symbols"/> can be used together with this option.
        /// </summary>
        /// <param name="symbols">The options, arguments, or commands that conflict with this option.</param>
        /// <returns>The added constraint, which supports a typed value condition.</returns>
        public new Constraint<T> ConflictsWith(params Symbol[] symbols) => AddConstraint(new Constraint<T>(ConstraintKind.ConflictsWith, symbols));

        /// <summary>
        /// Adds a constraint stating that all of <paramref name="symbols"/> are required when this option is specified.
        /// </summary>
        /// <param name="symbols">The options or arguments that are required.</param>
        /// <returns>The added constraint, which supports a typed value condition.</returns>
        public new Constraint<T> Requires(params Symbol[] symbols) => AddConstraint(new Constraint<T>(ConstraintKind.Requires, symbols));

        /// <summary>
        /// Adds a constraint stating that at least one of <paramref name="symbols"/> is required when this option is specified.
        /// </summary>
        /// <param name="symbols">The options or arguments of which at least one is required.</param>
        /// <returns>The added constraint, which supports a typed value condition.</returns>
        public new Constraint<T> RequiresAny(params Symbol[] symbols) => AddConstraint(new Constraint<T>(ConstraintKind.RequiresAny, symbols));

        /// <summary>
        /// Configures the option to accept only the specified values, and to suggest them as command line completions.
        /// </summary>
        /// <param name="values">The values that are allowed for the option.</param>
        public Option<T> AcceptOnlyFromAmong(params string[] values)
        {
            _argument.AcceptOnlyFromAmong(values);
            return this;
        }

        /// <summary>
        /// Configures the option to accept only the specified values using the specified comparer, and to suggest them as command line completions.
        /// </summary>
        /// <param name="comparer">The comparer used to match argument values against the allowed values.</param>
        /// <param name="values">The values that are allowed for the option.</param>
        public Option<T> AcceptOnlyFromAmong(StringComparer comparer, params string[] values)
        {
            _argument.AcceptOnlyFromAmong(comparer, values);
            return this;
        }

        /// <summary>
        /// Configures the option to accept only values representing legal file paths.
        /// </summary>
        public Option<T> AcceptLegalFilePathsOnly()
        {
            _argument.AcceptLegalFilePathsOnly();
            return this;
        }

        /// <summary>
        /// Configures the option to accept only values representing legal file names.
        /// </summary>
        /// <remarks>A parse error will result, for example, if file path separators are found in the parsed value.</remarks>
        public Option<T> AcceptLegalFileNamesOnly()
        {
            _argument.AcceptLegalFileNamesOnly();
            return this;
        }
    }
}