using System;
using System.Data.SQLite;
using ComputerScan.Admin.Services;

namespace ComputerScan.Admin.Data
{
    internal static class SchemaMigration
    {
        public static void Apply(SQLiteConnection conn)
        {
            EnsureEquipmentSnapshotDetailColumn(conn);
            MigrateScanSnapshotToEquipmentId(conn);
            EnsureEquipmentMovementLogTable(conn);
            EnsurePersonIsArchivedColumn(conn);
            EnsureEquipmentLastArmLocationColumns(conn);
            MigratePersonArmUniqueTriple(conn);
            EnsureEquipmentInventoryHistoryTable(conn);
            EnsureCartridgeTables(conn);
            EnsureWarehouseRefTable(conn);
            EnsureEquipmentRepairRestoreColumns(conn);
        }

        private static void EnsureEquipmentRepairRestoreColumns(SQLiteConnection conn)
        {
            if (!ColumnExists(conn, "Equipment", "RepairRestoreStatus"))
            {
                using (var cmd = conn.CreateCommand())
                {
                    cmd.CommandText = "ALTER TABLE Equipment ADD COLUMN RepairRestoreStatus TEXT";
                    cmd.ExecuteNonQuery();
                }
            }

            if (!ColumnExists(conn, "Equipment", "RepairRestorePersonId"))
            {
                using (var cmd = conn.CreateCommand())
                {
                    cmd.CommandText = "ALTER TABLE Equipment ADD COLUMN RepairRestorePersonId INTEGER";
                    cmd.ExecuteNonQuery();
                }
            }

            if (!ColumnExists(conn, "Equipment", "RepairRestoreWarehouse"))
            {
                using (var cmd = conn.CreateCommand())
                {
                    cmd.CommandText = "ALTER TABLE Equipment ADD COLUMN RepairRestoreWarehouse TEXT";
                    cmd.ExecuteNonQuery();
                }
            }

            if (!ColumnExists(conn, "Equipment", "RepairRestoreLastArmAddress"))
            {
                using (var cmd = conn.CreateCommand())
                {
                    cmd.CommandText = "ALTER TABLE Equipment ADD COLUMN RepairRestoreLastArmAddress TEXT";
                    cmd.ExecuteNonQuery();
                }
            }

            if (!ColumnExists(conn, "Equipment", "RepairRestoreLastArmKabinet"))
            {
                using (var cmd = conn.CreateCommand())
                {
                    cmd.CommandText = "ALTER TABLE Equipment ADD COLUMN RepairRestoreLastArmKabinet TEXT";
                    cmd.ExecuteNonQuery();
                }
            }

            if (!ColumnExists(conn, "Equipment", "RepairComment"))
            {
                using (var cmd = conn.CreateCommand())
                {
                    cmd.CommandText = "ALTER TABLE Equipment ADD COLUMN RepairComment TEXT";
                    cmd.ExecuteNonQuery();
                }
            }
        }

        private static void EnsureWarehouseRefTable(SQLiteConnection conn)
        {
            if (!TableExists(conn, "WarehouseRef"))
            {
                using (var cmd = conn.CreateCommand())
                {
                    cmd.CommandText = @"
CREATE TABLE WarehouseRef (
    WarehouseName TEXT NOT NULL PRIMARY KEY COLLATE NOCASE,
    Address TEXT
);";
                    cmd.ExecuteNonQuery();
                }
            }

            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = @"
INSERT OR IGNORE INTO WarehouseRef (WarehouseName, Address)
SELECT Value, '' FROM ReferenceItem WHERE ListName = @n";
                cmd.Parameters.AddWithValue("@n", ReferenceListNames.Warehouse);
                cmd.ExecuteNonQuery();
            }
        }

