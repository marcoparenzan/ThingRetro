[CmdletBinding()]
param(
    [string]$Artifacts = 'D:\Dev\BuildArtifacts\ThingVCS7800',
    [ValidateRange(1024,65535)][int]$Port = 5078,
    [switch]$SkipTests,
    [switch]$NoStart
)
$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$solution = Join-Path $root 'ThingVCS7800/src/ThingVCS7800.slnx'
$computer = Join-Path $root 'ThingVCS7800/src/ThingVCS7800.WebComputer/ThingVCS7800.WebComputer/ThingVCS7800.WebComputer.csproj'
$studio = Join-Path $root 'ThingVCS7800/src/ThingVCS7800.WebStudio/ThingVCS7800.WebStudio/ThingVCS7800.WebStudio.csproj'
$web = Join-Path $Artifacts 'web'
$logs = Join-Path $Artifacts 'logs'
New-Item -ItemType Directory -Force -Path $logs | Out-Null
function Invoke-DotNet([string[]]$Arguments, [string]$Log) {
    & dotnet @Arguments 2>&1 | Tee-Object -FilePath (Join-Path $logs $Log) | Out-Host
    if ($LASTEXITCODE -ne 0) { throw "dotnet failed ($LASTEXITCODE). See $logs\$Log" }
}
Push-Location $root
try {
    Invoke-DotNet -Arguments @('build', $solution, '-c', 'Release') 'build.log'
    if (-not $SkipTests) {
        Invoke-DotNet -Arguments @('test', $solution, '-c', 'Release', '--no-build', '--results-directory', $logs, '--logger', 'trx') 'tests.log'
    }
    Invoke-DotNet -Arguments @('publish', $computer, '-c', 'Release', '-p:RunAOTCompilation=true', '-o', $web) 'publish.log'
    $site = Join-Path $web 'wwwroot'
    if (-not (Test-Path (Join-Path $site 'index.html'))) { throw "Publish did not produce $site\index.html" }
    Write-Host "Studio: http://localhost:$Port | Computer: http://localhost:$Port/computer/"
    Write-Host "Published site: $site | Logs: $logs"
    if (-not $NoStart) {
        $previous = $env:Studio__ComputerFolder
        try {
            $env:Studio__ComputerFolder = $site
            & dotnet run --project $studio -c Release --no-build --no-launch-profile --urls "http://localhost:$Port"
            if ($LASTEXITCODE -ne 0) { throw "Studio stopped with exit code $LASTEXITCODE" }
        } finally { $env:Studio__ComputerFolder = $previous }
    }
} finally { Pop-Location }
