<#
.SYNOPSIS
    Sao lưu tự động Microsoft SQL Server (KhoAppDB), kiểm tra RESTORE VERIFYONLY và dọn bản cũ.
.EXAMPLE
    .\scripts\backup_sqlserver.ps1 -ServerInstance "localhost\SQLEXPRESS" -DatabaseName "KhoAppDB" -BackupDir "D:\Backups\KhoXR" -RetentionDays 14
#>
param(
    [string]$ServerInstance = $(if ($env:SQL_SERVER) { $env:SQL_SERVER } else { "localhost\SQLEXPRESS" }),
    [string]$DatabaseName = $(if ($env:SQL_DATABASE) { $env:SQL_DATABASE } else { "KhoAppDB" }),
    [string]$BackupDir = $(if ($env:BACKUP_DIR) { $env:BACKUP_DIR } else { "D:\Backups\KhoXR" }),
    [string]$Username = $env:SQL_USERNAME,
    [string]$Password = $env:SQL_PASSWORD,
    [int]$RetentionDays = 14
)

$ErrorActionPreference = "Stop"

if (-not (Get-Command sqlcmd -ErrorAction SilentlyContinue)) {
    throw "Không tìm thấy lệnh 'sqlcmd'. Vui lòng cài Microsoft Command Line Utilities for SQL Server."
}

New-Item -ItemType Directory -Force -Path $BackupDir | Out-Null

$timestamp = Get-Date -Format "yyyyMMdd_HHmmss"
$backupFile = Join-Path $BackupDir "${DatabaseName}_${timestamp}.bak"

Write-Host "[KhoXR Backup] Đang sao lưu '$DatabaseName' tại '$ServerInstance' -> '$backupFile'..."

$authArgs = if (-not [string]::IsNullOrWhiteSpace($Username) -and -not [string]::IsNullOrWhiteSpace($Password)) {
    @("-U", $Username, "-P", $Password)
} else {
    @("-E")
}

$backupSql = "BACKUP DATABASE [$DatabaseName] TO DISK = N'$backupFile' WITH INIT, CHECKSUM, STATS = 25;"
& sqlcmd -S $ServerInstance @authArgs -C -b -Q $backupSql
if ($LASTEXITCODE -ne 0) {
    throw "BACKUP DATABASE thất bại với mã thoát $LASTEXITCODE."
}

Write-Host "[KhoXR Backup] Đang kiểm tra tính toàn vẹn file backup (RESTORE VERIFYONLY)..."
$verifySql = "RESTORE VERIFYONLY FROM DISK = N'$backupFile' WITH CHECKSUM;"
& sqlcmd -S $ServerInstance @authArgs -C -b -Q $verifySql
if ($LASTEXITCODE -ne 0) {
    throw "RESTORE VERIFYONLY phát hiện file backup không hợp lệ (mã $LASTEXITCODE)."
}

$cutoff = (Get-Date).AddDays(-[Math]::Abs($RetentionDays))
$oldBackups = Get-ChildItem -Path $BackupDir -Filter "${DatabaseName}_*.bak" -File |
    Where-Object { $_.LastWriteTime -lt $cutoff }

foreach ($old in $oldBackups) {
    Remove-Item -Path $old.FullName -Force
    Write-Host "[KhoXR Backup] Đã xóa bản sao lưu quá hạn ($RetentionDays ngày): $($old.Name)"
}

Write-Host "[KhoXR Backup] Hoàn tất sao lưu và xác minh thành công: $backupFile"
