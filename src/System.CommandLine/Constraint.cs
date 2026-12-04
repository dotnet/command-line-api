// Copyright (c) .NET Foundation and contributors. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Generic;
using System.CommandLine.Parsing;

namespace System.CommandLine
{
    /// <summary>
    /// Describes a relationship between symbols that is checked when its owner is active in a parse.
    /// </summary>
    /// <remarks>
    /// An option or argument owner is active when the user specifies it. A command owner is active when the command is
    /// part of the parsed command chain. A symbol counts as specified only when it is given explicitly on the command line.
    /// Default values do not count.
    /// </remarks>
    public class Constraint
    {
        private readonly Symbol[] _symbols;
        private Func<SymbolResult, bool>? _condition;
        private Type? _conditionType;

        private protected Constraint(ConstraintKind kind, Symbol[] symbols)
        {
            Kind = kind;
            _symbols = ValidateSymbols(kind, symbols);
        }

        /// <summary>
        /// Gets the kind of relationship that this constraint describes.
        /// </summary>
        public ConstraintKind Kind { get; }

        /// <summary>
        /// Gets the symbol that owns this constraint, or <see langword="null"/> if it has not been added to a symbol.
        /// </summary>
        public Symbol? Owner { get; private set; }

        /// <summary>
        /// Gets the symbols referenced by this constraint.
        /// </summary>
        public IReadOnlyList<Symbol> Symbols => _symbols;

        /// <summary>
        /// Gets or sets a value indicating whether the constraint is left out of help and completions.
        /// </summary>
        public bool Hidden { get; set; }

        /// <summary>
        /// Gets or sets a custom error message that replaces the default message when the constraint is violated.
        /// </summary>
        public string? ErrorMessage { get; set; }

        /// <summary>
        /// Gets or sets a function that creates the error message when the constraint is violated.
        /// It takes precedence over <see cref="ErrorMessage"/>.
        /// </summary>
        public Func<ConstraintViolation, string>? ErrorMessageFactory { get; set; }

        /// <summary>
        /// Gets the text that describes the value condition set by a <c>When</c> method, or <see langword="null"/> if the constraint has no condition.
        /// </summary>
        public string? ConditionDisplay { get; private set; }

        internal bool HasCondition => _condition is not null;

        /// <summary>
        /// Creates a constraint stating that none of the specified symbols can be used when the owner is active.
        /// </summary>
        /// <param name="symbols">The options, arguments, or commands that conflict with the owner.</param>
        public static Constraint ConflictsWith(params Symbol[] symbols) => new(ConstraintKind.ConflictsWith, symbols);

        /// <summary>
        /// Creates a constraint stating that all of the specified symbols are required when the owner is active.
        /// </summary>
        /// <param name="symbols">The options or arguments that are required.</param>
        public static Constraint Requires(params Symbol[] symbols) => new(ConstraintKind.Requires, symbols);

        /// <summary>
        /// Creates a constraint stating that at least one of the specified symbols is required when the owner is active.
        /// </summary>
        /// <param name="symbols">The options or arguments of which at least one is required.</param>
        public static Constraint RequiresAny(params Symbol[] symbols) => new(ConstraintKind.RequiresAny, symbols);

        /// <summary>
        /// Creates a constraint stating that the owner must be the only option or argument specified.
        /// </summary>
        public static Constraint Exclusive() => new(ConstraintKind.Exclusive, Array.Empty<Symbol>());

        /// <summary>
        /// Creates a constraint stating that at most one of the specified symbols can be used.
        /// </summary>
        /// <param name="symbols">Two or more options or arguments.</param>
        public static Constraint MutuallyExclusive(params Symbol[] symbols) => new(ConstraintKind.MutuallyExclusive, symbols);

        /// <summary>
        /// Creates a constraint stating that exactly one of the specified symbols must be used.
        /// </summary>
        /// <param name="symbols">Two or more options or arguments.</param>
        public static Constraint ExactlyOne(params Symbol[] symbols) => new(ConstraintKind.ExactlyOne, symbols);

