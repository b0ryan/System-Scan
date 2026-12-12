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
            if (headerFields.Count > 0 && headerFields[0].Length > 0 && headerFields[0][0] == '\uFEFF')
                headerFields[0] = headerFields[0].TrimStart('\uFEFF');

            if (headerFields.Count != InventoryCsvWriter.Headers.Length)
            {
                result.Errors.Add("Ожидается " + InventoryCsvWriter.Headers.Length + " столбцов, в файле: " + headerFields.Count);
                return result;
            }

            for (var i = 0; i < InventoryCsvWriter.Headers.Length; i++)
            {
                if (!string.Equals(headerFields[i].Trim(), InventoryCsvWriter.Headers[i], StringComparison.Ordinal))
                    result.Errors.Add("Столбец " + (i + 1) + ": ожидалось «" + InventoryCsvWriter.Headers[i] + "», в файле «" + headerFields[i] + "»");
            }
            if (result.Errors.Count > 0) return result;

            for (var lineIndex = 1; lineIndex < lines.Length; lineIndex++)
            {
                var line = lines[lineIndex];
                if (string.IsNullOrWhiteSpace(line)) continue;
                var fields = CsvRowParser.Parse(line);
                if (fields.Count != InventoryCsvWriter.Headers.Length)
                {
                    result.Errors.Add("Строка " + (lineIndex + 1) + ": неверное число полей (" + fields.Count + ").");
                    continue;
                }
                result.Records.Add(Map(fields));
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