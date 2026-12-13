# ComputerScan Admin — комплект 1.6.0

Готовая сборка приложения администратора 1.6.0: исполняемый файл в корне, библиотеки и клиент в `resources`, образцы в `examples`, инструкции в `docs`.

## Запуск

1. Распакуйте архив в любую папку на локальном диске (не обязательно с сети).
2. Запустите **`ComputerScan.Admin.exe`**.
3. При первом запуске при необходимости уточните пути в **Настройки** (уже заданы в `admin.settings` относительно папки exe).

| Файл / папка | Назначение |
|--------------|------------|
| `ComputerScan.Admin.exe` | Приложение администратора |
| `ComputerScan.Admin.exe.config` | Рядом с exe. Внутри поиск библиотек в `resources` |
| `resources\` | DLL, `x86`/`x64` (SQLite) и `ComputerScan.Client.exe` для комплекта сотрудника |
| `ReportTemplates\` | Шаблоны отчётов Excel |
| `admin.settings` | Пути к базе и клиенту |
| `inventory.db` | Создаётся рядом с exe при первом запуске |
| `backup\` | Резервные копии БД при каждом запуске |
| `examples\` | `справочник.example.csv`, образец настроек, `.env.example`, `TestData` |
| `docs\` | Инструкции для сотрудника и администратора (TXT, DOCX, PDF), `database-schema.md` |

Не переносите DLL из `resources` в корень и не удаляйте `ComputerScan.Admin.exe.config`: без него приложение администратора не найдёт библиотеки.

## Требования

- Windows 10+ (или Windows 7 SP1 с обновлениями)
- **.NET Framework 4.6.2** (на многих ПК уже установлен)

Если при запуске exe сообщается об отсутствии .NET 4.6.2:

1. [Прямая загрузка — Developer Pack, offline installer](https://dotnet.microsoft.com/en-us/download/dotnet-framework/thank-you/net462-developer-pack-offline-installer)
2. [Страница загрузки 4.6.2](https://dotnet.microsoft.com/en-us/download/dotnet-framework/net462) — на ней выберите **Runtime**, если нужен только запуск программ (без сборки из исходников).

Подробнее о сборке из репозитория: [EASY-START.md](../EASY-START.md) в корне проекта.

## Тестовый импорт

Используйте **тестовую** копию БД или пустую папку. В админке: **Импорт** → файлы из `examples\TestData\admin-import\` по порядку 01 → 06 (см. README в той папке).

## Сборка из исходников

`scripts\Package-AdminRelease.ps1 -Version 1.6.0` → папка `release\ComputerScan-Admin-1.6.0\` и ZIP-файл.
