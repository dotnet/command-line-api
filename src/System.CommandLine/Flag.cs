// Copyright (c) .NET Foundation and contributors. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections;
using System.Collections.Generic;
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
        private NegatedAliasCollection? _negatedAliases;
        private readonly Func<ArgumentResult, bool> _defaultValueFactory;
        private bool _defaultValue;

        /// <summary>
        /// Initializes a new instance of the <see cref="Flag"/> class.
        /// </summary>
        /// <param name="name">The name used during parsing and displayed in help.</param>
        /// <param name="aliases">Optional aliases for the flag.</param>
        public Flag(string name, params string[] aliases) : base(name, aliases)
        {
            _defaultValueFactory = _ => _defaultValue;
            base.Arity = ArgumentArity.Zero;
            base.DefaultValueFactory = _defaultValueFactory;
            Argument.SuppressDefaultCompletionSources();
        }

        /// <summary>
        /// Gets the aliases that specify <see langword="false"/> for this flag.
        /// </summary>
        public ICollection<string> NegatedAliases => _negatedAliases ??= new(this);

        /// <summary>
        /// Adds a negated alias using <c>--no-</c> followed by <see cref="Symbol.Name"/> without leading dashes or slashes.
        /// </summary>
        /// <returns>This flag.</returns>
        /// <exception cref="InvalidOperationException">The name contains only dashes or slashes.</exception>
        /// <exception cref="ArgumentException">The generated alias is already a positive alias.</exception>
        public Flag AddNegatedAlias()
        {
            string name = Name.TrimStart('-', '/');
            if (name.Length == 0)
            {
                throw new InvalidOperationException("A flag name must contain more than a prefix to generate a negated alias.");
            }

            NegatedAliases.Add($"--no-{name}");
            return this;
        }

        /// <summary>
        /// Gets or sets the value used when neither the flag nor a negated alias is specified.
        /// </summary>
        public bool DefaultValue
        {
            get => _defaultValue;
            set => _defaultValue = value;
        }

        internal bool GetValueForAlias(string alias) => _negatedAliases is null || !_negatedAliases.Contains(alias);

        internal override bool IsFlag => true;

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
        /// Gets the default factory. Only a null assignment is accepted to restore the configured <see cref="DefaultValue"/>.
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

                base.DefaultValueFactory = _defaultValueFactory;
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

        private sealed class NegatedAliasCollection : ICollection<string>
        {
            private readonly Flag _flag;
            private readonly HashSet<string> _aliases = new(StringComparer.Ordinal);

            internal NegatedAliasCollection(Flag flag) => _flag = flag;

            public int Count => _aliases.Count;

            public bool IsReadOnly => false;

            public void Add(string item)
            {
                Symbol.ThrowIfEmptyOrWithWhitespaces(item, nameof(item));

                if (_aliases.Contains(item))
                {
                    return;
                }

                if (item == _flag.Name || _flag.Aliases.Contains(item))
                {
                    throw new ArgumentException($"Alias '{item}' is already used by this flag.", nameof(item));
                }

                _aliases.Add(item);
                _flag.Aliases.Add(item);
            }

            public void Clear()
            {
                foreach (string alias in _aliases)
                {
                    _flag.Aliases.Remove(alias);
                }

                _aliases.Clear();
            }

            public bool Contains(string item) => _aliases.Contains(item);

            public void CopyTo(string[] array, int arrayIndex) => _aliases.CopyTo(array, arrayIndex);

            public bool Remove(string item)
            {
                if (_aliases.Remove(item))
                {
                    _flag.Aliases.Remove(item);
                    return true;
                }

                return false;
            }

            public IEnumerator<string> GetEnumerator() => _aliases.GetEnumerator();

            IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
        }
    }
}
