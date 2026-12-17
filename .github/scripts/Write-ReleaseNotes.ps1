param(
   [Parameter(Mandatory)][string]$Tag,
   [Parameter(Mandatory)][string]$PackageDirectory
)
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true

if ((git rev-parse HEAD) -ne (git rev-parse refs/remotes/origin/main)) {
   throw 'A release tag must point to the current main commit.'
}
if ($Tag -cnotmatch '^v(\d+\.\d+\.\d+(?:-[0-9A-Za-z.-]+)?)$') { throw "Invalid release tag $Tag" }
$version = $Matches[1]
if (!(Test-Path -LiteralPath "$PackageDirectory/Loynks.$version.nupkg" -PathType Leaf)) {
   throw "The packed version does not match $Tag."
}

$sections = (Get-Content -Raw -LiteralPath "$PSScriptRoot/../../CHANGELOG.md") -split '(?m)^## '
$heading = '^\[' + [regex]::Escape($version) + '\] - \d{4}-\d{2}-\d{2}\r?\n'
$release = @($sections | Where-Object { $_ -cmatch $heading })
if ($release.Count -ne 1) { throw "Expected one dated changelog section for $version." }
$notes = ($release[0] -replace $heading, '').Trim()
if (!$notes) { throw "Empty changelog section for $version." }
$notes | Set-Content -LiteralPath release-notes.md -Encoding utf8NoBOM
