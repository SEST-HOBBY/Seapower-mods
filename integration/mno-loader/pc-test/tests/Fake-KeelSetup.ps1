# Test stand-in for clicking Install or Restore in KeelSetup.exe, for the
# offline self-test on a made-up game folder. It makes the same file changes
# as Keel Setup (stub into BepInEx\plugins, patcher into BepInEx\patchers,
# Anchor Chain's preloader renamed to .keel-off, a record in keel-setup.txt
# that Restore undoes), written for this test; it contains no Keel code.
# MNO_FAKE_SETUP=noop: the window was closed without a click.
# MNO_FAKE_SETUP=abort: Install is clicked, then the step's console is closed
# while the window is still open (the whole PowerShell process ends).
param([string]$GameRoot, [string]$KeelFolder, [ValidateSet('Install', 'Restore')][string]$Action)
$ErrorActionPreference = 'Stop'
if ($env:MNO_FAKE_SETUP -eq 'noop') { Write-Host "(fake Keel Setup: closed without $Action)"; return }
function J { $p = [string]$args[0]; for ($i = 1; $i -lt $args.Count; $i++) { $p = [IO.Path]::Combine($p, [string]$args[$i]) }; return $p }
$record = J $GameRoot 'keel-setup.txt'
$plugins = J $GameRoot 'BepInEx' 'plugins'
$patchers = J $GameRoot 'BepInEx' 'patchers'
if ($Action -eq 'Install') {
    $lines = New-Object 'System.Collections.Generic.List[string]'
    $stub = J $plugins 'SeaPowerKeel.Stub.dll'
    if (!(Test-Path $stub)) { $lines.Add("created`tBepInEx\plugins\SeaPowerKeel.Stub.dll") }
    Copy-Item (J $KeelFolder 'copy-to-BepInEx-plugins' 'SeaPowerKeel.Stub.dll') $stub -Force
    New-Item -ItemType Directory -Path $patchers -Force | Out-Null
    $patcher = J $patchers 'SeaPowerKeel.Patcher.dll'
    if (!(Test-Path $patcher)) { $lines.Add("created`tBepInEx\patchers\SeaPowerKeel.Patcher.dll") }
    Copy-Item (J $KeelFolder 'SeaPowerKeel.Patcher.dll') $patcher -Force
    $pre = J $plugins 'AnchorChain.Preloader.dll'
    if (Test-Path $pre) { $lines.Add("renamed`tBepInEx\plugins\AnchorChain.Preloader.dll"); Move-Item $pre ($pre + '.keel-off') -Force }
    [IO.File]::WriteAllLines($record, $lines)
    Write-Host '(fake Keel Setup: Done.)'
    if ($env:MNO_FAKE_SETUP -eq 'abort') { Write-Host '(console closed while Keel Setup was open)'; [Environment]::Exit(1) }
    return
}
if (!(Test-Path $record)) { return }
# As Keel Setup's Restore: its patcher's .old copy and BepInEx's plugin cache go too.
$old = J $patchers 'SeaPowerKeel.Patcher.dll.old'
if (Test-Path $old) { Remove-Item $old -Force }
$entries = @([IO.File]::ReadAllLines($record)); [array]::Reverse($entries)
foreach ($line in $entries) {
    $parts = $line.Split("`t")
    if ($parts.Count -ne 2) { continue }
    $path = J $GameRoot ($parts[1].Replace('\', [IO.Path]::DirectorySeparatorChar))
    if ($parts[0] -eq 'created' -and (Test-Path $path)) {
        Remove-Item $path -Force
        $dir = Split-Path -Parent $path
        if (@(Get-ChildItem $dir -Force).Count -eq 0) { Remove-Item $dir -Force }
    }
    elseif ($parts[0] -eq 'renamed' -and (Test-Path ($path + '.keel-off')) -and !(Test-Path $path)) { Move-Item ($path + '.keel-off') $path }
}
Remove-Item $record -Force
$cache = J $GameRoot 'BepInEx' 'cache' 'chainloader_typeloader.dat'
if (Test-Path $cache) { Remove-Item $cache -Force }
Write-Host '(fake Keel Setup: Everything Keel''s setup changed is back as it was.)'
