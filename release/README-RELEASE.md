# ComputerScan Admin — комплект 1.3.0

Готовая сборка: **админка** в корне, библиотеки и **клиент** в `resources`, образцы в `examples`, **инструкции** в `docs`.

## Запуск

1. Распакуйте архив в любую папку на локальном диске (не обязательно с сети).
2. Запустите **`ComputerScan.Admin.exe`**.
3. При первом запуске при необходимости уточните пути в **Настройки** (уже заданы в `admin.settings` относительно папки exe).

| Файл / папка | Назначение |
|--------------|------------|
| `ComputerScan.Admin.exe` | Админка |
| `ComputerScan.Admin.exe.config` | Рядом с exe. Внутри поиск библиотек в `resources` |
| `resources\` | DLL, `x86`/`x64` (SQLite) и `ComputerScan.Client.exe` для комплекта сотрудника |
| `ReportTemplates\` | Шаблоны отчётов Excel |
| `admin.settings` | Пути к базе и клиенту |
| `inventory.db` | Создаётся рядом с exe при первом запуске |
| `backup\` | Резервные копии БД при каждом запуске |
| `examples\` | `справочник.example.csv`, образец настроек, `.env.example`, `TestData` |
| `docs\` | Инструкции для сотрудника и администратора (TXT, DOCX, PDF), `database-schema.md` |

Не переносите DLL из `resources` в корень и не удаляйте `ComputerScan.Admin.exe.config`: без него админка не найдёт библиотеки.

## Требования

- Windows 10+ (или Windows 7 SP1 с обновлениями)
- **.NET Framework 4.6.2** (обычно уже установлен)

## Тестовый импорт

Используйте **тестовую** копию БД или пустую папку. В админке: **Импорт** → файлы из `examples\TestData\admin-import\` по порядку 01 → 06 (см. README в той папке).

## Сборка из исходников

`scripts\Package-AdminRelease.ps1` → папка `release\ComputerScan-Admin-1.3.0\` и zip.
