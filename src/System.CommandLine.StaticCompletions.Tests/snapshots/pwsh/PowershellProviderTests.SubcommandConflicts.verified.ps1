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
                [CompletionResult]::new('--all', '--all', [CompletionResultType]::ParameterName, "--all")
                [CompletionResult]::new('--all', '-a', [CompletionResultType]::ParameterName, "--all")
                [CompletionResult]::new('--keep', '--keep', [CompletionResultType]::ParameterName, "--keep")
                if (-not ($commandElements | Where-Object { $_.Extent.Text -cmatch '^(?:--all|-a)(?:[=:].*)?$' })) {
                    [CompletionResult]::new('sub', 'sub', [CompletionResultType]::ParameterValue, "Conflicts with --all.")
                }
                [CompletionResult]::new('other', 'other', [CompletionResultType]::ParameterValue, "No conflicts.")
            )
            $completions += $staticCompletions
            break
        }
        'mycommand;sub' {
            $staticCompletions = @(
                [CompletionResult]::new('--keep', '--keep', [CompletionResultType]::ParameterName, "--keep")
            )
            $completions += $staticCompletions
            break
        }
        'mycommand;other' {
            $staticCompletions = @(
                [CompletionResult]::new('--all', '--all', [CompletionResultType]::ParameterName, "--all")
                [CompletionResult]::new('--all', '-a', [CompletionResultType]::ParameterName, "--all")
                [CompletionResult]::new('--keep', '--keep', [CompletionResultType]::ParameterName, "--keep")
            )
            $completions += $staticCompletions
            break
        }
    }
    $completions | Where-Object -FilterScript { $_.CompletionText -like "$wordToComplete*" } | Sort-Object -Property ListItemText
}
