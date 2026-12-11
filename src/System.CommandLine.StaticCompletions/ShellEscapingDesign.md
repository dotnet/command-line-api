# Shell Completion Data Escaping

## Status

This document defines how static completion providers must handle completion data.

## Context

The static completions generator emits scripts for many different shells.
Each shell uses different quoting rules and can parse completion data more than once.

Completion sources can return data that the command-line author does not control.
For example, a source can return file names, database values, or values from an external service.
The generator must preserve this data as completion data and must not emit it as shell syntax.

This requirement applies when the generator resolves a completion source during script generation.
It also applies when a generated script resolves a dynamic completion source at run time.

## API diff

This diff lists each declaration that the implementation adds or removes.
It does not change the public API surface.
The public members in the diff belong to private nested escaper types.
Unchanged members are omitted, and unchanged containing types are shown as context.

```diff
 namespace System.CommandLine.Completions
 {
     internal sealed class CompletionAction : SynchronousCommandLineAction
     {
+        // #if NET
+        private static readonly SearchValues<char> s_recordSeparators;
+        // #else
+        private static readonly char[] s_recordSeparators;
+        // #endif
+        private static void WriteNormalizedLine(TextWriter output, string value);
+        private static int FindNextRecordSeparator(string value, int start);
+        private static void WriteSegment(TextWriter output, string value, int start, int length);
     }

     public class CompletionContext
     {
+        internal static Token? LastNonDirectiveToken(ParseResult parseResult);
     }
 }

 namespace System.CommandLine.StaticCompletions
 {
+    internal interface IShellEscaper
+    {
+        static abstract string Quote { get; }
+        static abstract string SpecialCharacters { get; }
+        static abstract void WriteEscaped(TextWriter writer, char character);
+    }
+
+    internal static class ShellText
+    {
+        internal const string RecordSeparators = "\r\n\t";
+        internal static void WriteEncoded<TEscaper>(this TextWriter writer, string? value) where TEscaper : IShellEscaper;
+        internal static void WriteTemplate<TEscaper>(this TextWriter writer, [InterpolatedStringHandlerArgument("writer")] ref ShellTemplateHandler<TEscaper> template) where TEscaper : IShellEscaper;
+        internal static void WriteTemplateLine<TEscaper>(this TextWriter writer, [InterpolatedStringHandlerArgument("writer")] ref ShellTemplateHandler<TEscaper> template) where TEscaper : IShellEscaper;
+        internal static TrustedShellText Trusted(string value);
+        internal static EncodedShellText<TEscaper> Encode<TEscaper>(string? value) where TEscaper : IShellEscaper;
+        internal static SeparatedShellValues Separated(IReadOnlyList<string> values, TrustedShellText separator);
+        internal static void WriteJoined(this TextWriter writer, string[] values, string separator);
+        internal static string ToScript(this StringWriter writer);
+        private static void WriteEscaped<TEscaper>(this TextWriter writer, string? value) where TEscaper : IShellEscaper;
+
+        private static class SpecialCharacters<TEscaper> where TEscaper : IShellEscaper
+        {
+            internal static readonly SearchValues<char> Values;
+        }
+
+        internal readonly struct DoublySingleQuotedEscaper : IShellEscaper
+        {
+            private const string OuterQuote = "'\\''";
+            public static string Quote { get; }
+            public static string SpecialCharacters { get; }
+            public static void WriteEscaped(TextWriter writer, char character);
+        }
+    }
+
+    [InterpolatedStringHandler]
+    internal readonly ref struct ShellTemplateHandler<TEscaper> where TEscaper : IShellEscaper
+    {
+        private readonly TextWriter _writer;
+        public ShellTemplateHandler(int literalLength, int formattedCount, TextWriter writer);
+        public void AppendLiteral(string value);
+        public void AppendFormatted(string? value);
+        public void AppendFormatted(IReadOnlyList<string> values);
+        public void AppendFormatted(SeparatedShellValues value);
+        public void AppendFormatted<TOther>(EncodedShellText<TOther> value) where TOther : IShellEscaper;
+        public void AppendFormatted(TrustedShellText value);
+    }
+
+    internal readonly record struct TrustedShellText(string Value);
+
+    internal readonly record struct EncodedShellText<TEscaper>(string? Value) where TEscaper : IShellEscaper;
+
+    internal readonly record struct SeparatedShellValues(IReadOnlyList<string> Values, TrustedShellText Separator);
 }

 namespace System.CommandLine.StaticCompletions.Shells
 {
     public class BashShellProvider : IShellProvider
     {
-        private string GenerateCommandsCompletions(string[] parentCommandNames, Command command, bool isNestedCommand);
+        private void GenerateCommandsCompletions(string[] parentCommandNames, Command command, bool isNestedCommand, IndentedTextWriter writer);
-        internal static string[] PositionalArgumentTerms(Argument[] arguments);
-        internal static string GenerateDynamicCall();
-        internal static string? GenerateOptionHandlers(Command command);
-        internal static string GenerateChoicesPrompt(string choicesInvocation);
-        internal static string? GenerateOptionHandler(Option option);
+        private static void WriteState(IndentedTextWriter writer);
+        private static void WriteOptionHandlers(Command command, IndentedTextWriter writer);
+        private const string DynamicChoicesPrompt = ...;
+        private const string OptsChoicesPrompt = ...;
+        private const string StaticChoicesPromptStart = ...;
+        private const string StaticChoicesPromptEnd = ...;
+        private const string DeduplicatePrompt = ...;
     }

     public class FishShellProvider : IShellProvider
     {
-        private static void CollectStates(Command cmd, List<(int id, Command cmd)> states);
-        private static void WriteStateWalker(IndentedTextWriter writer, List<(int id, Command cmd)> states, Dictionary<Command, int> stateIdByCommand);
-        private static void WriteOptionValueCompletions(IndentedTextWriter writer, List<(int id, Command cmd)> states);
-        private static void WriteStateCompletions(IndentedTextWriter writer, List<(int id, Command cmd)> states);
-        internal static string GenerateDynamicCall();
-        internal static string FishEscape(string? s);
-        private static string SanitizeDescription(string? s);
+        private static void CollectStates(Command cmd, List<State> states);
+        private static void WriteStateWalker(IndentedTextWriter writer, List<State> states, Dictionary<Command, int> stateIdByCommand);
+        private static void WriteOptionValueCompletions(IndentedTextWriter writer, List<State> states);
+        private static void WriteStateCompletions(IndentedTextWriter writer, List<State> states);
+        private const string DynamicCall = ...;
+
+        private sealed record State(int Id, Command Command, Command[] Subcommands, Option[] Options, bool HasValueOptions);
+
+        private readonly struct FishSingleQuotedEscaper : IShellEscaper
+        {
+            public static string Quote { get; }
+            public static string SpecialCharacters { get; }
+            public static void WriteEscaped(TextWriter writer, char character);
+        }
     }

     public class PowerShellShellProvider : IShellProvider
     {
-        private static string CompletionResult(string name, string value, string type, string? helpText);
-        private static string ParameterNameResult(string name, string value, string? helpText);
-        private static string ParameterValueResult(string name, string value, string? helpText);
-        private static string? SanitizeHelpDescription(Symbol s);
-        private static IEnumerable<string> GenerateOptionNameCompletions(Option o);
-        private static IEnumerable<string> GenerateArgumentCompletions(Argument argument);
-        private static void GenerateDynamicCompletionsForArguments(string[] commandNameList, IList<Argument> arguments, IndentedTextWriter writer);
-        private static void GenerateDynamicCompletionsForOptions(string[] commandNameList, IList<Option> options, IndentedTextWriter writer);
+        private static void WriteCompleterPreamble(string binaryName, IndentedTextWriter writer);
+        private static void WriteFilterAndSort(IndentedTextWriter writer);
+        private static void WriteCompletionResult(IndentedTextWriter writer, string name, string value, string type, string? helpText);
+        private static void WriteOptionNameCompletions(IndentedTextWriter writer, Option o);
+        private static void WriteArgumentCompletions(IndentedTextWriter writer, Argument argument);
+
+        private readonly struct PowerShellSingleQuotedEscaper : IShellEscaper
+        {
+            public static string Quote { get; }
+            public static string SpecialCharacters { get; }
+            public static void WriteEscaped(TextWriter writer, char character);
+        }
     }

     public class ZshShellProvider : IShellProvider
     {
-        private static string ArgumentsHandler();
-        private static string SanitizeHelp(string? s);
-        private static string SanitizeValue(string? s);
-        private static string[]? ZshValueExpression(Option option);
-        private static string[]? ZshValueExpression(Argument arg);
-        private static string[]? ZshValueExpression(Symbol sym);
-        // local function
-        static void WriteValueExpression(IndentedTextWriter writer, string[]? argumentValues);
+        private const string ArgumentsHandler = ...;
+        private static void WriteFunctionPreamble(string binaryName, IndentedTextWriter writer);
+        private static void WriteEntryPoint(string binaryName, IndentedTextWriter writer);
+        private static void WriteValueExpression(IndentedTextWriter writer, Symbol symbol, bool isDynamic, CompletionItem[]? staticCompletions);
+        private static bool IsZshOptionName(string name);
+
+        private readonly struct ZshHelpEscaper : IShellEscaper
+        {
+            public static string Quote { get; }
+            public static string SpecialCharacters { get; }
+            public static void WriteEscaped(TextWriter writer, char character);
+        }
     }
 }
```

