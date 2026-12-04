// Copyright (c) .NET Foundation and contributors. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System;
using System.CommandLine;
using System.CommandLine.Parsing;
using System.Linq;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Exporters.Json;
using BenchmarkDotNet.Jobs;
using BenchmarkDotNet.Running;
using BenchmarkDotNet.Toolchains.InProcess.Emit;
using Perfolizer.Horology;

namespace System.CommandLine.Benchmarks.SingleValueOptions;

public static class Program
{
    public static int Main(string[] args)
    {
        var config = DefaultConfig.Instance.AddExporter(JsonExporter.Full).AddJob(
            Job.Default
               .WithToolchain(InProcessEmitToolchain.Instance)
               .WithWarmupCount(6)
               .WithIterationTime(TimeInterval.FromMilliseconds(250))
               .WithIterationCount(20));

        var summaries = BenchmarkSwitcher.FromTypes(new[] { typeof(SingleValueOptionBenchmarks) }).Run(args, config);
        return summaries.Any() && summaries.All(s => !s.HasCriticalValidationErrors && s.Reports.All(r => r.Success))
            ? 0
            : 1;
    }
}

[MemoryDiagnoser]
public class SingleValueOptionBenchmarks
{
    private RootCommand _command;
    private string[] _tokens;

    [Params(1, 2, 10)]
    public int Occurrences { get; set; }

    [Params(false, true)]
    public bool AllowMultipleArgumentsPerToken { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        _command = new RootCommand
        {
            new Option<string>("--name") { AllowMultipleArgumentsPerToken = AllowMultipleArgumentsPerToken }
        };
        _tokens = new string[Occurrences * 2];
        for (int i = 0; i < Occurrences; i++)
        {
            _tokens[i * 2] = "--name";
            _tokens[i * 2 + 1] = i.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
    }

    [Benchmark]
    public ParseResult Parse() => _command.Parse(_tokens);
}
