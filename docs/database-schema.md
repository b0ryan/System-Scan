# База данных SQLite (`inventory.db`)

Приложение администратора хранит учёт в одном файле **SQLite 3**. Путь задаётся в настройках (`admin.settings`). При запуске схема создаётся или дообновляется миграциями (`DatabaseInitializer`, `SchemaMigration`).

Кодировка текста в полях — UTF-8. Даты в импорте и журналах чаще хранятся **строками** в привычных форматах (например `ДД.ММ.ГГГГ ЧЧ:ММ` или ISO-подобные из журнала).

---

## Связи (логическая модель)

```text
Person (АРМ / сотрудник)
  │
  ├──< Equipment (единица техники, уникальный InventoryNumber)
  │       │
  │       ├── ScanSnapshot (1:1, только для «компьютера» — снимок ПК и ViPNet в CSV)
  │       ├── SnapshotDetail (поле Equipment.SnapshotDetail — печать, монитор и др.)
  │       ├── EquipmentInventoryHistory (смены инв. №)
  │       └── EquipmentMovementLog (журнал перемещений и событий)
  │
ImportedRow, ImportLog — учёт импорта CSV
ChangeLog — прочие изменения полей (устаревающий/доп. журнал)
ReferenceItem — справочники в БД (типы, адреса, склады)
```

Один **Person** — одна карточка АРМ, уникальная по тройке **(ФИО, Кабинет, Address)**. На одном ФИО может быть несколько карточек (разные кабинеты/адреса).

Одна **Equipment** — одна инвентарная единица; **InventoryNumber** уникален в таблице.

---

## Таблицы

### Person

Карточка рабочего места (сотрудник или «АРМ без сотрудника», вакансия и т.д.).

| Поле | Тип | Описание |
|------|-----|----------|
| Id | INTEGER PK | |
| Fio | TEXT NOT NULL | ФИО или служебная подпись |
| Kabinet | TEXT | Кабинет (может быть пустым в особых случаях) |
| Address | TEXT | Адрес отделения |
| VipNetPurpose | TEXT | Назначение ViPNet с формы клиента |
| LastScanDate | TEXT | Дата последнего учтённого сбора |
| UpdatedAt | TEXT | Метка обновления карточки |
| IsArchived | INTEGER | 0 — в работе, 1 — в архиве (уволен / не показывать в списке) |

**UNIQUE (Fio, Kabinet, Address)**

---

### Equipment

Единица техники (компьютер, монитор, принтер, МФУ, …).

| Поле | Тип | Описание |
|------|-----|----------|
| Id | INTEGER PK | |
| InventoryNumber | TEXT NOT NULL | Инв. №, **UNIQUE** |
| PersonId | INTEGER FK → Person | Текущий АРМ; NULL — вне состава / склад / списано |
| EquipmentType | TEXT | Тип из справочника / импорта |
| Model | TEXT | Модель |
| Status | TEXT | См. статусы ниже |
| DispositionNote | TEXT | Комментарий при списании / вне состава |
| WarehouseName | TEXT | Имя склада, если Status = OnWarehouse |
| LastSeenScanDate | TEXT | Дата из последнего импорта по этой единице |
| SnapshotDetail | TEXT | Доп. снимок (монитор, печать и т.д.) в текстовом виде |
| LastArmKabinet | TEXT | Кабинет АРМ при снятии с состава |
| LastArmAddress | TEXT | Адрес при снятии с состава |

**Статусы (`Equipment.Status`):**

| Значение | Смысл в интерфейсе |
|----------|---------------------|
| `OnArm` | На АРМ (в составе сотрудника) |
| `PendingDisposition` | Техника вне состава (очередь) |
| `OnWarehouse` | На складе |
| `WrittenOff` | Списана |
| `InRepair` | Отправлена в ремонт |

Дополнительные сущности:

- `EquipmentRepairHistory` — история отправок и возвратов техники из ремонта;
- `WarehouseRef` — связь названия склада со справочником адресов;
- `CartridgeCatalog` — модель принтера, картридж и аналог;
- `CartridgeRefillDraft` и заявки заправки — черновик и архивные запросы;
- `CartridgeRefillRequestItem` — состав заявки по картриджам.

Точные названия полей следует проверять в `ComputerScan.Admin/Data/DatabaseInitializer.cs` и `SchemaMigration.cs`.

