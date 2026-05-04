@echo off
REM ========================================================================
REM  post-install.bat — выполняется один раз при первом старте Windows
REM  после развёртывания образа.
REM
REM  Что делает:
REM   1. Ставит .NET 8 Runtime (если не зашит в образ)
REM   2. Устанавливает RustDesk-клиент с pre-configured нашим сервером
REM   3. Кладёт IcanLock.exe в C:\ICAN и регистрирует shell-replacement
REM      для юзера 'kiosk'
REM   4. Регистрирует IcanLock в auto-start
REM   5. Применяет групповые политики kiosk-режима
REM ========================================================================

setlocal

set INSTALL_LOG=C:\ICAN\post-install.log
mkdir C:\ICAN >nul 2>&1
echo [%date% %time%] post-install start > "%INSTALL_LOG%"

REM ===== 1. .NET 8 Runtime =====
REM   Если IcanLock публиковали с self-contained=true — не нужно. Иначе:
REM   winget install Microsoft.DotNet.Runtime.8 --silent

REM ===== 2. RustDesk =====
REM   Скачиваем последний stable release. Версию пины — иначе при апдейте
REM   могут поломать unattended config. Сейчас 1.4.0:
set RUSTDESK_VER=1.4.0
set RUSTDESK_URL=https://github.com/rustdesk/rustdesk/releases/download/%RUSTDESK_VER%/rustdesk-%RUSTDESK_VER%-x86_64.exe

powershell -Command "Invoke-WebRequest -Uri '%RUSTDESK_URL%' -OutFile 'C:\ICAN\rustdesk-installer.exe'" >> "%INSTALL_LOG%" 2>&1
"C:\ICAN\rustdesk-installer.exe" --silent-install >> "%INSTALL_LOG%" 2>&1

REM Конфиг RustDesk: указываем наш сервер + ключ.
set RD_CFG=C:\Windows\ServiceProfiles\LocalService\AppData\Roaming\RustDesk\config\RustDesk2.toml
mkdir "C:\Windows\ServiceProfiles\LocalService\AppData\Roaming\RustDesk\config" >nul 2>&1
(
  echo rendezvous_server = 'api.icansoft.ru'
  echo nat_type = 1
  echo serial = 0
  echo.
  echo [options]
  echo custom-rendezvous-server = 'api.icansoft.ru'
  echo relay-server = 'api.icansoft.ru'
  echo key = 'IoDMDYzyirPdhyBgNXrlGUj4iVBnzMy9XSgA6VkMHJk='
  echo enable-audio = 'Y'
  echo allow-remote-config-modification = 'N'
  echo verification-method = 'use-permanent-password'
  echo.
  echo [options.permanent-password]
  echo password = 'CHANGE_ME_PER_HOST'
) > "%RD_CFG%"

REM ===== 3. IcanLock в C:\ICAN\ =====
REM   Положи IcanLock.exe + appsettings.json в дистрибутив образа в C:\ICAN-src\
xcopy /Y /I "C:\ICAN-src\*" "C:\ICAN\" >> "%INSTALL_LOG%" 2>&1

REM ===== 4. Shell-replacement для юзера 'kiosk' =====
REM   Регистрируем под HKU юзера kiosk (SID найдём через wmic).
REM   Проще всего — задать через HKLM групповой политики, но тогда сломается
REM   admin-юзер. Лучше залогиниться под kiosk и применить HKCU там.
REM
REM   Сейчас просто регистрируем для текущего пользователя (это будет kiosk
REM   из-за AutoLogon в unattend.xml).

reg add "HKCU\Software\Microsoft\Windows NT\CurrentVersion\Winlogon" ^
    /v Shell /t REG_SZ /d "C:\ICAN\IcanLock.exe" /f >> "%INSTALL_LOG%" 2>&1

reg add "HKCU\Software\Microsoft\Windows\CurrentVersion\Run" ^
    /v IcanLock /t REG_SZ /d "C:\ICAN\IcanLock.exe" /f >> "%INSTALL_LOG%" 2>&1

REM ===== 5. Политики kiosk =====
reg add "HKCU\Software\Microsoft\Windows\CurrentVersion\Policies\System" ^
    /v DisableTaskMgr /t REG_DWORD /d 1 /f >> "%INSTALL_LOG%" 2>&1

reg add "HKCU\Software\Microsoft\Windows\CurrentVersion\Policies\Explorer" ^
    /v NoRun /t REG_DWORD /d 1 /f >> "%INSTALL_LOG%" 2>&1

reg add "HKCU\Software\Microsoft\Windows\CurrentVersion\Policies\Explorer" ^
    /v NoLogoff /t REG_DWORD /d 1 /f >> "%INSTALL_LOG%" 2>&1

REM ===== 6. Отключаем Switch User в политике =====
reg add "HKLM\Software\Microsoft\Windows\CurrentVersion\Policies\System" ^
    /v HideFastUserSwitching /t REG_DWORD /d 1 /f >> "%INSTALL_LOG%" 2>&1

REM ===== 7. Отключаем USB-Storage =====
sc config USBSTOR start= disabled >> "%INSTALL_LOG%" 2>&1

echo [%date% %time%] post-install done >> "%INSTALL_LOG%"

REM Перезагрузка чтобы применить shell-replacement
shutdown /r /t 5 /c "ICAN setup complete, restarting"
endlocal
