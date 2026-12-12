using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using ComputerScan.Client.Models;
using ComputerScan.Client.Services;

namespace ComputerScan.Admin.Services
{
    public sealed class CsvInventoryReadResult
    {
        public List<InventoryRecord> Records { get; set; } = new List<InventoryRecord>();
        public List<string> Errors { get; set; } = new List<string>();
    }

    public static class CsvInventoryReader
    {
        public static CsvInventoryReadResult Read(string filePath)
        {
            var result = new CsvInventoryReadResult();
            var lines = File.ReadAllLines(filePath, Encoding.UTF8);
            if (lines.Length == 0)
            {
                result.Errors.Add("Файл пуст.");
                return result;
            }

            var headerFields = CsvRowParser.Parse(lines[0]);
            if (headerFields.Count > 0 && headerFields.Count > 0 && headerFields[0].Length > 0 &&
                headerFields[0][0] == '\uFEFF')
                headerFields[0] = headerFields[0].TrimStart('\uFEFF');

            var kind = DetectKind(headerFields);
            if (kind == CsvKind.Unknown)
            {
                result.Errors.Add("Ожидается " + InventoryCsvWriter.Headers.Length +
                                  " столбцов (или 33/31 устаревших), в файле: " + headerFields.Count);
                return result;
            }

            ValidateHeader(headerFields, kind, result);
            if (result.Errors.Count > 0) return result;

            for (var lineIndex = 1; lineIndex < lines.Length; lineIndex++)
            {
                var line = lines[lineIndex];
                if (string.IsNullOrWhiteSpace(line)) continue;
                var fields = CsvRowParser.Parse(line);
                if (fields.Count != headerFields.Count)
                {
                    result.Errors.Add("Строка " + (lineIndex + 1) + ": неверное число полей (" + fields.Count + ").");
                    continue;
                }
                result.Records.Add(kind == CsvKind.Current
                    ? Map(fields)
                    : kind == CsvKind.LegacySnapshot
                        ? MapLegacySnapshot(fields)
                        : MapLegacy(fields));
            }

            return result;
        }

        private static InventoryRecord Map(List<string> f)
        {
            var i = 0;
            return new InventoryRecord
            {
                Fio = f[i++],
                Kabinet = f[i++],
                Address = f[i++],
                ArmComposition = f[i++],
                PcInventoryNumber = f[i++],
                MonitorInventoryNumber = f[i++],
                PrinterInventoryNumber = f[i++],
                PrinterModel = f[i++],
                PrinterConnection = f[i++],
                PcName = f[i++],
                OsName = f[i++],
                OsVersion = f[i++],
                Architecture = f[i++],
                RamTotal = f[i++],
                RamDetails = f[i++],
                Domain = f[i++],
                UserName = f[i++],
                Processor = f[i++],
                Disks = f[i++],
                Gpu = f[i++],
                Monitors = f[i++],
                IpAddresses = f[i++],
                MacAddresses = f[i++],
                Dhcp = f[i++],
                VipNetNetworkId = f[i++],
                VipNetNodeId = f[i++],
                VipNetNodeName = f[i++],
                VipNetVersion = f[i++],
                VipNetPurpose = f[i++],
                SecretNetInstalled = f[i++],
                SecretNetVersion = f[i++],
                CryptoProInstalled = f[i++],
                CryptoProVersion = f[i++],
                ScanDate = f[i]
            };
        }

        private enum CsvKind { Unknown, Current, Legacy31, LegacySnapshot }

        private static CsvKind DetectKind(List<string> header)
        {
            if (header.Count == InventoryCsvWriter.Headers.Length) return CsvKind.Current;
            if (header.Count == InventoryCsvWriter.LegacyPrinterSnapshotColumnCount &&
                header.Count > 7 &&
                string.Equals(header[7].Trim(), "Принтер (снимок)", StringComparison.Ordinal))
                return CsvKind.LegacySnapshot;
            if (header.Count == InventoryCsvWriter.LegacyColumnCount) return CsvKind.Legacy31;
            return CsvKind.Unknown;
        }

