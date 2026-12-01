#Requires -Version 5.1
<#
Read-only installed-byte check against an actual candidate build-receipt.json.
The five own DLLs and the native game DLL are read from fixed relative paths.
No process is stopped, no installation changes, and no loaded-state claim is made.
Exit 0: all six files match; 1: missing/mismatch/unreadable; 2: invalid input/output.
-Output writes one new JSON file outside the game and Workshop trees.
#>
param(
    [Parameter(Mandatory=$true)][string]$Receipt,
    [Parameter(Mandatory=$true)][string]$GameRoot,
    [Parameter(Mandatory=$true)][string]$WorkshopRoot,
    [string]$MnoWorkshopItemId = '3812461539',
    [string]$Output = ''
)
$ErrorActionPreference = 'Stop'

function Read-StrictJson([string]$Text) {
    # ConvertFrom-Json in Windows PowerShell can discard repeated keys. Scan
    # object keys first, including escaped keys, and reject case collisions too.
    $pattern = '\G(?:\s+|"(?:[^"\\\x00-\x1f]|\\(?:["\\/bfnrt]|u[0-9a-fA-F]{4}))*"|-?(?:0|[1-9][0-9]*)(?:\.[0-9]+)?(?:[eE][+-]?[0-9]+)?|true|false|null|[{}\[\],:])'
    $lexer = [regex]::new($pattern)
    $stack = [Collections.Generic.Stack[object]]::new()
    $offset = 0
    while ($offset -lt $Text.Length) {
        $tokenMatch = $lexer.Match($Text, $offset)
        if (!$tokenMatch.Success -or $tokenMatch.Index -ne $offset) { throw ('Invalid JSON token at offset ' + $offset) }
        $token = $tokenMatch.Value
        $offset += $token.Length
        if ([string]::IsNullOrWhiteSpace($token)) { continue }
        if ($token -eq '{' -or $token -eq '[') {
            if ($stack.Count -ge 64) { throw 'Receipt JSON nesting exceeds 64 levels.' }
            $stack.Push(@{Kind=$token; ExpectKey=($token -eq '{'); Keys=[Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)})
        } elseif ($token -eq '}' -or $token -eq ']') {
            if ($stack.Count -eq 0) { throw 'Unbalanced receipt JSON.' }
            $context = $stack.Pop()
            if (($token -eq '}' -and $context.Kind -ne '{') -or ($token -eq ']' -and $context.Kind -ne '[')) { throw 'Mismatched receipt JSON brackets.' }
        } elseif ($token -eq ',') {
            if ($stack.Count -gt 0 -and $stack.Peek().Kind -eq '{') { $stack.Peek().ExpectKey = $true }
        } elseif ($token.StartsWith('"') -and $stack.Count -gt 0) {
            $context = $stack.Peek()
            if ($context.Kind -eq '{' -and $context.ExpectKey) {
                $key = ('{"k":' + $token + '}' | ConvertFrom-Json).k
                if (!$context.Keys.Add([string]$key)) { throw ('Duplicate or case-colliding JSON key: ' + $key) }
                $context.ExpectKey = $false
            }
        }
    }
    if ($stack.Count -ne 0) { throw 'Unbalanced receipt JSON.' }
    return ($Text | ConvertFrom-Json)
}

function Checked-Hash($Value, [string]$Name) {
    if ($Value -isnot [string] -or $Value -cnotmatch '\A[0-9a-fA-F]{64}\z') { throw ('Invalid SHA-256 for ' + $Name) }
    return $Value.ToLowerInvariant()
}

function Existing-Directory([string]$Path, [string]$Name) {
    $item = Get-Item -LiteralPath $Path -ErrorAction Stop
    if ($item -isnot [IO.DirectoryInfo]) { throw ($Name + ' must be an existing filesystem directory.') }
    return $item.FullName
}

function Path-IsWithin([string]$Path, [string]$Root) {
    $prefix = $Root.TrimEnd([char[]]'\/') + [IO.Path]::DirectorySeparatorChar
    return $Path.Equals($Root, [StringComparison]::OrdinalIgnoreCase) -or $Path.StartsWith($prefix, [StringComparison]::OrdinalIgnoreCase)
}

