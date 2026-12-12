using System;
using System.Data.SQLite;
using ComputerScan.Client.Models;

namespace ComputerScan.Admin.Services
{
    public static class EquipmentSnapshotService
    {
        public static long? FindEquipmentIdByInventory(SQLiteConnection conn, SQLiteTransaction trans, string inventoryNumber)
        {
            if (string.IsNullOrWhiteSpace(inventoryNumber)) return null;
            using (var cmd = conn.CreateCommand())
            {
                cmd.Transaction = trans;
                cmd.CommandText = "SELECT Id FROM Equipment WHERE InventoryNumber = @inv LIMIT 1";
                cmd.Parameters.AddWithValue("@inv", inventoryNumber.Trim());
                var o = cmd.ExecuteScalar();
                return o == null || o == DBNull.Value ? (long?)null : Convert.ToInt64(o);
            }
        }

        public static InventoryRecord TryLoadPcSnapshot(SQLiteConnection conn, SQLiteTransaction trans, long equipmentId)
        {
            using (var cmd = conn.CreateCommand())
            {
                cmd.Transaction = trans;
                cmd.CommandText =
                    @"SELECT PcName, OsName, OsVersion, Architecture,
                             RamTotal, RamDetails, Domain, UserName, Processor, Disks, Gpu, Monitors,
                             IpAddresses, MacAddresses, Dhcp,
                             VipNetNetworkId, VipNetNodeId, VipNetNodeName, VipNetVersion,
                             SecretNetInstalled, SecretNetVersion, CryptoProInstalled, CryptoProVersion,
                             ScanDate
                      FROM ScanSnapshot WHERE EquipmentId = @id";
                cmd.Parameters.AddWithValue("@id", equipmentId);
                using (var r = cmd.ExecuteReader())
                {
                    if (!r.Read()) return null;
                    return new InventoryRecord
                    {
                        PcName = Str(r, 0),
                        OsName = Str(r, 1),
                        OsVersion = Str(r, 2),
                        Architecture = Str(r, 3),
                        RamTotal = Str(r, 4),
                        RamDetails = Str(r, 5),
                        Domain = Str(r, 6),
                        UserName = Str(r, 7),
                        Processor = Str(r, 8),
                        Disks = Str(r, 9),
                        Gpu = Str(r, 10),
                        Monitors = Str(r, 11),
                        IpAddresses = Str(r, 12),
                        MacAddresses = Str(r, 13),
                        Dhcp = Str(r, 14),
                        VipNetNetworkId = Str(r, 15),
                        VipNetNodeId = Str(r, 16),
                        VipNetNodeName = Str(r, 17),
                        VipNetVersion = Str(r, 18),
                        SecretNetInstalled = Str(r, 19),
                        SecretNetVersion = Str(r, 20),
                        CryptoProInstalled = Str(r, 21),
                        CryptoProVersion = Str(r, 22),
                        ScanDate = Str(r, 23)
                    };
                }
            }
        }

