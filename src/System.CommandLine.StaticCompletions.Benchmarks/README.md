# Static completion generation benchmarks

Run the shell-provider generation benchmarks in Release mode:

```powershell
dotnet run -c Release --project src\System.CommandLine.StaticCompletions.Benchmarks -- --job short
```

The benchmark builds one medium-sized command tree during global setup: one root command, four groups, three leaf commands per group, and five options plus one argument per command. Static completion values include documentation so the providers exercise value quoting and description generation. Each benchmark measures only script generation for one shell provider. BenchmarkDotNet's memory diagnoser reports allocated bytes and garbage collections.
