param(
    [switch]$SkipBuild
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$processes = [System.Collections.Generic.List[System.Diagnostics.Process]]::new()
$failures = [System.Collections.Generic.List[string]]::new()

function Start-LabProcess {
    param([string]$DllPath, [string[]]$Arguments, [string]$Name)
    $logDirectory = Join-Path $root 'artifacts\integration-logs'
    New-Item -ItemType Directory -Force -Path $logDirectory | Out-Null
    $stdout = Join-Path $logDirectory "$Name.stdout.log"
    $stderr = Join-Path $logDirectory "$Name.stderr.log"
    $argumentList = @($DllPath) + $Arguments
    $process = Start-Process dotnet -ArgumentList $argumentList -PassThru -WindowStyle Hidden `
        -WorkingDirectory (Split-Path -Parent $DllPath) `
        -RedirectStandardOutput $stdout -RedirectStandardError $stderr
    $processes.Add($process)
}

function Wait-ForHttp {
    param([string]$Uri, [int]$ExpectedStatus = 200, [int]$TimeoutSeconds = 20)
    $deadline = [DateTime]::UtcNow.AddSeconds($TimeoutSeconds)
    while ([DateTime]::UtcNow -lt $deadline) {
        try {
            $status = Get-HttpStatus $Uri 2
            if ($status -eq $ExpectedStatus) { return }
        }
        catch { }
        Start-Sleep -Milliseconds 250
    }
    throw "Timed out waiting for $Uri to return $ExpectedStatus"
}

function Get-HttpStatus {
    param([string]$Uri, [int]$TimeoutSeconds = 10)
    try {
        $response = Invoke-WebRequest -Uri $Uri -UseBasicParsing -TimeoutSec $TimeoutSeconds
        return [int]$response.StatusCode
    }
    catch {
        if ($_.Exception.Response) {
            return [int]$_.Exception.Response.StatusCode
        }
        throw
    }
}

function Assert-True {
    param([bool]$Condition, [string]$Message)
    if ($Condition) {
        Write-Host "PASS: $Message" -ForegroundColor Green
    }
    else {
        Write-Host "FAIL: $Message" -ForegroundColor Red
        $failures.Add($Message)
    }
}

try {
    if (-not $SkipBuild) {
        dotnet build (Join-Path $root 'LoadBalancer.slnx') --no-restore --disable-build-servers -m:1
        if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
    }

    $webApi1Dll = Join-Path $root 'LoadBalancer.WebAPI1\bin\Debug\net10.0\LoadBalancer.WebAPI1.dll'
    $webApi2Dll = Join-Path $root 'LoadBalancer.WebAPI2\bin\Debug\net10.0\LoadBalancer.WebAPI2.dll'
    $webApi3Dll = Join-Path $root 'LoadBalancer.WebAPI3\bin\Debug\net10.0\LoadBalancer.WebAPI3.dll'
    $proxyDll = Join-Path $root 'LoadBalancer.ReverseProxy\bin\Debug\net10.0\LoadBalancer.ReverseProxy.dll'
    Start-LabProcess $webApi1Dll @() 'web-api-1'
    Start-LabProcess $webApi2Dll @() 'web-api-2'
    Start-LabProcess $webApi3Dll @() 'web-api-3'
    Start-LabProcess $proxyDll @('--urls', 'http://localhost:5000') 'loadbalancer'

    Wait-ForHttp 'http://localhost:5001/health'
    Wait-ForHttp 'http://localhost:5002/health'
    Wait-ForHttp 'http://localhost:5003/health'
    Wait-ForHttp 'http://localhost:5000/api/whoami'

    $servers = 1..6 | ForEach-Object {
        (Invoke-RestMethod 'http://localhost:5000/api/whoami').serverName
    }
    $counts = $servers | Group-Object -AsHashTable -AsString
    Assert-True ($counts['WebAPI-1'].Count -eq 2 -and $counts['WebAPI-2'].Count -eq 2 -and $counts['WebAPI-3'].Count -eq 2) `
        'Round Robin distributes six requests evenly.'

    Invoke-RestMethod -Method Post 'http://localhost:5002/lab/unhealthy' | Out-Null
    Wait-ForHttp 'http://localhost:5002/health/ready' 503
    Start-Sleep -Seconds 12
    $afterExclusion = 1..6 | ForEach-Object {
        (Invoke-RestMethod 'http://localhost:5000/api/whoami').serverName
    }
    Assert-True (-not ($afterExclusion -contains 'WebAPI-2')) 'Active health checks exclude an unhealthy destination.'

    Invoke-RestMethod -Method Post 'http://localhost:5002/lab/healthy' | Out-Null
    Start-Sleep -Seconds 7
    $afterRecovery = 1..9 | ForEach-Object {
        (Invoke-RestMethod 'http://localhost:5000/api/whoami').serverName
    }
    Assert-True ($afterRecovery -contains 'WebAPI-2') 'A recovered destination becomes eligible again.'

    1..3 | ForEach-Object { Invoke-RestMethod -Method Post "http://localhost:500$_/lab/unhealthy" | Out-Null }
    Start-Sleep -Seconds 12
    $unavailableStatus = Get-HttpStatus 'http://localhost:5000/api/whoami'
    Assert-True ($unavailableStatus -eq 503) 'The proxy returns 503 when every destination is unhealthy.'
    1..3 | ForEach-Object { Invoke-RestMethod -Method Post "http://localhost:500$_/lab/healthy" | Out-Null }
    Start-Sleep -Seconds 7

    $timeoutWatch = [System.Diagnostics.Stopwatch]::StartNew()
    $timeoutStatus = Get-HttpStatus 'http://localhost:5000/api/slow?delayMs=5000'
    $timeoutWatch.Stop()
    Assert-True ($timeoutStatus -eq 504 -and $timeoutWatch.Elapsed.TotalSeconds -lt 5) `
        'A request exceeding the three-second proxy timeout returns 504.'

    Add-Type -AssemblyName System.Net.Http
    $client = [System.Net.Http.HttpClient]::new()
    $tasks = 1..20 | ForEach-Object { $client.GetAsync('http://localhost:5000/api/whoami') }
    [System.Threading.Tasks.Task]::WaitAll([System.Threading.Tasks.Task[]]$tasks)
    $statuses = $tasks | ForEach-Object { [int]$_.Result.StatusCode }
    foreach ($task in $tasks) { $task.Result.Dispose() }
    $client.Dispose()
    Assert-True (($statuses | Where-Object { $_ -eq 200 }).Count -eq 20) 'Twenty concurrent requests complete successfully.'

    if ($failures.Count -gt 0) {
        throw "$($failures.Count) integration assertion(s) failed."
    }
    Write-Host 'All integration checks passed.' -ForegroundColor Green
}
finally {
    foreach ($process in $processes) {
        if (-not $process.HasExited) {
            Stop-Process -Id $process.Id -Force -ErrorAction SilentlyContinue
        }
    }
}