The built-in providers emit scripts with LF line endings and shell-specific quoting for embedded completion data.
The default `[suggest]` action now writes insertion text instead of labels and normalizes record separators.
If insertion text is null, it writes the label.
An empty completion list produces no output instead of a blank line.

The public `IShellProvider` interface does not enforce escaping.
Custom providers must follow the trust boundary and shell-specific encoding rules in this document.

## Trust boundary

Command-line authors control these values:

- Command names and aliases.
- Option names and aliases.
- Argument names.
- Symbol descriptions.

Authors must use values that are valid for each supported shell.
The generator does not treat malicious author-controlled symbol metadata as a security boundary.

Completion source output is outside this trust boundary.
The generator must sanitize and quote completion candidates, insertion text, and completion documentation.

## Goals

The implementation must:

- Preserve one completion item as one shell completion candidate.
- Prevent shell evaluation of completion source output.
- Prevent completion data from changing generated shell syntax.
- Prevent variable, command, path, tilde, and glob expansion.
- Preserve spaces, quotes, backslashes, and shell metacharacters.
- Use `CompletionItem.InsertText` as the inserted value when it is available.
- Use `CompletionItem.Label` when insertion text is not available.
- Keep completion descriptions separate from inserted values.

## Non-goals

The implementation does not:

- Make arbitrary command, option, or argument names valid in all shells.
- Treat author-controlled symbol names as untrusted input.
- Change a shell grammar to support an incompatible alias.
- Guarantee that all Unicode control characters are valid completion text.

