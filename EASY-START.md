# Easy Start (для администраторов и разработчиков)

Развёртывание **System Scan** (`ComputerScan.Client`), сборка из репозитория, справочник, `.env` и формат **`inventory.csv`**.

Пользовательская инструкция — [README.md](README.md).

---

## Требования

| Компонент | Версия / примечание |
|-----------|---------------------|
| ОС на АРМ | Windows 7 SP1, 8/8.1, 10, 11 |
| .NET Framework на АРМ | **4.6.2** (обычно уже в образе ОС) |
| Сборка из исходников | Visual Studio 2017+ или MSBuild, **.NET 4.6.2 Developer Pack** |

---

## Сборка

Из корня репозитория:

```text
"C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Current\Bin\MSBuild.exe" ComputerScan.Client\ComputerScan.Client.csproj /p:Configuration=Release
```

Готовый файл: `ComputerScan.Client\bin\Release\ComputerScan.Client.exe` (для отладки — `bin\Debug\`).

В выходную папку MSBuild копирует **`ComputerScan.Client\.env.example`**.

### Админка (релиз 1.1)

Нужен [.NET SDK](https://dotnet.microsoft.com/download) для сборки `ComputerScan.Admin` (на ПК администратора — **.NET Framework 4.6.2**).

```text
dotnet build ComputerScan.sln -c Release
powershell -ExecutionPolicy Bypass -File scripts\Package-AdminRelease.ps1
```

Готовый комплект: `release\ComputerScan-Admin-1.1.0\` и `release\ComputerScan-Admin-1.1.0.zip`. В корне — `ComputerScan.Admin.exe`, в `resources` — DLL и клиент, в `examples` — справочник и TestData. См. `release\README-RELEASE.md`.

Запуск: `ComputerScan.Admin\bin\Release\net462\ComputerScan.Admin.exe` (для отладки — `Debug`).

| Возможность | Кратко |
|-------------|--------|
| **Импорт** | CSV с АРМ → SQLite, файл переименовывается в `*_journal_*` |
| **Справочник** | Типы техники, адреса, склады → экспорт `справочник_*.csv` |
| **Комплект сотрудника** | Подпапка `ComputerScan_ДД_ММ_ГГГГ_ЧЧ_ММ` с клиентом, `.env` и справочником |
| **Техника вне состава** | Очередь, склад, списание, перестановка |
| **Отчёты** | Excel по сотруднику и по всей технике |
| **Резерв БД** | Папка `backup` рядом с `inventory.db` при каждом запуске |

При первом запуске задаётся путь к **`inventory.db`** (локальный диск). Настройки — **`admin.settings`** (образец `ComputerScan.Admin\admin.settings.example`).

Тестовый импорт: [TestData/admin-import/README.md](TestData/admin-import/README.md).

---

## Комплект для пользователя

В одну папку положите:

| Файл | Назначение |
|------|------------|
| `ComputerScan.Client.exe` | Программа |
| `ComputerScan.Client.exe.config` | Рядом с exe после сборки |
| `.env` | Скопировать из `.env.example`, задать `SMB_PATH` |
| `справочник_ДД_ММ_ГГГГ_ЧЧ_ММ.csv` | Актуальный справочник (см. ниже) |

Пользователь запускает exe из этой папки. В строке состояния отображаются имя загруженного справочника и путь SMB.

---

## Справочник

Имя: **`справочник_ДД_ММ_ГГГГ_ЧЧ_ММ.csv`**. В папке exe используется файл с **самым новым** именем (лексикографически).

Если `справочник_*.csv` нет — клиент читает **`справочник.example.csv`** (копируется при сборке из репозитория).

Кодировка UTF-8, разделитель `;` — образец: файл **`справочник.example.csv`** в корне репозитория.

Пустые значения не добавляйте. Актуальный справочник от админки в git не хранится.

---

## Файл `.env`

| Переменная | Назначение |
|------------|------------|
| `SMB_PATH` | UNC-каталог, куда дописывается `inventory.csv` (например `\\server\share\inventory`) |
| `SMB_USER`, `SMB_PASSWORD` | Зарезервировано; подключение под учёткой **пока не реализовано** |
| `SERVER_HOST`, `SERVER_PORT` | Зарезервировано под будущий сервер/API |

Поведение при сохранении:

1. Строка дописывается в локальный **`inventory.csv`** рядом с exe.
2. Попытка дописать ту же строку в `SMB_PATH\inventory.csv`.
3. При ошибке share — дополнительно создаётся **`ФИО.csv`** (имя из поля ФИО) в папке exe.

---

## Формат `inventory.csv`

- UTF-8 с BOM, разделитель **`;`**
- Одна строка = один запуск = один сотрудник и его АРМ
- Заголовок создаётся при первой записи

**34 столбца** (`InventoryCsvWriter.Headers`; импорт также читает устаревшие **33** и **31**):

После «Инв. № монитора» — **«Инв. № принтера»**, **«Модель печати»**, **«Тип подключения»** (USB или Сеть). Если устройство со сканером, в составе АРМ тип **МФУ**.

После «Состав АРМ» идут отдельные **«Инв. № компьютера»** и **«Инв. № монитора»** (удобно для отчётов). Полный перечень — в коде или `plan.txt` §10.1.

Инв. № также входят в **«Состав АРМ»**: `Тип | инв. № | модель || …`. Для ПК и монитора с одним базовым номером: суффиксы **-1** (компьютер) и **-2** (монитор), см. `plan.txt` §10.2.1.

В **«Мониторы Windows»** — модель и разрешение через ` / `.

---

## Автосбор (реализация)

Класс **`SystemCollector`** (`ComputerScan.Client/Services/SystemCollector.cs`):

| Данные | Источник |
|--------|----------|
| ПК, пользователь, дата | `Environment`, `WindowsIdentity` |
| Процессор | реестр `ProcessorNameString` |
| ОС, ОЗУ, диски, GPU, сеть | WMI |
| Монитор | `WmiMonitorID` (EDID), запасной `Win32_DesktopMonitor` |
| Принтер | `Win32_Printer` (по умолчанию); не `\\сервер\…`; сеть — метка `[сеть]` в модели |
| Разрешение | `Screen.AllScreens` |
| ViPNet | каталог ViPNet Client, версия exe, `iplir.ini` |
| Secret Net, КриптоПро | реестр uninstall; КриптоПро — также `Crypto Pro\Settings` |

**Ограничения:** Node ID / Node Name ViPNet без полного аналога `iplircmd` и журналов `ses-*.log` — часто «Не найдено» до ручного ввода.

---

## Структура репозитория

```text
README.md
EASY-START.md
CHANGELOG.md
LICENSE
ComputerScan.sln
ComputerScan.Client/     — клиент на АРМ (.NET 4.6.2)
ComputerScan.Admin/      — админка, SQLite, импорт и отчёты
TestData/admin-import/   — сценарии тестового импорта
backup/README.md         — описание резервных копий БД
справочник.example.csv
```

Заголовок окна клиента: **«ComputerScan — сбор АРМ»** (или с пометкой тест — см. сборку).

---

## Дальнейшие доработки (ориентир)

- Полный сбор ViPNet (`iplircmd`, `ses-*.log`)
- Принтер в состав АРМ из Windows
- SMB с `SMB_USER` / `SMB_PASSWORD`
- Сервер / синхронизация (вне 1.0)