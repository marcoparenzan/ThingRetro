# Stages editable project folders; does not build, publish, or alter source files.
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string] $OutputRoot
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$repo = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$sources = Join-Path $repo 'ThingVCS7800/src/Samples'
$manifests = Join-Path $PSScriptRoot '../src/Samples/manifests'
$destination = [IO.Path]::GetFullPath($OutputRoot)
if (Test-Path -LiteralPath $destination) {
    throw "Destination already exists; choose a new folder to avoid overwriting projects: $destination"
}
$index = Get-Content -LiteralPath (Join-Path $manifests 'samples.json') -Raw | ConvertFrom-Json
New-Item -ItemType Directory -Path $destination | Out-Null
foreach ($entry in $index.samples) {
    # The maintained index uses one simple project directory per manifest.
    if ($entry -notmatch '^[a-z0-9-]+/thingvcs7800\.json$') { throw "Invalid index entry: $entry" }
    $name = $entry.Split('/')[0]
    $manifestPath = Join-Path $manifests $entry
    $manifest = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
    # Optional POKEY is cartridge metadata, not a separate mapper or extra source dependency.
    if ($manifest.PSObject.Properties.Name -contains 'pokeyAddress') {
        if ($manifest.pokeyAddress -notin @(0, 16384)) { throw "Unsupported POKEY address in $name" }
        if ($manifest.pokeyAddress -eq 16384 -and $manifest.mapper -eq 'SuperGameRam') {
            throw "POKEY overlaps SuperGame RAM in $name"
        }
    }
    $folder = Join-Path $destination $name
    New-Item -ItemType Directory -Path $folder | Out-Null
    Copy-Item -LiteralPath $manifestPath -Destination (Join-Path $folder 'thingvcs7800.json')
    $assemblyFiles = @($manifest.source)
    if ($manifest.PSObject.Properties.Name -contains 'banks') { $assemblyFiles += $manifest.banks }
    foreach ($file in ($assemblyFiles | Select-Object -Unique)) {
        if ($file -notmatch '^[a-z0-9-]+\.asm$') { throw "Invalid source filename: $file" }
        Copy-Item -LiteralPath (Join-Path $sources $file) -Destination (Join-Path $folder $file)
    }
    Get-ChildItem -LiteralPath $sources -Filter '*.inc' -File | Copy-Item -Destination $folder
    Copy-Item -LiteralPath (Join-Path $repo 'ThingVCS7800/src/ThingVCS7800.Build/Include/atari7800.inc') -Destination $folder
    Write-Output "Staged $name -> $folder"
}
Copy-Item -LiteralPath (Join-Path $manifests 'samples.json') -Destination $destination
Write-Output 'Ready: open an individual folder in Studio, or pass its manifest to the CLI build command.'
