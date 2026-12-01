# Static completion generation benchmarks

Run the shell-provider generation benchmarks in Release mode:

```powershell
dotnet run -c Release --project src\System.CommandLine.StaticCompletions.Benchmarks -- --job short
```

The benchmark builds one medium-sized command tree during global setup: one root command, four groups, three leaf commands per group, and five options plus one argument per command. Static completion values include documentation so the providers exercise value quoting and description generation. Each benchmark measures only script generation for one shell provider. BenchmarkDotNet's memory diagnoser reports allocated bytes and garbage collections.

## Reference results

Measured with a ShortRun job on .NET 10, x64, in process.

| Provider | Allocated before optimization | Allocated after optimization | Mean after optimization |
|---|---:|---:|---:|
| Bash | 959 KB | 318 KB | 126 µs |
| Fish | 530 KB | 356 KB | 155 µs |
| PowerShell | 295 KB | 177 KB | 59 µs |
| Zsh | 435 KB | 335 KB | 147 µs |
| Nushell | 0.6 KB | 1 KB | 0.3 µs |

Most of the remaining allocation is the generated script itself and `GetCompletions` calls in the core library.
