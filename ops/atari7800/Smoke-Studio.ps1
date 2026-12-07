param([switch]$CaptureBrowser)
$ErrorActionPreference='Stop'
$root=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$artifacts='D:\Dev\BuildArtifacts\ThingVCS7800'
$logs=Join-Path $artifacts 'logs'
New-Item -ItemType Directory -Force $logs | Out-Null
$studio=Join-Path $root 'ThingVCS7800/src/ThingVCS7800.WebStudio/ThingVCS7800.WebStudio/bin/Release/net10.0/ThingVCS7800.WebStudio.dll'
if(-not (Test-Path $studio)){throw "Release Studio binary missing: $studio. Build Studio -c Release (or run Verify) before Screenshots."}
$previous=$env:Studio__ComputerFolder
$previousProjects=$env:Studio__ProjectsFolder
$testProjects=Join-Path $logs ('acceptance-projects-'+[Guid]::NewGuid().ToString('N'))
if($CaptureBrowser){$env:Studio__ProjectsFolder=$testProjects}
$env:Studio__ComputerFolder=Join-Path $artifacts 'web/wwwroot'
$port=Get-Random -Minimum 20000 -Maximum 60000
$baseUrl="http://localhost:$port"
$process=$null
try {
    $process=Start-Process dotnet -ArgumentList @($studio,'--urls',$baseUrl) -WorkingDirectory (Split-Path (Split-Path (Split-Path (Split-Path $studio)))) -PassThru -RedirectStandardOutput (Join-Path $logs 'http-stdout.log') -RedirectStandardError (Join-Path $logs 'http-stderr.log')
    $available=$false
    for($i=0;$i -lt 60;$i++) {
        if($process.HasExited){throw 'Studio exited before responding'}
        try {$response=Invoke-WebRequest ($baseUrl+'/') -UseBasicParsing; $available=$true;break} catch {Start-Sleep -Milliseconds 500}
    }
    if(-not $available){throw 'Studio startup timed out'}
    foreach($path in @('/','/_framework/blazor.web.js','/img/thingvcs7800-logo.svg','/img/thingvcs7800-chip.svg','/computer/','/computer/_framework/blazor.webassembly.js','/computer/css/app.css','/computer/img/thingvcs7800-chip.svg')) {
        if($process.HasExited){throw 'Studio exited during HTTP checks'}
        $response=Invoke-WebRequest ($baseUrl+$path) -UseBasicParsing
        if($response.StatusCode -ne 200){throw "HTTP failure: $path"}
        $type=$response.Headers['Content-Type']
        if($path.EndsWith('.svg') -and $type -notmatch 'image/svg\+xml'){throw "Expected SVG, received $type at $path"}
        if($path.EndsWith('.js') -and $type -notmatch 'javascript'){throw "Expected JavaScript, received $type at $path"}
        if($path.EndsWith('.css') -and $type -notmatch 'text/css'){throw "Expected CSS, received $type at $path"}
        if($path.StartsWith('/computer/') -and $response.Headers['Cache-Control'] -notmatch 'no-cache'){throw "Missing cache policy: $path"}
        Write-Output "HTTP 200 $path"
    }
    if ($CaptureBrowser) {
        $probe=Join-Path $root 'ThingVCS7800/src/ThingVCS7800.BrowserCheck/ThingVCS7800.BrowserCheck/ThingVCS7800.BrowserCheck.csproj'
        $probeTests=Join-Path $root 'ThingVCS7800/src/ThingVCS7800.BrowserCheck.Tests/ThingVCS7800.BrowserCheck.Tests/ThingVCS7800.BrowserCheck.Tests.csproj'
        & dotnet test $probeTests -c Release
        if($LASTEXITCODE -ne 0){throw 'BrowserCheck isolation / persisted export validation tests failed'}
        Write-Output "Browser snapshot export staging (isolated, deleted after check): $testProjects"
        & dotnet run --project $probe -c Release -- $baseUrl (Join-Path $root 'ops/atari7800/validation') $testProjects
        if($LASTEXITCODE -ne 0){throw 'Browser readiness / snapshot MARIA export check failed; see stage diagnostics above'}
    }
} finally {
    if($null -ne $process -and -not $process.HasExited){Stop-Process -Id $process.Id -Force}
    $env:Studio__ComputerFolder=$previous
    $env:Studio__ProjectsFolder=$previousProjects
    if($CaptureBrowser -and (Test-Path $testProjects)){Remove-Item $testProjects -Recurse -Force}
}