For example, Zsh `_arguments` does not accept `/v` as an option switch.
Escaping `/v` does not make that alias valid.
A shell completions provider must omit aliases that its shell grammar cannot represent.

## Common completion normalization

Completion protocols commonly use lines and tabs as record separators.
A completion item must not contain these separators.

Before shell-specific quoting, replace these characters with one space:

- Carriage return followed by line feed.
- Line feed.
- Carriage return.
- Tab.

`ShellText.WriteEncoded<TEscaper>` implements this rule for all generated static candidates and descriptions.
It normalizes the separators itself, before any shell-specific escaping, so a quoting context cannot omit them.
The `[suggest]` directive in System.CommandLine applies the same rule when it writes dynamic candidates.

Generated scripts must use line feed line endings only.
Script templates are raw string literals, which take the line endings of the source checkout.
Providers return their output through `ShellText.ToScript`, which converts template CRLF sequences to LF.

## Shell-specific encoding

Each provider must encode data at the last shell syntax boundary.
A shared generic shell-escape function is not sufficient.
Each quoting context is an `IShellEscaper`, which gives the quotes for that context and lists the characters that are special in it.
The escaper also writes the escaped form of each special character.
`ShellText.WriteEncoded<TEscaper>` owns the quotes, the scan, the separator rule, and the output of unchanged text.

Providers write script fragments with `ShellText.WriteTemplate<TEscaper>` and `ShellText.WriteTemplateLine<TEscaper>`.
These methods take an interpolated string handler, `ShellTemplateHandler<TEscaper>`.
The literal parts of the template are script text.
Each `string` hole is encoded with `TEscaper`, including its quotes.
For an `IReadOnlyList<string>` hole, each item is encoded separately.
The default separator is a space.
An empty list writes no text.
Other supported hole types make the encoding choice explicit:

- `ShellText.Trusted(value)` writes author-controlled script text without encoding.
- `ShellText.Encode<TOther>(value)` encodes one hole for a different quoting context.
- `ShellText.Separated(values, ShellText.Trusted(", "))` encodes a list with the specified separator.

The separator is trusted script syntax, not completion data.

For example, the PowerShell provider writes each completion result with this template:

```csharp
writer.WriteTemplateLine<PowerShellSingleQuotedEscaper>(
    $"[CompletionResult]::new({value}, {name}, [CompletionResultType]::{Trusted(type)}, {helpText ?? value})");
```

Encoding is the default for string and list holes, so a missing wrapper cannot insert unencoded completion data.
A reviewer must examine each `Trusted` value and confirm that it is inside the trust boundary.
The handler cannot stop a provider from writing data with `TextWriter.Write` directly.

### Bash

