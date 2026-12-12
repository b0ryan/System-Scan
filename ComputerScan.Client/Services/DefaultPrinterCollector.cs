using System;
using System.Collections.Generic;
using System.Drawing.Printing;
using System.Management;
using System.Text.RegularExpressions;

namespace ComputerScan.Client.Services
{
    public sealed class DefaultPrinterSnapshot
    {
        public bool SkipAsShared { get; set; }
        public string SkipReason { get; set; }
        public string DisplayName { get; set; }
        public string DriverName { get; set; }
        public string PortName { get; set; }
        public bool IsNetworkNotUsb { get; set; }
        public bool IsMfp { get; set; }

        public string ModelLabel => FormatModelLabel(DisplayName, DriverName);

        public string ConnectionLabel => IsNetworkNotUsb ? "Сеть" : "USB";

        public string EquipmentTypeName => IsMfp ? "МФУ" : "Принтер";

        private static string FormatModelLabel(string queueName, string driverName)
        {
            var name = (queueName ?? "").Trim();
            var driver = (driverName ?? "").Trim();
            if (name.Length > 0)
            {
                if (driver.Length == 0 || IsGenericDriverName(driver) ||
                    !driver.Equals(name, StringComparison.OrdinalIgnoreCase))
                    return name;
            }

            return driver.Length > 0 ? driver : name;
        }

        private static bool IsGenericDriverName(string driver)
        {
            if (string.IsNullOrWhiteSpace(driver)) return true;
            var d = driver.ToLowerInvariant();
            if (d.IndexOf("ipp class", StringComparison.Ordinal) >= 0) return true;
            if (d.IndexOf("print to pdf", StringComparison.Ordinal) >= 0) return true;
            if (d.IndexOf("xps document", StringComparison.Ordinal) >= 0) return true;
            if (d.IndexOf("onenote", StringComparison.Ordinal) >= 0) return true;
            if (d.IndexOf("generic / text", StringComparison.Ordinal) >= 0) return true;
            if (d.IndexOf("fax", StringComparison.Ordinal) >= 0 && d.IndexOf("microsoft", StringComparison.Ordinal) >= 0)
                return true;
            return false;
        }
    }

    public static class DefaultPrinterCollector
    {
        public static DefaultPrinterSnapshot Collect()
        {
            try
            {
                var fromSettings = CollectFromPrinterSettings();
                if (fromSettings != null) return fromSettings;
                return CollectFromWmiDefaultFlag();
            }
            catch
            {
                return null;
            }
        }

        /// <summary>Как в параметрах Windows — очередь печати пользователя по умолчанию.</summary>
        private static DefaultPrinterSnapshot CollectFromPrinterSettings()
        {
            string name;
            try
            {
                name = new PrinterSettings().PrinterName;
            }
            catch
            {
                return null;
            }

            if (string.IsNullOrWhiteSpace(name)) return null;
            using (var searcher = new ManagementObjectSearcher(
                       "SELECT Name, PortName, DriverName, Network, Local FROM Win32_Printer WHERE Name=" +
                       QuoteWmi(name)))
            {
                foreach (ManagementObject o in searcher.Get())
                {
                    return BuildSnapshot(
                        o["Name"]?.ToString(),
                        o["PortName"]?.ToString(),
                        o["DriverName"]?.ToString(),
                        o["Network"] as bool?);
                }
            }

            return BuildSnapshot(name, "", name, null);
        }

        private static DefaultPrinterSnapshot CollectFromWmiDefaultFlag()
        {
            using (var searcher = new ManagementObjectSearcher(
                       "SELECT Name, PortName, DriverName, Network, Local FROM Win32_Printer WHERE Default=TRUE"))
            {
                foreach (ManagementObject o in searcher.Get())
                {
                    return BuildSnapshot(
                        o["Name"]?.ToString(),
                        o["PortName"]?.ToString(),
                        o["DriverName"]?.ToString(),
                        o["Network"] as bool?);
                }
            }

            return null;
        }

