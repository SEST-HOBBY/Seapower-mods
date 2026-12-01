#Requires -Version 5.1
# SEST-DEV. Shared, filesystem-only validation for the explicit MNO migration.
function MJoin { $p=[string]$args[0]; for($i=1;$i -lt $args.Count;$i++){ $p=[IO.Path]::Combine($p,[string]$args[$i]) }; $p }
function MHash([string]$Path) {
    MNoLink $Path
    if (Test-Path -LiteralPath $Path -PathType Container) { throw "Expected a regular file, found a directory: $Path" }
    if (!(Test-Path -LiteralPath $Path -PathType Leaf)) { return '' }
    (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash.ToLowerInvariant()
}
function MNoLink([string]$Path) {
    $p=[IO.Path]::GetFullPath($Path)
    while ($p) {
        $item=Get-Item -LiteralPath $p -Force -ErrorAction SilentlyContinue
        if ($item -and ($item.Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0) { throw "Links and junctions are not accepted: $p" }
        $parent=[IO.Path]::GetDirectoryName($p)
        if ($parent -eq $p) { break }; $p=$parent
    }
}
function MWithin([string]$Path,[string]$Root) {
    $Path.Equals($Root,[StringComparison]::OrdinalIgnoreCase) -or $Path.StartsWith($Root.TrimEnd([char[]]'\/')+[IO.Path]::DirectorySeparatorChar,[StringComparison]::OrdinalIgnoreCase)
}
function MRoot([string]$Path,[bool]$MustExist=$true) {
    if ([string]::IsNullOrWhiteSpace($Path)) { throw 'Explicit nonempty filesystem roots are required.' }
    $p=[IO.Path]::GetFullPath($Path).TrimEnd([char[]]'\/'); MNoLink $p
    if ($MustExist -and !(Test-Path -LiteralPath $p -PathType Container)) { throw "Directory does not exist: $p" }
    if ($p -eq [IO.Path]::GetPathRoot($p).TrimEnd([char[]]'\/')) { throw 'A filesystem root is not a permitted installation directory.' }
    $p
}
function MRead([string]$Path,[switch]$Bound) {
    MNoLink $Path
    if((Get-Item -LiteralPath $Path -Force).Length -gt 16777216){throw 'JSON exceeds the 16 MiB input limit.'}
    $bytes=[IO.File]::ReadAllBytes($Path)
    if ($bytes.Length -gt 16777216) { throw 'JSON exceeds the 16 MiB input limit.' }
    $text=[Text.UTF8Encoding]::new($false,$true).GetString($bytes).TrimStart([char]0xfeff)
    # The former PowerShell token loop took minutes on a real item manifest.
    # Compile only this own-code, bounded grammar/key guard, never a game DLL.
    # Full grammar validation also removes parser-version differences such as
    # accepting comments, trailing commas or unquoted property names.
    if(-not ('SEST.MnoMigrationJsonV1' -as [type])) {
        Add-Type -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.Text;
namespace SEST {
    public sealed class MnoMigrationJsonV1 {
        readonly string text; int at;
        MnoMigrationJsonV1(string source) { text = source; }
        void Fail(string message) { throw new FormatException(message + " at JSON offset " + at); }
        void Space() { while (at < text.Length && (text[at] == ' ' || text[at] == '\t' || text[at] == '\r' || text[at] == '\n')) at++; }
        bool Take(char c) { if (at < text.Length && text[at] == c) { at++; return true; } return false; }
        void Need(char c) { if (!Take(c)) Fail("Expected '" + c + "'"); }
        bool Digit() { return at < text.Length && text[at] >= '0' && text[at] <= '9'; }
        string StringValue(bool retain) {
            Need('"'); var value = retain ? new StringBuilder() : null;
            while (at < text.Length) {
                char c = text[at++];
                if (c == '"') return retain ? value.ToString() : null;
                if (c < 32) Fail("Control character in JSON string");
                if (c == '\\') {
                    if (at == text.Length) Fail("Incomplete JSON escape");
                    c = text[at++];
                    switch (c) {
                        case '"': case '\\': case '/': break;
                        case 'b': c = '\b'; break; case 'f': c = '\f'; break;
                        case 'n': c = '\n'; break; case 'r': c = '\r'; break; case 't': c = '\t'; break;
                        case 'u':
                            if (at + 4 > text.Length) Fail("Incomplete Unicode escape");
                            int code = 0;
                            for (int n = 0; n < 4; n++) {
                                char h = text[at++];
                                int d = h >= '0' && h <= '9' ? h - '0' : h >= 'a' && h <= 'f' ? h - 'a' + 10 : h >= 'A' && h <= 'F' ? h - 'A' + 10 : -1;
                                if (d < 0) Fail("Invalid Unicode escape"); code = code * 16 + d;
                            }
                            c = (char)code; break;
                        default: Fail("Invalid JSON escape"); break;
                    }
                }
                if (retain) value.Append(c);
            }
            Fail("Unterminated JSON string"); return null;
        }
        void Word(string word) {
            if (at + word.Length > text.Length || string.CompareOrdinal(text, at, word, 0, word.Length) != 0) Fail("Invalid JSON primitive");
            at += word.Length;
        }
        void Number() {
            Take('-');
            if (Take('0')) { if (Digit()) Fail("Leading zero in JSON number"); }
            else { if (!Digit()) Fail("Invalid JSON number"); while (Digit()) at++; }
            if (Take('.')) { if (!Digit()) Fail("Missing JSON fraction"); while (Digit()) at++; }
            if (Take('e') || Take('E')) { if (!Take('+')) Take('-'); if (!Digit()) Fail("Missing JSON exponent"); while (Digit()) at++; }
        }
        void Value(int depth) {
            Space(); if (at >= text.Length) Fail("Missing JSON value");
            char c = text[at];
            if (c == '{' || c == '[') {
                if (depth >= 64) Fail("JSON nesting exceeds 64 levels");
                at++; Space();
                if (c == '{') {
                    var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    if (Take('}')) return;
                    while (true) {
                        Space(); string key = StringValue(true);
                        if (!keys.Add(key)) Fail("Duplicate or case-colliding JSON key: " + key);
                        Space(); Need(':'); Value(depth + 1); Space();
                        if (Take('}')) return; Need(',');
                    }
                } else {
                    if (Take(']')) return;
                    while (true) { Value(depth + 1); Space(); if (Take(']')) return; Need(','); }
                }
            }
            else if (c == '"') StringValue(false);
            else if (c == 't') Word("true"); else if (c == 'f') Word("false"); else if (c == 'n') Word("null");
            else if (c == '-' || Digit()) Number(); else Fail("Invalid JSON token");
        }
        public static void Check(string text) {
            var parser = new MnoMigrationJsonV1(text); parser.Value(0); parser.Space();
            if (parser.at != text.Length) parser.Fail("Trailing JSON content");
        }
    }
}
'@
    }
    [SEST.MnoMigrationJsonV1]::Check($text)
    $document=$text | ConvertFrom-Json
    if($Bound){
        $algorithm=[Security.Cryptography.SHA256]::Create()
        try{$hash=[BitConverter]::ToString($algorithm.ComputeHash($bytes)).Replace('-','').ToLowerInvariant()}finally{$algorithm.Dispose()}
        [pscustomobject]@{document=$document;sha256=$hash}
    }else{$document}
}
function MFormat1($Value){if(($Value -isnot [int] -and $Value -isnot [long]) -or $Value -ne 1){throw 'Expected numeric format 1.'}}
function MSha($Value) {
    if ($Value -isnot [string] -or $Value -cnotmatch '\A[0-9a-f]{64}\z') { throw 'Expected a lowercase SHA-256.' }; $Value
}
function MId([string]$Value) {
    [UInt64]$number=0
    if ($Value -cnotmatch '\A[1-9][0-9]{5,19}\z' -or ![UInt64]::TryParse($Value,[ref]$number)) { throw 'Supply the real decimal Workshop ID (6-20 digits, UInt64); no placeholders.' }; $Value
}
function MRelative($Path) {
    if ($Path -isnot [string] -or !$Path -or $Path -match '[\\\x00-\x1f<>:"|?*]' -or $Path.StartsWith('/') -or $Path.EndsWith('/')) { throw "Unsafe relative file path: $Path" }
    foreach ($part in $Path.Split('/')) {
        if (!$part -or $part -in @('.','..') -or $part -match '[. ]$' -or $part -match '^(?i:con|prn|aux|nul|com[1-9]|lpt[1-9])(?:\.|$)') { throw "Unsafe relative file path: $Path" }
    }
    $Path
}
function MRows($Rows,[switch]$AllowEmpty) {
    if ($null -eq $Rows -or (!$AllowEmpty -and @($Rows).Count -eq 0)) { throw 'Expected a file manifest array.' }
    $seen=[Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
    $result=[Collections.Generic.List[object]]::new()
    foreach ($row in @($Rows)) {
        $path=MRelative $row.path
        if (!$seen.Add($path)) { throw "Duplicate or case-colliding file: $path" }
        if (($row.bytes -isnot [int] -and $row.bytes -isnot [long] -and $row.bytes -isnot [bigint]) -or $row.bytes -lt 0) { throw "Invalid file length: $path" }
        $result.Add([pscustomobject]@{path=$path;bytes=[long]$row.bytes;sha256=(MSha $row.sha256)})
    }
    # A file cannot also be a parent directory, including a differently cased parent.
    $directories=@{}
    foreach ($row in $result) {
        $p=$row.path
        while ($p.Contains('/')) {
            $p=$p.Substring(0,$p.LastIndexOf('/'))
            if ($seen.Contains($p)) { throw "File/directory collision: $p" }
            if ($directories.ContainsKey($p) -and $directories[$p] -cne $p) { throw "Directory case collision: $p" };$directories[$p]=$p
        }
    }
    $result.ToArray() | Sort-Object path
}
function MTree([string]$Root) {
    MNoLink $Root
    if (!(Test-Path -LiteralPath $Root -PathType Container)) { throw "Missing item tree: $Root" }
    $rows=[Collections.Generic.List[object]]::new(); $stack=[Collections.Generic.Stack[string]]::new(); $stack.Push($Root)
    $dirs=[Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
    $algorithm=[Security.Cryptography.SHA256]::Create()
    try { while ($stack.Count) {
        $directory=$stack.Pop();$current=Get-Item -LiteralPath $directory -Force
        if(($current.Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0){throw "Links and junctions are not accepted: $directory"}
        foreach ($item in @(Get-ChildItem -LiteralPath $directory -Force)) {
            if (($item.Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0) { throw "Links and junctions are not accepted: $($item.FullName)" }
            $relative=$item.FullName.Substring($Root.Length+1).Replace([IO.Path]::DirectorySeparatorChar,'/')
            $null=MRelative $relative
            if ($item.PSIsContainer) { if (!$dirs.Add($relative)) { throw "Directory case collision: $relative" }; $stack.Push($item.FullName) }
            else {
                # The root, traversed directories and this file were checked
                # above. Do not re-walk every ancestor for every regular file.
                $stream=[IO.File]::OpenRead($item.FullName)
                try{$hash=[BitConverter]::ToString($algorithm.ComputeHash($stream)).Replace('-','').ToLowerInvariant()}finally{$stream.Dispose()}
                $rows.Add([pscustomobject]@{path=$relative;bytes=[long]$item.Length;sha256=$hash})
            }
        }
    }} finally {$algorithm.Dispose()}
    MRows $rows.ToArray() -AllowEmpty
}
function MExactTree([string]$Root,$Rows) {
    $expected=@(MRows $Rows -AllowEmpty); $actual=@(MTree $Root)
    if ($expected.Count -ne $actual.Count) { throw "Unlisted or missing files in tree: $Root" }
    $map=@{}; foreach($row in $expected){$map[$row.path]=$row}
    foreach ($row in $actual) {
        if (!$map.ContainsKey($row.path) -or $map[$row.path].path -cne $row.path -or $map[$row.path].sha256 -ne $row.sha256 -or $map[$row.path].bytes -ne $row.bytes) { throw "Tree file differs from manifest: $Root / $($row.path)" }
    }
}
function MDeclaredTree([string]$Root,$Rows,$Controls) {
    $all=[Collections.Generic.List[object]]::new(); foreach($row in @(MRows $Rows)) { $all.Add($row) }
    foreach($name in $Controls.Keys) {
        $path=MJoin $Root $name
        if (Test-Path -LiteralPath $path) {
            if (@($all | Where-Object {$_.path -ieq $name}).Count) { throw "Control file must not list itself: $name" }
            if ((MHash $path) -ne (MSha $Controls[$name])) { throw "Control manifest hash differs: $name" }
            $all.Add([pscustomobject]@{path=$name;bytes=[long](Get-Item -LiteralPath $path).Length;sha256=$Controls[$name]})
        }
    }
    MExactTree $Root $all.ToArray(); $all.ToArray()
}
function MLength([string]$Path,[bool]$Directory=$false) {
    $limit=259; if($Directory){$limit=247}
    if ($Path.Length -gt $limit) { throw "Windows path length exceeds $limit characters; use shorter explicit roots: $Path" }
}
function MCopy([string]$From,[string]$To) {
    $hash=MHash $From; if(!$hash){throw "Missing copy source: $From"}; MNoLink $To; MLength $To
    $parent=Split-Path -Parent $To; MLength $parent $true; [IO.Directory]::CreateDirectory($parent) | Out-Null
    # Same-directory temporary file then rename; a failed copy never truncates the destination.
    $tmp=MJoin $parent ('.mno-'+[guid]::NewGuid().ToString('N'))
    try { Copy-Item -LiteralPath $From -Destination $tmp -Force; if((MHash $tmp) -ne $hash){throw 'Copy verification failed.'}; Move-Item -LiteralPath $tmp -Destination $To -Force }
    finally { if(Test-Path -LiteralPath $tmp){Remove-Item -LiteralPath $tmp -Force} }
}
function MWrite([string]$Path,[string]$Text) {
    MNoLink $Path; MLength $Path; $parent=Split-Path -Parent $Path; [IO.Directory]::CreateDirectory($parent) | Out-Null
    $tmp=MJoin $parent ('.mno-'+[guid]::NewGuid().ToString('N'))
    try { [IO.File]::WriteAllText($tmp,$Text,[Text.UTF8Encoding]::new($false)); Move-Item -LiteralPath $tmp -Destination $Path -Force }
    finally { if(Test-Path -LiteralPath $tmp){Remove-Item -LiteralPath $tmp -Force} }
}
function MJson([string]$Path,$Object) { MWrite $Path (($Object | ConvertTo-Json -Depth 32)+"`n") }
function MCopyTree([string]$From,[string]$To,$Rows) {
    if (Test-Path -LiteralPath $To) { throw "Refusing existing staging directory: $To" }
    [IO.Directory]::CreateDirectory($To) | Out-Null
    foreach($row in $Rows){MCopy (MJoin $From $row.path) (MJoin $To $row.path)}
    MExactTree $To $Rows
}
function MOwnMap($Files) {
    $names=@('AnchorChain.dll','SEST.BetaSafeBootstrap.dll','SEST.RuntimeFixes.dll','SEST.ContactsFix.dll','SEST.IdentifyDataPaths.dll')
    if ($Files -isnot [Management.Automation.PSCustomObject] -or @($Files.PSObject.Properties).Count -ne 5) { throw 'Receipt must have exactly five owned DLLs.' }
    $map=@{}; foreach($name in $names){if(@($Files.PSObject.Properties.Name) -cnotcontains $name){throw "Wrong receipt file name: $name"};$map[$name]=MSha $Files.PSObject.Properties[$name].Value}; $map
}
function MSettings([string]$Path) {
    $bytes=[IO.File]::ReadAllBytes($Path); $bom=$false; $encoding=[Text.UTF8Encoding]::new($false,$true); $offset=0
    if ($bytes.Length -ge 3 -and $bytes[0] -eq 239 -and $bytes[1] -eq 187 -and $bytes[2] -eq 191) { $bom=$true; $offset=3 }
    $text=$encoding.GetString($bytes,$offset,$bytes.Length-$offset)
    $sections=[regex]::Matches($text,'(?im)^\[LoadOrder\][^\r\n]*\r?\n')
    if($sections.Count -ne 1){throw 'Expected exactly one LoadOrder section.'}
    $section=[regex]::Match($text,'(?ims)^\[LoadOrder\][^\r\n]*\r?\n(.*?)(?=^\[|\z)')
    $entries=[Collections.Generic.List[object]]::new(); $indices=[Collections.Generic.HashSet[int]]::new(); $tokens=[Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase);$count=-1
    foreach($line in [regex]::Split($section.Groups[1].Value,'\r?\n')){
        if(!$line.Trim() -or $line.TrimStart().StartsWith(';') -or $line.TrimStart().StartsWith('#')){continue}
        $m=[regex]::Match($line,'^\s*NumberOfModFiles\s*=\s*(\d+)\s*$',[Text.RegularExpressions.RegexOptions]::IgnoreCase)
        if($m.Success){if($count -ge 0){throw 'Duplicate LoadOrder count.'};$count=[int]$m.Groups[1].Value;continue}
        $m=[regex]::Match($line,'^\s*Mod(\d+)Directory\s*=\s*([^,\r\n]+?)\s*,\s*(True|False)\s*(?:,\s*(\d+)\s*)?$',[Text.RegularExpressions.RegexOptions]::IgnoreCase)
        if(!$m.Success){throw "Unsupported LoadOrder line: $line"}
        $index=[int]$m.Groups[1].Value; $token=$m.Groups[2].Value.Trim()
        if($index -lt 1 -or !$indices.Add($index) -or !$tokens.Add($token)){throw 'Duplicate or invalid LoadOrder row.'}
        $entries.Add([pscustomobject]@{index=$index;token=$token;enabled=($m.Groups[3].Value -ieq 'True');suffix=$m.Groups[4].Value})
    }
    if($count -ne $entries.Count){throw 'LoadOrder count is inconsistent.'}
    $sorted=@($entries | Sort-Object index);for($i=0;$i -lt $sorted.Count;$i++){if($sorted[$i].index -ne $i+1){throw 'LoadOrder row indices are not contiguous.'}}
    [pscustomobject]@{text=$text;bom=$bom;section=$section.Value;index=$section.Index;length=$section.Length;rows=$sorted}
}
function MNewSettings([string]$Path,[string]$Destination) {
    $s=MSettings $Path; $old=@($s.rows | Where-Object {$_.token -ceq '3812461539'});$new=@($s.rows | Where-Object {$_.token -ceq $Destination})
    if($old.Count -ne 1 -or !$old[0].enabled -or ($new.Count -and $new[0].enabled)){throw 'Migration requires enabled legacy3812461539 and an absent or disabled destination row.'}
    foreach($required in @('3380210757','3790594162')){if(@($s.rows | Where-Object {$_.token -ceq $required -and $_.enabled}).Count -ne 1){throw "Required author item must already be enabled: $required"}}
    $rows=[Collections.Generic.List[string]]::new()
    foreach($row in $s.rows){
        if($row.token -ceq $Destination){continue}
        $suffix='';if($row.suffix){$suffix=','+$row.suffix}
        if($row.token -ceq '3812461539'){$rows.Add($Destination+',True,'+$Destination);$rows.Add($row.token+',False'+$suffix)}
        else{$rows.Add($row.token+','+$row.enabled.ToString()+$suffix)}
    }
    $lines=@('[LoadOrder]',('NumberOfModFiles='+$rows.Count));$i=0;foreach($row in $rows){$i++;$lines+="Mod${i}Directory=$row"}
    $replacement=($lines -join "`r`n")+"`r`n"; $text=$s.text.Substring(0,$s.index)+$replacement+$s.text.Substring($s.index+$s.length)
    if($s.bom){$text=([char]0xfeff)+$text};$text
}
function MSettingsRows([string]$Path) { $s=MSettings $Path; @($s.rows | ForEach-Object {$_.token+','+$_.enabled.ToString()+','+$_.suffix}) -join "`n" }