        private static void EnsureCartridgeTables(SQLiteConnection conn)
        {
            if (TableExists(conn, "CartridgeCatalog")) return;
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = @"
CREATE TABLE CartridgeCatalog (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    PrinterModel TEXT NOT NULL,
    CartridgeName TEXT NOT NULL,
    CartridgeAnalog TEXT,
    UNIQUE (PrinterModel, CartridgeName)
);
CREATE TABLE CartridgeRefillDraft (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    Address TEXT,
    Fio TEXT,
    PrinterInv TEXT NOT NULL,
    PrinterModel TEXT,
    CartridgeName TEXT,
    CartridgeAnalog TEXT,
    Quantity INTEGER NOT NULL DEFAULT 1,
    AddedAt TEXT
);
CREATE TABLE CartridgeRefillRequest (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    CreatedAt TEXT NOT NULL,
    Address TEXT,
    RequestText TEXT NOT NULL,
    TotalQuantity INTEGER NOT NULL
);
CREATE TABLE CartridgeRefillRequestLine (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    RequestId INTEGER NOT NULL,
    PrinterInv TEXT NOT NULL,
    Quantity INTEGER NOT NULL,
    PrinterModel TEXT,
    CartridgeName TEXT,
    CartridgeAnalog TEXT,
    Fio TEXT,
    FOREIGN KEY (RequestId) REFERENCES CartridgeRefillRequest(Id)
);
CREATE INDEX idx_cartridge_refill_line_req ON CartridgeRefillRequestLine(RequestId);";
                cmd.ExecuteNonQuery();
            }
        }

        private static void EnsureEquipmentInventoryHistoryTable(SQLiteConnection conn)
        {
            if (TableExists(conn, "EquipmentInventoryHistory")) return;
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = @"
CREATE TABLE EquipmentInventoryHistory (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    EquipmentId INTEGER NOT NULL,
    OldInventoryNumber TEXT NOT NULL,
    NewInventoryNumber TEXT NOT NULL,
    ChangedAt TEXT NOT NULL,
    ChangedBy TEXT,
    Source TEXT NOT NULL,
    FOREIGN KEY (EquipmentId) REFERENCES Equipment(Id)
);
CREATE INDEX idx_invhist_equip ON EquipmentInventoryHistory(EquipmentId);
CREATE INDEX idx_invhist_old ON EquipmentInventoryHistory(OldInventoryNumber);
CREATE INDEX idx_invhist_new ON EquipmentInventoryHistory(NewInventoryNumber);";
                cmd.ExecuteNonQuery();
            }
        }

        private static void MigratePersonArmUniqueTriple(SQLiteConnection conn)
        {
            if (IndexExists(conn, "idx_person_arm_triple")) return;
            if (!TableExists(conn, "Person")) return;

            var createSql = GetTableCreateSql(conn, "Person") ?? "";
            if (createSql.IndexOf("UNIQUE (Fio, Kabinet, Address)", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                using (var cmd = conn.CreateCommand())
                {
                    cmd.CommandText =
                        "CREATE UNIQUE INDEX IF NOT EXISTS idx_person_arm_triple ON Person (Fio, Kabinet, Address);";
                    cmd.ExecuteNonQuery();
                }

                return;
            }

            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "PRAGMA foreign_keys=OFF";
                cmd.ExecuteNonQuery();
            }

            var rows = new System.Collections.Generic.List<PersonMigrationRow>();
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText =
                    @"SELECT Id, Fio, Kabinet, Address, VipNetPurpose, LastScanDate, UpdatedAt,
                             COALESCE(IsArchived, 0) FROM Person ORDER BY Id";
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        rows.Add(new PersonMigrationRow
                        {
                            Id = r.GetInt32(0),
                            Fio = r.IsDBNull(1) ? "" : r.GetString(1),
                            Kabinet = r.IsDBNull(2) ? "" : r.GetString(2),
                            Address = r.IsDBNull(3) ? "" : r.GetString(3),
                            VipNetPurpose = r.IsDBNull(4) ? "" : r.GetString(4),
                            LastScanDate = r.IsDBNull(5) ? "" : r.GetString(5),
                            UpdatedAt = r.IsDBNull(6) ? "" : r.GetString(6),
                            IsArchived = r.GetInt32(7)
                        });
                    }
                }
            }

            var usedTriples = new System.Collections.Generic.HashSet<string>(StringComparer.Ordinal);
            foreach (var row in rows)
            {
                row.Kabinet = (row.Kabinet ?? "").Trim();
                row.Address = (row.Address ?? "").Trim();
                row.Fio = PersonArmIdentity.AllocateUniqueFioInMemory(row.Fio, row.Kabinet, row.Address, usedTriples);
                usedTriples.Add(PersonArmIdentity.MakeKey(row.Fio, row.Kabinet, row.Address));
            }

            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = @"
