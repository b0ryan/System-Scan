using System;
using System.Data.SQLite;
using System.IO;

namespace ComputerScan.Admin.Data
{
    public static class DatabaseInitializer
    {
        /// <summary>Временная копия БД (второй сеанс): подключения только для чтения.</summary>
        public static bool ForceReadOnlyConnections { get; set; }

        public static void EnsureCreated(string databasePath)
        {
            if (string.IsNullOrWhiteSpace(databasePath))
                throw new ArgumentException("Не указан путь к inventory.db");

            var dir = Path.GetDirectoryName(databasePath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            var create = !File.Exists(databasePath);
            var cs = "Data Source=" + databasePath + ";Version=3;";

            using (var conn = new SQLiteConnection(cs))
            {
                conn.Open();
                if (create)
                {
                    using (var cmd = conn.CreateCommand())
                    {
                        cmd.CommandText = SchemaScript;
                        cmd.ExecuteNonQuery();
                    }
                }
                else
                {
                    using (var cmd = conn.CreateCommand())
                    {
                        cmd.CommandText = "SELECT name FROM sqlite_master WHERE type='table' AND name='Person';";
                        var exists = cmd.ExecuteScalar() != null;
                        if (!exists)
                        {
                            cmd.CommandText = SchemaScript;
                            cmd.ExecuteNonQuery();
                        }
                    }
                }

                SchemaMigration.Apply(conn);
            }
        }

        internal static void ApplyMigrations(string databasePath)
        {
            using (var conn = Open(databasePath))
                SchemaMigration.Apply(conn);
        }

        public static SQLiteConnection Open(string databasePath)
        {
            var mode = ForceReadOnlyConnections ? ";Mode=ReadOnly" : "";
            var cs = "Data Source=" + databasePath + ";Version=3;" + mode;
            var conn = new SQLiteConnection(cs);
            conn.Open();
            return conn;
        }

        private const string SchemaScript = @"
CREATE TABLE IF NOT EXISTS Person (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    Fio TEXT NOT NULL,
    Kabinet TEXT NOT NULL DEFAULT '',
    Address TEXT NOT NULL DEFAULT '',
    VipNetPurpose TEXT,
    LastScanDate TEXT,
    UpdatedAt TEXT,
    IsArchived INTEGER NOT NULL DEFAULT 0,
    UNIQUE (Fio, Kabinet, Address)
);

CREATE TABLE IF NOT EXISTS ScanSnapshot (
    EquipmentId INTEGER PRIMARY KEY,
    PcName TEXT, OsName TEXT, OsVersion TEXT, Architecture TEXT,
    RamTotal TEXT, RamDetails TEXT, Domain TEXT, UserName TEXT,
    Processor TEXT, Disks TEXT, Gpu TEXT, Monitors TEXT,
    IpAddresses TEXT, MacAddresses TEXT, Dhcp TEXT,
    VipNetNetworkId TEXT, VipNetNodeId TEXT, VipNetNodeName TEXT, VipNetVersion TEXT,
    SecretNetInstalled TEXT, SecretNetVersion TEXT, CryptoProInstalled TEXT, CryptoProVersion TEXT,
    ScanDate TEXT,
    ImportedAt TEXT,
    SourceFile TEXT,
    SourceLineHash TEXT,
    FOREIGN KEY (EquipmentId) REFERENCES Equipment(Id)
);

CREATE TABLE IF NOT EXISTS Equipment (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    InventoryNumber TEXT NOT NULL UNIQUE,
    PersonId INTEGER,
    EquipmentType TEXT,
    Model TEXT,
    Status TEXT,
    DispositionNote TEXT,
    WarehouseName TEXT,
    LastSeenScanDate TEXT,
    SnapshotDetail TEXT,
    LastArmKabinet TEXT,
    LastArmAddress TEXT,
    FOREIGN KEY (PersonId) REFERENCES Person(Id)
);

CREATE TABLE IF NOT EXISTS ReferenceItem (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    ListName TEXT NOT NULL,
    Value TEXT NOT NULL,
    UNIQUE(ListName, Value)
);

CREATE TABLE IF NOT EXISTS ImportLog (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    FilePath TEXT,
    FileHash TEXT,
    ImportedAt TEXT,
    RowsTotal INTEGER,
    RowsApplied INTEGER,
    RowsSkipped INTEGER,
    RenameSucceeded INTEGER
);

CREATE TABLE IF NOT EXISTS ChangeLog (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    ChangedAt TEXT,
    ChangedBy TEXT,
    Source TEXT,
    EntityType TEXT,
    EntityId INTEGER,
    FieldName TEXT,
    OldValue TEXT,
    NewValue TEXT,
    Comment TEXT
);

CREATE TABLE IF NOT EXISTS ImportedRow (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    Fio TEXT NOT NULL,
    ScanDate TEXT NOT NULL,
    LineHash TEXT,
    UNIQUE(Fio, ScanDate)
);

CREATE TABLE IF NOT EXISTS EquipmentMovementLog (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    ChangedAt TEXT NOT NULL,
    ChangedBy TEXT,
    Source TEXT NOT NULL,
    EventKind TEXT NOT NULL,
    EquipmentId INTEGER,
    EquipmentTypeLabel TEXT,
    InventoryNumber TEXT,
    FromText TEXT,
    ToText TEXT,
    Details TEXT,
    FromPersonId INTEGER,
    ToPersonId INTEGER
);

CREATE INDEX IF NOT EXISTS idx_equipment_person ON Equipment(PersonId);
CREATE INDEX IF NOT EXISTS idx_equipment_status ON Equipment(Status);
CREATE INDEX IF NOT EXISTS idx_equipment_inv ON Equipment(InventoryNumber);
CREATE INDEX IF NOT EXISTS idx_movement_from_person ON EquipmentMovementLog(FromPersonId);
CREATE INDEX IF NOT EXISTS idx_movement_to_person ON EquipmentMovementLog(ToPersonId);
CREATE INDEX IF NOT EXISTS idx_movement_equipment ON EquipmentMovementLog(EquipmentId);

CREATE TABLE IF NOT EXISTS EquipmentInventoryHistory (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    EquipmentId INTEGER NOT NULL,
    OldInventoryNumber TEXT NOT NULL,
    NewInventoryNumber TEXT NOT NULL,
    ChangedAt TEXT NOT NULL,
    ChangedBy TEXT,
    Source TEXT NOT NULL,
    FOREIGN KEY (EquipmentId) REFERENCES Equipment(Id)
);

CREATE INDEX IF NOT EXISTS idx_invhist_equip ON EquipmentInventoryHistory(EquipmentId);
CREATE INDEX IF NOT EXISTS idx_invhist_old ON EquipmentInventoryHistory(OldInventoryNumber);
CREATE INDEX IF NOT EXISTS idx_invhist_new ON EquipmentInventoryHistory(NewInventoryNumber);
";
    }
}