# Checks the PC test scripts: every .ps1 parses, uses no syntax or cmdlet
# parameter that Windows PowerShell 5.1 lacks, and every shipped text file
# is plain ASCII. In a built pack (a folder with pack-manifest.json) the
# .ps1, .cmd and .txt files must also be CRLF; in the repository the .ps1
# files must be. Runs on PowerShell 7 (its parser knows the newer syntax,
# so it can find it).
#
#   pwsh -NoProfile -File Lint-Scripts.ps1 [folder]
param([string]$Folder = (Split-Path -Parent $PSScriptRoot))
$ErrorActionPreference = 'Stop'
$failures = New-Object 'System.Collections.Generic.List[string]'
$isPack = Test-Path -LiteralPath (Join-Path $Folder 'pack-manifest.json')
$files = @(Get-ChildItem -LiteralPath $Folder -File | Where-Object { $_.Extension -in @('.ps1', '.cmd', '.txt', '.ini') })
if ($isPack) { $files += @(Get-ChildItem -LiteralPath (Join-Path $Folder 'payload') -Recurse -File -Filter '*.ini') }
$checked = 0
foreach ($f in $files) {
    $bytes = [IO.File]::ReadAllBytes($f.FullName)
    for ($i = 0; $i -lt $bytes.Length; $i++) {
        if ($bytes[$i] -gt 0x7e -or ($bytes[$i] -lt 0x20 -and $bytes[$i] -notin @(9, 10, 13))) { $failures.Add("$($f.Name): byte 0x{0:x2} at offset $i is not plain ASCII" -f $bytes[$i]); break }
    }
    $needCrlf = ($f.Extension -eq '.ps1') -or ($isPack -and $f.Extension -in @('.cmd', '.txt'))
    if ($needCrlf) {
        for ($i = 0; $i -lt $bytes.Length; $i++) {
            if ($bytes[$i] -eq 10 -and ($i -eq 0 -or $bytes[$i - 1] -ne 13)) { $failures.Add("$($f.Name): line ending at offset $i is LF, not CRLF"); break }
        }
    }
    if ($f.Extension -ne '.ps1') { continue }
    $checked++
    $tokens = $null; $errors = $null
    $ast = [System.Management.Automation.Language.Parser]::ParseFile($f.FullName, [ref]$tokens, [ref]$errors)
    foreach ($e in $errors) { $failures.Add("$($f.Name):$($e.Extent.StartLineNumber): parse error: $($e.Message)") }
    $newer = $ast.FindAll({ param($n)
            $n -is [System.Management.Automation.Language.TernaryExpressionAst] -or
            $n -is [System.Management.Automation.Language.PipelineChainAst] -or
            ($n -is [System.Management.Automation.Language.BinaryExpressionAst] -and $n.Operator -eq 'QuestionQuestion') -or
            ($n -is [System.Management.Automation.Language.AssignmentStatementAst] -and $n.Operator -eq 'QuestionQuestionEquals') -or
            ($n -is [System.Management.Automation.Language.MemberExpressionAst] -and $n.NullConditional) -or
            ($n -is [System.Management.Automation.Language.IndexExpressionAst] -and $n.NullConditional)
        }, $true)
    foreach ($n in $newer) { $failures.Add("$($f.Name):$($n.Extent.StartLineNumber): PowerShell 7 only syntax: $($n.Extent.Text)") }
    # Cmdlet parameters and .NET members Windows PowerShell 5.1 (.NET Framework) does not have.
    $bad = @{
        'ConvertFrom-Json' = @('AsHashtable', 'Depth', 'NoEnumerate')
        'Get-Content' = @('AsByteStream')
        'Set-Content' = @('AsByteStream')
        'Join-Path' = @('AdditionalChildPath')
        'ForEach-Object' = @('Parallel')
        'Get-ChildItem' = @('FollowSymlink')
        'Remove-Item' = @('ProgressAction')
        'Test-Path' = @('OlderThan', 'NewerThan')
    }
    foreach ($c in $ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.CommandAst] }, $true)) {
        $name = $c.GetCommandName()
        if ($name -in @('Test-Json', 'Get-Error', 'ConvertFrom-Markdown', 'Join-String')) { $failures.Add("$($f.Name):$($c.Extent.StartLineNumber): $name is not in Windows PowerShell 5.1") }
        if ($name -and $bad.ContainsKey($name)) {
            foreach ($p in $c.CommandElements | Where-Object { $_ -is [System.Management.Automation.Language.CommandParameterAst] }) {
                if ($bad[$name] -contains $p.ParameterName) { $failures.Add("$($f.Name):$($c.Extent.StartLineNumber): $name -$($p.ParameterName) is not in Windows PowerShell 5.1") }
            }
            if ($name -eq 'Join-Path' -and @($c.CommandElements | Where-Object { $_ -isnot [System.Management.Automation.Language.CommandParameterAst] }).Count -gt 3) {
                $failures.Add("$($f.Name):$($c.Extent.StartLineNumber): Join-Path with more than two parts needs PowerShell 6")
            }
        }
        foreach ($p in $c.CommandElements | Where-Object { $_ -is [System.Management.Automation.Language.StringConstantExpressionAst] }) {
            if ($p.Value -match '^(?i)utf8NoBOM$|^(?i)utf8BOM$') { $failures.Add("$($f.Name):$($c.Extent.StartLineNumber): encoding $($p.Value) is PowerShell 6+") }
        }
    }
    foreach ($m in $ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.InvokeMemberExpressionAst] -and $n.Static }, $true)) {
        $member = $m.Member.Extent.Text
        if ($member -in @('GetRelativePath', 'IsPathFullyQualified', 'Join', 'TrimEndingDirectorySeparator') -and $m.Expression.Extent.Text -match 'Path') {
            $failures.Add("$($f.Name):$($m.Extent.StartLineNumber): [IO.Path]::$member is not in .NET Framework 4.8")
        }
    }
    foreach ($t in $tokens) {
        if ($t.Kind -eq 'Identifier' -and $t.Text -eq 'clean') { $failures.Add("$($f.Name):$($t.Extent.StartLineNumber): clean blocks are PowerShell 7.3+") }
    }
}
if ($checked -eq 0) { $failures.Add("No .ps1 file in $Folder") }
if ($failures.Count) {
    foreach ($x in $failures) { Write-Host "FAIL $x" }
    Write-Host "Lint: $($failures.Count) problem(s) in $($files.Count) files."
    exit 1
}
Write-Host "Lint: $checked scripts parse; $($files.Count) files are plain ASCII with the right line endings; no PowerShell 6+ syntax or parameters."