CREATE TABLE Person_arm (
    Id INTEGER PRIMARY KEY,
    Fio TEXT NOT NULL,
    Kabinet TEXT NOT NULL,
    Address TEXT NOT NULL,
    VipNetPurpose TEXT,
    LastScanDate TEXT,
    UpdatedAt TEXT,
    IsArchived INTEGER NOT NULL DEFAULT 0,
    UNIQUE (Fio, Kabinet, Address)
);";
                cmd.ExecuteNonQuery();
            }

            foreach (var row in rows)
            {
                using (var ins = conn.CreateCommand())
                {
                    ins.CommandText =
                        @"INSERT INTO Person_arm (Id, Fio, Kabinet, Address, VipNetPurpose, LastScanDate, UpdatedAt, IsArchived)
                          VALUES (@id, @f, @k, @a, @vip, @scan, @upd, @arch)";
                    ins.Parameters.AddWithValue("@id", row.Id);
                    ins.Parameters.AddWithValue("@f", row.Fio);
                    ins.Parameters.AddWithValue("@k", row.Kabinet);
                    ins.Parameters.AddWithValue("@a", row.Address);
                    ins.Parameters.AddWithValue("@vip", row.VipNetPurpose ?? "");
                    ins.Parameters.AddWithValue("@scan", row.LastScanDate ?? "");
                    ins.Parameters.AddWithValue("@upd", row.UpdatedAt ?? "");
                    ins.Parameters.AddWithValue("@arch", row.IsArchived);
                    ins.ExecuteNonQuery();
                }
            }

            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "DROP TABLE Person; ALTER TABLE Person_arm RENAME TO Person;";
                cmd.ExecuteNonQuery();
                cmd.CommandText =
                    "CREATE UNIQUE INDEX IF NOT EXISTS idx_person_arm_triple ON Person (Fio, Kabinet, Address);";
                cmd.ExecuteNonQuery();
                cmd.CommandText = "PRAGMA foreign_keys=ON";
                cmd.ExecuteNonQuery();
            }
        }

        private sealed class PersonMigrationRow
        {
            public int Id { get; set; }
            public string Fio { get; set; }
            public string Kabinet { get; set; }
            public string Address { get; set; }
            public string VipNetPurpose { get; set; }
            public string LastScanDate { get; set; }
            public string UpdatedAt { get; set; }
            public int IsArchived { get; set; }
        }

        private static bool IndexExists(SQLiteConnection conn, string name)
        {
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT 1 FROM sqlite_master WHERE type='index' AND name=@n LIMIT 1";
                cmd.Parameters.AddWithValue("@n", name);
                return cmd.ExecuteScalar() != null;
            }
        }

        private static string GetTableCreateSql(SQLiteConnection conn, string table)
        {
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT sql FROM sqlite_master WHERE type='table' AND name=@n LIMIT 1";
                cmd.Parameters.AddWithValue("@n", table);
                var o = cmd.ExecuteScalar();
                return o == null || o == DBNull.Value ? null : o.ToString();
            }
        }

        private static void EnsurePersonIsArchivedColumn(SQLiteConnection conn)
        {
            if (ColumnExists(conn, "Person", "IsArchived")) return;
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "ALTER TABLE Person ADD COLUMN IsArchived INTEGER NOT NULL DEFAULT 0";
                cmd.ExecuteNonQuery();
            }
        }

        private static void EnsureEquipmentLastArmLocationColumns(SQLiteConnection conn)
        {
            if (!ColumnExists(conn, "Equipment", "LastArmKabinet"))
            {
                using (var cmd = conn.CreateCommand())
                {
                    cmd.CommandText = "ALTER TABLE Equipment ADD COLUMN LastArmKabinet TEXT";
                    cmd.ExecuteNonQuery();
                }
            }

            if (!ColumnExists(conn, "Equipment", "LastArmAddress"))
            {
                using (var cmd = conn.CreateCommand())
                {
                    cmd.CommandText = "ALTER TABLE Equipment ADD COLUMN LastArmAddress TEXT";
                    cmd.ExecuteNonQuery();
                }
            }
        }

        private static void EnsureEquipmentMovementLogTable(SQLiteConnection conn)
        {
            if (TableExists(conn, "EquipmentMovementLog")) return;
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = @"
CREATE TABLE EquipmentMovementLog (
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
CREATE INDEX idx_movement_from_person ON EquipmentMovementLog(FromPersonId);
CREATE INDEX idx_movement_to_person ON EquipmentMovementLog(ToPersonId);
CREATE INDEX idx_movement_equipment ON EquipmentMovementLog(EquipmentId);";
                cmd.ExecuteNonQuery();
            }
        }

        private static void EnsureEquipmentSnapshotDetailColumn(SQLiteConnection conn)
        {
            if (ColumnExists(conn, "Equipment", "SnapshotDetail")) return;
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "ALTER TABLE Equipment ADD COLUMN SnapshotDetail TEXT";
                cmd.ExecuteNonQuery();
            }
        }

        private static void MigrateScanSnapshotToEquipmentId(SQLiteConnection conn)
        {
            if (!TableExists(conn, "ScanSnapshot")) return;
            if (ColumnExists(conn, "ScanSnapshot", "EquipmentId"))
            {
                if (ColumnExists(conn, "ScanSnapshot", "PersonId"))
                    DropPersonIdFromScanSnapshot(conn);
                return;
            }

            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = @"
CREATE TABLE ScanSnapshot_new (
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
);";
                cmd.ExecuteNonQuery();
            }

            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = @"