        private static void ValidateHeader(List<string> header, CsvKind kind, CsvInventoryReadResult result)
        {
            if (kind == CsvKind.Current)
            {
                for (var i = 0; i < InventoryCsvWriter.Headers.Length; i++)
                    Expect(header, i, InventoryCsvWriter.Headers[i], result);
                return;
            }

            if (kind == CsvKind.Legacy31)
            {
                for (var i = 0; i < 6; i++)
                    Expect(header, i, InventoryCsvWriter.Headers[i], result);
                for (var i = 6; i < header.Count; i++)
                    Expect(header, i, InventoryCsvWriter.Headers[i + 3], result);
                return;
            }

            for (var i = 0; i < 7; i++)
                Expect(header, i, InventoryCsvWriter.Headers[i], result);
            Expect(header, 7, "Принтер (снимок)", result);
            for (var i = 8; i < header.Count; i++)
                Expect(header, i, InventoryCsvWriter.Headers[i + 1], result);
        }

        private static void Expect(List<string> header, int index, string expected, CsvInventoryReadResult result)
        {
            if (index >= header.Count) return;
            if (!string.Equals(header[index].Trim(), expected, StringComparison.Ordinal))
                result.Errors.Add("Столбец " + (index + 1) + ": ожидалось «" + expected + "», в файле «" + header[index] + "»");
        }

        private static InventoryRecord MapLegacySnapshot(List<string> f)
        {
            var i = 0;
            return new InventoryRecord
            {
                Fio = f[i++],
                Kabinet = f[i++],
                Address = f[i++],
                ArmComposition = f[i++],
                PcInventoryNumber = f[i++],
                MonitorInventoryNumber = f[i++],
                PrinterInventoryNumber = f[i++],
                PrinterSnapshot = f[i++],
                PcName = f[i++],
                OsName = f[i++],
                OsVersion = f[i++],
                Architecture = f[i++],
                RamTotal = f[i++],
                RamDetails = f[i++],
                Domain = f[i++],
                UserName = f[i++],
                Processor = f[i++],
                Disks = f[i++],
                Gpu = f[i++],
                Monitors = f[i++],
                IpAddresses = f[i++],
                MacAddresses = f[i++],
                Dhcp = f[i++],
                VipNetNetworkId = f[i++],
                VipNetNodeId = f[i++],
                VipNetNodeName = f[i++],
                VipNetVersion = f[i++],
                VipNetPurpose = f[i++],
                SecretNetInstalled = f[i++],
                SecretNetVersion = f[i++],
                CryptoProInstalled = f[i++],
                CryptoProVersion = f[i++],
                ScanDate = f[i]
            };
        }

        private static InventoryRecord MapLegacy(List<string> f)
        {
            var i = 0;
            return new InventoryRecord
            {
                Fio = f[i++],
                Kabinet = f[i++],
                Address = f[i++],
                ArmComposition = f[i++],
                PcInventoryNumber = f[i++],
                MonitorInventoryNumber = f[i++],
                PcName = f[i++],
                OsName = f[i++],
                OsVersion = f[i++],
                Architecture = f[i++],
                RamTotal = f[i++],
                RamDetails = f[i++],
                Domain = f[i++],
                UserName = f[i++],
                Processor = f[i++],
                Disks = f[i++],
                Gpu = f[i++],
                Monitors = f[i++],
                IpAddresses = f[i++],
                MacAddresses = f[i++],
                Dhcp = f[i++],
                VipNetNetworkId = f[i++],
                VipNetNodeId = f[i++],
                VipNetNodeName = f[i++],
                VipNetVersion = f[i++],
                VipNetPurpose = f[i++],
                SecretNetInstalled = f[i++],
                SecretNetVersion = f[i++],
                CryptoProInstalled = f[i++],
                CryptoProVersion = f[i++],
                ScanDate = f[i]
            };
        }
    }
}