# Adds two profile choices. No load-order activation, downloads or save changes.
[CmdletBinding(SupportsShouldProcess)]
param([string]$PlayerFolder = (Join-Path $env:USERPROFILE 'AppData\LocalLow\Triassic Games\Sea Power'))
$ErrorActionPreference = 'Stop'
if (Get-Process -Name 'Sea Power','SeaPower' -ErrorAction SilentlyContinue) { throw 'Close Sea Power first.' }
$file = (Get-Item -LiteralPath (Join-Path $PlayerFolder 'usersettings.ini')).FullName
$utf8 = [Text.UTF8Encoding]::new($false,$true)
$original = [IO.File]::ReadAllBytes($file)
$text = $utf8.GetString($original).TrimStart([char]0xfeff)
if (!$text.Trim() -or $text.Contains([char]0)) { throw 'Expected nonempty UTF-8 settings.' }
$source = [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'DCM-LAND-PROFILES.ini'),$utf8)
$profiles = [regex]::Split($source.Trim(), '(?m)(?=^\[)') | Where-Object { $_.Trim() }
if ($profiles.Count -ne 2) { throw 'Expected two profile sections.' }
$add = @()
foreach ($block in $profiles) {
    $lines = $block.Trim() -split '\r?\n'
    if ($lines[0] -notmatch '^\[LoadOrderProfile_MNO 1\.2\.2 (DCM Land|Standard)\]$') { throw 'Unexpected section.' }
    $count = if ($Matches[1] -eq 'Standard') {229} else {231}
    if ($lines.Count -ne $count+2 -or $lines[1] -ne "NumberOfModFiles=$count" -or
        $lines[2] -ne 'Mod1Directory=3857664985' -or $lines[3] -ne 'Mod2Directory=3849057685') { throw 'Invalid profile order.' }
    for ($i=1; $i -le $count; $i++) {
        if ($lines[$i+1] -notmatch "^Mod${i}Directory=[0-9]+$") { throw "Invalid mod entry $i" }
    }
    if ($count -eq 231 -and ($lines[231] -ne 'Mod230Directory=3847479552' -or $lines[232] -ne 'Mod231Directory=3849094699')) { throw 'Expected both DCM extensions.' }
    $existing = [regex]::Matches($text,'(?ims)^'+[regex]::Escape($lines[0])+'[ \t]*\r?$.*?(?=^\[|\z)')
    if ($existing.Count -gt 1) { throw 'Duplicate profile names. Settings unchanged.' }
    if ($existing.Count -eq 1) {
        if ($existing[0].Value.Trim().Replace("`r","") -cne $block.Trim().Replace("`r","")) { throw "Existing profile differs: $($lines[0]). Settings unchanged." }
    } else { $add += ($lines -join "`r`n") }
}
if (!$add.Count) { Write-Output 'Both profiles already present.'; return }
if (!$PSCmdlet.ShouldProcess($file,'Back up settings and append missing MNO Land profile choices')) { return }
$temp = "$file.$([guid]::NewGuid()).tmp"
$backup = "$file.MNO-$([guid]::NewGuid()).bak"
try {
    [IO.File]::WriteAllBytes($temp,$original)
    [IO.File]::AppendAllText($temp,"`r`n`r`n"+($add -join "`r`n`r`n")+"`r`n",$utf8)
    if ([Convert]::ToBase64String([IO.File]::ReadAllBytes($file)) -cne [Convert]::ToBase64String($original)) { throw 'Settings changed. Close the game and retry.' }
    [IO.File]::Replace($temp,$file,$backup)
    Write-Output "Profiles added. Backup: $backup"
} finally { if ([IO.File]::Exists($temp)) { [IO.File]::Delete($temp) } }
