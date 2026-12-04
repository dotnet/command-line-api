using namespace System.Management.Automation
using namespace System.Management.Automation.Language

Register-ArgumentCompleter -Native -CommandName 'mycommand' -ScriptBlock {
    param($wordToComplete, $commandAst, $cursorPosition)

    $commandElements = $commandAst.CommandElements
    $command = @(
        'mycommand'
        for ($i = 1; $i -lt $commandElements.Count; $i++) {
            $element = $commandElements[$i]
            if ($element -isnot [StringConstantExpressionAst] -or
                $element.StringConstantType -ne [StringConstantType]::BareWord -or
                $element.Value.StartsWith('-') -or
                $element.Value -eq $wordToComplete) {
                break
            }
            $element.Value
        }) -join ';'

    $completions = @()
    switch ($command) {
        'mycommand' {
            $staticCompletions = @(
                if (-not ($commandElements | Where-Object { $_.Extent.Text -cmatch '^(?:--yaml|--raw)(?:[=:].*)?$' })) {
                    [CompletionResult]::new('--json', '--json', [CompletionResultType]::ParameterName, "--json")
                    [CompletionResult]::new('--json', '-j', [CompletionResultType]::ParameterName, "--json")
                }
                if (-not ($commandElements | Where-Object { $_.Extent.Text -cmatch '^(?:--json|-j)(?:[=:].*)?$' })) {
                    [CompletionResult]::new('--yaml', '--yaml', [CompletionResultType]::ParameterName, "--yaml")
                }
                if (-not ($commandElements | Where-Object { $_.Extent.Text -cmatch '^(?:--json|-j)(?:[=:].*)?$' })) {
                    [CompletionResult]::new('--raw', '--raw', [CompletionResultType]::ParameterName, "--raw")
                }
                [CompletionResult]::new('--format', '--format', [CompletionResultType]::ParameterName, "--format")
                [CompletionResult]::new('--output', '--output', [CompletionResultType]::ParameterName, "--output")
            )
            $completions += $staticCompletions
            break
        }
    }
    $completions | Where-Object -FilterScript { $_.CompletionText -like "$wordToComplete*" } | Sort-Object -Property ListItemText
}
