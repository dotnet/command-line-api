# Single-value option benchmarks

This focused project uses the current API independently of the older benchmarks that reference `Cli*` types.
It measures parsing pre-tokenized input with one, two, or ten occurrences of a single-value option.
One occurrence checks the unchanged path.

The benchmark runs in process so the existing BenchmarkDotNet version can measure the repository's current target framework.
It reports parse time and managed allocations, not process startup.

Build with the repository SDK, then run the Release assembly:

```powershell
.\build.cmd -configuration Release -projects src\System.CommandLine.Benchmarks\SingleValueOptions\SingleValueOptions.csproj /bl:1.binlog
.\.dotnet\dotnet.exe artifacts\bin\SingleValueOptions\Release\net10.0\SingleValueOptions.dll --filter "*"
```

For comparisons, set `SystemCommandLineDllPath` during the build to reference an assembly from another revision.
Use separate output directories and the same benchmark source for both revisions.
Record each assembly's commit, runtime version, and machine configuration.

With repeated occurrences, the old parser reports an error when `AllowMultipleArgumentsPerToken` is false.
Those measurements compare the old error path with the new success path.
With that property true, both revisions succeed, so the comparison isolates precedence implementation costs.

## Managed and Native AOT probe

`Probe\SingleValueOptions.Probe.csproj` has no BenchmarkDotNet dependency.
Publish it with `PublishAot=true` to check native behavior and measure native parsing and process startup:

```powershell
$parser = (Resolve-Path artifacts\bin\System.CommandLine\Release\net10.0\System.CommandLine.dll).Path
.\.dotnet\dotnet.exe publish src\System.CommandLine.Benchmarks\SingleValueOptions\Probe\SingleValueOptions.Probe.csproj -c Release -r win-x64 -p:PublishAot=true -p:TreatWarningsAsErrors=true "-p:SystemCommandLineDllPath=$parser" /bl:2.binlog
```

The explicit assembly reference avoids applying `PublishAot` to the parser's `netstandard2.0` target.
To publish a managed probe, set `PublishAot=false` and `--self-contained false` instead.

Run the published executable with one of these arguments:

```text
--verify
--startup 1 false
--startup 10 true
--measure 1 false 1000000
--measure 10 true 1000000
```

`--verify` checks final values, optional defaults, boolean flags, custom parsing, validation, recursive options, and retained token history.
`--measure` warms the parser, then reports nanoseconds and allocated bytes per parse.
`--startup` performs one parse and exits without output. Use repeated external timings to measure process launch through exit.
Alternate base and changed executables to reduce drift. These timings include process creation, not only runtime initialization.
Report the native executable size separately from symbols.
