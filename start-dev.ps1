$root = $PSScriptRoot
$backendPath = Join-Path $root "src\TabulaWMS"
$clientPath = Join-Path $root "client"

if (-not (Test-Path -LiteralPath (Join-Path $backendPath "TabulaWMS.csproj"))) {
    Write-Error "Could not find TabulaWMS.csproj at: $backendPath"
    exit 1
}

if (-not (Test-Path -LiteralPath $clientPath)) {
    Write-Error "Could not find client directory at: $clientPath"
    exit 1
}

$composeFile = Join-Path $root "docker-compose.yml"
if (-not (Get-Command docker -ErrorAction SilentlyContinue)) {
    Write-Error "Docker CLI is not available. Install Docker Desktop."
    exit 1
}

$dockerInfoOutput = & docker info 2>&1
$dockerInfoExitCode = $LASTEXITCODE
if ($dockerInfoExitCode -ne 0) {
    $dockerDesktopCandidates = @()
    if ($env:ProgramW6432) {
        $dockerDesktopCandidates += Join-Path $env:ProgramW6432 "Docker\Docker\Docker Desktop.exe"
    }
    if ($env:ProgramFiles) {
        $dockerDesktopCandidates += Join-Path $env:ProgramFiles "Docker\Docker\Docker Desktop.exe"
    }
    if ($env:LocalAppData) {
        $dockerDesktopCandidates += Join-Path $env:LocalAppData "Programs\Docker\Docker Desktop.exe"
    }

    $dockerDesktopPath = $dockerDesktopCandidates |
        Where-Object { Test-Path -LiteralPath $_ } |
        Select-Object -First 1
    if (-not $dockerDesktopPath) {
        Write-Error "Docker Engine is unavailable and Docker Desktop was not found in its standard install locations. $dockerInfoOutput"
        exit 1
    }

    Write-Host "Docker Engine is unavailable. Starting Docker Desktop..." -ForegroundColor Cyan
    try {
        Start-Process -FilePath $dockerDesktopPath -ErrorAction Stop | Out-Null
    } catch {
        Write-Error "Could not start Docker Desktop at '$dockerDesktopPath'. $($_.Exception.Message)"
        exit 1
    }

    Write-Host "Waiting for Docker Engine to become ready..." -ForegroundColor Cyan
    $dockerEngineReady = $false
    $dockerEngineTimeout = (Get-Date).AddSeconds(180)
    do {
        Start-Sleep -Seconds 2
        $dockerInfoOutput = & docker info 2>&1
        $dockerInfoExitCode = $LASTEXITCODE
        if ($dockerInfoExitCode -eq 0) {
            $dockerEngineReady = $true
            break
        }
    } while ((Get-Date) -lt $dockerEngineTimeout)

    if (-not $dockerEngineReady) {
        Write-Error "Docker Engine did not become ready within 180 seconds. $dockerInfoOutput"
        exit 1
    }
}

Write-Host "Docker Engine is ready." -ForegroundColor Green

Write-Host "Starting PostgreSQL with Docker Compose..." -ForegroundColor Cyan
& docker compose -f $composeFile up -d postgres
if ($LASTEXITCODE -ne 0) {
    Write-Error "Could not start the PostgreSQL service."
    exit 1
}

Write-Host "Waiting for PostgreSQL to accept connections..." -ForegroundColor Cyan
$databaseReady = $false
$databaseReadyTimeout = (Get-Date).AddSeconds(60)
do {
    $readinessOutput = & docker compose -f $composeFile exec -T postgres pg_isready -U postgres -d tabulawms 2>&1
    if ($LASTEXITCODE -eq 0) {
        $databaseReady = $true
        break
    }

    Start-Sleep -Seconds 2
} while ((Get-Date) -lt $databaseReadyTimeout)

if (-not $databaseReady) {
    Write-Error "PostgreSQL did not become ready within 60 seconds. $readinessOutput"
    exit 1
}

Write-Host "PostgreSQL is ready." -ForegroundColor Green

Write-Host "Starting C# backend from: $backendPath" -ForegroundColor Cyan
Start-Process powershell -ArgumentList @(
    "-NoExit",
    "-Command",
    "Set-Location -LiteralPath '$backendPath'; dotnet run"
)

Write-Host "Starting Vite frontend from: $clientPath" -ForegroundColor Cyan
Start-Process powershell -ArgumentList @(
    "-NoExit",
    "-Command",
    "Set-Location -LiteralPath '$clientPath'; npm run dev"
)