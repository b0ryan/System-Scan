using System;
using System.Data;
using System.Data.SQLite;
using ComputerScan.Admin.Data;
using ComputerScan.Admin.Models;

namespace ComputerScan.Admin.Services
{
    public static class EquipmentDetailQuery
    {
        public static DataTable LoadUnitRows(string databasePath, int equipmentId)
        {
            var table = new DataTable();
            table.Columns.Add("Поле", typeof(string));
            table.Columns.Add("Значение", typeof(string));

            using (var conn = DatabaseInitializer.Open(databasePath))
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText =
                    @"SELECT e.InventoryNumber, e.EquipmentType, e.Model, e.Status, e.WarehouseName,
                             e.DispositionNote, e.LastSeenScanDate, p.Fio, p.Kabinet, p.Address, p.VipNetPurpose
                      FROM Equipment e
                      LEFT JOIN Person p ON p.Id = e.PersonId
                      WHERE e.Id = @id";
                cmd.Parameters.AddWithValue("@id", equipmentId);
                using (var r = cmd.ExecuteReader())
                {
                    if (!r.Read())
                    {
                        Add(table, "Статус", "Техника не найдена");
                        return table;
                    }

                    Add(table, "Инв. №", Str(r, 0));
                    Add(table, "Тип", Str(r, 1));
                    Add(table, "Модель / характеристики", Str(r, 2));
                    Add(table, "Статус", EquipmentStatusLabels.ToRussian(Str(r, 3)));
                    if (!r.IsDBNull(4) && !string.IsNullOrWhiteSpace(r.GetString(4)))
                        Add(table, "Склад", r.GetString(4));
                    if (!r.IsDBNull(5) && !string.IsNullOrWhiteSpace(r.GetString(5)))
                        Add(table, "Комментарий", r.GetString(5));
                    Add(table, "Дата (последний скан)", Str(r, 6));
                    var equipType = Str(r, 1);
                    var vipPurpose = Str(r, 10);
                    if (!r.IsDBNull(7) && !string.IsNullOrWhiteSpace(r.GetString(7)))
                    {
                        Add(table, "Сотрудник (Person)", Str(r, 7));
                        Add(table, "Кабинет Person", Str(r, 8));
                        Add(table, "Адрес Person", Str(r, 9));
                    }

                    AppendComputerSoftwareRows(table, conn, equipmentId, equipType, vipPurpose);
                }
            }

            return table;
        }

