// Copyright (c) .NET Foundation and contributors. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace System.CommandLine.Help
{
    // The test project links ConstraintHelp.cs but cannot see the internal members that the product pre-check uses.
    internal static partial class ConstraintHelp
    {
        private static partial bool MayHaveApplicableConstraints(Command command) => true;
    }
}
