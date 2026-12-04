// Copyright (c) .NET Foundation and contributors. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using BenchmarkDotNet.Attributes;
using System.IO;
using System.Linq;

namespace System.CommandLine.Benchmarks.CommandLine
{
    /// <summary>
    /// Measures parsing, help, and completions for a command tree with and without constraints.
    /// The constraints are defined in Perf_Constraints.Definitions.cs. Without that file, the
    /// partial method is removed by the compiler, so this file also builds against versions of
    /// System.CommandLine that do not have constraints, for baseline measurements.
    /// </summary>
    [BenchmarkCategory(Categories.CommandLine)]
    [MemoryDiagnoser]
    public partial class Perf_Constraints
    {
        private const string ValidArgs = "-vv --log-file x.log export src --json --format file --output o.txt --user u --token t --deploy --prod --cert c --key k";
        private const string InvalidArgs = "-vv export src --json --yaml --raw --format file --user u --deploy --cert c";
        private const string HelpArgs = "export --help";
        private const string CompletionArgs = "export src --json ";

        private RootCommand _root;
        private InvocationConfiguration _quiet;

        [Params(false, true)]
        public bool WithConstraints { get; set; }

        [GlobalSetup]
        public void Setup()
        {
            _root = BuildCommand(WithConstraints);
            _quiet = new InvocationConfiguration { Output = TextWriter.Null, Error = TextWriter.Null };
        }

        [Benchmark]
        public ParseResult BuildAndParse() => BuildCommand(WithConstraints).Parse(ValidArgs);

        [Benchmark]
        public ParseResult Parse_Valid() => _root.Parse(ValidArgs);

        [Benchmark]
        public ParseResult Parse_Invalid() => _root.Parse(InvalidArgs);

        [Benchmark]
        public int Help() => _root.Parse(HelpArgs).Invoke(_quiet);

        [Benchmark]
        public int Completions() => _root.Parse(CompletionArgs).GetCompletions().Count();

        internal static RootCommand BuildCommand(bool withConstraints)
        {
            var verbose = new CountingFlag("--verbose", "-v") { Recursive = true, Description = "Increase verbosity." };
            var logFile = new Option<string>("--log-file") { Recursive = true, Description = "Write a log file." };
            var json = new Flag("--json") { Description = "Write JSON." };
            var yaml = new Flag("--yaml") { Description = "Write YAML." };
            var raw = new Flag("--raw") { Description = "Write raw output." };
            var format = new Option<string>("--format") { Description = "The output format." };
            var output = new Option<string>("--output") { Description = "The output file." };
            var user = new Option<string>("--user") { Description = "The user name." };
            var password = new Option<string>("--password") { Description = "The password." };
            var token = new Option<string>("--token") { Description = "The access token." };
            var deploy = new Flag("--deploy") { Description = "Deploy after export." };
            var prod = new Flag("--prod") { Description = "Deploy to production." };
            var staging = new Flag("--staging") { Description = "Deploy to staging." };
            var cert = new Option<string>("--cert") { Description = "The certificate." };
            var key = new Option<string>("--key") { Description = "The certificate key." };
            var source = new Argument<string>("source") { Description = "The source." };

            var export = new Command("export", "Export data.")
            {
                source, json, yaml, raw, format, output, user, password, token, deploy, prod, staging, cert, key
            };
            export.SetAction(_ => 0);

            var root = new RootCommand("Constraint benchmark app.") { verbose, logFile, export };

            if (withConstraints)
            {
                AddConstraints(root, export, verbose, logFile, json, yaml, raw, format, output, user, password, token, deploy, prod, staging, cert, key);
            }

            return root;
        }

        static partial void AddConstraints(
            RootCommand root, Command export, CountingFlag verbose, Option<string> logFile,
            Flag json, Flag yaml, Flag raw, Option<string> format, Option<string> output,
            Option<string> user, Option<string> password, Option<string> token,
            Flag deploy, Flag prod, Flag staging, Option<string> cert, Option<string> key);
    }
}
