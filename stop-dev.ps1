$root = $PSScriptRoot
$backendPath = Join-Path $root "src\TabulaWMS"
$clientPath = Join-Path $root "client"
$backendCommand = "Set-Location -LiteralPath '$backendPath'; dotnet run"
$clientCommand = "Set-Location -LiteralPath '$clientPath'; npm run dev"
$composeFile = Join-Path $root "docker-compose.yml"

$processes = @(Get-CimInstance Win32_Process -ErrorAction Stop)
$rootProcesses = @(
    $processes | Where-Object {
        $_.Name -in @("powershell.exe", "pwsh.exe") -and
        ($_.CommandLine -like "*$backendCommand*" -or $_.CommandLine -like "*$clientCommand*")
    }
)

$processTree = New-Object System.Collections.Generic.List[object]
$seenProcessIds = @{}
$pendingProcessIds = New-Object System.Collections.Generic.Queue[int]
foreach ($process in $rootProcesses) {
    if (-not $seenProcessIds.ContainsKey([int]$process.ProcessId)) {
        $seenProcessIds[[int]$process.ProcessId] = $true
        $processTree.Add($process)
        $pendingProcessIds.Enqueue([int]$process.ProcessId)
    }
}

while ($pendingProcessIds.Count -gt 0) {
    $parentProcessId = $pendingProcessIds.Dequeue()
    foreach ($childProcess in $processes | Where-Object {
        $_.ParentProcessId -eq $parentProcessId -and
        -not $seenProcessIds.ContainsKey([int]$_.ProcessId)
    }) {
        $seenProcessIds[[int]$childProcess.ProcessId] = $true
        $processTree.Add($childProcess)
        $pendingProcessIds.Enqueue([int]$childProcess.ProcessId)
    }
}

$stopFailed = $false
for ($index = $processTree.Count - 1; $index -ge 0; $index--) {
    $process = $processTree[$index]
    try {
        Stop-Process -Id ([int]$process.ProcessId) -Force -ErrorAction Stop
        Write-Host "Stopped $($process.Name) (PID $($process.ProcessId))."
    } catch {
        $stopFailed = $true
        Write-Warning "Could not stop $($process.Name) (PID $($process.ProcessId)): $($_.Exception.Message)"
    }
}

if ($rootProcesses.Count -eq 0) {
    Write-Host "No TabulaWMS backend or frontend process windows were found."
}

$composeStopFailed = $false
if (Get-Command docker -ErrorAction SilentlyContinue) {
    Write-Host "Stopping the TabulaWMS Docker Compose services..."
    & docker compose -f $composeFile down
    if ($LASTEXITCODE -ne 0) {
        $composeStopFailed = $true
        Write-Warning "Could not stop the TabulaWMS Docker Compose services."
    }
} else {
    $composeStopFailed = $true
    Write-Warning "Docker CLI is unavailable; skipped stopping the PostgreSQL service."
}

$dockerDesktopProcesses = @(
    $processes | Where-Object { $_.Name -ieq "Docker Desktop.exe" }
)
$dockerCliCandidates = @()
foreach ($dockerDesktopProcess in $dockerDesktopProcesses) {
    if ($dockerDesktopProcess.ExecutablePath) {
        $dockerCliCandidates += Join-Path (Split-Path $dockerDesktopProcess.ExecutablePath) "resources\DockerCli.exe"
    }
}
if ($env:ProgramW6432) {
    $dockerCliCandidates += Join-Path $env:ProgramW6432 "Docker\Docker\resources\DockerCli.exe"
}
if ($env:ProgramFiles) {
    $dockerCliCandidates += Join-Path $env:ProgramFiles "Docker\Docker\resources\DockerCli.exe"
}
if ($env:LocalAppData) {
    $dockerCliCandidates += Join-Path $env:LocalAppData "Programs\Docker\Docker\resources\DockerCli.exe"
}

$dockerCliPath = $dockerCliCandidates |
    Where-Object { Test-Path -LiteralPath $_ } |
    Select-Object -First 1
$dockerDesktopStopFailed = $false
if ($dockerDesktopProcesses.Count -eq 0) {
    Write-Host "Docker Desktop is not running."
} elseif ($dockerCliPath) {
    Write-Host "Shutting down Docker Desktop..."
    & $dockerCliPath -Shutdown
    if ($LASTEXITCODE -ne 0) {
        $dockerDesktopStopFailed = $true
        Write-Warning "Docker Desktop's shutdown command returned exit code $LASTEXITCODE."
    }
} elseif ($dockerDesktopProcesses.Count -gt 0 -and (Get-Command docker -ErrorAction SilentlyContinue)) {
    Write-Host "Shutting down Docker Desktop..."
    & docker desktop stop
    if ($LASTEXITCODE -ne 0) {
        $dockerDesktopStopFailed = $true
        Write-Warning "Could not shut down Docker Desktop using the Docker CLI."
    }
} else {
    $dockerDesktopStopFailed = $true
    Write-Warning "Docker Desktop is running, but its shutdown command could not be found."
}

if ($stopFailed) {
    Write-Warning "One or more TabulaWMS processes could not be stopped."
}
if ($composeStopFailed -or $dockerDesktopStopFailed -or $stopFailed) {
    Write-Error "One or more development services could not be shut down cleanly."
    exit 1
}

Write-Host "TabulaWMS development services and Docker Desktop are stopped." -ForegroundColor Green
