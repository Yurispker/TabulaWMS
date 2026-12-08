$root = $PSScriptRoot
$backendPath = Join-Path $root "src\TabulaWMS"
$projectFile = Join-Path $backendPath "TabulaWMS.csproj"
$clientPath = Join-Path $root "client"

if (-not (Test-Path -LiteralPath $projectFile)) {
    Write-Error "Could not find TabulaWMS.csproj at: $backendPath"
    exit 1
}

if (-not (Test-Path -LiteralPath $clientPath)) {
    Write-Error "Could not find client directory at: $clientPath"
    exit 1
}

Write-Host "Building TabulaWMS backend..." -ForegroundColor Cyan
& dotnet build $projectFile
if ($LASTEXITCODE -ne 0) {
    Write-Error "Could not build the TabulaWMS backend."
    exit 1
}

$postgresContainerName = "tabula-postgres"
$databaseCheckOutput = & dotnet run --no-build --project $projectFile -- --check-database 2>&1
$databaseCheckExitCode = $LASTEXITCODE
if ($databaseCheckExitCode -eq 0) {
    Write-Host "Found the expected TabulaWMS database on port 5432; skipping Docker database startup." -ForegroundColor Green
} else {
    $postgresPortInUse = Test-NetConnection -ComputerName "localhost" -Port 5432 -InformationLevel Quiet -WarningAction SilentlyContinue
    if ($postgresPortInUse) {
        Write-Error "A service is listening on port 5432, but it is not the configured TabulaWMS database. Docker startup was skipped. Database check output: $($databaseCheckOutput -join ' ')"
        exit 1
    }

    if (-not (Get-Command docker -ErrorAction SilentlyContinue)) {
        Write-Error "Docker CLI is not available and no PostgreSQL service is listening on port 5432. Install Docker Desktop."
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

    $containerRunning = & docker inspect --format '{{.State.Running}}' $postgresContainerName 2>$null
    if ($LASTEXITCODE -ne 0) {
        Write-Error "Existing PostgreSQL container '$postgresContainerName' was not found. Refusing to create or replace a container."
        exit 1
    }

    if ($containerRunning -ne "true") {
        Write-Host "Starting existing PostgreSQL container '$postgresContainerName'..." -ForegroundColor Cyan
        & docker start $postgresContainerName
        if ($LASTEXITCODE -ne 0) {
            Write-Error "Could not start existing PostgreSQL container '$postgresContainerName'."
            exit 1
        }
    } else {
        Write-Host "Reusing running PostgreSQL container '$postgresContainerName'." -ForegroundColor Green
    }

    Write-Host "Waiting for PostgreSQL to accept connections..." -ForegroundColor Cyan
    $databaseReady = $false
    $databaseReadyTimeout = (Get-Date).AddSeconds(60)
    do {
        $readinessOutput = & docker exec $postgresContainerName pg_isready -U postgres -d tabulawms 2>&1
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

    $databaseCheckOutput = & dotnet run --no-build --project $projectFile -- --check-database 2>&1
    if ($LASTEXITCODE -ne 0) {
        Write-Error "The existing container is running, but it does not provide the configured TabulaWMS database. $($databaseCheckOutput -join ' ')"
        exit 1
    }
}

Write-Host "Starting C# backend from: $backendPath" -ForegroundColor Cyan
Start-Process powershell -ArgumentList @(
    "-NoExit",
    "-Command",
    "Set-Location -LiteralPath '$backendPath'; dotnet run --no-build"
)

Write-Host "Starting Vite frontend from: $clientPath" -ForegroundColor Cyan
Start-Process powershell -ArgumentList @(
    "-NoExit",
    "-Command",
    "Set-Location -LiteralPath '$clientPath'; npm run dev"
)