        private static void AppendComputerSoftwareRows(DataTable table, SQLiteConnection conn, int equipmentId,
            string equipType, string vipNetPurpose)
        {
            if (!ReportCharacteristicFormatter.IsComputer(equipType)) return;

            Add(table, "——— Программы и ViPNet ———", "");
            if (!string.IsNullOrWhiteSpace(vipNetPurpose))
                Add(table, "Назначение ViPNet", vipNetPurpose.Trim());

            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText =
                    @"SELECT s.VipNetNetworkId, s.VipNetNodeId, s.VipNetNodeName, s.VipNetVersion,
                             s.SecretNetInstalled, s.SecretNetVersion, s.CryptoProInstalled, s.CryptoProVersion,
                             s.ScanDate
                      FROM ScanSnapshot s WHERE s.EquipmentId = @id";
                cmd.Parameters.AddWithValue("@id", equipmentId);
                using (var r = cmd.ExecuteReader())
                {
                    if (!r.Read())
                    {
                        Add(table, "Снимок ПК", "Нет данных (повторите импорт CSV или проверьте инв. № ПК)");
                        return;
                    }

                    Add(table, "Номер сети ViPNet", Str(r, 0));
                    Add(table, "Node ID ViPNet", Str(r, 1));
                    Add(table, "Имя узла ViPNet", Str(r, 2));
                    Add(table, "Версия ViPNet", Str(r, 3));
                    AddSoftwareRow(table, "Secret Net", Str(r, 4), Str(r, 5));
                    AddSoftwareRow(table, "КриптоПро CSP", Str(r, 6), Str(r, 7));
                    Add(table, "Дата сбора (снимок ПК)", Str(r, 8));
                }
            }
        }

        private static void AddSoftwareRow(DataTable table, string name, string installed, string version)
        {
            var inst = (installed ?? "").Trim();
            var ver = (version ?? "").Trim();
            if (inst.Length == 0 && ver.Length == 0)
            {
                Add(table, name, "Не указано");
                return;
            }

            if (ver.Length == 0)
            {
                Add(table, name, inst);
                return;
            }

            if (inst.Length == 0 || IsAffirmative(inst))
                Add(table, name, "Установлено, версия: " + ver);
            else
                Add(table, name, inst + (ver.Length > 0 ? ", версия: " + ver : ""));
        }

        private static bool IsAffirmative(string text)
        {
            var t = text.Trim();
            return t.Equals("Да", StringComparison.CurrentCultureIgnoreCase) ||
                   t.Equals("Yes", StringComparison.OrdinalIgnoreCase) ||
                   t.Equals("1", StringComparison.Ordinal);
        }

        public static DataTable LoadSnapshotRows(string databasePath, int equipmentId)
        {
            var table = new DataTable();
            table.Columns.Add("Поле", typeof(string));
            table.Columns.Add("Значение", typeof(string));

            using (var conn = DatabaseInitializer.Open(databasePath))
            {
                string equipType = null;
                string inv = null;
                using (var cmd = conn.CreateCommand())
                {
                    cmd.CommandText = "SELECT EquipmentType, InventoryNumber FROM Equipment WHERE Id = @id";
                    cmd.Parameters.AddWithValue("@id", equipmentId);
                    using (var r = cmd.ExecuteReader())
                    {
                        if (!r.Read()) return table;
                        equipType = Str(r, 0);
                        inv = Str(r, 1);
                    }
                }

                if (!ReportCharacteristicFormatter.IsComputer(equipType))
                {
                    Add(table, "Снимок ПК", "Только для компьютера");
                    if (ReportCharacteristicFormatter.IsPrintDevice(equipType) ||
                        ReportCharacteristicFormatter.IsMonitor(equipType))
                    {
                        using (var cmd = conn.CreateCommand())
                        {
                            cmd.CommandText = "SELECT SnapshotDetail FROM Equipment WHERE Id = @id";
                            cmd.Parameters.AddWithValue("@id", equipmentId);
                            var o = cmd.ExecuteScalar();
                            if (o != null && o != DBNull.Value && !string.IsNullOrWhiteSpace(o.ToString()))
                                Add(table, "Снимок (учёт)", o.ToString());
                        }
                    }

                    return table;
                }

                using (var cmd = conn.CreateCommand())
                {
                    cmd.CommandText =
                        @"SELECT s.PcName, s.OsName, s.OsVersion, s.Architecture,
                                 s.RamTotal, s.RamDetails, s.Domain, s.UserName,
                                 s.Processor, s.Disks, s.Gpu, s.Monitors,
                                 s.IpAddresses, s.MacAddresses, s.Dhcp,
                                 s.VipNetNetworkId, s.VipNetNodeId, s.VipNetNodeName, s.VipNetVersion,
                                 s.SecretNetInstalled, s.SecretNetVersion, s.CryptoProInstalled, s.CryptoProVersion,
                                 s.ScanDate
                          FROM ScanSnapshot s WHERE s.EquipmentId = @id";
                    cmd.Parameters.AddWithValue("@id", equipmentId);
                    using (var r = cmd.ExecuteReader())
                    {
                        if (!r.Read())
                        {
                            Add(table, "Снимок ПК", "Нет данных");
                            return table;
                        }

                        Add(table, "——— Снимок ПК ———", inv);
                        Add(table, "Имя ПК", Str(r, 0));
                        Add(table, "Название ОС", Str(r, 1));
                        Add(table, "Версия ОС", Str(r, 2));
                        Add(table, "Разрядность", Str(r, 3));
                        Add(table, "Объем ОЗУ", Str(r, 4));
                        Add(table, "Тип и частота ОЗУ", Str(r, 5));
                        Add(table, "Домен / Группа", Str(r, 6));
                        Add(table, "Пользователь", Str(r, 7));
                        Add(table, "Процессор", Str(r, 8));
                        Add(table, "Накопители", Str(r, 9));
                        Add(table, "Видеокарта", Str(r, 10));
                        Add(table, "Мониторы Windows", Str(r, 11));
                        Add(table, "IP-адрес", Str(r, 12));
                        Add(table, "MAC-адрес", Str(r, 13));
                        Add(table, "DHCP", Str(r, 14));
                        Add(table, "Номер сети ViPNet", Str(r, 15));
                        Add(table, "Node ID ViPNet", Str(r, 16));
                        Add(table, "Имя узла ViPNet", Str(r, 17));
                        Add(table, "Версия ViPNet", Str(r, 18));
                        Add(table, "Secret Net", Str(r, 19));
                        Add(table, "Версия Secret Net", Str(r, 20));
                        Add(table, "КриптоПро CSP", Str(r, 21));
                        Add(table, "Версия КриптоПро CSP", Str(r, 22));
                        Add(table, "Дата сбора (снимок)", Str(r, 23));
                    }
                }
            }

            return table;
        }

        public static bool TryLoadVipNetFields(string databasePath, int equipmentId, out VipNetSnapshotFields fields)
        {
            fields = new VipNetSnapshotFields();
            using (var conn = DatabaseInitializer.Open(databasePath))
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText =
                    @"SELECT e.EquipmentType, e.InventoryNumber, e.PersonId,
                             s.VipNetNetworkId, s.VipNetNodeId, s.VipNetNodeName, s.VipNetVersion,
                             p.VipNetPurpose
                      FROM Equipment e
                      LEFT JOIN ScanSnapshot s ON s.EquipmentId = e.Id
                      LEFT JOIN Person p ON p.Id = e.PersonId
                      WHERE e.Id = @id";
                cmd.Parameters.AddWithValue("@id", equipmentId);
                using (var r = cmd.ExecuteReader())
                {
                    if (!r.Read()) return false;
                    if (!ReportCharacteristicFormatter.IsComputer(Str(r, 0))) return false;
                    fields.InventoryNumber = Str(r, 1);
                    fields.PersonId = r.IsDBNull(2) ? (int?)null : r.GetInt32(2);
                    fields.NetworkId = Str(r, 3);
                    fields.NodeId = Str(r, 4);
                    fields.NodeName = Str(r, 5);
                    fields.Version = Str(r, 6);
                    fields.Purpose = Str(r, 7);
                    return true;
                }
            }
        }

        private static void Add(DataTable table, string field, string value) =>
            table.Rows.Add(field, value ?? "");

        private static string Str(SQLiteDataReader r, int i) =>
            r.IsDBNull(i) ? "" : r.GetString(i);
    }

    public sealed class VipNetSnapshotFields
    {
        public string InventoryNumber { get; set; }
        public int? PersonId { get; set; }
        public string NetworkId { get; set; }
        public string NodeId { get; set; }
        public string NodeName { get; set; }
        public string Version { get; set; }
        public string Purpose { get; set; }
    }
}