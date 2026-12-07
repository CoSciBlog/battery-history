#Requires -Version 7.0

[CmdletBinding()]
param(
    [ValidateSet('Debug', 'Release')][string]$Configuration = 'Debug',
    [ValidateSet('x64', 'x86', 'ARM64')][string]$Architecture = 'x64',
    [string]$PortableRoot
)

. "$PSScriptRoot/Development.ps1"
$rid = "win-$($Architecture.ToLowerInvariant())"
$folder = "bin/$Architecture/$Configuration/net10.0-windows10.0.19041.0/$rid"
$collector = Join-Path $script:ProjectRoot "src/BatteryHistory.Collector/$folder/BatteryHistory.Collector.exe"
$localApi = Join-Path $script:ProjectRoot "src/BatteryHistory.LocalApi/$folder/BatteryHistory.LocalApi.exe"
if ($PortableRoot) {
    $collector = Join-Path $PortableRoot 'Collector/BatteryHistory.Collector.exe'
    $localApi = Join-Path $PortableRoot 'LocalApi/BatteryHistory.LocalApi.exe'
}
$instance = 'verify-api-' + [Guid]::NewGuid().ToString('N').Substring(0, 10)
$root = Join-Path $script:ProjectRoot "artifacts/api-tests/$instance"
[IO.Directory]::CreateDirectory($root) | Out-Null
$configPath = Join-Path $root 'local-api.json'
$listener = [Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback, 0)
$listener.Start()
$port = $listener.LocalEndpoint.Port
$listener.Stop()
$secret = [Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(32)).TrimEnd('=').Replace('+','-').Replace('/','_')
$hash = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData([Text.Encoding]::UTF8.GetBytes($secret)))
$client = [Net.Http.HttpClient]::new()
$client.Timeout = [TimeSpan]::FromSeconds(6)
$server = $null
$sampler = $null

function Start-LocalApi([string]$run) {
    Start-Process -FilePath $localApi -WorkingDirectory (Split-Path -Parent $localApi) -ArgumentList @('--config', ('"{0}"' -f $configPath), '--instance', $instance) -PassThru -WindowStyle Hidden `
        -RedirectStandardOutput (Join-Path $root "$run.out.log") -RedirectStandardError (Join-Path $root "$run.err.log") `
        -Environment @{ ASPNETCORE_URLS = "http://0.0.0.0:$port" }
}

function Set-LocalApi([bool]$enabled, [bool]$applications) {
    @{ enabled = $enabled; port = $port; allowApplications = $applications; tokenHash = $hash } |
        ConvertTo-Json | Set-Content -LiteralPath $configPath -Encoding utf8NoBOM
}

function Stop-OwnedProcess($process) {
    if ($process) {
        if (-not $process.HasExited) { $process.Kill(); $null = $process.WaitForExit(5000) }
        $process.Dispose()
    }
}

function Get-Response([string]$route, [int]$expected, [string]$token = $secret, [string]$method = 'GET',
    [string]$alias = '', [string]$origin = '') {
    $message = [Net.Http.HttpRequestMessage]::new([Net.Http.HttpMethod]::new($method), "http://127.0.0.1:$port/api/v1/$route")
    try {
        if ($token) { $message.Headers.Authorization = [Net.Http.Headers.AuthenticationHeaderValue]::new('Bearer', $token) }
        if ($alias) { $message.Headers.Host = $alias }
        if ($origin) { $message.Headers.Add('Origin', $origin) }
        $response = $client.Send($message)
        try {
            if ([int]$response.StatusCode -ne $expected) {
                throw "$method $route returned $([int]$response.StatusCode), expected $expected. Evidence: $root"
            }
            $response.Content.ReadAsStringAsync().GetAwaiter().GetResult() | ConvertFrom-Json
        } finally { $response.Dispose() }
    } finally { $message.Dispose() }
}

