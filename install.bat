@echo off
REM ========================================================================
REM  IcanLock kiosk-агент — установка на ПК студии.
REM
REM  Запускать ТОЛЬКО под учёткой kiosk-юзера (не администратора).
REM  Скрипт копирует exe в C:\ICAN\, прописывает shell-replacement в реестре
REM  ТЕКУЩЕГО юзера и регистрирует автостарт. Под админом всё работает как
REM  обычно — это позволяет удалённо чинить машину через RustDesk.
REM ========================================================================

setlocal

echo === IcanLock installer ===

REM 1. Скопировать файлы
set TARGET=C:\ICAN
if not exist "%TARGET%" mkdir "%TARGET%"
xcopy /Y /I "publish\*" "%TARGET%\"
if errorlevel 1 (
    echo ERROR: скопируй сначала результат "dotnet publish" в папку publish\
    pause
    exit /b 1
)

REM 2. Прописать shell-replacement для текущего юзера.
REM    Под этой учёткой при логине будет грузиться IcanLock вместо explorer.
echo === регистрируем shell для текущего юзера ===
reg add "HKCU\Software\Microsoft\Windows NT\CurrentVersion\Winlogon" ^
    /v Shell /t REG_SZ /d "%TARGET%\IcanLock.exe" /f

REM 3. Дублирующий autostart — на случай если юзер вышел и зашёл снова,
REM    или если shell-key сбросился после Windows Update.
reg add "HKCU\Software\Microsoft\Windows\CurrentVersion\Run" ^
    /v IcanLock /t REG_SZ /d "%TARGET%\IcanLock.exe" /f

REM 4. Перехват UAC: запретить в политиках Win+R, Task Manager (для kiosk-user).
REM    Эти ключи действуют только для текущего юзера (HKCU).
reg add "HKCU\Software\Microsoft\Windows\CurrentVersion\Policies\System" ^
    /v DisableTaskMgr /t REG_DWORD /d 1 /f
reg add "HKCU\Software\Microsoft\Windows\CurrentVersion\Policies\Explorer" ^
    /v NoRun /t REG_DWORD /d 1 /f

echo.
echo === Установка завершена. ===
echo Перезайди под этой учёткой — вместо рабочего стола загрузится IcanLock.
echo Чтобы откатить: удали HKCU\...\Winlogon\Shell или замени на explorer.exe
pause
endlocal
