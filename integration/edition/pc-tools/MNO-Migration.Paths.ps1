#Requires -Version 5.1
# SEST-DEV. Pure destination planning. No directory/file is created here.
# Windows roots are handled lexically so owner paths can be tested on Linux too.
function MPathJoin([string]$Root,[string]$Relative) {
    if($Root -match '^(?:[A-Za-z]:[\\/]|\\\\)'){
        return $Root.TrimEnd([char[]]'\/')+'\'+$Relative.Replace('/','\')
    }
    [IO.Path]::Combine($Root,$Relative.Replace('/',[IO.Path]::DirectorySeparatorChar))
}
function MPathParent([string]$Path) {
    $last=$Path.LastIndexOfAny([char[]]'\/')
    if($last -lt 0){return ''};if($last -eq 0){return $Path.Substring(0,1)}
    if($last -eq 2 -and $Path[1] -eq ':'){return $Path.Substring(0,3)}
    $Path.Substring(0,$last)
}
function MSwapPaths([string]$WorkshopRoot,[string]$Token) {
    if($Token -cnotmatch '\A[0-9a-f]{32}\z'){throw 'Invalid transaction token for path planning.'}
    $short=$Token.Substring(0,8)
    [pscustomobject]@{ready=(MPathJoin $WorkshopRoot ('.mr'+$short));parked=(MPathJoin $WorkshopRoot ('.mb'+$short));retired=(MPathJoin $WorkshopRoot ('.mt'+$short))}
}
function New-MnoMigrationPathPlan {
    param([string]$WorkshopRoot,[string]$DestinationWorkshopId,[string]$MigrationRoot,
          [string]$Token,$SharedPaths,$PortableFiles,$MaterializedFiles)
    $null=MId $DestinationWorkshopId
    $swap=MSwapPaths $WorkshopRoot $Token
    $tx=MPathJoin $MigrationRoot $Token;$target=MPathJoin $WorkshopRoot $DestinationWorkshopId
    $rows=[Collections.Generic.List[object]]::new()
    $seen=[Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
    $addDirectory={param([string]$Path)
        while($Path){
            if($seen.Add('d|'+$Path)){$rows.Add([pscustomobject]@{path=$Path;directory=$true})}
            $parent=MPathParent $Path;if($parent -eq $Path){break};$Path=$parent
        }
    }
    $addFile={param([string]$Path,[bool]$Atomic)
        if($seen.Add('f|'+$Path)){$rows.Add([pscustomobject]@{path=$Path;directory=$false})}
        $parent=MPathParent $Path;& $addDirectory $parent
        # MCopy/MWrite use a same-directory .mno-<32 hex> temporary file.
        # Its length must fit even when the real destination filename is shorter.
        if($Atomic){$temporary=MPathJoin $parent ('.mno-'+('0'*32));if($seen.Add('f|'+$temporary)){$rows.Add([pscustomobject]@{path=$temporary;directory=$false})}}
    }
    foreach($path in @($MigrationRoot,$tx,$target,$swap.ready,$swap.parked,$swap.retired)){& $addDirectory $path}
    foreach($name in @('owner.json','active.json')){& $addFile (MPathJoin $MigrationRoot $name) $true}
    & $addFile (MPathJoin $MigrationRoot '.lock') $false
    foreach($name in @('state.json','restore-settings','restore-input-settings')){& $addFile (MPathJoin $tx $name) $true}
    foreach($key in $SharedPaths.Keys){
        & $addFile ([string]$SharedPaths[$key]) $true
        & $addFile (MPathJoin $tx ('before/'+$key)) $true
        & $addFile (MPathJoin $tx ('after/'+$key)) $true
    }
    # Complete copies may occur during initial preparation, Restore or Recover.
    foreach($row in $PortableFiles){
        $relative=MRelative $row.path
        foreach($root in @((MPathJoin $tx 'original-item'),$target,$swap.parked)){& $addFile (MPathJoin $root $relative) $true}
    }
    foreach($row in $MaterializedFiles){
        $relative=MRelative $row.path
        & $addFile (MPathJoin $swap.ready $relative) $true
        foreach($root in @($target,$swap.retired)){& $addFile (MPathJoin $root $relative) $false}
    }
    [pscustomobject]@{token=$Token;swap=$swap;entries=$rows.ToArray()}
}
function Assert-MnoMigrationPathPlan($Plan) {
    $maxFile=0;$maxDirectory=0
    foreach($entry in $Plan.entries){
        MLength $entry.path $entry.directory
        if($entry.directory){$maxDirectory=[Math]::Max($maxDirectory,$entry.path.Length)}else{$maxFile=[Math]::Max($maxFile,$entry.path.Length)}
    }
    [pscustomobject]@{maximum_file_characters=$maxFile;maximum_directory_characters=$maxDirectory;checked_paths=$Plan.entries.Count}
}
