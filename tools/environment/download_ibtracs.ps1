# Build-time acquisition only. Never invoked by Sea Power or SETUP.
# Run manually on the owner's Windows PC; writes to a new directory only.
param(
    [ValidateSet('last3years','since1980')][string]$Subset = 'last3years',
    [string]$Destination = ''
)
$ErrorActionPreference = 'Stop'
if (-not $Destination) {
    $Destination = Join-Path (Join-Path $env:USERPROFILE 'Downloads') ('MNO-Environment-' + (Get-Date -Format 'yyyyMMdd-HHmmss'))
}
if (Test-Path -LiteralPath $Destination) { throw 'Choose a new destination directory; no existing files will be overwritten.' }
[void][IO.Directory]::CreateDirectory($Destination)
$filename = 'ibtracs.' + $Subset + '.list.v04r01.csv'
$url = 'https://www.ncei.noaa.gov/data/international-best-track-archive-for-climate-stewardship-ibtracs/v04r01/access/csv/' + $filename
$csv = Join-Path $Destination $filename
$tmp = $csv + '.partial'
try {
    Invoke-WebRequest -UseBasicParsing -Uri $url -OutFile $tmp
    $firstLine = Get-Content -LiteralPath $tmp -TotalCount 1
    if ($firstLine -notmatch '^SID,') { throw 'Download does not look like the expected IBTrACS CSV.' }
    Move-Item -LiteralPath $tmp -Destination $csv
    $accessed = (Get-Date).ToUniversalTime().ToString('yyyy-MM-dd')
    $record = [ordered]@{
        dataset = 'IBTrACS'
        version = 'v04r01'
        source_url = $url
        accessed = $accessed
        citation = "Gahtan et al. (2024), International Best Track Archive for Climate Stewardship (IBTrACS), Version 4.01, $Subset subset, NOAA NCEI, doi:10.25921/82ty-9e16; accessed $accessed. Also Knapp et al. (2010), doi:10.1175/2009BAMS2755.1."
        sha256 = (Get-FileHash -LiteralPath $csv -Algorithm SHA256).Hash.ToLowerInvariant()
        rights = [ordered]@{
            status = 'pending'
            terms_url = 'https://www.ncei.noaa.gov/access/metadata/landing-page/bin/iso?id=gov.noaa.ncdc%3AC01552'
            notice = 'Publicly accessible NOAA NCEI archive with multiple contributing agencies. Review applicable contributor and redistribution terms before shipping derived data. No warranty. Preserve citation.'
        }
    }
    $record | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath (Join-Path $Destination 'ibtracs-source.json') -Encoding UTF8
    Write-Host "Downloaded: $csv"
    Write-Host "Source receipt: $(Join-Path $Destination 'ibtracs-source.json')"
    Write-Host 'Redistribution remains pending. This is a private build-time input, not a game update.'
} catch {
    if (Test-Path -LiteralPath $tmp) { Remove-Item -LiteralPath $tmp -Force }
    throw
}