        public static void UpsertPcSnapshot(SQLiteConnection conn, SQLiteTransaction trans, long equipmentId,
            InventoryRecord rec, string sourceFile, string importedAt)
        {
            using (var cmd = conn.CreateCommand())
            {
                cmd.Transaction = trans;
                cmd.CommandText =
                    @"INSERT OR REPLACE INTO ScanSnapshot (
                        EquipmentId, PcName, OsName, OsVersion, Architecture,
                        RamTotal, RamDetails, Domain, UserName, Processor, Disks, Gpu, Monitors,
                        IpAddresses, MacAddresses, Dhcp,
                        VipNetNetworkId, VipNetNodeId, VipNetNodeName, VipNetVersion,
                        SecretNetInstalled, SecretNetVersion, CryptoProInstalled, CryptoProVersion,
                        ScanDate, ImportedAt, SourceFile, SourceLineHash
                      ) VALUES (
                        @eid, @PcName, @OsName, @OsVersion, @Architecture,
                        @RamTotal, @RamDetails, @Domain, @UserName, @Processor, @Disks, @Gpu, @Monitors,
                        @IpAddresses, @MacAddresses, @Dhcp,
                        @VipNetNetworkId, @VipNetNodeId, @VipNetNodeName, @VipNetVersion,
                        @SecretNetInstalled, @SecretNetVersion, @CryptoProInstalled, @CryptoProVersion,
                        @ScanDate, @ImportedAt, @SourceFile, @Hash
                      )";
                cmd.Parameters.AddWithValue("@eid", equipmentId);
                cmd.Parameters.AddWithValue("@PcName", rec.PcName ?? "");
                cmd.Parameters.AddWithValue("@OsName", rec.OsName ?? "");
                cmd.Parameters.AddWithValue("@OsVersion", rec.OsVersion ?? "");
                cmd.Parameters.AddWithValue("@Architecture", rec.Architecture ?? "");
                cmd.Parameters.AddWithValue("@RamTotal", rec.RamTotal ?? "");
                cmd.Parameters.AddWithValue("@RamDetails", rec.RamDetails ?? "");
                cmd.Parameters.AddWithValue("@Domain", rec.Domain ?? "");
                cmd.Parameters.AddWithValue("@UserName", rec.UserName ?? "");
                cmd.Parameters.AddWithValue("@Processor", rec.Processor ?? "");
                cmd.Parameters.AddWithValue("@Disks", rec.Disks ?? "");
                cmd.Parameters.AddWithValue("@Gpu", rec.Gpu ?? "");
                cmd.Parameters.AddWithValue("@Monitors", rec.Monitors ?? "");
                cmd.Parameters.AddWithValue("@IpAddresses", rec.IpAddresses ?? "");
                cmd.Parameters.AddWithValue("@MacAddresses", rec.MacAddresses ?? "");
                cmd.Parameters.AddWithValue("@Dhcp", rec.Dhcp ?? "");
                cmd.Parameters.AddWithValue("@VipNetNetworkId", rec.VipNetNetworkId ?? "");
                cmd.Parameters.AddWithValue("@VipNetNodeId", rec.VipNetNodeId ?? "");
                cmd.Parameters.AddWithValue("@VipNetNodeName", rec.VipNetNodeName ?? "");
                cmd.Parameters.AddWithValue("@VipNetVersion", rec.VipNetVersion ?? "");
                cmd.Parameters.AddWithValue("@SecretNetInstalled", rec.SecretNetInstalled ?? "");
                cmd.Parameters.AddWithValue("@SecretNetVersion", rec.SecretNetVersion ?? "");
                cmd.Parameters.AddWithValue("@CryptoProInstalled", rec.CryptoProInstalled ?? "");
                cmd.Parameters.AddWithValue("@CryptoProVersion", rec.CryptoProVersion ?? "");
                cmd.Parameters.AddWithValue("@ScanDate", rec.ScanDate ?? "");
                cmd.Parameters.AddWithValue("@ImportedAt", importedAt);
                cmd.Parameters.AddWithValue("@SourceFile", sourceFile ?? "");
                cmd.Parameters.AddWithValue("@Hash", "");
                cmd.ExecuteNonQuery();
            }
        }

        public static void UpdateEquipmentSnapshotDetail(SQLiteConnection conn, SQLiteTransaction trans,
            string inventoryNumber, string snapshotDetail)
        {
            if (string.IsNullOrWhiteSpace(inventoryNumber)) return;
            using (var cmd = conn.CreateCommand())
            {
                cmd.Transaction = trans;
                cmd.CommandText = "UPDATE Equipment SET SnapshotDetail = @d WHERE InventoryNumber = @inv";
                cmd.Parameters.AddWithValue("@d", snapshotDetail ?? "");
                cmd.Parameters.AddWithValue("@inv", inventoryNumber.Trim());
                cmd.ExecuteNonQuery();
            }
        }

        public static void UpdateMonitorSnapshotDetail(SQLiteConnection conn, SQLiteTransaction trans,
            string monitorInventoryNumber, string snapshotDetail) =>
            UpdateEquipmentSnapshotDetail(conn, trans, monitorInventoryNumber, snapshotDetail);

