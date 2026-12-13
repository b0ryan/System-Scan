# Быстрый старт ComputerScan 1.6

Развёртывание **ComputerScan**: сборка, комплект для сотрудника, справочник, `.env`, импорт в базу.

| Документ | Содержание |
|----------|------------|
| [README.md](README.md) | Кратко для сотрудника и администратора |
| [docs/](docs/) | Подробные инструкции (TXT / DOCX / PDF) |
| [docs/database-schema.md](docs/database-schema.md) | Структура SQLite |
| [example/TestData/admin-import/README.md](example/TestData/admin-import/README.md) | Тестовый импорт |
| [release/README-RELEASE.md](release/README-RELEASE.md) | Готовый релизный комплект админки |

---

## Требования

| Компонент | Версия / примечание |
|-----------|---------------------|
| ОС на АРМ сотрудника | Windows 7 SP1, 8/8.1, 10, 11 |
| .NET Framework на АРМ | **4.6.2** |
| ПК администратора | Windows 10+, **.NET Framework 4.6.2** |
| Сборка решения | [.NET SDK](https://dotnet.microsoft.com/download) (для `ComputerScan.Admin`) или MSBuild (для клиента) |

**Скачивание .NET Framework 4.6.2**

1. [Прямая загрузка — Developer Pack, offline installer](https://dotnet.microsoft.com/en-us/download/dotnet-framework/thank-you/net462-developer-pack-offline-installer) (для сборки на ПК без полного комплекта разработчика).
2. [Страница загрузки 4.6.2](https://dotnet.microsoft.com/en-us/download/dotnet-framework/net462) — Runtime, Developer Pack и другие варианты. Для **запуска** Client и Admin на рабочих местах обычно достаточно **.NET Framework 4.6.2 Runtime** с этой страницы.

---

## Сборка

Из корня репозитория:

```text
dotnet build ComputerScan.sln -c Release
```

- Клиент: `ComputerScan.Client\bin\Release\ComputerScan.Client.exe`
- Администратор: `ComputerScan.Admin\bin\Release\net462\ComputerScan.Admin.exe`

Только клиент (MSBuild):

```text
msbuild ComputerScan.Client\ComputerScan.Client.csproj /p:Configuration=Release
```

В папку клиента копируются `справочник.example.csv` и `.env.example`.

### Релизный комплект админки

```text
powershell -ExecutionPolicy Bypass -File scripts\Package-AdminRelease.ps1
```

Результат: `release\ComputerScan-Admin-1.6.0\` и ZIP-файл. В корне — `ComputerScan.Admin.exe`, в `resources` — DLL и клиент, в `examples` — образцы и TestData, в `docs` — инструкции и описание базы данных.

---

## Первый запуск приложения администратора

1. Запустите **ComputerScan.Admin.exe** с локального диска.
2. Укажите путь к **`inventory.db`** (создаётся при первом запуске).
3. В **Настройки** задайте:
   - путь к **ComputerScan.Client.exe** (для «Собрать приложение сотрудника»);
   - **папку справочника** (экспорт CSV для клиентов);
   - **SMB по умолчанию** (каталог с `inventory.csv` от сотрудников).

Параметры сохраняются в **`admin.settings`** (образец: `ComputerScan.Admin\admin.settings.example`). Файл с секретами в git не коммитится.

При каждом запуске рядом с базой создаётся копия в подпапке **`backup`**. Пока приложение администратора открыто, рабочий файл БД может быть переименован в `*.inuse` — не запускайте вторую копию программы на ту же базу.

---

## Возможности приложения администратора

| Раздел | Назначение |
|--------|------------|
| **Импорт** | CSV → SQLite; файл на диске → `*_journal_ДД_ММ_ГГГГ_ЧЧ_ММ` |
| **Справочник** | Типы техники, адреса (в клиент); склады (только в админке) |
| **Собрать приложение сотрудника** | Подпапка `ComputerScan_ДД_ММ_ГГГГ_ЧЧ_ММ` с exe, `.env`, справочником |
| **Сотрудники / Техника** | Списки, карточка АРМ, перестановки, склад, списание, смена инв. №, ViPNet |
| **Техника вне состава** | Очередь и учёт судьбы техники |
| **Неполноценные АРМ** | Нет ПК и/или монитора на АРМ |
| **Проверки** | Дубликаты инв. № и имён узлов ViPNet; экспорт в Excel |
| **Отчёты** | Шаблоны Excel и свой SELECT (только чтение) |

---

## Комплект для сотрудника

В одной папке на АРМ:

| Файл | Назначение |
|------|------------|
| `ComputerScan.Client.exe` + `.config` | Программа |
| `.env` | Из `.env.example`, обязателен **`SMB_PATH`** |
| `справочник_ДД_ММ_ГГГГ_ЧЧ_ММ.csv` | Актуальный справочник из админки |

Если датированного справочника нет, используется **`справочник.example.csv`** из комплекта.

Администратор может собрать папку кнопкой **«Собрать приложение сотрудника»** вместо ручного копирования.

---

## Справочник (CSV)

- Имя: **`справочник_ДД_ММ_ГГГГ_ЧЧ_ММ.csv`**
- Кодировка **UTF-8**, разделитель **`;`**
- В папке клиента берётся файл с **самым новым** именем (по дате в имени)
- Пустые ячейки в сохраняемых строках не допускаются
- Образец колонок: **`example/справочник.example.csv`**

Экспортированные справочники с реальными данными в репозиторий не включаются (см. `.gitignore`).

---

## Файл `.env` (клиент)

| Переменная | Назначение |
|------------|------------|
| `SMB_PATH` | Каталог, куда пишется `inventory.csv` (UNC или локальный путь) |
| `SMB_USER`, `SMB_PASSWORD` | Зарезервировано (автовход под учёткой не реализован) |
| `SERVER_HOST`, `SERVER_PORT` | Зарезервировано под будущий сервер |

При сохранении:

1. Строка дописывается в локальный **`inventory.csv`** рядом с exe.
2. Та же строка дописывается в **`SMB_PATH\inventory.csv`**.
3. При ошибке сети — дополнительно **`ФИО.csv`** в папке exe.

---

## Формат `inventory.csv`

- **UTF-8 с BOM**, разделитель **`;`**
- Одна строка данных = один сотрудник и его АРМ на момент сбора
- Заголовок создаётся при первой записи

**34 столбца** (класс `InventoryCsvWriter` в клиенте). Импорт в админке также принимает устаревшие **33** и **31** столбец.

Заголовки (порядок):

```text
ФИО; Кабинет; Адрес отделения; Состав АРМ;
Инв. № компьютера; Инв. № монитора;
Инв. № принтера; Модель печати; Тип подключения;
Имя ПК; Название ОС; Версия ОС; Разрядность; Объем ОЗУ; Тип и частота ОЗУ;
Домен / Группа; Пользователь; Процессор; Накопители; Видеокарта; Мониторы Windows;
IP-адрес; MAC-адрес; DHCP;
Номер сети ViPNet; Node ID ViPNet; Node Name ViPNet; Версия ViPNet; Назначение ViPNet;
Secret Net; Версия Secret Net; КриптоПро CSP; Версия КриптоПро CSP;
Дата сбора
```

**Состав АРМ:** фрагменты `Тип | инв. № | модель`, разделитель блоков `||`. Для печати — модель и тип подключения (USB / Сеть) в отдельных столбцах.

**Инв. №:** при одинаковом базовом номере у ПК и монитора клиент записывает **-1** и **-2**.

---

## Автосбор (клиент)

Реализация: **`SystemCollector`** (`ComputerScan.Client/Services/SystemCollector.cs`).

| Данные | Источник |
|--------|----------|
| ПК, пользователь, дата | `Environment`, учётная запись Windows |
| Процессор, ОС, ОЗУ, диски, GPU, сеть | WMI |
| Монитор | EDID (`WmiMonitorID`), запасной путь через WMI |
| Принтер по умолчанию | WMI; сетевой принтер `\\сервер\…` не подставляется |
| ViPNet, Secret Net, КриптоПро | реестр, файлы ViPNet |

Поля ViPNet (Node ID / Name) могут остаться пустыми — их можно ввести в форме вручную.

---

## Структура репозитория

```text
README.md, EASY-START.md, CHANGELOG.md, LICENSE
ComputerScan.sln
ComputerScan.Client/
ComputerScan.Admin/
docs/                         — инструкции, database-schema.md
example/                      — справочник.example.csv, TestData/
scripts/
backup/README.md              — про резервные копии inventory.db
release/
```

Окно клиента: **«ComputerScan — сбор АРМ»** (в Debug-сборке может быть пометка «тест»).

---

## Тестирование импорта

Сценарии и CSV: [example/TestData/admin-import/](example/TestData/admin-import/). Пересборка файлов:

```text
powershell -ExecutionPolicy Bypass -File example\TestData\admin-import\Generate-TestCsv.ps1
```

Импортируйте на **тестовой** копии `inventory.db` файлы `test_import_01` … `06` по порядку.