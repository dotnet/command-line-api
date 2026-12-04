// Copyright (c) .NET Foundation and contributors. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.CommandLine.Completions;
using System.Threading.Tasks;
using BenchmarkDotNet.Attributes;

namespace System.CommandLine.Benchmarks.CommandLine
{
    /// <summary>
    /// Measures the performance of [suggest] directive.
    /// </summary>
    [BenchmarkCategory(Categories.CommandLine)]
    public class Perf_Parser_Directives_Suggest
    {
        private RootCommand _rootCommand;
        private InvocationConfiguration _invocationConfiguration;

        [GlobalSetup]
        public void Setup()
        {
            Option<string> fruitOption = new("--fruit");
            fruitOption.CompletionSources.Add("apple", "banana", "cherry");

            Option<string> vegetableOption = new("--vegetable");
            vegetableOption.CompletionSources.Add("asparagus", "broccoli", "carrot");

            var eatCommand = new Command("eat")
            {
                fruitOption,
                vegetableOption
            };

            // RootCommand registers SuggestDirective by default.
            _rootCommand = new RootCommand { eatCommand };
            _invocationConfiguration = new InvocationConfiguration
            {
                Output = System.IO.TextWriter.Null
            };
        }

        [Params(
          "[suggest:4] \"eat\"",
          "[suggest:13] \"eat --fruit\""
        )]
        public string TestCmdArgs;

        [Benchmark]
        public Task InvokeSuggest()
            => _rootCommand.Parse(TestCmdArgs).InvokeAsync(_invocationConfiguration);

    }
}
