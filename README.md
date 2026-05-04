# IcanLock — kiosk-агент для ПК студий ICAN

Полноэкранный лок-экран на Windows 10/11. Юзер вбивает 6-значный PIN, агент
проверяет на нашем беке, разблокирует компьютер на время сессии, по концу
блокирует обратно. Удалённое администрирование — через RustDesk.

## Что нужно для сборки

- **Windows 10/11** (для запуска и тестирования)
- **.NET 8 SDK**: <https://dotnet.microsoft.com/download/dotnet/8.0>

Установка SDK ставится за 2 минуты, ничего больше не требует.

## Сборка

```powershell
cd IcanLock
dotnet publish -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
    -o ../publish
```

В папке `publish/` появится `IcanLock.exe` (~80 МБ — внутри весь .NET runtime,
машина без .NET его запустит).

## Конфигурация

Редактируем `appsettings.json` рядом с exe:

```json
{
  "Api": {
    "BaseUrl": "https://api.icansoft.ru",
    "KioskToken": "fb05a8fd611dadc6b7b4d67e00878fd23db12e9248e868fa6466427694e610d7"
  },
  "Pc": {
    "StudioId": "4870e40a-a8b4-4ece-9133-ce5c1fb4fc1b",
    "HostName": ""
  }
}
```

- `KioskToken` — это `KIOSK_SHARED_TOKEN` из `.env` бэка. **Один на все ПК.**
- `StudioId` — UUID студии в которой стоит ПК (берётся из админки).
- `HostName` — пустая строка = автоматически берётся `Environment.MachineName`.

## Установка на чистом ПК студии

1. Создай в Windows **отдельного юзера без прав администратора** —
   например `kiosk`. Под ним всегда будет грузиться kiosk-агент.
2. Войди под `kiosk`, скопируй папку с проектом + папку `publish/`.
3. Открой `install.bat` **обычным двойным кликом** (НЕ от админа). Скрипт:
   - скопирует exe в `C:\ICAN\`
   - пропишет в реестре `HKCU\...\Winlogon\Shell = C:\ICAN\IcanLock.exe`
     (вместо `explorer.exe` для этого юзера)
   - заблокирует Task Manager и Win+R через политики
4. Перезайди под `kiosk` — вместо рабочего стола загрузится lock-экран.

Под админскую учётку зайдя на этом же ПК ты увидишь обычную Windows и
сможешь чинить через RustDesk.

## RustDesk на том же ПК

Помимо IcanLock на каждый ПК нужен RustDesk-клиент для удалённого доступа.

1. Скачай <https://github.com/rustdesk/rustdesk/releases> → Windows x64
2. Установи как обычно (под админом)
3. Settings → Network → ID/Relay Server:
   - `ID Server: api.icansoft.ru`
   - `Relay Server: api.icansoft.ru`
   - `Key: IoDMDYzyirPdhyBgNXrlGUj4iVBnzMy9XSgA6VkMHJk=`
4. Включи **Enable unattended access** + задай пароль
5. Скопируй 9-значный ID (показан в окне RustDesk) → введи на странице
   `/pcs/` нашей админки → теперь оттуда 1 кликом подключишься к экрану.

## Защита от обхода

- **L1 (по умолчанию)**: shell-replacement через реестр + перехват
  Win/Alt+Tab/Ctrl+Esc/F11/PrtSc через `WH_KEYBOARD_LL`. Покрывает 95%
  бытовых попыток обойти lock.
- **L2 (рекомендуется)**: kiosk-юзер без админ-прав + GPO-политики
  отключающие `Switch User`, `Lock`, USB-носители, установку программ.
- **L3 (опционально, для пилота не критично)**: Windows-служба `IcanLock-watchdog`
  которая мониторит `IcanLock.exe` и перезапускает если убит. Можно добавить
  отдельной задачей.
- **Ctrl+Alt+Del** перехватить нельзя — это secure attention sequence.
  От него защищаемся через GPO `Disable Switch User` + `Single Sign-On`.

## Troubleshooting

**Запустился, но окно не во весь экран** — в `MainWindow.xaml.cs` уже
`WindowState=Maximized + Topmost=true`. Если не помогает — проверь что у
монитора `DPI scaling = 100%`. WPF на нестандартном DPI иногда теряет
размер.

**Heartbeat ругается на 400 Invalid kiosk token** — сверь `KioskToken` в
`appsettings.json` с `KIOSK_SHARED_TOKEN` в `.env` бэка.

**После Windows Update слетел shell-replacement** — реестр HKCU обычно
переживает обновления, но если слетел — перезапусти `install.bat`.
Можно добавить watchdog-сервис чтобы это автоматически.

**Юзер закрыл агент через Task Manager** — Task Manager должен быть
заблокирован через `DisableTaskMgr=1` (это делает install.bat). Если он
работает — значит на ПК активна групповая политика которая перебивает
HKCU. Решение — добавить тот же ключ в Local Group Policy.

## Архитектура

```
┌─────────────────────────────┐         ┌──────────────────────────┐
│ ПК студии                   │         │ Сервер api.icansoft.ru   │
│                             │         │                          │
│  ┌─────────────────────┐    │         │  ┌─────────────────┐     │
│  │ IcanLock.exe (WPF)  │ ───┼─────────┼─►│ Bun-API         │     │
│  │  - PIN-экран        │    │  HTTPS  │  │  /kiosk/host/   │     │
│  │  - heartbeat 30s    │    │         │  │  /kiosk/admin/  │     │
│  │  - таймер сессии    │ ◄──┼─────────┼──│                 │     │
│  └─────────────────────┘    │         │  └─────────────────┘     │
│                             │         │                          │
│  ┌─────────────────────┐    │         │  ┌─────────────────┐     │
│  │ RustDesk-client     │ ◄──┼─────────┼──│ hbbs + hbbr     │     │
│  └─────────────────────┘    │ TCP/UDP │  │ (RustDesk)      │     │
│                             │ 21115-  │  └─────────────────┘     │
│                             │  21119  │                          │
└─────────────────────────────┘         └──────────────────────────┘
```

## Лицензия

Внутренний проект ICAN. Не для распространения.
