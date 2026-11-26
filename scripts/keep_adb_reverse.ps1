$adb = "$env:LOCALAPPDATA\Android\Sdk\platform-tools\adb.exe"
if (-not (Test-Path $adb)) {
    $adb = "adb"
}

Write-Host "====================================================" -ForegroundColor Cyan
Write-Host "  DICH VU TU DONG GIU KET NOI ADB REVERSE (PORT 5187)" -ForegroundColor Green
Write-Host "====================================================" -ForegroundColor Cyan
Write-Host "Dang theo doi ket noi USB giua dien thoai va may tinh..." -ForegroundColor Yellow
Write-Host "Nhan Ctrl + C de dung lai.`n"

while ($true) {
    try {
        $rules = & $adb reverse --list 2>$null
        if ($rules -notmatch "5187") {
            $devices = & $adb devices 2>$null | Where-Object { $_ -match "\bdevice\b" }
            if ($devices) {
                & $adb reverse tcp:5187 tcp:5187 2>$null
                $time = (Get-Date).ToString("HH:mm:ss")
                Write-Host "[$time] [DA KET NOI] Tu dong kich hoat adb reverse port 5187 thanh cong!" -ForegroundColor Green
            }
        }
    } catch {
        # Bo qua loi tam thoi
    }
    Start-Sleep -Seconds 3
}