function Wait-ApiReady($process, [string]$run) {
    $deadline = (Get-Date).AddSeconds(40)
    while ((Get-Date) -lt $deadline -and -not $process.HasExited) {
        if (Select-String -LiteralPath (Join-Path $root "$run.out.log") -SimpleMatch 'ready') { return }
        Start-Sleep -Milliseconds 200
    }
    throw "Local API did not start. Evidence: $root"
}

try {
    Set-LocalApi $false $false
    $server = Start-LocalApi 'disabled'
    if (-not $server.WaitForExit(35000) -or $server.ExitCode -ne 0) { throw "Disabled API did not exit. Evidence: $root" }
    Stop-OwnedProcess $server
    $server = $null
    $startArguments = @(('"{0}"' -f "--StorageRoot=$root"), "--Pipe:Instance=$instance",
        '--Recording:SampleSeconds=1', '--RunSeconds=100')
    $sampler = Start-Process -FilePath $collector -WorkingDirectory (Split-Path -Parent $collector) -ArgumentList $startArguments -WindowStyle Hidden -PassThru
    Set-LocalApi $true $false
    $server = Start-LocalApi 'enabled'
    Wait-ApiReady $server 'enabled'
    try {
        $deadline = (Get-Date).AddSeconds(40)
        do {
            try { $status = Get-Response 'status' 200; break }
            catch { if ($sampler.HasExited -or (Get-Date) -ge $deadline) { throw }; Start-Sleep -Milliseconds 350 }
        } while ($true)
        if ($status.version -ne 1 -or -not $status.timestamp -or -not $status.source) { throw 'Status envelope is incomplete.' }
        $null = Get-Response 'status' 401 ''
        $null = Get-Response 'status' 401 ('A' * 43)
        $null = Get-Response 'status' 403 $secret 'GET' "unsafe.invalid:$port"
        $null = Get-Response 'status' 403 $secret 'GET' '' 'https://unsafe.invalid'
        $null = Get-Response 'status' 405 $secret 'POST'
        $null = Get-Response 'settings' 404
        $null = Get-Response 'history?limit=129' 400
        $null = Get-Response 'history?from=bad' 400
        $null = Get-Response 'history?metric=bogus' 400
        $null = Get-Response 'sessions/bad-id' 400
        $null = Get-Response 'batteries/missing' 404
        $null = Get-Response 'applications' 403
        foreach ($route in @('batteries','sessions','history?limit=5','statistics','system','benchmarks','capabilities')) {
            $result = Get-Response $route 200
            if ($result.version -ne 1 -or -not $result.quality) { throw "Missing metadata at $route." }
        }
        $batteries = (Get-Response 'batteries' 200).data
        if (@($batteries).Count -gt 0) { $null = Get-Response "batteries/$($batteries[0].id)" 200 }
        $sessions = (Get-Response 'sessions' 200).data.items
        if (@($sessions).Count -gt 0) { $null = Get-Response "sessions/$($sessions[0].session.id)" 200 }
        $bindings = @(Get-NetTCPConnection -OwningProcess $server.Id -State Listen)
        if ($bindings.Count -ne 1 -or $bindings[0].LocalAddress -ne '127.0.0.1' -or $bindings[0].LocalPort -ne $port) {
            throw "Unexpected API listener. Evidence: $root"
        }
    } finally { Stop-OwnedProcess $server; $server = $null }
    Set-LocalApi $true $true
    $server = Start-LocalApi 'application-opt-in'
    Wait-ApiReady $server 'application-opt-in'
    $null = Get-Response 'applications?limit=2' 200
    [pscustomobject]@{ Architecture = $Architecture; LoopbackOnly = $true; Authentication = $true; ReadOnly = $true;
        TimeAndPageLimits = $true; AppPrivacyOptIn = $true; EndpointsVerified = $true; Evidence = $root } | ConvertTo-Json
} finally {
    $client.Dispose()
    Stop-OwnedProcess $server
    Stop-OwnedProcess $sampler
}
