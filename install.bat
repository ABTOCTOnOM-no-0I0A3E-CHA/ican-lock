@echo off
REM ========================================================================
REM  IcanLock kiosk-агент — установка на ПК студии.
REM
REM  Использование:
REM    install.bat <STUDIO_UUID>
REM
REM  Пример:
REM    install.bat 4870e40a-a8b4-4ece-9133-ce5c1fb4fc1b
REM
REM  Запускать ТОЛЬКО под учёткой kiosk-юзера (не администратора).
REM  Скрипт:
REM   1. Скопирует exe в C:\ICAN\
REM   2. Запишет StudioId в реестр HKCU\Software\ICAN\StudioId
REM   3. Пропишет shell-replacement (вместо explorer.exe)
REM   4. Заблокирует Task Manager и Win+R через политики
REM ========================================================================

setlocal

if "%~1"=="" (
    echo.
    echo ОШИБКА: не указан UUID студии.
    echo Использование: install.bat ^<STUDIO_UUID^>
    echo Пример:        install.bat 4870e40a-a8b4-4ece-9133-ce5c1fb4fc1b
    pause
    exit /b 1
)

set STUDIO_ID=%~1
set TARGET=C:\ICAN

echo === IcanLock installer ===
echo Studio: %STUDIO_ID%
echo Target: %TARGET%

REM 1. Скопировать файлы
if not exist "%TARGET%" mkdir "%TARGET%"
xcopy /Y /I "publish\*" "%TARGET%\"
if errorlevel 1 (
    echo ERROR: скопируй сначала результат "dotnet publish" в папку publish\
    pause
    exit /b 1
)

REM 2. Записать конфиг в реестр HKCU\Software\ICAN
echo === пишем StudioId в реестр ===
reg add "HKCU\Software\ICAN" /v StudioId /t REG_SZ /d "%STUDIO_ID%" /f

REM 3. Прописать shell-replacement для текущего юзера
echo === регистрируем shell для текущего юзера ===
reg add "HKCU\Software\Microsoft\Windows NT\CurrentVersion\Winlogon" ^
    /v Shell /t REG_SZ /d "%TARGET%\IcanLock.exe" /f

REM 4. Дублирующий autostart на случай если shell-key сбросился
reg add "HKCU\Software\Microsoft\Windows\CurrentVersion\Run" ^
    /v IcanLock /t REG_SZ /d "%TARGET%\IcanLock.exe" /f

REM 5. Политики kiosk — глушим Ctrl+Alt+Del меню целиком
echo === применяем kiosk-политики ===

REM HKCU — для текущего юзера
reg add "HKCU\Software\Microsoft\Windows\CurrentVersion\Policies\System" ^
    /v DisableTaskMgr /t REG_DWORD /d 1 /f
reg add "HKCU\Software\Microsoft\Windows\CurrentVersion\Policies\System" ^
    /v DisableLockWorkstation /t REG_DWORD /d 1 /f
reg add "HKCU\Software\Microsoft\Windows\CurrentVersion\Policies\System" ^
    /v DisableChangePassword /t REG_DWORD /d 1 /f
reg add "HKCU\Software\Microsoft\Windows\CurrentVersion\Policies\Explorer" ^
    /v NoRun /t REG_DWORD /d 1 /f
reg add "HKCU\Software\Microsoft\Windows\CurrentVersion\Policies\Explorer" ^
    /v NoLogoff /t REG_DWORD /d 1 /f
reg add "HKCU\Software\Microsoft\Windows\CurrentVersion\Policies\Explorer" ^
    /v NoClose /t REG_DWORD /d 1 /f
reg add "HKCU\Software\Microsoft\Windows\CurrentVersion\Policies\Explorer" ^
    /v StartMenuLogOff /t REG_DWORD /d 1 /f
reg add "HKCU\Software\Microsoft\Windows\CurrentVersion\Policies\Explorer" ^
    /v NoStartMenuMorePrograms /t REG_DWORD /d 1 /f

REM HKLM — машинные политики (нужны админ-права чтобы записать).
REM   Если у kiosk-юзера прав нет, эти строки тихо упадут — это ок,
REM   ставь под админом отдельно или просто оставь HKCU-уровня.
reg add "HKLM\Software\Microsoft\Windows\CurrentVersion\Policies\System" ^
    /v HideFastUserSwitching /t REG_DWORD /d 1 /f >nul 2>&1
reg add "HKLM\Software\Microsoft\Windows\CurrentVersion\Policies\System" ^
    /v DisableLockWorkstation /t REG_DWORD /d 1 /f >nul 2>&1
reg add "HKLM\Software\Microsoft\Windows\CurrentVersion\Policies\System" ^
    /v NoLogoff /t REG_DWORD /d 1 /f >nul 2>&1

echo.
echo === Установка завершена. ===
echo StudioId сохранён: %STUDIO_ID%
echo Перезайди под этой учёткой — вместо рабочего стола загрузится IcanLock.
echo.
echo Откатить shell: reg delete "HKCU\Software\Microsoft\Windows NT\CurrentVersion\Winlogon" /v Shell /f
pause
endlocal
