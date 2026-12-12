using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using ClosedXML.Excel;
using ComputerScan.Admin.Data;

namespace ComputerScan.Admin.Services
{
    public static class PersonFullXlsxExporter
    {
        public static int Export(string databasePath, int? personId, string filePath)
        {
            var personIds = personId.HasValue
                ? new List<int> { personId.Value }
                : PersonListQuery.AllPersonIds(databasePath);

            if (personIds.Count == 0)
                throw new InvalidOperationException("В базе нет сотрудников.");

            var dir = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            using (var book = new XLWorkbook())
            {
                var ws = book.Worksheets.Add("По сотруднику");
                var row = 1;
                foreach (var id in personIds)
                {
                    row = WritePersonSection(ws, databasePath, id, row);
                    row += 2;
                }

                ws.Column(1).Width = 16;
                ws.Column(2).Width = 18;
                ws.Column(3).Width = 64;
                book.SaveAs(filePath);
            }

            return personIds.Count;
        }

        private static int WritePersonSection(IXLWorksheet ws, string databasePath, int personId, int startRow)
        {
            var snap = PersonSnapshotLoader.Load(databasePath, personId);
            if (snap == null) return startRow;

            var row = startRow;
            WriteKv(ws, ref row, "ФИО", snap.Fio);
            WriteKv(ws, ref row, "Кабинет", snap.Kabinet);
            WriteKv(ws, ref row, "Адрес отделения", snap.Address);
            WriteKv(ws, ref row, "Назначение ViPNet", snap.VipNetPurpose);
            WriteKv(ws, ref row, "Дата сбора", snap.LastScanDate);

            if (snap.HasPcSnapshot)
                WritePersonNetworkAndSoftwareHeader(ws, ref row, snap);

            row++;
            ws.Cell(row, 1).Value = "Тип";
            ws.Cell(row, 2).Value = "Инв. №";
            ws.Cell(row, 3).Value = "Характеристики";
            ws.Range(row, 1, row, 3).Style.Font.Bold = true;
            row++;

            var equipment = PersonEquipmentQuery.LoadForPerson(databasePath, personId);
            if (equipment.Rows.Count == 0)
            {
                ws.Cell(row, 1).Value = "(техника не привязана)";
                return row + 1;
            }

            foreach (DataRow eq in equipment.Rows)
            {
                var equipId = Convert.ToInt32(eq["Id"]);
                var type = eq["Тип"] as string ?? "";
                var inv = eq["Инв. №"] as string ?? "";
                var equipModel = eq["Модель"] as string ?? "";
                var status = eq["Статус"] as string ?? "";

                string characteristics;
                if (ReportCharacteristicFormatter.IsMonitor(type))
                {
                    var monDetail = EquipmentSnapshotService.GetEquipmentSnapshotDetail(databasePath, inv);
                    ReportCharacteristicFormatter.ParseMonitor(equipModel, monDetail, out var sn, out var model,
                        out var resolution);
                    characteristics = ReportCharacteristicFormatter.BuildMonitorDetails(sn, model, resolution);
                }
                else if (ReportCharacteristicFormatter.IsPrintDevice(type))
                {
                    var prnDetail = EquipmentSnapshotService.GetEquipmentSnapshotDetail(databasePath, inv);
                    characteristics = ReportCharacteristicFormatter.BuildPrinterDetails(equipModel, prnDetail);
                }
                else if (ReportCharacteristicFormatter.IsComputer(type))
                {
                    var pcSnap = EquipmentSnapshotService.LoadByEquipmentId(databasePath, equipId);
                    characteristics = pcSnap != null && pcSnap.HasPcSnapshot
                        ? ReportCharacteristicFormatter.BuildComputerHardwareOnly(pcSnap)
                        : "(нет снимка для этого инв. № — выполните импорт CSV)";
                }
                else
                {
                    characteristics = ReportCharacteristicFormatter.BuildOtherEquipmentDetails(equipModel);
                    if (!string.IsNullOrWhiteSpace(status))
                        characteristics = ReportCharacteristicFormatter.AppendLine(characteristics, "Статус: " + status);
                }

                if ((ReportCharacteristicFormatter.IsComputer(type) || ReportCharacteristicFormatter.IsMonitor(type)) &&
                    !string.IsNullOrWhiteSpace(status) && status != "На АРМ")
                    characteristics = ReportCharacteristicFormatter.AppendLine(characteristics, "Статус: " + status);

                ws.Cell(row, 1).Value = type;
                ws.Cell(row, 2).Value = inv;
                ws.Cell(row, 3).Value = characteristics;
                ws.Cell(row, 3).Style.Alignment.WrapText = true;
                row++;
            }

            return row;
        }