        private static DefaultPrinterSnapshot BuildSnapshot(string name, string port, string driver, bool? networkFlag)
        {
            name = (name ?? "").Trim();
            port = (port ?? "").Trim();
            driver = (driver ?? "").Trim();

            if (IsSharedAccessConnection(name, port))
            {
                return new DefaultPrinterSnapshot
                {
                    SkipAsShared = true,
                    SkipReason = "Принтер по умолчанию подключён через общий доступ (" + Shorten(name, port) +
                                 ") — в состав АРМ не заносится."
                };
            }

            return new DefaultPrinterSnapshot
            {
                DisplayName = name,
                DriverName = driver,
                PortName = port,
                IsNetworkNotUsb = IsNetworkNotUsb(port, networkFlag),
                IsMfp = LooksLikeMfp(name, driver)
            };
        }

        private static bool LooksLikeMfp(string queueName, string driver)
        {
            var blob = ((queueName ?? "") + " " + (driver ?? "")).ToLowerInvariant();
            if (blob.IndexOf("мфу", StringComparison.Ordinal) >= 0) return true;
            if (blob.IndexOf("mfp", StringComparison.Ordinal) >= 0) return true;
            if (blob.IndexOf("all-in-one", StringComparison.Ordinal) >= 0) return true;
            if (blob.IndexOf("multifunction", StringComparison.Ordinal) >= 0) return true;
            return HasMatchingScanner(queueName);
        }

        /// <summary>Очередь печати и устройство класса Image с тем же модельным кодом (например M6500W).</summary>
        private static bool HasMatchingScanner(string queueName)
        {
            var token = ModelToken(queueName);
            if (token.Length < 4) return false;
            foreach (var device in ListImageDeviceNames())
            {
                var other = ModelToken(device);
                if (other.Length >= 4 &&
                    (string.Equals(token, other, StringComparison.OrdinalIgnoreCase) ||
                     device.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0))
                    return true;
            }

            return false;
        }

        private static string ModelToken(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return "";
            string best = "";
            foreach (Match m in Regex.Matches(text, @"[A-Za-z]*\d[A-Za-z0-9]{2,}"))
            {
                if (m.Value.Length > best.Length)
                    best = m.Value;
            }

            return best;
        }

        private static List<string> ListImageDeviceNames()
        {
            var list = new List<string>();
            try
            {
                using (var searcher = new ManagementObjectSearcher(
                           "SELECT Name FROM Win32_PnPEntity WHERE PNPClass='Image' OR PNPClass='WPD'"))
                {
                    foreach (ManagementObject o in searcher.Get())
                    {
                        var n = o["Name"]?.ToString();
                        if (!string.IsNullOrWhiteSpace(n)) list.Add(n);
                    }
                }
            }
            catch { }

            return list;
        }

        /// <summary>Подключение к принтеру на другом ПК (\\сервер\имя), не локальный и не прямой IP.</summary>
        private static bool IsSharedAccessConnection(string name, string port)
        {
            if (name.StartsWith(@"\\", StringComparison.Ordinal)) return true;
            if (port.StartsWith(@"\\", StringComparison.Ordinal)) return true;
            return false;
        }

        private static bool IsNetworkNotUsb(string port, bool? networkFlag)
        {
            if (string.IsNullOrWhiteSpace(port)) return networkFlag == true;

            if (port.StartsWith("USB", StringComparison.OrdinalIgnoreCase)) return false;
            if (port.StartsWith("DOT4", StringComparison.OrdinalIgnoreCase)) return false;
            if (port.StartsWith("LPT", StringComparison.OrdinalIgnoreCase)) return false;
            if (port.StartsWith("COM", StringComparison.OrdinalIgnoreCase)) return false;
            if (port.StartsWith("PORTPROMPT:", StringComparison.OrdinalIgnoreCase)) return false;
            if (port.StartsWith("FILE:", StringComparison.OrdinalIgnoreCase)) return false;

            if (port.StartsWith("IP_", StringComparison.OrdinalIgnoreCase)) return true;
            if (port.StartsWith("LAN", StringComparison.OrdinalIgnoreCase)) return true;
            if (port.IndexOf("WSD", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (port.IndexOf("TCP", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (networkFlag == true) return true;
            return false;
        }

        private static string Shorten(string name, string port)
        {
            var s = !string.IsNullOrWhiteSpace(name) ? name : port;
            return s.Length <= 64 ? s : s.Substring(0, 61) + "...";
        }

        private static string QuoteWmi(string value) =>
            "'" + (value ?? "").Replace("\\", "\\\\").Replace("'", "''") + "'";
    }
}