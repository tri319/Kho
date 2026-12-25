param(
    [switch]$Rebuild
)

$ErrorActionPreference = 'Stop'

$repoRoot = Split-Path -Parent $PSScriptRoot
$backendDir = Join-Path $repoRoot 'KhoBackend'
$dllPath = Join-Path $backendDir 'bin\Release\net8.0\KhoBackend.dll'
$cloudflaredExe = Join-Path $PSScriptRoot 'cloudflared.exe'
$envFile = Join-Path $repoRoot '.env.public'
$logsDir = Join-Path $repoRoot 'logs'
$cfLog = Join-Path $logsDir 'cloudflared-public.log'
$beOutLog = Join-Path $logsDir 'khobackend-public.out.log'
$beErrLog = Join-Path $logsDir 'khobackend-public.err.log'

if (-not (Test-Path $cloudflaredExe)) {
    throw "Khong tim thay $cloudflaredExe"
}

New-Item -ItemType Directory -Force -Path $logsDir | Out-Null

# Load or generate persistent strong JWT secret (stored in gitignored .env.public)
$jwtSecret = $null
if (Test-Path $envFile) {
    $line = Get-Content $envFile | Where-Object { $_ -match '^JWT_SECRET_KEY=' } | Select-Object -First 1
    if ($line) {
        $jwtSecret = $line.Substring('JWT_SECRET_KEY='.Length).Trim()
    }
}
if ([string]::IsNullOrWhiteSpace($jwtSecret) -or $jwtSecret.Length -lt 32) {
    $bytes = New-Object byte[] 48
    [System.Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
    $jwtSecret = [Convert]::ToBase64String($bytes)
    Set-Content -Path $envFile -Value "JWT_SECRET_KEY=$jwtSecret" -Encoding UTF8
    Write-Output "Generated persistent JWT_SECRET_KEY in .env.public (gitignored)."
}

# Stop existing cloudflared/KhoBackend on port 5187 if any
$existingListen = Get-NetTCPConnection -LocalPort 5187 -State Listen -ErrorAction SilentlyContinue
if ($existingListen) {
    $oldPid = $existingListen[0].OwningProcess
    Write-Output "Port 5187 is already in use by PID $oldPid. Reusing running backend? Stopping is safer only when requested."
    Write-Output "Checking existing backend health..."
    try {
        $h = Invoke-WebRequest -Uri 'http://127.0.0.1:5187/health/ready' -UseBasicParsing -TimeoutSec 5
        Write-Output "Existing backend /health/ready => $($h.StatusCode)"
    } catch {
        throw "Port 5187 is busy (PID $oldPid) and /health/ready failed: $($_.Exception.Message)"
    }
} else {
    if ($Rebuild -or -not (Test-Path $dllPath)) {
        Write-Output "Building KhoBackend (Release)..."
        dotnet build (Join-Path $backendDir 'KhoBackend.csproj') --configuration Release
        if ($LASTEXITCODE -ne 0) {
            throw "dotnet build failed with exit code $LASTEXITCODE"
        }
    }

    $env:ASPNETCORE_ENVIRONMENT = 'Production'
    $env:ASPNETCORE_URLS = 'http://127.0.0.1:5187'
    $env:JWT_SECRET_KEY = $jwtSecret
    $env:Networking__TrustedProxies__0 = '127.0.0.1'
    $env:Networking__TrustedProxies__1 = '::1'

    Write-Output "Starting KhoBackend in Production mode on http://127.0.0.1:5187 ..."
    $beProc = Start-Process -FilePath 'dotnet' `
        -ArgumentList @('bin\Release\net8.0\KhoBackend.dll') `
        -WorkingDirectory $backendDir `
        -RedirectStandardOutput $beOutLog `
        -RedirectStandardError $beErrLog `
        -WindowStyle Hidden `
        -PassThru

    $ready = $false
    for ($i = 0; $i -lt 30; $i++) {
        Start-Sleep -Seconds 1
        try {
            $resp = Invoke-WebRequest -Uri 'http://127.0.0.1:5187/health/ready' -UseBasicParsing -TimeoutSec 3
            if ($resp.StatusCode -eq 200) {
                $ready = $true
                break
            }
        } catch {
            if ($beProc.HasExited) {
                $errText = Get-Content $beErrLog -Tail 30 -ErrorAction SilentlyContinue
                throw "KhoBackend exited early (PID $($beProc.Id)): $errText"
            }
        }
    }
    if (-not $ready) {
        throw "KhoBackend did not become ready on http://127.0.0.1:5187/health/ready within 30s."
    }
    Write-Output "KhoBackend READY (PID $($beProc.Id), Environment=Production, Swagger=OFF)."
}

# Stop old cloudflared quick tunnel if running
Get-Process -Name 'cloudflared' -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 300
if (Test-Path $cfLog) { Remove-Item $cfLog -Force }

Write-Output "Starting Cloudflare Quick Tunnel -> http://127.0.0.1:5187 ..."
$cfProc = Start-Process -FilePath $cloudflaredExe `
    -ArgumentList @('tunnel', '--url', 'http://127.0.0.1:5187', '--no-autoupdate', '--logfile', $cfLog) `
    -WorkingDirectory $repoRoot `
    -WindowStyle Hidden `
    -PassThru

$publicUrl = $null
for ($i = 0; $i -lt 30; $i++) {
    Start-Sleep -Seconds 1
    if (Test-Path $cfLog) {
        $match = Select-String -Path $cfLog -Pattern 'https://[a-z0-9-]+\.trycloudflare\.com' -ErrorAction SilentlyContinue | Select-Object -First 1
        if ($match) {
            $publicUrl = $match.Matches[0].Value
            break
        }
    }
    if ($cfProc.HasExited) {
        $cfTail = Get-Content $cfLog -Tail 30 -ErrorAction SilentlyContinue
        throw "cloudflared exited early (PID $($cfProc.Id)): $cfTail"
    }
}

if (-not $publicUrl) {
    throw "Could not obtain trycloudflare.com URL within 30s. Check $cfLog"
}

Write-Output "PUBLIC_URL=$publicUrl"
Write-Output "CLOUDFLARED_PID=$($cfProc.Id)"
if ($beProc) {
    Write-Output "BACKEND_PID=$($beProc.Id)"
}
