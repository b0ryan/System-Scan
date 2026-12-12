using System;
using System.Data.SQLite;

namespace ComputerScan.Admin.Data
{
    internal static class SchemaMigration
    {
        public static void Apply(SQLiteConnection conn)
        {
            EnsureEquipmentSnapshotDetailColumn(conn);
            MigrateScanSnapshotToEquipmentId(conn);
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