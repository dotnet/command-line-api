// Copyright (c) .NET Foundation and contributors. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using BenchmarkDotNet.Attributes;

namespace System.CommandLine.Benchmarks.CommandLine
{
    /// <summary>
    /// Compares <see cref="Flag"/>, negated aliases, and counting flags with the equivalent <see cref="Option{T}"/> forms.
    /// </summary>
    [BenchmarkCategory(Categories.CommandLine)]
    public class Perf_Parser_Flags
    {
        public enum Verbosity { Normal, Detailed, Diagnostic, Trace }

        private static readonly string[] BoolArgs = { "-v", "a.txt", "b.txt" };
        private static readonly string[] NegatedArgs = { "--no-color", "a.txt" };
        private static readonly string[] OptionCountArgs = { "-c", "3" };
        private static readonly string[] CountArgs = { "-ccc" };
        private static readonly string[] OptionEnumArgs = { "-l", "Trace" };
        private static readonly string[] EnumCountArgs = { "-lll" };

        private Option<bool> _boolOption;
        private RootCommand _boolOptionRoot;
        private Flag _flag;
        private RootCommand _flagRoot;
        private Flag _negatedFlag;
        private RootCommand _negatedFlagRoot;
        private Option<int> _intOption;
        private RootCommand _intOptionRoot;
        private CountingFlag _countingFlag;
        private RootCommand _countingFlagRoot;
        private Option<Verbosity> _enumOption;
        private RootCommand _enumOptionRoot;
        private CountingFlag<Verbosity> _enumCountingFlag;
        private RootCommand _enumCountingFlagRoot;

        [GlobalSetup]
        public void Setup()
        {
            _boolOption = new Option<bool>("--verbose", "-v");
            _boolOptionRoot = new RootCommand { _boolOption, new Argument<string[]>("files") };

            _flag = new Flag("--verbose", "-v");
            _flagRoot = new RootCommand { _flag, new Argument<string[]>("files") };

            _negatedFlag = new Flag("--color") { DefaultValue = true }.AddNegatedAlias();
            _negatedFlagRoot = new RootCommand { _negatedFlag, new Argument<string[]>("files") };

            _intOption = new Option<int>("--count", "-c");
            _intOptionRoot = new RootCommand { _intOption };

            _countingFlag = new CountingFlag("--count", "-c");
            _countingFlagRoot = new RootCommand { _countingFlag };

            _enumOption = new Option<Verbosity>("--level", "-l");
            _enumOptionRoot = new RootCommand { _enumOption };

            _enumCountingFlag = new CountingFlag<Verbosity>("--level", "-l");
            _enumCountingFlagRoot = new RootCommand { _enumCountingFlag };
        }

        [Benchmark(Baseline = true)]
        public bool OptionBool_Parse() => _boolOptionRoot.Parse(BoolArgs).GetValue(_boolOption);

        [Benchmark]
        public bool Flag_Parse() => _flagRoot.Parse(BoolArgs).GetValue(_flag);

        [Benchmark]
        public bool NegatedFlag_Parse() => _negatedFlagRoot.Parse(NegatedArgs).GetValue(_negatedFlag);

        [Benchmark]
        public int OptionInt_Parse() => _intOptionRoot.Parse(OptionCountArgs).GetValue(_intOption);

        [Benchmark]
        public int CountingFlag_Parse() => _countingFlagRoot.Parse(CountArgs).GetValue(_countingFlag);

        [Benchmark]
        public Verbosity OptionEnum_Parse() => _enumOptionRoot.Parse(OptionEnumArgs).GetValue(_enumOption);

        [Benchmark]
        public Verbosity CountingFlagEnum_Parse() => _enumCountingFlagRoot.Parse(EnumCountArgs).GetValue(_enumCountingFlag);

        [Benchmark]
        public Option<bool> OptionBool_Construct() => new Option<bool>("--verbose", "-v");

        [Benchmark]
        public Flag Flag_Construct() => new Flag("--verbose", "-v");

        [Benchmark]
        public Flag NegatedFlag_Construct() => new Flag("--color").AddNegatedAlias();

        [Benchmark]
        public Option<Verbosity> OptionEnum_Construct() => new Option<Verbosity>("--level", "-l");

        [Benchmark]
        public CountingFlag<Verbosity> CountingFlagEnum_Construct() => new CountingFlag<Verbosity>("--level", "-l");

        [Benchmark]
        public RootCommand Flags_Construct() => new RootCommand
        {
            new Flag("--verbose", "-v"),
            new Flag("--color") { DefaultValue = true }.AddNegatedAlias(),
            new CountingFlag("--count", "-c"),
            new CountingFlag<Verbosity>("--level", "-l")
        };

        [Benchmark]
        public RootCommand Options_Construct() => new RootCommand
        {
            new Option<bool>("--verbose", "-v"),
            new Option<bool>("--color"),
            new Option<int>("--count", "-c"),
            new Option<Verbosity>("--level", "-l")
        };
    }
}
