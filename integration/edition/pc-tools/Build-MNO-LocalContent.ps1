#Requires -Version 5.1
<#
.SYNOPSIS
Assembles a fresh MNO item staging tree from verified local sources.
.DESCRIPTION
Reads the portable files, installed Workshop sources and original game data.
Writes only a new staging directory and a new receipt outside those inputs.
It never downloads, installs, edits game/Workshop files or changes Mod Manager.
Successful assembly is not a licence grant or a PC/gameplay acceptance result.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)][string]$Plan,
    [Parameter(Mandatory=$true)][string]$PortableRoot,
    [Parameter(Mandatory=$true)][string]$GameRoot,
    [Parameter(Mandatory=$true)][string]$WorkshopRoot,
    [Parameter(Mandatory=$true)][string]$OutputRoot,
    [Parameter(Mandatory=$true)][string]$ReceiptPath,
    [string]$PortableManifest = ''
)
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

function Full-Path([string]$Path) {
    return [IO.Path]::GetFullPath($Path).TrimEnd([char[]]@('\','/'))
}
function Is-Within([string]$Path, [string]$Root) {
    return $Path.Equals($Root, [StringComparison]::OrdinalIgnoreCase) -or
        $Path.StartsWith($Root + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)
}
function Assert-NoReparse([string]$Path) {
    $probe = $Path
    while ($probe) {
        if (Test-Path -LiteralPath $probe) {
            $attributes = [IO.File]::GetAttributes($probe)
            if (($attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0) {
                throw "Reparse point is not an accepted input/output ancestor: $probe"
            }
        }
        $parent = [IO.Path]::GetDirectoryName($probe)
        if ($parent -eq $probe) { break }
        $probe = $parent
    }
}
function Relative-Path([string]$Path) {
    if ([string]::IsNullOrWhiteSpace($Path) -or $Path.Contains('\') -or $Path.Contains(':') -or
        [IO.Path]::IsPathRooted($Path) -or $Path -match '[\x00-\x1f<>"|?*]') {
        throw "Unsafe relative path: $Path"
    }
    foreach ($part in $Path.Split('/')) {
        if ($part -eq '' -or $part -eq '.' -or $part -eq '..' -or $part -match '[ .]$' -or
            $part -match '^(?i:CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])(?:\.|$)') {
            throw "Non-portable relative path: $Path"
        }
    }
    return $Path
}
function Hash-Bytes([byte[]]$Bytes) {
    $algorithm = [Security.Cryptography.SHA256]::Create()
    try { return ([BitConverter]::ToString($algorithm.ComputeHash($Bytes))).Replace('-', '').ToLowerInvariant() }
    finally { $algorithm.Dispose() }
}
function File-Hash([string]$Path) {
    return (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash.ToLowerInvariant()
}
function Is-Integer($Value) { return ($Value -is [int] -or $Value -is [long]) }
function Read-JsonStrict([byte[]]$Bytes) {
    if ($Bytes.Length -gt 33554432) { throw 'JSON input exceeds 32 MiB.' }
    $text = [Text.UTF8Encoding]::new($false,$true).GetString($Bytes).TrimStart([char]0xfeff)
    # A linear scanner catches duplicate decoded keys before ConvertFrom-Json can
    # silently discard them on Windows PowerShell5.1. Values are never executed.
    # Compile the small guard once; scanning multi-megabyte plans in a PowerShell
    # token loop caused unnecessary multi-minute startup time.
    if (-not ('SEST.MnoJsonKeyGuardV1' -as [type])) {
        Add-Type -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.Text;
namespace SEST {
    public static class MnoJsonKeyGuardV1 {
        sealed class Context {
            internal char Kind;
            internal bool Key;
            internal HashSet<string> Keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            internal Context(char kind) { Kind = kind; Key = kind == '{'; }
        }
        public static void Check(string text) {
            var stack = new Stack<Context>();
            int i = 0;
            while (i < text.Length) {
                char c = text[i++];
                if (c == ' ' || c == '\t' || c == '\r' || c == '\n' || c == ':') continue;
                if (c == '{' || c == '[') {
                    if (stack.Count >= 64) throw new FormatException("JSON nesting exceeds 64 levels.");
                    stack.Push(new Context(c));
                } else if (c == '}' || c == ']') {
                    if (stack.Count == 0) throw new FormatException("Unbalanced JSON.");
                    char kind = stack.Pop().Kind;
                    if ((c == '}' && kind != '{') || (c == ']' && kind != '[')) throw new FormatException("Mismatched JSON brackets.");
                } else if (c == ',') {
                    if (stack.Count > 0 && stack.Peek().Kind == '{') stack.Peek().Key = true;
                } else if (c == '"') {
                    Context context = stack.Count > 0 ? stack.Peek() : null;
                    bool key = context != null && context.Kind == '{' && context.Key;
                    var value = key ? new StringBuilder() : null;
                    bool closed = false;
                    while (i < text.Length) {
                        c = text[i++];
                        if (c == '"') { closed = true; break; }
                        if (c < 32) throw new FormatException("Control character in JSON string.");
                        if (c == '\\') {
                            if (i >= text.Length) throw new FormatException("Incomplete JSON escape.");
                            c = text[i++];
                            switch (c) {
                                case '"': case '\\': case '/': break;
                                case 'b': c = '\b'; break;
                                case 'f': c = '\f'; break;
                                case 'n': c = '\n'; break;
                                case 'r': c = '\r'; break;
                                case 't': c = '\t'; break;
                                case 'u':
                                    if (i + 4 > text.Length) throw new FormatException("Incomplete JSON unicode escape.");
                                    int code = 0;
                                    for (int n = 0; n < 4; n++) {
                                        char h = text[i++];
                                        int digit = h >= '0' && h <= '9' ? h - '0' : h >= 'a' && h <= 'f' ? h - 'a' + 10 : h >= 'A' && h <= 'F' ? h - 'A' + 10 : -1;
                                        if (digit < 0) throw new FormatException("Invalid JSON unicode escape.");
                                        code = code * 16 + digit;
                                    }
                                    c = (char)code; break;
                                default: throw new FormatException("Invalid JSON escape.");
                            }
                        }
                        if (key) value.Append(c);
                    }
                    if (!closed) throw new FormatException("Unterminated JSON string.");
                    if (key) {
                        if (!context.Keys.Add(value.ToString())) throw new FormatException("Duplicate or case-colliding JSON key: " + value);
                        context.Key = false;
                    }
                } else {
                    // ConvertFrom-Json performs full primitive/comma/colon grammar
                    // validation. Reject comments and non-JSON token characters here.
                    if (stack.Count > 0 && stack.Peek().Kind == '{' && stack.Peek().Key) throw new FormatException("JSON object keys must be quoted strings.");
                    if ("-+0123456789.eEtruefalsn".IndexOf(c) < 0) throw new FormatException("Invalid JSON token character.");
                }
            }
            if (stack.Count != 0) throw new FormatException("Unbalanced JSON.");
        }
    }
}
'@
    }
    [SEST.MnoJsonKeyGuardV1]::Check($text)
    return ($text | ConvertFrom-Json)
}
function Row-Map($Rows) {
    $map = [Collections.Generic.Dictionary[string,object]]::new([StringComparer]::OrdinalIgnoreCase)
    foreach ($row in @($Rows)) {
        $rel = Relative-Path $row.path
        if (-not (Is-Integer $row.bytes) -or $row.bytes -lt 0 -or $row.bytes -gt [int]::MaxValue -or
            $row.sha256 -cnotmatch '^[0-9a-f]{64}$') { throw "Invalid file metadata: $rel" }
        if ($map.ContainsKey($rel)) { throw "Duplicate/case-colliding path: $rel" }
        $map.Add($rel, $row)
    }
    return ,$map
}
function Same-Row($Left, $Right) {
    return $Left.path -ceq $Right.path -and $Left.bytes -eq $Right.bytes -and $Left.sha256 -ceq $Right.sha256
}
function Assert-File([string]$Root, $Row) {
    $path = Join-Path $Root (Relative-Path $Row.path)
    Assert-NoReparse $path
    if (-not [IO.File]::Exists($path) -or (Get-Item -LiteralPath $path).Length -ne $Row.bytes -or
        (File-Hash $path) -cne $Row.sha256) { throw "Missing/changed file: $path" }
}
function Assert-Tree([string]$Root, $Rows, [string]$PortableControlHash = '') {
    if (-not [IO.Directory]::Exists($Root)) { throw "Content root is absent: $Root" }
    $map = Row-Map $Rows
    $files = @(Get-ChildItem -LiteralPath $Root -Recurse -Force)
    foreach ($entry in $files) {
        if (($entry.Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0) { throw "Reparse point in tree: $($entry.FullName)" }
    }
    $leaves = @($files | Where-Object { -not $_.PSIsContainer })
    $controlCount = 0
    $control = Join-Path $Root 'portable-distribution.json'
    if ($PortableControlHash -and [IO.File]::Exists($control)) {
        if ($map.ContainsKey('portable-distribution.json') -or (File-Hash $control) -cne $PortableControlHash -or
            @( $leaves | Where-Object { $_.FullName -ceq $control } ).Count -ne 1) {
            throw 'Embedded portable-distribution.json must exactly match the selected external manifest.'
        }
        $controlCount = 1
    }
    if ($leaves.Count -ne $map.Count + $controlCount) { throw "Undeclared/missing files in tree: $Root" }
    foreach ($row in @($Rows)) { Assert-File $Root $row }
}

$temporary = $null
$receiptTemporary = $null
$receiptCommitted = $false
try {
    $Plan = Full-Path $Plan
    $PortableRoot = Full-Path $PortableRoot
    $GameRoot = Full-Path $GameRoot
    $WorkshopRoot = Full-Path $WorkshopRoot
    $OutputRoot = Full-Path $OutputRoot
    $ReceiptPath = Full-Path $ReceiptPath
    if (-not $PortableManifest) { $PortableManifest = Join-Path ([IO.Path]::GetDirectoryName($Plan)) 'portable-distribution.json' }
    $PortableManifest = Full-Path $PortableManifest
    $VanillaRoot = Join-Path $GameRoot 'Sea Power_Data/StreamingAssets/original'
    foreach ($path in @($Plan,$PortableManifest,$PortableRoot,$GameRoot,$WorkshopRoot,$OutputRoot,$ReceiptPath)) {
        Assert-NoReparse $path
    }
    foreach ($root in @($PortableRoot,$GameRoot,$WorkshopRoot,([IO.Path]::GetDirectoryName($Plan)))) {
        if ((Is-Within $OutputRoot $root) -or (Is-Within $root $OutputRoot) -or (Is-Within $ReceiptPath $root)) {
            throw "Output and receipt must be outside protected input trees: $root"
        }
    }
    if ((Is-Within $ReceiptPath $OutputRoot) -or $OutputRoot -eq $ReceiptPath -or
        (Test-Path -LiteralPath $OutputRoot) -or (Test-Path -LiteralPath $ReceiptPath)) {
        throw 'OutputRoot and ReceiptPath must be distinct, new paths; the receipt must be outside the content root.'
    }
    foreach ($root in @($PortableRoot,$GameRoot,$WorkshopRoot)) {
        if (-not [IO.Directory]::Exists($root)) { throw "Required input root is missing: $root" }
    }
    if ((Get-Item -LiteralPath $Plan).Length -gt 134217728) { throw 'Local plan exceeds 128 MiB.' }
    $planBytes = [IO.File]::ReadAllBytes($Plan)
    Write-Host 'Checking local plan and portable manifest...'
    $planData = Read-JsonStrict $planBytes
    if ($planData.format -cne 'mno-local-content-plan/1') { throw 'Unsupported local content plan.' }
    $portableManifestBytes = [IO.File]::ReadAllBytes($PortableManifest)
    if ((Hash-Bytes $portableManifestBytes) -cne $planData.portable_manifest_sha256) { throw 'Portable manifest hash mismatch.' }
    $portable = Read-JsonStrict $portableManifestBytes
    if ($portable.format -cne 'mno-portable-distribution/1' -or
        $portable.build_receipt_sha256 -cne $planData.build_receipt_sha256) { throw 'Portable/build receipt identity mismatch.' }
    $required = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
    $missing = [Collections.Generic.List[string]]::new()
    foreach ($wid in @($planData.required_workshop_ids)) {
        if ($wid -cnotmatch '^[0-9]{9,12}$' -or -not $required.Add($wid)) { throw 'Invalid/duplicate required Workshop ID.' }
        $upstreamDirectory = Join-Path $WorkshopRoot $wid
        Assert-NoReparse $upstreamDirectory
        if (-not [IO.Directory]::Exists($upstreamDirectory) -or
            @(Get-ChildItem -LiteralPath $upstreamDirectory -Force | Select-Object -First 1).Count -eq 0) { $missing.Add($wid) }
    }
    if ($missing.Count -gt 0) { throw ('Required subscribed items are missing: ' + ($missing -join ', ')) }
    $portableIds = @($portable.required_workshop_ids)
    if ($portableIds.Count -ne $required.Count) { throw 'Portable/plan dependency lists differ.' }
    $portableRequired = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
    foreach ($wid in $portableIds) {
        if (-not $portableRequired.Add($wid) -or -not $required.Contains($wid)) { throw 'Portable/plan dependency lists differ or contain duplicates.' }
    }
    $portableMap = Row-Map $portable.files
    $finalMap = Row-Map $planData.files
    $recipeMap = Row-Map $planData.recipes
    if ($portableMap.Count + $recipeMap.Count -ne $finalMap.Count) { throw 'Portable/recipe outputs do not cover final manifest exactly.' }
    foreach ($row in @($portable.files) + @($planData.recipes)) {
        if (-not $finalMap.ContainsKey($row.path) -or -not (Same-Row $row $finalMap[$row.path])) {
            throw "Output manifest mismatch: $($row.path)"
        }
    }
    foreach ($key in $recipeMap.Keys) {
        if ($portableMap.ContainsKey($key)) { throw "Recipe overwrites a portable file: $key" }
    }
    Write-Host "Verifying $($portableMap.Count) portable files..."
    Assert-Tree $PortableRoot $portable.files $planData.portable_manifest_sha256

    # Preflight every exact source before creating any output. Cache the verified bytes
    # so a source changing later cannot alter what is assembled during this run.
    $sourceBytes = @{}
    $sourceRows = @{}
    Write-Host 'Verifying exact Workshop and original-game source files...'
    foreach ($property in $planData.sources.PSObject.Properties) {
        $sid = $property.Name
        if ($sid -cnotmatch '^s[0-9]+$' -or $sourceBytes.ContainsKey($sid)) { throw "Invalid/duplicate source ID: $sid" }
        $row = $property.Value
        $rel = Relative-Path $row.path
        if (-not (Is-Integer $row.bytes) -or $row.bytes -lt 0 -or $row.bytes -gt [int]::MaxValue -or
            $row.sha256 -cnotmatch '^[0-9a-f]{64}$') { throw "Invalid source metadata: $sid" }
        if ($row.root -ceq 'workshop') {
            if ($row.workshop_id -cnotmatch '^[0-9]{9,12}$') { throw "Invalid Workshop source ID: $sid" }
            if (-not $required.Contains($row.workshop_id)) { throw "Source is not a declared Workshop dependency: $sid" }
            $root = Join-Path $WorkshopRoot $row.workshop_id
        } elseif ($row.root -ceq 'vanilla') { $root = $VanillaRoot }
        else { throw "Unknown source root: $($row.root)" }
        $sourcePath = Join-Path $root $rel
        Assert-NoReparse $sourcePath
        if (-not [IO.File]::Exists($sourcePath)) { throw "Required exact source is missing: $sourcePath" }
        $bytes = [IO.File]::ReadAllBytes($sourcePath)
        if ($bytes.Length -ne $row.bytes -or (Hash-Bytes $bytes) -cne $row.sha256) { throw "Source changed since this recipe was built: $sourcePath" }
        $sourceBytes[$sid] = $bytes
        $sourceRows[$sid] = $row
    }
    $views = @{}
    $assembled = @{}
    Write-Host "Assembling $($recipeMap.Count) configuration files in memory..."
    foreach ($recipe in @($planData.recipes)) {
        $stream = [IO.MemoryStream]::new()
        try {
            foreach ($operation in @($recipe.operations)) {
                $names = @($operation.PSObject.Properties.Name)
                if ($names.Count -ne 1) { throw 'Recipe operation must have exactly one kind.' }
                if ($names[0] -ceq 'literal') {
                    $part = [Convert]::FromBase64String($operation.literal)
                    $stream.Write($part, 0, $part.Length)
                } elseif ($names[0] -ceq 'copy') {
                    $copy = $operation.copy
                    if (-not $sourceBytes.ContainsKey($copy.source) -or $copy.lf -isnot [bool] -or
                        -not (Is-Integer $copy.offset) -or -not (Is-Integer $copy.length) -or
                        $copy.offset -lt 0 -or $copy.length -le 0) { throw 'Invalid source copy operation.' }
                    $viewKey = $copy.source + '|' + $copy.lf.ToString()
                    if (-not $views.ContainsKey($viewKey)) {
                        $data = $sourceBytes[$copy.source]
                        if ($copy.lf) {
                            $latin1 = [Text.Encoding]::GetEncoding(28591)
                            $data = $latin1.GetBytes($latin1.GetString($data).Replace("`r`n", "`n"))
                        }
                        $views[$viewKey] = $data
                    }
                    $data = $views[$viewKey]
                    if ([long]$copy.offset + [long]$copy.length -gt $data.Length) { throw 'Copy range exceeds verified source.' }
                    $stream.Write($data, [int]$copy.offset, [int]$copy.length)
                } else { throw 'Unrecognised recipe operation.' }
                if ($stream.Length -gt $recipe.bytes) { throw "Recipe exceeds output length: $($recipe.path)" }
            }
            $result = $stream.ToArray()
        } finally { $stream.Dispose() }
        if ($result.Length -ne $recipe.bytes -or (Hash-Bytes $result) -cne $recipe.sha256) {
            throw "Assembled output hash mismatch: $($recipe.path)"
        }
        $assembled[$recipe.path] = $result
    }
    Write-Host 'Writing and verifying the fresh complete item staging tree...'
    $parent = [IO.Path]::GetDirectoryName($OutputRoot)
    $receiptParent = [IO.Path]::GetDirectoryName($ReceiptPath)
    [IO.Directory]::CreateDirectory($parent) | Out-Null
    [IO.Directory]::CreateDirectory($receiptParent) | Out-Null
    $temporary = Join-Path $parent ('.mno-local-' + [Guid]::NewGuid().ToString('N'))
    [IO.Directory]::CreateDirectory($temporary) | Out-Null
    foreach ($row in @($portable.files)) {
        $dest = Join-Path $temporary $row.path
        [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($dest)) | Out-Null
        [IO.File]::Copy((Join-Path $PortableRoot $row.path), $dest, $false)
    }
    foreach ($recipe in @($planData.recipes)) {
        $dest = Join-Path $temporary $recipe.path
        [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($dest)) | Out-Null
        [IO.File]::WriteAllBytes($dest, $assembled[$recipe.path])
    }
    Assert-Tree $temporary $planData.files
    $receipt = [ordered]@{
        format = 'mno-local-content-receipt/1'
        status = 'assembled-not-installed'
        content_scope = 'complete-item-tree'
        plan_sha256 = Hash-Bytes $planBytes
        portable_manifest_sha256 = $planData.portable_manifest_sha256
        build_receipt_sha256 = $planData.build_receipt_sha256
        files = @($planData.files)
        verified_source_count = $sourceBytes.Count
        required_workshop_ids = @($planData.required_workshop_ids)
        dependency_presence_check = 'nonempty directories; exact bytes verified only for declared sources'
        pc_gameplay_acceptance = 'not-performed'
        legal_scope_note = $planData.legal_scope_note
    }
    $receiptTemporary = Join-Path $receiptParent ('.mno-receipt-' + [Guid]::NewGuid().ToString('N'))
    [IO.File]::WriteAllText($receiptTemporary, (($receipt | ConvertTo-Json -Depth 12) + "`n"), [Text.UTF8Encoding]::new($false))
    [IO.File]::Move($receiptTemporary, $ReceiptPath)
    $receiptTemporary = $null
    $receiptCommitted = $true
    [IO.Directory]::Move($temporary, $OutputRoot)
    $temporary = $null
    Write-Host "Assembled $($finalMap.Count) files in $OutputRoot"
    Write-Host "Receipt: $ReceiptPath"
    Write-Host 'No game or Workshop files were changed. This is not a PC/gameplay acceptance or permission result.'
    exit 0
} catch {
    if ($temporary -and [IO.Directory]::Exists($temporary)) { Remove-Item -LiteralPath $temporary -Recurse -Force }
    if ($receiptTemporary -and [IO.File]::Exists($receiptTemporary)) { Remove-Item -LiteralPath $receiptTemporary -Force }
    if ($receiptCommitted -and -not [IO.Directory]::Exists($OutputRoot)) { Remove-Item -LiteralPath $ReceiptPath -Force }
    Write-Error -Message $_.Exception.Message -ErrorAction Continue
    exit 1
}
