@echo off
chcp 65001 >nul
title Kich hoat ket noi USB cho Kho - Cong 5187
echo ========================================================
echo   KICH HOAT CHUYEN TIEP CONG USB CHO KHO - CONG 5187
echo ========================================================
echo.

set "ADB=%LOCALAPPDATA%\Android\Sdk\platform-tools\adb.exe"
if not exist "%ADB%" (
    set "ADB=adb"
)

echo Dang kiem tra thiet bi dien thoai...
"%ADB%" devices
echo.

echo Dang thong cong 5187 qua cap USB...
"%ADB%" reverse tcp:5187 tcp:5187
echo.
echo Cac cong dang chuyen tiep:
"%ADB%" reverse --list
echo.

netstat -ano | findstr :5187 >nul
if %errorlevel% neq 0 (
    echo [NHAC NHO] May chu KhoBackend chua bat tren Visual Studio.
    echo Hay bam nut Run [phim F5] tren Visual Studio de ung dung ket noi duoc.
    echo.
)

echo ========================================================
echo [HOAN TAT] Cong 5187 da san sang cho dien thoai qua USB!
echo Ban co the mo ung dung tren dien thoai de su dung ngay.
echo ========================================================
echo.
echo Cua so se tu dong dong sau 5 giay...
ping -n 6 127.0.0.1 >nul
exit
