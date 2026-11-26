@echo off
chcp 65001 >nul
title Ket noi khong day cho Kho - Cloudflare Tunnel
echo ========================================================
echo   KET NOI KHONG DAY CHO UNG DUNG KHO [CLOUDFLARE TUNNEL]
echo ========================================================
echo.

netstat -ano | findstr :5187 >nul
if %errorlevel% neq 0 (
    echo [CANH BAO] May chu KhoBackend chua duoc bat tren Visual Studio!
    echo Hay mo Visual Studio va bam nut Run [phim F5] de bat KhoBackend truoc.
    echo.
)

echo Dang tao duong link HTTPS truc tuyen cho cong 5187...
echo - Ban co the rut day cap USB, dien thoai dung 4G hay moi WiFi deu ket noi duoc.
echo.
echo Hay copy duong link co duoi .trycloudflare.com xuat hien ben duoi
echo va dan vao o "Dia chi Host API" tren ung dung dien thoai.
echo.
echo ========================================================
echo Khi khong dung nua, chi can dong cua so nay la xong [khong chay ngam]!
echo ========================================================
echo.

if not exist "%~dp0scripts\cloudflared.exe" (
    echo [LOI] Khong tim thay file scripts\cloudflared.exe!
    pause
    exit /b 1
)

"%~dp0scripts\cloudflared.exe" tunnel --url http://127.0.0.1:5187
if %errorlevel% neq 0 (
    echo.
    echo [THONG BAO] Tunnel da dung.
    pause
)
