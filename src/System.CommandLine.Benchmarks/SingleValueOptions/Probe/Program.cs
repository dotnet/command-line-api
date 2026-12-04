// Copyright (c) .NET Foundation and contributors. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System;
using System.CommandLine;
using System.Diagnostics;
using System.Globalization;
using System.Linq;

if (args.Length == 1 && args[0] == "--verify")
{
    Verify();
    Console.WriteLine("Last-one-wins verified.");
    return 0;
}

if (!((args.Length == 3 && args[0] == "--startup") ||
      (args.Length == 4 && args[0] == "--measure")))
{
    Console.Error.WriteLine("Use --verify, --startup <occurrences> <allow-multiple>, or --measure <occurrences> <allow-multiple> <iterations>.");
    return 1;
}

int occurrences = int.Parse(args[1], CultureInfo.InvariantCulture);
bool allowMultiple = bool.Parse(args[2]);
if (occurrences < 1)
{
    throw new ArgumentOutOfRangeException(nameof(occurrences));
}

var option = new Option<string>("--name") { AllowMultipleArgumentsPerToken = allowMultiple };
var command = new RootCommand { option };
var tokens = new string[occurrences * 2];
for (int i = 0; i < occurrences; i++)
{
    tokens[i * 2] = "--name";
    tokens[i * 2 + 1] = i.ToString(CultureInfo.InvariantCulture);
}

if (args[0] == "--startup")
{
    // Both revisions must succeed for the startup comparison.
    var result = command.Parse(tokens);
    return result.Errors.Count == 0 && result.GetValue(option) == tokens[tokens.Length - 1] ? 0 : 1;
}

int iterations = int.Parse(args[3], CultureInfo.InvariantCulture);
if (iterations < 1)
{
    throw new ArgumentOutOfRangeException(nameof(iterations));
}

for (int i = 0; i < 10_000; i++)
{
    command.Parse(tokens);
}

GC.Collect();
GC.WaitForPendingFinalizers();
GC.Collect();

long allocatedBefore = GC.GetAllocatedBytesForCurrentThread();
long started = Stopwatch.GetTimestamp();
int checksum = 0;
for (int i = 0; i < iterations; i++)
{
    var result = command.Parse(tokens);
    checksum += result.Tokens.Count + result.Errors.Count;
}
long elapsed = Stopwatch.GetTimestamp() - started;
long allocated = GC.GetAllocatedBytesForCurrentThread() - allocatedBefore;

Console.WriteLine(FormattableString.Invariant(
    $"{{\"nanosecondsPerParse\":{elapsed * 1_000_000_000.0 / Stopwatch.Frequency / iterations},\"bytesPerParse\":{(double)allocated / iterations},\"checksum\":{checksum}}}"));
return 0;

static void Verify()
{
    var name = new Option<string>("--name", "-n");
    var flag = new Option<bool>("--flag");
    var optional = new Option<int>("--optional")
    {
        Arity = ArgumentArity.ZeroOrOne,
        DefaultValueFactory = _ => 42
    };
    var custom = new Option<string>("--custom")
    {
        CustomParser = result => result.Tokens.Single().Value
    };
    var validated = new Option<string>("--validated").AcceptOnlyFromAmong("valid");
    var recursive = new Option<int>("--recursive") { Recursive = true };
    var root = new RootCommand
    {
        name, flag, optional, custom, validated, recursive, new Command("child")
    };

    var result = root.Parse(new[]
    {
        "--name", "first", "-n", "second",
        "--flag", "false", "--flag",
        "--optional", "1", "--optional",
        "--custom", "first", "--custom", "second",
        "--validated", "invalid", "--validated", "valid",
        "--recursive", "1", "child", "--recursive", "2"
    });

    if (result.Errors.Count != 0 ||
        result.GetValue(name) != "second" ||
        !result.GetValue(flag) ||
        result.GetValue(optional) != 42 ||
        result.GetValue(custom) != "second" ||
        result.GetValue(validated) != "valid" ||
        result.GetValue(recursive) != 2 ||
        result.GetResult(name).Tokens.Count != 2 ||
        result.GetResult(name).IdentifierTokenCount != 2)
    {
        throw new InvalidOperationException("Repeated single-value option verification failed.");
    }
}
