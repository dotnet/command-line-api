// Copyright (c) .NET Foundation and contributors. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace System.CommandLine
{
    /// <summary>
    /// An option whose value is its number of occurrences, and that accepts no argument values.
    /// </summary>
    public sealed class CountingFlag : CountingFlag<int>
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="CountingFlag"/> class.
        /// </summary>
        /// <param name="name">The name used during parsing and displayed in help.</param>
        /// <param name="aliases">Optional aliases for the flag.</param>
        public CountingFlag(string name, params string[] aliases) : base(name, aliases)
        {
        }
    }
}
