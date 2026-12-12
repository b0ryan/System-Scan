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

Кодировка UTF-8, разделитель `;`:

```text
Список;Значение
Тип техники;Компьютер
Тип техники;Монитор
Тип техники;Принтер
Адрес отделения;ул. Примерная, д. 1
```

Пустые значения не добавляйте. Справочник в git не хранится — выкладывается только в комплекте развёртывания.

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

**29 столбцов** (класс `InventoryCsvWriter`, файл `ComputerScan.Client/Services/InventoryCsvWriter.cs`):

ФИО; Кабинет; Адрес отделения; Состав АРМ; Имя ПК; Название ОС; Версия ОС; Разрядность; Объем ОЗУ; Тип и частота ОЗУ; Домен / Группа; Пользователь; Процессор; Накопители; Видеокарта; Мониторы Windows; IP-адрес; MAC-адрес; DHCP; Номер сети ViPNet; Node ID ViPNet; Node Name ViPNet; Версия ViPNet; Назначение ViPNet; Secret Net; Версия Secret Net; КриптоПро CSP; Версия КриптоПро CSP; Дата сбора

В колонку **«Мониторы Windows»** при сохранении попадают **модель и разрешение**, объединённые через ` / ` (в форме поля разделены).

**«Состав АРМ»:** `Тип | инв. № | модель || Тип | …` (`ArmCompositionFormatter`).

---

## Автосбор (реализация)

Класс **`SystemCollector`** (`ComputerScan.Client/Services/SystemCollector.cs`):

| Данные | Источник |
|--------|----------|
| ПК, пользователь, дата | `Environment`, `WindowsIdentity` |
| Процессор | реестр `ProcessorNameString` |
| ОС, ОЗУ, диски, GPU, сеть | WMI |
| Монитор | `WmiMonitorID` (EDID), запасной `Win32_DesktopMonitor` |
| Разрешение | `Screen.AllScreens` |
| ViPNet | каталог ViPNet Client, версия exe, `iplir.ini` |
| Secret Net, КриптоПро | реестр uninstall; КриптоПро — также `Crypto Pro\Settings` |

**Ограничения:** Node ID / Node Name ViPNet без полного аналога `iplircmd` и журналов `ses-*.log` — часто «Не найдено» до ручного ввода.

---

## Структура репозитория

```text
README.md              — для пользователей
EASY-START.md          — этот файл
LICENSE
.gitignore
ComputerScan.Client/
  .env.example
  ComputerScan.Client.csproj
  Forms/MainForm.cs
  Models/
  Services/
```

Заголовок окна клиента: **«ComputerScan — сбор АРМ (тест)»**.

---

## Дальнейшие доработки (ориентир)

- Полный сбор ViPNet (`iplircmd`, `ses-*.log`)
- Принтер в состав АРМ из Windows
- SMB с `SMB_USER` / `SMB_PASSWORD`
- Админка (SQLite) и сервер