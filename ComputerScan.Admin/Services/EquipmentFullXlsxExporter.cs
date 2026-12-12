using System;
using System.Data.SQLite;
using System.IO;
using ClosedXML.Excel;
using ComputerScan.Admin.Data;
using ComputerScan.Admin.Models;

namespace ComputerScan.Admin.Services
{
    public static class EquipmentFullXlsxExporter
    {
        public static int Export(string databasePath, string filePath)
        {
            var dir = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            var rowCount = 0;
            using (var book = new XLWorkbook())
            {
                var ws = book.Worksheets.Add("Вся техника");
                var row = 1;
                ws.Cell(row, 1).Value = "Тип";
                ws.Cell(row, 2).Value = "Инв. №";
                ws.Cell(row, 3).Value = "Характеристики";
                ws.Cell(row, 4).Value = "Статус";
                ws.Cell(row, 5).Value = "Склад";
                ws.Cell(row, 6).Value = "Последний сбор";
                ws.Cell(row, 7).Value = "ФИО";
                ws.Cell(row, 8).Value = "Кабинет";
                ws.Cell(row, 9).Value = "Адрес отделения";
                ws.Range(row, 1, row, 9).Style.Font.Bold = true;
                row++;

                using (var conn = DatabaseInitializer.Open(databasePath))
                using (var cmd = conn.CreateCommand())
                {
                    cmd.CommandText =
                        @"SELECT e.EquipmentType, e.InventoryNumber, e.Model, e.SnapshotDetail, e.Status, e.WarehouseName, e.LastSeenScanDate,
                                 p.Fio, p.Kabinet, p.Address, p.VipNetPurpose,
                                 s.PcName, s.OsName, s.OsVersion, s.Architecture,
                                 s.RamTotal, s.RamDetails, s.Processor, s.Disks, s.Gpu, s.Monitors,
                                 s.Domain, s.UserName, s.IpAddresses, s.MacAddresses, s.Dhcp,
                                 s.VipNetNetworkId, s.VipNetNodeId, s.VipNetNodeName, s.VipNetVersion,
                                 s.SecretNetInstalled, s.SecretNetVersion, s.CryptoProInstalled, s.CryptoProVersion,
                                 s.ScanDate
                          FROM Equipment e
                          LEFT JOIN Person p ON p.Id = e.PersonId
                          LEFT JOIN ScanSnapshot s ON s.EquipmentId = e.Id
                          ORDER BY e.InventoryNumber";

                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            rowCount++;
                            var type = Col(r, 0);
                            var inv = Col(r, 1);
                            var equipModel = Col(r, 2);
                            var equipMonDetail = Col(r, 3);
                            var status = EquipmentStatusLabels.ToRussian(Col(r, 4));
                            var warehouse = Col(r, 5);
                            var lastScan = Col(r, 6);
                            var fio = Col(r, 7);
                            var kabinet = Col(r, 8);
                            var address = Col(r, 9);
                            var vipPurpose = Col(r, 10);

                            var snap = ReadSnapshot(r, 11);
                            var characteristics = BuildCharacteristics(type, equipModel, equipMonDetail, snap, vipPurpose);

                            ws.Cell(row, 1).Value = type;
                            ws.Cell(row, 2).Value = inv;
                            ws.Cell(row, 3).Value = characteristics;
                            ws.Cell(row, 3).Style.Alignment.WrapText = true;
                            ws.Cell(row, 4).Value = status;
                            ws.Cell(row, 5).Value = warehouse;
                            ws.Cell(row, 6).Value = lastScan;
                            ws.Cell(row, 7).Value = fio;
                            ws.Cell(row, 8).Value = kabinet;
                            ws.Cell(row, 9).Value = address;
                            row++;
                        }
                    }
                }

                ws.Column(1).Width = 14;
                ws.Column(2).Width = 16;
                ws.Column(3).Width = 52;
                ws.Column(4).Width = 14;
                ws.Column(5).Width = 16;
                ws.Column(6).Width = 16;
                ws.Column(7).Width = 28;
                ws.Column(8).Width = 10;
                ws.Column(9).Width = 28;
                ws.SheetView.FreezeRows(1);
                book.SaveAs(filePath);
            }

            return rowCount;
        }

        private static string BuildCharacteristics(string type, string equipModel, string monitorSnapshotDetail,
            PersonSnapshot snap, string vipPurpose)
        {
            if (ReportCharacteristicFormatter.IsMonitor(type))
            {
                var src = string.IsNullOrWhiteSpace(monitorSnapshotDetail) ? null : monitorSnapshotDetail;
                ReportCharacteristicFormatter.ParseMonitor(equipModel, src, out var sn, out var model,
                    out var resolution);
                return ReportCharacteristicFormatter.BuildMonitorDetails(sn, model, resolution);
            }

            if (ReportCharacteristicFormatter.IsPrintDevice(type))
                return ReportCharacteristicFormatter.BuildPrinterDetails(equipModel, monitorSnapshotDetail);

            if (ReportCharacteristicFormatter.IsComputer(type))
            {
                var text = ReportCharacteristicFormatter.BuildComputerAndSoftware(snap, vipPurpose);
                return string.IsNullOrWhiteSpace(text)
                    ? "(нет снимка для этого инв. № компьютера)"
                    : text;
            }

            return ReportCharacteristicFormatter.BuildOtherEquipmentDetails(equipModel);
        }

        private static PersonSnapshot ReadSnapshot(SQLiteDataReader r, int start)
        {
            if (r.IsDBNull(start)) return null;
            var snap = new PersonSnapshot
            {
                HasPcSnapshot = true,
                PcName = r.GetString(start),
                OsName = Col(r, start + 1),
                OsVersion = Col(r, start + 2),
                Architecture = Col(r, start + 3),
                RamTotal = Col(r, start + 4),
                RamDetails = Col(r, start + 5),
                Processor = Col(r, start + 6),
                Disks = Col(r, start + 7),
                Gpu = Col(r, start + 8),
                Monitors = Col(r, start + 9),
                Domain = Col(r, start + 10),
                UserName = Col(r, start + 11),
                IpAddresses = Col(r, start + 12),
                MacAddresses = Col(r, start + 13),
                Dhcp = Col(r, start + 14),
                VipNetNetworkId = Col(r, start + 15),
                VipNetNodeId = Col(r, start + 16),
                VipNetNodeName = Col(r, start + 17),
                VipNetVersion = Col(r, start + 18),
                SecretNetInstalled = Col(r, start + 19),
                SecretNetVersion = Col(r, start + 20),
                CryptoProInstalled = Col(r, start + 21),
                CryptoProVersion = Col(r, start + 22),
                ScanDate = Col(r, start + 23)
            };
            return snap;
        }

        private static string Col(SQLiteDataReader r, int i) => r.IsDBNull(i) ? "" : r.GetString(i);
    }
}