# IcanLock — установка в виртуалке одной командой.
#
# Применение в PowerShell (от админа):
#   irm https://api.icansoft.ru/downloads/quick-install.ps1 | iex
#
# Что делает:
#   1. Скачивает IcanLock.exe в C:\ICAN\
#   2. Прописывает UUID студии в HKCU\Software\ICAN\StudioId
#   3. Регистрирует автостарт IcanLock через HKCU\...\Run
#   4. Применяет kiosk-политики (Ctrl+Alt+Del меню без рабочих кнопок)
#
# НЕ заменяет shell — Explorer работает как обычно. IcanLock запускается
# поверх рабочего стола и при активной сессии полностью прячется.

$ErrorActionPreference = 'Stop'

mkdir C:\ICAN -Force | Out-Null
Invoke-WebRequest 'https://api.icansoft.ru/downloads/IcanLock.exe' -OutFile 'C:\ICAN\IcanLock.exe'

# StudioId больше не задаётся скриптом — IcanLock сам покажет мастер
# выбора студии при первом запуске.

$reg = @{
    'HKCU\Software\Microsoft\Windows\CurrentVersion\Run'                           = @{ IcanLock = 'C:\ICAN\IcanLock.exe' }
    'HKCU\Software\Microsoft\Windows\CurrentVersion\Policies\System'               = @{ DisableTaskMgr = 1; DisableLockWorkstation = 1; DisableChangePassword = 1 }
    'HKCU\Software\Microsoft\Windows\CurrentVersion\Policies\Explorer'             = @{ NoRun = 1; NoLogoff = 1; NoClose = 1; StartMenuLogOff = 1 }
}
foreach ($path in $reg.Keys) {
    if (-not (Test-Path "Registry::$path")) { New-Item -Path "Registry::$path" -Force | Out-Null }
    foreach ($name in $reg[$path].Keys) {
        $val = $reg[$path][$name]
        $type = if ($val -is [int]) { 'DWord' } else { 'String' }
        Set-ItemProperty -Path "Registry::$path" -Name $name -Value $val -Type $type
    }
}

# На случай если был старый shell-replacement — снимаем (без падения если ключа нет)
Remove-ItemProperty -Path 'Registry::HKCU\Software\Microsoft\Windows NT\CurrentVersion\Winlogon' `
    -Name 'Shell' -ErrorAction SilentlyContinue

# ============================================================
# Watchdog: scheduled task который каждую минуту проверяет
# что IcanLock.exe запущен, иначе запускает. Защита от того что
# юзер убьёт процесс через cmd/taskkill.
# ============================================================
$watchdogBat = @'
@echo off
tasklist /FI "IMAGENAME eq IcanLock.exe" 2>nul | findstr /I "IcanLock.exe" >nul
if errorlevel 1 start "" "C:\ICAN\IcanLock.exe"
'@
Set-Content -Path 'C:\ICAN\watchdog.bat' -Value $watchdogBat -Encoding ASCII

# Удаляем старую таск (если была) и создаём заново.
# Через cmd /c — иначе PowerShell с ErrorActionPreference=Stop ловит
# stderr нативного schtasks /delete (когда таски нет) как fatal error.
cmd /c 'schtasks /delete /tn IcanLockWatchdog /f >nul 2>&1'
cmd /c 'schtasks /create /tn IcanLockWatchdog /tr "C:\ICAN\watchdog.bat" /sc minute /mo 1 /rl limited /f >nul'
cmd /c 'schtasks /delete /tn IcanLockOnLogon /f >nul 2>&1'
cmd /c 'schtasks /create /tn IcanLockOnLogon /tr "C:\ICAN\IcanLock.exe" /sc onlogon /rl limited /f >nul'

Write-Host ''
Write-Host '✅ IcanLock установлен.' -ForegroundColor Green
Write-Host '   Запускаю IcanLock сразу...'
Start-Process 'C:\ICAN\IcanLock.exe'
Write-Host ''
Write-Host '   Lock-экран должен появиться через 1-2 секунды поверх рабочего стола.'
Write-Host '   После ввода PIN он скроется, останется только мини-таймер в правом верхнем углу.'