INSERT OR IGNORE INTO ScanSnapshot_new (
    EquipmentId, PcName, OsName, OsVersion, Architecture,
    RamTotal, RamDetails, Domain, UserName, Processor, Disks, Gpu, Monitors,
    IpAddresses, MacAddresses, Dhcp,
    VipNetNetworkId, VipNetNodeId, VipNetNodeName, VipNetVersion,
    SecretNetInstalled, SecretNetVersion, CryptoProInstalled, CryptoProVersion,
    ScanDate, ImportedAt, SourceFile, SourceLineHash)
SELECT e.Id, s.PcName, s.OsName, s.OsVersion, s.Architecture,
    s.RamTotal, s.RamDetails, s.Domain, s.UserName, s.Processor, s.Disks, s.Gpu, s.Monitors,
    s.IpAddresses, s.MacAddresses, s.Dhcp,
    s.VipNetNetworkId, s.VipNetNodeId, s.VipNetNodeName, s.VipNetVersion,
    s.SecretNetInstalled, s.SecretNetVersion, s.CryptoProInstalled, s.CryptoProVersion,
    s.ScanDate, s.ImportedAt, s.SourceFile, s.SourceLineHash
FROM ScanSnapshot s
INNER JOIN Equipment e ON e.PersonId = s.PersonId AND e.Status = 'OnArm'
WHERE e.Id = (
    SELECT e2.Id FROM Equipment e2
    WHERE e2.PersonId = s.PersonId AND e2.Status = 'OnArm'
    ORDER BY CASE WHEN e2.InventoryNumber LIKE '%-1' THEN 0 ELSE 1 END, e2.Id
    LIMIT 1
);";
                cmd.ExecuteNonQuery();
            }

            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "DROP TABLE ScanSnapshot";
                cmd.ExecuteNonQuery();
                cmd.CommandText = "ALTER TABLE ScanSnapshot_new RENAME TO ScanSnapshot";
                cmd.ExecuteNonQuery();
            }
        }

        private static void DropPersonIdFromScanSnapshot(SQLiteConnection conn)
        {
            if (!ColumnExists(conn, "ScanSnapshot", "PersonId")) return;

            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = @"
CREATE TABLE ScanSnapshot_cleanup (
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
INSERT INTO ScanSnapshot_cleanup (
    EquipmentId, PcName, OsName, OsVersion, Architecture,
    RamTotal, RamDetails, Domain, UserName, Processor, Disks, Gpu, Monitors,
    IpAddresses, MacAddresses, Dhcp,
    VipNetNetworkId, VipNetNodeId, VipNetNodeName, VipNetVersion,
    SecretNetInstalled, SecretNetVersion, CryptoProInstalled, CryptoProVersion,
    ScanDate, ImportedAt, SourceFile, SourceLineHash)
SELECT EquipmentId, PcName, OsName, OsVersion, Architecture,
    RamTotal, RamDetails, Domain, UserName, Processor, Disks, Gpu, Monitors,
    IpAddresses, MacAddresses, Dhcp,
    VipNetNetworkId, VipNetNodeId, VipNetNodeName, VipNetVersion,
    SecretNetInstalled, SecretNetVersion, CryptoProInstalled, CryptoProVersion,
    ScanDate, ImportedAt, SourceFile, SourceLineHash
FROM ScanSnapshot;
DROP TABLE ScanSnapshot;
ALTER TABLE ScanSnapshot_cleanup RENAME TO ScanSnapshot;";
                cmd.ExecuteNonQuery();
            }
        }

        private static bool TableExists(SQLiteConnection conn, string name)
        {
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT 1 FROM sqlite_master WHERE type='table' AND name=@n LIMIT 1";
                cmd.Parameters.AddWithValue("@n", name);
                return cmd.ExecuteScalar() != null;
            }
        }

        private static bool ColumnExists(SQLiteConnection conn, string table, string column)
        {
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "PRAGMA table_info(" + table + ")";
                using (var r = cmd.ExecuteReader())
                    while (r.Read())
                    {
                        var col = r.GetString(1);
                        if (string.Equals(col, column, StringComparison.OrdinalIgnoreCase))
                            return true;
                    }
            }

            return false;
        }
    }
}