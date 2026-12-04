// Copyright (c) .NET Foundation and contributors. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.CommandLine.Binding;
using System.CommandLine.Parsing;
using System.Globalization;

namespace System.CommandLine
{
    /// <summary>
    /// An option that converts its number of occurrences to <typeparamref name="T"/> and accepts no argument values.
    /// </summary>
    /// <typeparam name="T">The type to which the count is converted.</typeparam>
    /// <remarks>
    /// An absent flag has a count of zero. Enum counts must match a defined enum value.
    /// </remarks>
    public class CountingFlag<T> : Option<T>
    {
        private readonly Func<ArgumentResult, T> _parseCount;

        /// <summary>
        /// Initializes a new instance of the <see cref="CountingFlag{T}"/> class.
        /// </summary>
        /// <param name="name">The name used during parsing and displayed in help.</param>
        /// <param name="aliases">Optional aliases for the flag.</param>
        public CountingFlag(string name, params string[] aliases) : base(name, aliases)
        {
            _parseCount = ParseCount;
            base.Arity = ArgumentArity.Zero;
            base.DefaultValueFactory = _parseCount;
            base.CustomParser = _parseCount;
            Argument.SuppressDefaultCompletionSources();
        }

        internal sealed override bool IsFlag => true;

        /// <summary>
        /// Gets or sets the arity, which must be zero.
        /// </summary>
        /// <exception cref="ArgumentException">The assigned arity is not zero.</exception>
        public sealed override ArgumentArity Arity
        {
            get => base.Arity;
            set
            {
                if (value.MinimumNumberOfValues != 0 || value.MaximumNumberOfValues != 0)
                {
                    throw new ArgumentException("A counting flag must have zero arity.", nameof(value));
                }

                base.Arity = ArgumentArity.Zero;
            }
        }

        /// <summary>
        /// Gets the built-in default factory. Only a null assignment is accepted to restore count conversion.
        /// </summary>
        /// <exception cref="ArgumentException">A non-null factory is assigned.</exception>
        public sealed override Func<ArgumentResult, T>? DefaultValueFactory
        {
            get => base.DefaultValueFactory;
            set
            {
                if (value is not null)
                {
                    throw new ArgumentException("A counting flag cannot have a custom default value factory.", nameof(value));
                }

                base.DefaultValueFactory = _parseCount;
            }
        }

        /// <summary>
        /// Gets the built-in parser. Only a null assignment is accepted to restore count conversion.
        /// </summary>
        /// <exception cref="ArgumentException">A non-null parser is assigned.</exception>
        public sealed override Func<ArgumentResult, T?>? CustomParser
        {
            get => base.CustomParser;
            set
            {
                if (value is not null)
                {
                    throw new ArgumentException("A counting flag cannot have a custom parser.", nameof(value));
                }

                base.CustomParser = _parseCount;
            }
        }

        private T ParseCount(ArgumentResult result)
        {
            int count = result.Parent is OptionResult optionResult ? optionResult.IdentifierTokenCount : 0;

            if (typeof(T) == typeof(int))
            {
                return (T)(object)count;
            }

            string value = count.ToString(CultureInfo.InvariantCulture);
            ArgumentConversionResult conversion;
            try
            {
                // Convert the computed count without adding argument tokens to this zero-arity option.
                conversion = ArgumentConverter.ConvertObject(result, typeof(T), new Token(value, TokenType.Argument, this));
            }
            catch (OverflowException)
            {
                // Enum.Parse can throw for counts outside the underlying type's range on .NET Framework.
                conversion = ArgumentConversionResult.ArgumentConversionCannotParse(result, typeof(T), value);
            }

            if (conversion.Result == ArgumentConversionResultType.Successful)
            {
                Type valueType = Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T);
                if (!valueType.IsEnum || Enum.IsDefined(valueType, conversion.Value!))
                {
                    return conversion.GetValueOrDefault<T>();
                }

                conversion = ArgumentConversionResult.ArgumentConversionCannotParse(result, typeof(T), value);
            }

            result.AddError(conversion.ErrorMessage!);
            return default!;
        }
    }
}
