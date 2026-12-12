using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using ComputerScan.Client.Models;

namespace ComputerScan.Client.Services
{
    public static class InventoryCsvWriter
    {
        public const int LegacyColumnCount = 31;
        public const int LegacyPrinterSnapshotColumnCount = 33;

        public static readonly string[] Headers =
        {
            "ФИО", "Кабинет", "Адрес отделения", "Состав АРМ",
            "Инв. № компьютера", "Инв. № монитора",
            "Инв. № принтера", "Модель печати", "Тип подключения",
            "Имя ПК", "Название ОС", "Версия ОС", "Разрядность", "Объем ОЗУ", "Тип и частота ОЗУ",
            "Домен / Группа", "Пользователь", "Процессор", "Накопители", "Видеокарта", "Мониторы Windows",
            "IP-адрес", "MAC-адрес", "DHCP",
            "Номер сети ViPNet", "Node ID ViPNet", "Node Name ViPNet", "Версия ViPNet", "Назначение ViPNet",
            "Secret Net", "Версия Secret Net", "КриптоПро CSP", "Версия КриптоПро CSP",
            "Дата сбора"
        };

        public static string BuildDataLine(InventoryRecord r)
        {
            return string.Join(";", ToValues(r).Select(Escape));
        }

        public static void AppendRow(string filePath, InventoryRecord r)
        {
            var dir = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            var line = BuildDataLine(r);
            var utf8Bom = new UTF8Encoding(true);
            if (!File.Exists(filePath))
            {
                var header = string.Join(";", Headers);
                File.WriteAllLines(filePath, new[] { header, line }, utf8Bom);
            }
            else
            {
                File.AppendAllText(filePath, line + "\r\n", utf8Bom);
            }
        }

        private static List<string> ToValues(InventoryRecord r)
        {
            return new List<string>
            {
                r.Fio, r.Kabinet, r.Address, r.ArmComposition,
                r.PcInventoryNumber, r.MonitorInventoryNumber,
                r.PrinterInventoryNumber, r.PrinterModel, r.PrinterConnection,
                r.PcName, r.OsName, r.OsVersion, r.Architecture, r.RamTotal, r.RamDetails,
                r.Domain, r.UserName, r.Processor, r.Disks, r.Gpu, r.Monitors,
                r.IpAddresses, r.MacAddresses, r.Dhcp,
                r.VipNetNetworkId, r.VipNetNodeId, r.VipNetNodeName, r.VipNetVersion, r.VipNetPurpose,
                r.SecretNetInstalled, r.SecretNetVersion, r.CryptoProInstalled, r.CryptoProVersion,
                r.ScanDate
            };
        }

        private static string Escape(string s)
        {
            if (string.IsNullOrEmpty(s)) return string.Empty;
            var clean = s.Replace("\r", " ").Replace("\n", " ");
            if (clean.Contains(";") || clean.Contains("\""))
                return "\"" + clean.Replace("\"", "\"\"") + "\"";
            return clean;
        }

        public static string SafeFileNameFromFio(string fio)
        {
            if (string.IsNullOrWhiteSpace(fio)) return "export";
            var sb = new StringBuilder();
            foreach (var ch in fio.Trim())
            {
                if (ch == ' ') sb.Append('_');
                else if (Path.GetInvalidFileNameChars().Length > 0 && ch.ToString().IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                    sb.Append('_');
                else sb.Append(ch);
            }
            return sb.ToString();
        }
    }
}