        private static void WritePersonNetworkAndSoftwareHeader(IXLWorksheet ws, ref int row, PersonSnapshot s)
        {
            WriteKvIfNotEmpty(ws, ref row, "Имя ПК", s.PcName);
            WriteKvIfNotEmpty(ws, ref row, "Домен / Группа", s.Domain);
            WriteKvIfNotEmpty(ws, ref row, "Пользователь", s.UserName);
            WriteKvIfNotEmpty(ws, ref row, "IP-адрес", s.IpAddresses);
            WriteKvIfNotEmpty(ws, ref row, "DHCP", s.Dhcp);
            WriteKvIfNotEmpty(ws, ref row, "Номер сети ViPNet", s.VipNetNetworkId);
            WriteKvIfNotEmpty(ws, ref row, "Node ID ViPNet", s.VipNetNodeId);
            WriteKvIfNotEmpty(ws, ref row, "Node Name ViPNet", s.VipNetNodeName);
            WriteKvIfNotEmpty(ws, ref row, "Версия ViPNet", s.VipNetVersion);
            WriteKvIfNotEmpty(ws, ref row, "Secret Net", Join(s.SecretNetInstalled, s.SecretNetVersion));
            WriteKvIfNotEmpty(ws, ref row, "КриптоПро CSP", Join(s.CryptoProInstalled, s.CryptoProVersion));
        }

        private static void WriteKv(IXLWorksheet ws, ref int row, string key, string value)
        {
            ws.Cell(row, 1).Value = key;
            ws.Cell(row, 2).Value = value ?? "";
            ws.Cell(row, 1).Style.Font.Bold = true;
            ws.Range(row, 2, row, 3).Merge();
            row++;
        }

        private static void WriteKvIfNotEmpty(IXLWorksheet ws, ref int row, string key, string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return;
            WriteKv(ws, ref row, key, value);
        }

        private static string Join(string a, string b) =>
            string.IsNullOrWhiteSpace(a) ? (b ?? "").Trim() : string.IsNullOrWhiteSpace(b) ? a.Trim() : a.Trim() + "; " + b.Trim();
    }

    public static class PersonListQuery
    {
        public static List<(int Id, string Fio)> ListAll(string databasePath) =>
            ListByArchiveFlag(databasePath, includeArchived: true);

        public static List<(int Id, string Fio)> ListActive(string databasePath) =>
            ListByArchiveFlag(databasePath, includeArchived: false);

        private static List<(int Id, string Fio)> ListByArchiveFlag(string databasePath, bool includeArchived)
        {
            var list = new List<(int, string)>();
            using (var conn = DatabaseInitializer.Open(databasePath))
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = includeArchived
                    ? "SELECT Id, Fio FROM Person ORDER BY Fio COLLATE NOCASE"
                    : "SELECT Id, Fio FROM Person WHERE COALESCE(IsArchived, 0) = 0 ORDER BY Fio COLLATE NOCASE";
                using (var r = cmd.ExecuteReader())
                    while (r.Read())
                        list.Add((r.GetInt32(0), r.GetString(1)));
            }
            return list;
        }

        public static List<int> AllPersonIds(string databasePath)
        {
            var ids = new List<int>();
            foreach (var p in ListAll(databasePath))
                ids.Add(p.Id);
            return ids;
        }
    }
}