---

### ScanSnapshot

Один ряд на **компьютер** (EquipmentId = Id ПК): поля из CSV, соответствующие снимку Windows и ViPNet.

| Поле | Описание |
|------|----------|
| EquipmentId | PK, FK → Equipment.Id |
| PcName, OsName, OsVersion, Architecture | Имя ПК, ОС |
| RamTotal, RamDetails | ОЗУ |
| Domain, UserName | Домен / пользователь |
| Processor, Disks, Gpu, Monitors | Железо и мониторы (текст) |
| IpAddresses, MacAddresses, Dhcp | Сеть |
| VipNetNetworkId, VipNetNodeId, VipNetNodeName, VipNetVersion | ViPNet |
| SecretNetInstalled, SecretNetVersion | Secret Net |
| CryptoProInstalled, CryptoProVersion | КриптоПро |
| ScanDate | Дата сбора из CSV |
| ImportedAt | Когда импортировано в БД |
| SourceFile, SourceLineHash | Происхождение строки |

Монитор и принтер/MФУ обычно не имеют полной ScanSnapshot; детали — в **Equipment.SnapshotDetail** и колонках отчётов.

---

### ReferenceItem

Списки справочника в БД (до экспорта в CSV для клиента).

| Поле | Описание |
|------|----------|
| ListName | Имя списка: например `Тип техники`, `Адрес отделения`, `Склад` |
| Value | Значение |

**UNIQUE (ListName, Value)**. Склады в CSV клиента не экспортируются.

---

### ImportLog

Журнал загрузок файлов.

| Поле | Описание |
|------|----------|
| FilePath | Путь к импортированному CSV |
| FileHash | Хэш файла (повторный импорт) |
| ImportedAt | Время |
| RowsTotal, RowsApplied, RowsSkipped | Статистика строк |
| RenameSucceeded | 1, если переименование в `*_journal_*` успешно |

---

### ImportedRow

Дедупликация строк импорта по **(Fio, ScanDate)** — повторно та же дата сбора для того же ключа не применяется.

| Поле | Описание |
|------|----------|
| Fio | Ключ (для строк «вне состава» — служебный префикс) |
| ScanDate | Дата сбора из CSV |
| LineHash | Опционально |

---

### ChangeLog

Изменения атрибутов (импорт и действия в админке): кто, когда, сущность, поле, старое/новое значение.

| Поле | Описание |
|------|----------|
| ChangedAt, ChangedBy, Source | Когда, кем, откуда (Import / Admin) |
| EntityType, EntityId | Тип и Id сущности |
| FieldName, OldValue, NewValue | Поле |
| Comment | Пояснение |

Для перемещений техники предпочтительнее смотреть **EquipmentMovementLog**.

---

### EquipmentMovementLog

Журнал движения и событий по технике (импорт, перестановка, склад, списание, смена снимка ПК).

| Поле | Описание |
|------|----------|
| ChangedAt, ChangedBy, Source | Мета |
| EventKind | Тип события (Created, Move, PcSnapshot, Characteristic, …) |
| EquipmentId | FK |
| EquipmentTypeLabel, InventoryNumber | Дубли для отчётов |
| FromText, ToText | Откуда / куда (ФИО, «Вне состава», «Склад: …») |
| FromPersonId, ToPersonId | Связь с Person |
| Details | Текст (дифф ViPNet, причина снятия с АРМ и т.д.) |

Индексы: по EquipmentId, FromPersonId, ToPersonId.

---

### EquipmentInventoryHistory

История смены инвентарного номера (ручная операция в админке).

| Поле | Описание |
|------|----------|
| EquipmentId | FK → Equipment |
| OldInventoryNumber, NewInventoryNumber | Было / стало |
| ChangedAt, ChangedBy, Source | Мета |

Индексы по EquipmentId и по старому/новому номеру (поиск в каталоге и отчётах).

---

## Служебное поведение

- При работе админки файл БД может временно называться **`inventory.db.inuse`** (эксклюзивный сеанс).
- Резервные копии: подпапка **`backup`** рядом с номинальным путём к базе при старте программы.
- Пароль на SQLite не используется; защита — доступ к файлу на диске и к ПК администратора.

Актуальный DDL при создании пустой базы: `ComputerScan.Admin/Data/DatabaseInitializer.cs` (константа `SchemaScript`).