`compgen -W` parses its word-list argument as shell words.
The generated script also parses the assignment that contains that word list.
The Bash provider writes the outer quotes in the template and encodes each list item for both parsing stages:

```csharp
writer.WriteTemplateLine<DoublySingleQuotedEscaper>($"opts='{completionWords}'");
```

The Bash provider must:

1. Normalize each candidate.
2. Quote each candidate as one Bash single-quoted word.
3. Encode an apostrophe as `'\''`.
4. Join the quoted words with spaces.
5. Quote the complete word-list representation for the generated assignment.
6. Read `compgen` output line by line into `COMPREPLY`.

The provider must not use unquoted command substitution to construct `COMPREPLY`.
That operation splits candidates that contain spaces.

Dynamic completion output must use an equivalent record-preserving path.
It must not become unquoted input to a second shell evaluation.

### Zsh

Zsh `_arguments` evaluates some value expressions a second time.
Escaping only selected metacharacters is not sufficient.

The Zsh provider must:

1. Normalize each candidate.
2. Quote the complete candidate for the `_arguments` evaluation.
3. Quote that representation for the outer generated script.
4. Escape an apostrophe at each applicable single-quoted boundary.
5. Encode descriptions separately for their nested double-quoted context.
6. Escape description backslashes before quotes and other description metacharacters.

This design keeps pipes, control operators, globs, tildes, variables, and substitutions literal.

### Fish

The Fish provider emits candidates with `printf`.
Fish then consumes each output line as one candidate record.

The Fish provider must:

1. Normalize each candidate.
2. Pass each candidate as a separate single-quoted `printf` argument.
3. Escape backslashes and apostrophes for Fish single-quoted strings.
4. Normalize descriptions before producing `candidate<TAB>description` output.

The candidate must not contain a line feed or tab after normalization.

### PowerShell

The PowerShell provider constructs `CompletionResult` objects.

The PowerShell provider must:

1. Normalize completion text.
2. Emit each value as a PowerShell single-quoted string.
3. Encode each single-quote character by doubling it.
   PowerShell also treats the typographic quotes U+2018, U+2019, U+201A, and U+201B as single quotes.
   Localized descriptions often contain these characters.
4. Normalize tooltip line endings.
5. Escape `$wordToComplete` with `WildcardPattern.Escape` before using `-like`.

The final rule makes typed `*`, `?`, and `[` characters literal prefix text.

### Nushell

The Nushell provider currently delegates completion to the application through `[suggest]`.
It does not embed completion source values in the generated script.

The provider must continue to consume dynamic results as records.
It must not evaluate a returned candidate as Nushell source.

## Static and dynamic completion paths

Static and dynamic describe when the provider resolves a completion source.
They do not define whether completion source output is trusted.

The same data rules apply to both paths:

- Treat each result as one record.
- Normalize record separators.
- Quote data for the destination shell context.
- Do not evaluate returned text as shell source.

Providers should share normalization behavior where shell protocols have the same constraints.
Providers must keep shell-specific quoting in the provider implementation.

## Test strategy

### Provider contract

The escaping contract test enumerates `CompletionsCommandParser.ShellProviders`.
This enumeration automatically adds a test case when a provider is registered.

The common payload set must include:

- Spaces.
- Apostrophes and double quotes.
- Backslashes.
- Variable and command substitution syntax.
- Backticks.
- Pipes and control operators.
- Parentheses, brackets, and colons.
- Glob characters.
- Carriage returns, line feeds, and tabs.
- Different label, insertion text, and documentation values.

Snapshots verify the generated shell representation.

### Execution tests

Snapshots do not prove that a shell preserves candidate boundaries.
Where a shell executable is available, tests should:

1. Generate the completion script.
2. Parse or source the script.
3. Trigger the completion path.
4. Capture the resulting candidates.
5. Compare each candidate with the normalized expected value.
6. Verify that substitution payloads create no side effects.

Zsh tests must exercise the `_arguments` evaluation layer.
Bash tests must exercise `compgen -W`.
PowerShell tests must include unmatched wildcard syntax such as `[`.
At least one execution test for each provider must include completion
documentation containing shell metacharacters and record separators.
If a required shell executable is unavailable, the test must be reported as
skipped with the missing tool named; it must not pass by returning without
assertions.

## Acceptance criteria

A provider satisfies this design when:

- Each uncontrolled completion result produces one candidate.
- The candidate equals the normalized insertion text.
- Completion documentation cannot change candidate boundaries.
- Shell metacharacters remain literal.
- No candidate causes command execution or shell expansion.
- Adding a provider automatically adds the common escaping contract test.
