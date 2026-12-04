// Copyright (c) .NET Foundation and contributors. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using BenchmarkDotNet.Attributes;

namespace System.CommandLine.Benchmarks.CommandLine
{
    public partial class Perf_Constraints
    {
        [Benchmark]
        public void ValidateConstraints() => _root.ValidateConstraints();

        static partial void AddConstraints(
            RootCommand root, Command export, CountingFlag verbose, Option<string> logFile,
            Flag json, Flag yaml, Flag raw, Option<string> format, Option<string> output,
            Option<string> user, Option<string> password, Option<string> token,
            Flag deploy, Flag prod, Flag staging, Option<string> cert, Option<string> key)
        {
            export.ExactlyOne(json, yaml);
            export.AllOrNone(cert, key);
            raw.ConflictsWith(json, yaml);
            format.Requires(output).When("file");
            verbose.Requires(logFile).When(count => count >= 2, "-vv");
            user.RequiresAny(password, token);
            deploy.Constraints.Add(Constraint.ExactlyOne(prod, staging));
        }
    }
}