try {
    [UInt64]$itemNumber = 0
    if ($MnoWorkshopItemId -cnotmatch '\A[1-9][0-9]{5,19}\z' -or -not [UInt64]::TryParse($MnoWorkshopItemId, [ref]$itemNumber)) { throw 'MnoWorkshopItemId must be a positive numeric Steam Workshop ID (6-20 digits within UInt64).' }
    $game = Existing-Directory $GameRoot 'GameRoot'
    $workshop = Existing-Directory $WorkshopRoot 'WorkshopRoot'
    $receiptPath = (Get-Item -LiteralPath $Receipt -ErrorAction Stop).FullName
    $receiptBytes = [IO.File]::ReadAllBytes($receiptPath)
    if ($receiptBytes.Length -gt 4194304) { throw 'Receipt exceeds the 4 MiB input limit.' }
    $text = [Text.UTF8Encoding]::new($false, $true).GetString($receiptBytes).TrimStart([char]0xfeff)
    $receiptData = Read-StrictJson $text
    if ($receiptData -isnot [Management.Automation.PSCustomObject] -or $receiptData.format -isnot [ValueType] -or $receiptData.format -is [bool] -or $receiptData.format -ne 1) { throw 'Expected a format 1 build-receipt.json object.' }
    if ($receiptData.files -isnot [Management.Automation.PSCustomObject]) { throw 'Receipt files must be an object.' }
    $own = [ordered]@{
        'AnchorChain.dll' = @($game, 'BepInEx/config/SEST-BetaAnchorChain/AnchorChain.dll')
        'SEST.BetaSafeBootstrap.dll' = @($game, 'BepInEx/plugins/SEST.BetaSafeBootstrap.dll')
        'SEST.RuntimeFixes.dll' = @($workshop, ($MnoWorkshopItemId + '/plugins/SEST.RuntimeFixes.dll'))
        'SEST.ContactsFix.dll' = @($workshop, ($MnoWorkshopItemId + '/plugins/SEST.ContactsFix.dll'))
        'SEST.IdentifyDataPaths.dll' = @($workshop, ($MnoWorkshopItemId + '/plugins/SEST.IdentifyDataPaths.dll'))
    }
    $names = @($receiptData.files.PSObject.Properties.Name)
    if ($names.Count -ne $own.Count -or @($names | Where-Object { @($own.Keys) -cnotcontains $_ }).Count -ne 0) { throw 'Receipt files must contain exactly the five recognised MNO payload names.' }
    $expected = @{}
    foreach ($name in $own.Keys) { $expected[$name] = Checked-Hash $receiptData.files.PSObject.Properties[$name].Value $name }
    $nativeName = 'Seapower-Scripts.dll'
    $expected[$nativeName] = Checked-Hash $receiptData.target_game_sha256 'target_game_sha256'
    if ($null -ne $receiptData.captured_references) {
        $nativeReference = $receiptData.captured_references.PSObject.Properties[$nativeName]
        if ($null -eq $nativeReference) { throw 'captured_references must include Seapower-Scripts.dll.' }
        if ((Checked-Hash $nativeReference.Value $nativeName) -ne $expected[$nativeName]) { throw 'Receipt target_game_sha256 conflicts with captured_references.' }
    }
    $outputPath = $null
    if ($Output) {
        $outputPath = [IO.Path]::GetFullPath($Output)
        if ((Path-IsWithin $outputPath $game) -or (Path-IsWithin $outputPath $workshop)) { throw 'Output must be outside the game and Workshop directories.' }
        if (Test-Path -LiteralPath $outputPath) { throw 'Output already exists; choose a new JSON filename.' }
        if (!(Test-Path -LiteralPath ([IO.Path]::GetDirectoryName($outputPath)) -PathType Container)) { throw 'Output parent directory must exist.' }
    }
    $started = (Get-Date).ToUniversalTime().ToString('o')
    $map = [ordered]@{}
    foreach ($name in $own.Keys) { $map[$name] = $own[$name] }
    $map[$nativeName] = @($game, 'Sea Power_Data/Managed/Seapower-Scripts.dll')
    $rows = @(foreach ($name in $map.Keys) {
        $path = Join-Path $map[$name][0] $map[$name][1]
        $actual = $null
        $status = 'missing'
        $readError = $null
        try {
            if (Test-Path -LiteralPath $path -PathType Leaf) {
                $actual = (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash.ToLowerInvariant()
                $status = if ($actual -eq $expected[$name]) { 'match' } else { 'mismatch' }
            }
        } catch { $status = 'unreadable'; $readError = $_.Exception.Message }
        [pscustomobject][ordered]@{ name=$name; relative_path=$map[$name][1]; expected_sha256=$expected[$name]; observed_sha256=$actual; status=$status; error=$readError }
    })
    $allMatch = @($rows | Where-Object { $_.status -ne 'match' }).Count -eq 0
    $sha = [Security.Cryptography.SHA256]::Create()
    try { $receiptHash = [BitConverter]::ToString($sha.ComputeHash($receiptBytes)).Replace('-', '').ToLowerInvariant() } finally { $sha.Dispose() }
    $result = [ordered]@{
        format='mno-installed-payload-check/1'; started_utc=$started; completed_utc=(Get-Date).ToUniversalTime().ToString('o')
        receipt_sha256=$receiptHash; game_root=$game; workshop_root=$workshop; mno_workshop_item_id=$MnoWorkshopItemId
        scope='Installed file bytes at the time of reading; this is not proof that the DLLs loaded.'
        loaded_state='not_assessed'; gameplay_acceptance='not_assessed'; all_installed_hashes_match_receipt=$allMatch; files=$rows
    }
    if ($outputPath) {
        $bytes = [Text.UTF8Encoding]::new($false).GetBytes(($result | ConvertTo-Json -Depth 8) + [Environment]::NewLine)
        $stream = [IO.File]::Open($outputPath, [IO.FileMode]::CreateNew, [IO.FileAccess]::Write, [IO.FileShare]::None)
        try { $stream.Write($bytes, 0, $bytes.Length) } finally { $stream.Dispose() }
    }
    Write-Host ($rows | Select-Object name,status,expected_sha256,observed_sha256 | Format-Table -AutoSize -Wrap | Out-String -Width 260)
    Write-Host 'Scope: installed bytes only. Loaded state and gameplay acceptance were not assessed.'
    if ($outputPath) { Write-Host ('Saved: ' + $outputPath) }
    if ($allMatch) { exit 0 } else { exit 1 }
} catch {
    [Console]::Error.WriteLine('Installed payload verification failed: ' + $_.Exception.Message)
    exit 2
}
