$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$studio = Join-Path $root 'ThingVCS7800/src/ThingVCS7800.WebStudio/ThingVCS7800.WebStudio'
$dll = Join-Path $studio 'bin/Release/net10.0/ThingVCS7800.WebStudio.dll'
$site = 'D:\Dev\BuildArtifacts\ThingVCS7800\web\wwwroot'
$logs = 'D:\Dev\BuildArtifacts\logs'
$tmp = 'D:\Dev\BuildArtifacts\tmp\studio-http-smoke'
[IO.Directory]::CreateDirectory($logs) | Out-Null
[IO.Directory]::CreateDirectory($tmp) | Out-Null
function Assert-True($condition, $message) { if (-not $condition) { throw $message } }
function Run-Server($folder, $missing) {
    $listener = New-Object Net.Sockets.TcpListener([Net.IPAddress]::Loopback, 0)
    $listener.Start()
    $port = $listener.LocalEndpoint.Port
    $listener.Stop()
    $url = "http://127.0.0.1:$port"
    $tag = if ($missing) { 'missing' } else { 'present' }
    $process = Start-Process dotnet -ArgumentList @($dll, '--urls', $url, "--Studio:ComputerFolder=$folder", "--Studio:ProjectsFolder=$tmp") -WorkingDirectory $studio -PassThru -RedirectStandardOutput "$logs\studio-http-$tag.out.log" -RedirectStandardError "$logs\studio-http-$tag.err.log"
    try {
        $ready = $false
        for ($attempt = 0; $attempt -lt 60; $attempt++) {
            if ($process.HasExited) { throw "Studio process exited: $($process.ExitCode)" }
            try {
                $home = Invoke-WebRequest "$url/" -UseBasicParsing
                if ($home.StatusCode -eq 200) { $ready = $true; break }
            } catch { Start-Sleep -Milliseconds 250 }
        }
        Assert-True $ready 'Studio did not start'
        if ($missing) {
            $status = 0
            try { $reply = Invoke-WebRequest "$url/computer/" -UseBasicParsing; $status = $reply.StatusCode }
            catch { if ($_.Exception.Response) { $status = [int]$_.Exception.Response.StatusCode } else { throw } }
            Assert-True ($status -eq 404) 'Missing publish must not route to a Server computer'
            Write-Output 'PASS: missing publish returns 404, Studio root remains available'
        } else {
            $index = Invoke-WebRequest "$url/computer/" -UseBasicParsing
            Assert-True ($index.Content.Contains('blazor.webassembly.js')) 'Wrong computer boot page'
            Assert-True ($index.Headers['Cache-Control'] -eq 'no-cache') 'Index is not no-cache'
            $script = Invoke-WebRequest "$url/computer/js/computer.js" -UseBasicParsing
            Assert-True ($script.Content.Contains('ComputerController')) 'Browser module is missing'
            Assert-True ($script.Headers['Cache-Control'] -eq 'no-cache') 'Browser module is not no-cache'
            $wasm = Get-ChildItem "$site\_framework\dotnet.native*.wasm" | Select-Object -First 1
            $native = Invoke-WebRequest "$url/computer/_framework/$($wasm.Name)" -Method Head -UseBasicParsing
            Assert-True ($native.Headers['Content-Type'].StartsWith('application/wasm')) 'Wrong WASM MIME type'
            Write-Output 'PASS: published index and browser module served at /computer with no-cache; native WASM has correct MIME type'
        }
    } finally {
        if (-not $process.HasExited) { Stop-Process -Id $process.Id -Force; $process.WaitForExit() }
        $process.Dispose()
    }
}
Run-Server $site $false
Run-Server (Join-Path $tmp 'no-published-site') $true