        /// <summary>
        /// Creates a constraint stating that at least one of the specified symbols must be used.
        /// </summary>
        /// <param name="symbols">Two or more options or arguments.</param>
        public static Constraint AtLeastOne(params Symbol[] symbols) => new(ConstraintKind.AtLeastOne, symbols);

        /// <summary>
        /// Creates a constraint stating that either all or none of the specified symbols must be used.
        /// </summary>
        /// <param name="symbols">Two or more options or arguments.</param>
        public static Constraint AllOrNone(params Symbol[] symbols) => new(ConstraintKind.AllOrNone, symbols);

        /// <summary>
        /// Applies the constraint only when the owner's value equals <paramref name="value"/>.
        /// </summary>
        /// <typeparam name="T">The value type of the owner. It must match the owner's value type.</typeparam>
        /// <param name="value">The value that activates the constraint.</param>
        /// <returns>This constraint.</returns>
        public Constraint When<T>(T value)
        {
            SetCondition<T>(v => EqualityComparer<T>.Default.Equals(v, value), FormatValue(value));
            return this;
        }

        /// <summary>
        /// Applies the constraint only when <paramref name="predicate"/> returns <see langword="true"/> for the owner's value.
        /// </summary>
        /// <typeparam name="T">The value type of the owner. It must match the owner's value type.</typeparam>
        /// <param name="predicate">The condition on the owner's value.</param>
        /// <param name="display">Text that describes the condition in help and error messages.</param>
        /// <returns>This constraint.</returns>
        public Constraint When<T>(Func<T, bool> predicate, string display)
        {
            if (predicate is null)
            {
                throw new ArgumentNullException(nameof(predicate));
            }

            if (string.IsNullOrWhiteSpace(display))
            {
                throw new ArgumentException("A display text is required.", nameof(display));
            }

            SetCondition(predicate, display);
            return this;
        }

        private protected void SetCondition<T>(Func<T, bool> predicate, string display)
        {
            if (_condition is not null)
            {
                throw new InvalidOperationException("The constraint already has a value condition.");
            }

            if (Kind == ConstraintKind.Exclusive)
            {
                throw new InvalidOperationException("An exclusive constraint cannot have a value condition.");
            }

            if (Owner is not null)
            {
                ValidateConditionType(Owner, typeof(T));
            }

            _conditionType = typeof(T);
            ConditionDisplay = display;
            _condition = result => TryGetOwnerValue(result, out T value) && predicate(value);
        }

        internal bool IsConditionMet(SymbolResult ownerResult) => _condition is null || _condition(ownerResult);

        internal void Attach(Symbol owner)
        {
            if (Owner is not null)
            {
                throw new InvalidOperationException($"The constraint is already owned by '{Owner.Name}'. A constraint can have only one owner.");
            }

            switch (owner)
            {
                case Directive:
                    throw new ArgumentException("Constraints cannot be added to a directive.", nameof(owner));
                case Command when Kind == ConstraintKind.Exclusive:
                    throw new ArgumentException("An exclusive constraint can be added only to an option or an argument.", nameof(owner));
                case Command when _condition is not null:
                    throw new ArgumentException("A constraint with a value condition can be added only to an option or an argument.", nameof(owner));
            }

            for (var i = 0; i < _symbols.Length; i++)
            {
                if (ReferenceEquals(_symbols[i], owner))
                {
                    throw new ArgumentException($"The constraint on '{owner.Name}' cannot reference its owner.", nameof(owner));
                }
            }

            if (_conditionType is not null)
            {
                ValidateConditionType(owner, _conditionType);
            }

            Owner = owner;
        }

        internal void Detach() => Owner = null;

        private static void ValidateConditionType(Symbol owner, Type conditionType)
        {
            Type? ownerType = owner switch
            {
                Option option => option.ValueType,
                Argument argument => argument.ValueType,
                _ => null
            };

            if (ownerType is null)
            {
                throw new InvalidOperationException("A value condition can be used only on a constraint owned by an option or an argument.");
            }

            if (!conditionType.IsAssignableFrom(ownerType))
            {
                throw new InvalidOperationException($"The value condition type '{conditionType}' does not match the value type '{ownerType}' of '{owner.Name}'.");
            }
        }