        public static PersonSnapshot LoadPersonView(string databasePath, int personId)
        {
            using (var conn = ComputerScan.Admin.Data.DatabaseInitializer.Open(databasePath))
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText =
                    @"SELECT p.Fio, p.Kabinet, p.Address, p.VipNetPurpose, p.LastScanDate,
                             e.EquipmentType, e.InventoryNumber,
                             s.PcName, s.OsName, s.OsVersion, s.Architecture,
                             s.RamTotal, s.RamDetails, s.Processor, s.Disks, s.Gpu, s.Monitors,
                             s.Domain, s.UserName, s.IpAddresses, s.MacAddresses, s.Dhcp,
                             s.VipNetNetworkId, s.VipNetNodeId, s.VipNetNodeName, s.VipNetVersion,
                             s.SecretNetInstalled, s.SecretNetVersion, s.CryptoProInstalled, s.CryptoProVersion,
                             s.ScanDate
                      FROM Person p
                      LEFT JOIN Equipment e ON e.PersonId = p.Id AND e.Status = 'OnArm'
                      LEFT JOIN ScanSnapshot s ON s.EquipmentId = e.Id
                      WHERE p.Id = @id
                      ORDER BY e.Id";
                cmd.Parameters.AddWithValue("@id", personId);
                using (var r = cmd.ExecuteReader())
                {
                    PersonSnapshot snap = null;
                    while (r.Read())
                    {
                        if (snap == null)
                        {
                            snap = new PersonSnapshot
                            {
                                Fio = Str(r, 0),
                                Kabinet = Str(r, 1),
                                Address = Str(r, 2),
                                VipNetPurpose = Str(r, 3),
                                LastScanDate = Str(r, 4)
                            };
                        }

                        if (!ReportCharacteristicFormatter.IsComputer(Str(r, 5))) continue;
                        if (r.IsDBNull(7)) continue;
                        snap.HasPcSnapshot = true;
                        snap.PcName = r.GetString(7);
                        snap.OsName = Str(r, 8);
                        snap.OsVersion = Str(r, 9);
                        snap.Architecture = Str(r, 10);
                        snap.RamTotal = Str(r, 11);
                        snap.RamDetails = Str(r, 12);
                        snap.Processor = Str(r, 13);
                        snap.Disks = Str(r, 14);
                        snap.Gpu = Str(r, 15);
                        snap.Monitors = Str(r, 16);
                        snap.Domain = Str(r, 17);
                        snap.UserName = Str(r, 18);
                        snap.IpAddresses = Str(r, 19);
                        snap.MacAddresses = Str(r, 20);
                        snap.Dhcp = Str(r, 21);
                        snap.VipNetNetworkId = Str(r, 22);
                        snap.VipNetNodeId = Str(r, 23);
                        snap.VipNetNodeName = Str(r, 24);
                        snap.VipNetVersion = Str(r, 25);
                        snap.SecretNetInstalled = Str(r, 26);
                        snap.SecretNetVersion = Str(r, 27);
                        snap.CryptoProInstalled = Str(r, 28);
                        snap.CryptoProVersion = Str(r, 29);
                        snap.ScanDate = Str(r, 30);
                        break;
                    }

                    return snap;
                }
            }
        }

        public static PersonSnapshot LoadByEquipmentId(string databasePath, long equipmentId)
        {
            using (var conn = ComputerScan.Admin.Data.DatabaseInitializer.Open(databasePath))
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText =
                    @"SELECT s.PcName, s.OsName, s.OsVersion, s.Architecture,
                             s.RamTotal, s.RamDetails, s.Processor, s.Disks, s.Gpu, s.Monitors,
                             s.Domain, s.UserName, s.IpAddresses, s.MacAddresses, s.Dhcp,
                             s.VipNetNetworkId, s.VipNetNodeId, s.VipNetNodeName, s.VipNetVersion,
                             s.SecretNetInstalled, s.SecretNetVersion, s.CryptoProInstalled, s.CryptoProVersion,
                             s.ScanDate
                      FROM ScanSnapshot s WHERE s.EquipmentId = @id";
                cmd.Parameters.AddWithValue("@id", equipmentId);
                using (var r = cmd.ExecuteReader())
                {
                    if (!r.Read()) return null;
                    return new PersonSnapshot
                    {
                        HasPcSnapshot = true,
                        PcName = Str(r, 0),
                        OsName = Str(r, 1),
                        OsVersion = Str(r, 2),
                        Architecture = Str(r, 3),
                        RamTotal = Str(r, 4),
                        RamDetails = Str(r, 5),
                        Processor = Str(r, 6),
                        Disks = Str(r, 7),
                        Gpu = Str(r, 8),
                        Monitors = Str(r, 9),
                        Domain = Str(r, 10),
                        UserName = Str(r, 11),
                        IpAddresses = Str(r, 12),
                        MacAddresses = Str(r, 13),
                        Dhcp = Str(r, 14),
                        VipNetNetworkId = Str(r, 15),
                        VipNetNodeId = Str(r, 16),
                        VipNetNodeName = Str(r, 17),
                        VipNetVersion = Str(r, 18),
                        SecretNetInstalled = Str(r, 19),
                        SecretNetVersion = Str(r, 20),
                        CryptoProInstalled = Str(r, 21),
                        CryptoProVersion = Str(r, 22),
                        ScanDate = Str(r, 23)
                    };
                }
            }
        }

        public static string GetEquipmentSnapshotDetail(string databasePath, string inventoryNumber)
        {
            if (string.IsNullOrWhiteSpace(inventoryNumber)) return "";
            using (var conn = ComputerScan.Admin.Data.DatabaseInitializer.Open(databasePath))
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT SnapshotDetail FROM Equipment WHERE InventoryNumber = @inv";
                cmd.Parameters.AddWithValue("@inv", inventoryNumber.Trim());
                var o = cmd.ExecuteScalar();
                return o == null || o == DBNull.Value ? "" : o.ToString();
            }
        }

        private static string Str(SQLiteDataReader r, int i) => r.IsDBNull(i) ? "" : r.GetString(i);
    }
}