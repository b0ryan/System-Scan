using System;
using System.Text;
using System.Text.RegularExpressions;

namespace ComputerScan.Admin.Services
{
    public static class ReportCharacteristicFormatter
    {
        public static bool IsComputer(string type) =>
            type != null && type.IndexOf("компьютер", StringComparison.CurrentCultureIgnoreCase) >= 0;

        public static bool IsMonitor(string type) =>
            type != null && type.IndexOf("монитор", StringComparison.CurrentCultureIgnoreCase) >= 0;

        public static bool IsPrinter(string type) => IsPrintDevice(type);

        public static bool IsPrintDevice(string type)
        {
            if (string.IsNullOrEmpty(type)) return false;
            if (type.IndexOf("мфу", StringComparison.CurrentCultureIgnoreCase) >= 0) return true;
            return type.IndexOf("принтер", StringComparison.CurrentCultureIgnoreCase) >= 0;
        }

        public static string BuildPrintSnapshot(string model, string connection, string legacySnapshot)
        {
            if (!string.IsNullOrWhiteSpace(model) || !string.IsNullOrWhiteSpace(connection))
            {
                var sb = new StringBuilder();
                if (!string.IsNullOrWhiteSpace(model))
                    sb.Append("Модель: ").AppendLine(model.Trim());
                if (!string.IsNullOrWhiteSpace(connection))
                    sb.Append("Подключение: ").Append(connection.Trim());
                return sb.ToString().Trim();
            }

            return (legacySnapshot ?? "").Trim();
        }

        public static string BuildPrinterDetails(string equipModel, string snapshotDetail)
        {
            var snap = (snapshotDetail ?? "").Trim();
            if (snap.Length > 0) return snap;
            return BuildOtherEquipmentDetails(equipModel);
        }

        public static void ParseMonitor(string equipModel, string snapshotMonitors, out string sn, out string model,
            out string resolution)
        {
            sn = "";
            model = (equipModel ?? "").Trim();
            resolution = "";

            var src = model;
            if (string.IsNullOrEmpty(src) && !string.IsNullOrEmpty(snapshotMonitors))
                src = snapshotMonitors.Trim();

            var mSn = Regex.Match(src, @"S/N[:\s]*([^\s/|]+)", RegexOptions.IgnoreCase);
            if (mSn.Success)
            {
                sn = mSn.Groups[1].Value.Trim();
                model = src.Substring(0, mSn.Index).Trim().TrimEnd('|', ' ', '-');
            }

            if (!string.IsNullOrEmpty(snapshotMonitors))
            {
                var idx = snapshotMonitors.LastIndexOf(" / ", StringComparison.Ordinal);
                if (idx >= 0)
                {
                    resolution = snapshotMonitors.Substring(idx + 3).Trim();
                    if (string.IsNullOrWhiteSpace(model))
                        model = snapshotMonitors.Substring(0, idx).Trim();
                }
                else if (string.IsNullOrWhiteSpace(model))
                    model = snapshotMonitors.Trim();
            }

            if (string.IsNullOrWhiteSpace(model) && !string.IsNullOrWhiteSpace(equipModel))
                model = equipModel.Trim();
        }

        public static string BuildMonitorDetails(string sn, string model, string resolution)
        {
            var sb = new StringBuilder();
            Line(sb, "S/N", sn);
            Line(sb, "Модель", model);
            Line(sb, "Разрешение", resolution);
            return sb.ToString().TrimEnd();
        }

        /// <summary>Железо и ОС (для строки «Компьютер» в отчёте по сотруднику).</summary>
        public static string BuildComputerHardwareOnly(PersonSnapshot s)
        {
            if (s == null || !s.HasPcSnapshot) return "";
            var sb = new StringBuilder();
            Line(sb, "ОС", Join(s.OsName, s.OsVersion, s.Architecture));
            Line(sb, "ОЗУ", Join(s.RamTotal, s.RamDetails));
            Line(sb, "Процессор", s.Processor);
            Line(sb, "Накопители", s.Disks);
            Line(sb, "Видеокарта", s.Gpu);
            Line(sb, "MAC-адрес", s.MacAddresses);
            return sb.ToString().TrimEnd();
        }

        /// <summary>Железо, сеть и ПО (для строки «Компьютер» в реестре всей техники).</summary>
        public static string BuildComputerAndSoftware(PersonSnapshot s, string vipNetPurpose)
        {
            if (s == null || !s.HasPcSnapshot)
                return string.IsNullOrWhiteSpace(vipNetPurpose) ? "" : "Назначение ViPNet: " + vipNetPurpose.Trim();

            var sb = new StringBuilder();
            var hw = BuildComputerHardwareOnly(s);
            if (!string.IsNullOrWhiteSpace(hw))
                sb.Append(hw);

            Line(sb, "Имя ПК", s.PcName);
            Line(sb, "Домен / Группа", s.Domain);
            Line(sb, "Пользователь", s.UserName);
            Line(sb, "IP-адрес", s.IpAddresses);
            Line(sb, "DHCP", s.Dhcp);
            Line(sb, "Назначение ViPNet", vipNetPurpose);
            Line(sb, "Номер сети ViPNet", s.VipNetNetworkId);
            Line(sb, "Node ID ViPNet", s.VipNetNodeId);
            Line(sb, "Node Name ViPNet", s.VipNetNodeName);
            Line(sb, "Версия ViPNet", s.VipNetVersion);
            Line(sb, "Secret Net", Join(s.SecretNetInstalled, s.SecretNetVersion));
            Line(sb, "КриптоПро CSP", Join(s.CryptoProInstalled, s.CryptoProVersion));
            return sb.ToString().TrimEnd();
        }

        public static string BuildOtherEquipmentDetails(string model)
        {
            var sb = new StringBuilder();
            Line(sb, "Модель", model);
            return sb.ToString().TrimEnd();
        }

        /// <summary>Краткая модель для списка техники (без S/N, разрешения и прочих характеристик).</summary>
        public static string CatalogDisplayModel(string type, string equipModel, string equipmentSnapshotDetail)
        {
            if (IsComputer(type)) return "";
            if (IsMonitor(type))
            {
                ParseMonitor(equipModel, equipmentSnapshotDetail, out _, out var model, out _);
                return (model ?? "").Trim();
            }

            return (equipModel ?? "").Trim();
        }

        public static string AppendLine(string text, string line)
        {
            if (string.IsNullOrWhiteSpace(line)) return text ?? "";
            if (string.IsNullOrWhiteSpace(text)) return line;
            return text + Environment.NewLine + line;
        }

        private static void Line(StringBuilder sb, string label, string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return;
            if (sb.Length > 0) sb.AppendLine();
            sb.Append(label).Append(": ").Append(value.Trim());
        }

        private static string Join(string a, string b) =>
            string.IsNullOrWhiteSpace(a) ? (b ?? "").Trim() : string.IsNullOrWhiteSpace(b) ? a.Trim() : a.Trim() + "; " + b.Trim();

        private static string Join(string a, string b, string c)
        {
            var p = Join(a, b);
            return string.IsNullOrWhiteSpace(c) ? p : string.IsNullOrWhiteSpace(p) ? c.Trim() : p + "; " + c.Trim();
        }
    }
}