        private static bool TryGetOwnerValue<T>(SymbolResult result, out T value)
        {
            value = default!;
            SymbolResultTree tree = result.SymbolResultTree;
            ArgumentResult? argumentResult = result switch
            {
                OptionResult optionResult => tree.GetResult(optionResult.Option.Argument),
                ArgumentResult a => a,
                _ => null
            };

            if (result is OptionResult { Option: Flag, FlagValue: bool flagValue } && flagValue is T typed)
            {
                value = typed;
                return true;
            }

            if (argumentResult is null)
            {
                return false;
            }

            if (!ArgumentArity.Validate(argumentResult, out _))
            {
                return false;
            }

            int errorsBefore = tree.ErrorCount;
            try
            {
                value = result is OptionResult o ? o.GetValueOrDefault<T>() : argumentResult.GetValueOrDefault<T>();
            }
            catch (InvalidOperationException)
            {
                return false;
            }

            return tree.ErrorCount == errorsBefore;
        }

        private static string FormatValue<T>(T value) => value switch
        {
            null => "null",
            string s => $"'{s}'",
            bool b => b ? "true" : "false",
            IFormattable f => f.ToString(null, Globalization.CultureInfo.InvariantCulture),
            _ => value.ToString() ?? ""
        };

        private static Symbol[] ValidateSymbols(ConstraintKind kind, Symbol[] symbols)
        {
            if (symbols is null)
            {
                throw new ArgumentNullException(nameof(symbols));
            }

            if (kind == ConstraintKind.Exclusive)
            {
                return symbols;
            }

            int minimum = kind switch
            {
                ConstraintKind.MutuallyExclusive or ConstraintKind.ExactlyOne or ConstraintKind.AtLeastOne or ConstraintKind.AllOrNone => 2,
                _ => 1
            };

            if (symbols.Length < minimum)
            {
                throw new ArgumentException($"The constraint requires at least {minimum} symbol(s).", nameof(symbols));
            }

            var copy = new Symbol[symbols.Length];
            for (var i = 0; i < symbols.Length; i++)
            {
                Symbol symbol = symbols[i] ?? throw new ArgumentException("A constraint cannot reference a null symbol.", nameof(symbols));

                switch (symbol)
                {
                    case Directive:
                        throw new ArgumentException($"A constraint cannot reference the directive '{symbol.Name}'.", nameof(symbols));
                    case Command when kind != ConstraintKind.ConflictsWith:
                        throw new ArgumentException($"Only a ConflictsWith constraint can reference the command '{symbol.Name}'.", nameof(symbols));
                }

                for (var j = 0; j < i; j++)
                {
                    if (ReferenceEquals(copy[j], symbol))
                    {
                        throw new ArgumentException($"The symbol '{symbol.Name}' is referenced more than once.", nameof(symbols));
                    }
                }

                copy[i] = symbol;
            }

            return copy;
        }

        /// <inheritdoc />
        public override string ToString()
        {
            var names = new string[_symbols.Length];
            for (var i = 0; i < names.Length; i++)
            {
                names[i] = _symbols[i].Name;
            }

            return $"{Kind}({string.Join(", ", names)})";
        }
    }

    /// <summary>
    /// The kind of relationship that a <see cref="Constraint"/> describes.
    /// </summary>
    public enum ConstraintKind
    {
        /// <summary>None of the referenced symbols can be used when the owner is active.</summary>
        ConflictsWith,
        /// <summary>All of the referenced symbols are required when the owner is active.</summary>
        Requires,
        /// <summary>At least one of the referenced symbols is required when the owner is active.</summary>
        RequiresAny,
        /// <summary>The owner must be the only option or argument specified.</summary>
        Exclusive,
        /// <summary>At most one of the referenced symbols can be used.</summary>
        MutuallyExclusive,
        /// <summary>Exactly one of the referenced symbols must be used.</summary>
        ExactlyOne,
        /// <summary>At least one of the referenced symbols must be used.</summary>
        AtLeastOne,
        /// <summary>Either all or none of the referenced symbols must be used.</summary>
        AllOrNone
    }
}
