using System;
using System.Data;
using System.Data.SQLite;
using ComputerScan.Admin.Data;

namespace ComputerScan.Admin.Services
{
    public static class PersonDetailQuery
    {
        public static DataTable LoadSnapshotRows(string databasePath, int personId)
        {
            var table = new DataTable();
            table.Columns.Add("Поле", typeof(string));
            table.Columns.Add("Значение", typeof(string));

            using (var conn = DatabaseInitializer.Open(databasePath))
            {
                var personOk = false;
                string fio = "", kab = "", addr = "", vip = "", lastScan = "";
                using (var cmd = conn.CreateCommand())
                {
                    cmd.CommandText =
                        "SELECT Fio, Kabinet, Address, VipNetPurpose, LastScanDate FROM Person WHERE Id = @id";
                    cmd.Parameters.AddWithValue("@id", personId);
                    using (var r = cmd.ExecuteReader())
                    {
                        if (!r.Read())
                        {
                            AddRow(table, "Статус", "Сотрудник не найден");
                            return table;
                        }

                        personOk = true;
                        fio = Str(r, 0);
                        kab = Str(r, 1);
                        addr = Str(r, 2);
                        vip = Str(r, 3);
                        lastScan = Str(r, 4);
                    }
                }

                if (!personOk) return table;

                AddRow(table, "ФИО", fio);
                AddRow(table, "Кабинет", kab);
                AddRow(table, "Адрес отделения", addr);
                AddRow(table, "Назначение ViPNet", vip);
                AddRow(table, "Дата сбора (Person)", lastScan);

                using (var cmd = conn.CreateCommand())
                {
                    cmd.CommandText =
                        @"SELECT e.InventoryNumber, e.EquipmentType,
                                 s.PcName, s.OsName, s.OsVersion, s.Architecture,
                                 s.RamTotal, s.RamDetails, s.Domain, s.UserName,
                                 s.Processor, s.Disks, s.Gpu, s.Monitors,
                                 s.IpAddresses, s.MacAddresses, s.Dhcp,
                                 s.VipNetNetworkId, s.VipNetNodeId, s.VipNetNodeName, s.VipNetVersion,
                                 s.SecretNetInstalled, s.SecretNetVersion, s.CryptoProInstalled, s.CryptoProVersion,
                                 s.ScanDate, s.ImportedAt, s.SourceFile
                          FROM Equipment e
                          LEFT JOIN ScanSnapshot s ON s.EquipmentId = e.Id
                          WHERE e.PersonId = @id AND e.Status = 'OnArm'
                          ORDER BY e.Id";
                    cmd.Parameters.AddWithValue("@id", personId);
                    using (var r = cmd.ExecuteReader())
                    {
                        var wrotePc = false;
                        while (r.Read())
                        {
                            if (!ReportCharacteristicFormatter.IsComputer(Str(r, 1))) continue;
                            if (r.IsDBNull(2)) continue;
                            if (!wrotePc)
                            {
                                AddRow(table, "——— Снимок ПК (по компьютеру) ———", Str(r, 0));
                                wrotePc = true;
                            }

                            AddRow(table, "Инв. № компьютера", Str(r, 0));
                            AddRow(table, "Имя ПК", r.GetString(2));
                            AddRow(table, "Название ОС", Str(r, 3));
                            AddRow(table, "Версия ОС", Str(r, 4));
                            AddRow(table, "Разрядность", Str(r, 5));
                            AddRow(table, "Объем ОЗУ", Str(r, 6));
                            AddRow(table, "Тип и частота ОЗУ", Str(r, 7));
                            AddRow(table, "Домен / Группа", Str(r, 8));
                            AddRow(table, "Пользователь", Str(r, 9));
                            AddRow(table, "Процессор", Str(r, 10));
                            AddRow(table, "Накопители", Str(r, 11));
                            AddRow(table, "Видеокарта", Str(r, 12));
                            AddRow(table, "Мониторы Windows (со снимка ПК)", Str(r, 13));
                            AddRow(table, "IP-адрес", Str(r, 14));
                            AddRow(table, "MAC-адрес", Str(r, 15));
                            AddRow(table, "DHCP", Str(r, 16));
                            AddRow(table, "Номер сети ViPNet", Str(r, 17));
                            AddRow(table, "Node ID ViPNet", Str(r, 18));
                            AddRow(table, "Node Name ViPNet", Str(r, 19));
                            AddRow(table, "Версия ViPNet", Str(r, 20));
                            AddRow(table, "Secret Net", Str(r, 21));
                            AddRow(table, "Версия Secret Net", Str(r, 22));
                            AddRow(table, "КриптоПро CSP", Str(r, 23));
                            AddRow(table, "Версия КриптоПро CSP", Str(r, 24));
                            AddRow(table, "Дата сбора (снимок)", Str(r, 25));
                            AddRow(table, "Импортировано", Str(r, 26));
                            AddRow(table, "Файл-источник", Str(r, 27));
                        }

                        if (!wrotePc)
                            AddRow(table, "Снимок ПК", "Нет данных по компьютеру на АРМ");
                    }
                }

                using (var cmd = conn.CreateCommand())
                {
                    cmd.CommandText =
                        @"SELECT InventoryNumber, EquipmentType, Model, SnapshotDetail FROM Equipment
                          WHERE PersonId = @id AND Status = 'OnArm' ORDER BY Id";
                    cmd.Parameters.AddWithValue("@id", personId);
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            var inv = Str(r, 0);
                            var tp = Str(r, 1);
                            if (ReportCharacteristicFormatter.IsMonitor(tp))
                            {
                                AddRow(table, "——— Монитор " + inv + " ———", "");
                                AddRow(table, "Модель (учёт)", Str(r, 2));
                                AddRow(table, "Данные сбора", Str(r, 3));
                                continue;
                            }

                            if (!ReportCharacteristicFormatter.IsPrintDevice(tp)) continue;
                            AddRow(table, "——— " + tp + " " + inv + " ———", "");
                            AddRow(table, "Модель (учёт)", Str(r, 2));
                            AddRow(table, "Снимок принтера", Str(r, 3));
                        }
                    }
                }
            }

            return table;
        }

        public static DataTable LoadChangeLog(string databasePath, int personId)
        {
            using (var conn = DatabaseInitializer.Open(databasePath))
            {
                var raw = new DataTable();
                using (var cmd = conn.CreateCommand())
                {
                    cmd.CommandText =
                        @"SELECT c.ChangedAt,
                                 c.Source,
                                 c.EntityType,
                                 c.EntityId,
                                 c.FieldName,
                                 c.OldValue,
                                 c.NewValue,
                                 c.Comment,
                                 e.EquipmentType
                          FROM ChangeLog c
                          LEFT JOIN Equipment e ON c.EntityType = 'Equipment' AND c.EntityId = e.Id
                          WHERE (c.EntityType = 'Person' AND c.EntityId = @id)
                             OR (c.EntityType = 'Equipment' AND c.EntityId IN (
                                 SELECT Id FROM Equipment WHERE PersonId = @id))
                          ORDER BY c.Id DESC
                          LIMIT 300";
                    cmd.Parameters.AddWithValue("@id", personId);
                    using (var r = cmd.ExecuteReader())
                        raw.Load(r);
                }

                return ChangeLogHumanizer.ToDisplayTable(conn, raw);
            }
        }

        private static void AddRow(DataTable table, string field, string value)
        {
            table.Rows.Add(field, value ?? "");
        }

        private static string Str(SQLiteDataReader r, int i) => r.IsDBNull(i) ? "" : r.GetString(i);
    }
}