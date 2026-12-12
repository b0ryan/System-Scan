using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Management;
using System.Security.Principal;
using System.Windows.Forms;
using ComputerScan.Client.Models;
using Microsoft.Win32;

namespace ComputerScan.Client.Services
{
    /// <summary>
    /// Автосбор полей АРМ из WMI, реестра и каталога ViPNet Client.
    /// </summary>
    public static class SystemCollector
    {
        public static InventoryRecord Collect()
        {
            var r = new InventoryRecord
            {
                ScanDate = DateTime.Now.ToString("dd.MM.yyyy HH:mm"),
                PcName = Environment.MachineName,
                UserName = WindowsIdentity.GetCurrent().Name,
                Processor = ReadProcessorName(),
            };

            TryFillOs(r);
            TryFillRam(r);
            TryFillDomain(r);
            TryFillDisks(r);
            TryFillGpu(r);
            TryFillMonitors(r);
            TryFillScreenResolution(r);
            TryFillNetwork(r);
            TryFillVipNet(r);
            TryFillSecretNet(r);
            TryFillCryptoPro(r);

            return r;
        }

        private static string ReadProcessorName()
        {
            try
            {
                using (var key = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0"))
                {
                    return key?.GetValue("ProcessorNameString") as string ?? string.Empty;
                }
            }
            catch { return string.Empty; }
        }

        private static void TryFillOs(InventoryRecord r)
        {
            try
            {
                using (var s = new ManagementObjectSearcher("SELECT Caption, Version, OSArchitecture FROM Win32_OperatingSystem"))
                {
                    foreach (var o in s.Get())
                    {
                        r.OsName = o["Caption"]?.ToString() ?? string.Empty;
                        r.OsVersion = o["Version"]?.ToString() ?? string.Empty;
                        r.Architecture = o["OSArchitecture"]?.ToString() ?? string.Empty;
                    }
                }
            }
            catch { }
        }

        private static void TryFillRam(InventoryRecord r)
        {
            try
            {
                ulong total = 0;
                var parts = new List<string>();
                using (var s = new ManagementObjectSearcher("SELECT Capacity, Speed, SMBIOSMemoryType FROM Win32_PhysicalMemory"))
                {
                    foreach (var o in s.Get())
                    {
                        if (o["Capacity"] != null) total += Convert.ToUInt64(o["Capacity"]);
                        var capGb = o["Capacity"] != null ? Math.Round(Convert.ToUInt64(o["Capacity"]) / 1024.0 / 1024 / 1024, 0) + " ГБ" : "";
                        var spd = o["Speed"] != null ? o["Speed"] + " МГц" : "";
                        parts.Add((capGb + " " + spd).Trim());
                    }
                }
                r.RamTotal = total > 0 ? Math.Round(total / 1024.0 / 1024 / 1024, 0) + " ГБ" : string.Empty;
                r.RamDetails = string.Join(" + ", parts.Where(p => p.Length > 0));
            }
            catch { }
        }

        private static void TryFillDomain(InventoryRecord r)
        {
            try
            {
                using (var s = new ManagementObjectSearcher("SELECT Domain FROM Win32_ComputerSystem"))
                {
                    foreach (var o in s.Get())
                        r.Domain = o["Domain"]?.ToString() ?? string.Empty;
                }
            }
            catch { }
        }

        private static void TryFillDisks(InventoryRecord r)
        {
            try
            {
                var list = new List<string>();
                using (var s = new ManagementObjectSearcher("SELECT Model, Size FROM Win32_DiskDrive"))
                {
                    foreach (var o in s.Get())
                    {
                        var model = (o["Model"] ?? "Диск").ToString().Trim();
                        double gb = 0;
                        if (o["Size"] != null) gb = Math.Round(Convert.ToUInt64(o["Size"]) / 1024.0 / 1024 / 1024, 2);
                        list.Add(model + " (" + gb + " ГБ)");
                    }
                }
                r.Disks = string.Join(" / ", list);
            }
            catch { }
        }

        private static void TryFillGpu(InventoryRecord r)
        {
            try
            {
                var list = new List<string>();
                using (var s = new ManagementObjectSearcher("SELECT Name FROM Win32_VideoController"))
                {
                    foreach (var o in s.Get())
                    {
                        var name = o["Name"]?.ToString();
                        if (!string.IsNullOrWhiteSpace(name)) list.Add(name.Trim());
                    }
                }
                r.Gpu = string.Join(" / ", list);
            }
            catch { }
        }

        private static void TryFillMonitors(InventoryRecord r)
        {
            try
            {
                var list = new List<string>();
                using (var s = new ManagementObjectSearcher(@"root\wmi", "SELECT ManufacturerName, UserFriendlyName, SerialNumberID FROM WmiMonitorID"))
                {
                    foreach (var o in s.Get())
                    {
                        list.Add(DecodeEdid(o["ManufacturerName"]) + " " + DecodeEdid(o["UserFriendlyName"]) + " S/N:" + DecodeEdid(o["SerialNumberID"]));
                    }
                }
                if (list.Count == 0)
                {
                    using (var s2 = new ManagementObjectSearcher("SELECT Name FROM Win32_DesktopMonitor"))
                    {
                        foreach (var o in s2.Get())
                            if (o["Name"] != null) list.Add(o["Name"].ToString());
                    }
                }
                r.Monitors = string.Join(" / ", list);
            }
            catch { }
        }

        private static string DecodeEdid(object arr)
        {
            if (arr == null) return string.Empty;
            var bytes = arr as ushort[];
            if (bytes == null) return string.Empty;
            var chars = new List<char>();
            foreach (var b in bytes)
                if (b > 0) chars.Add((char)b);
            return new string(chars.ToArray()).Trim();
        }

        private static void TryFillScreenResolution(InventoryRecord r)
        {
            try
            {
                var parts = new List<string>();
                foreach (var s in Screen.AllScreens)
                {
                    var tag = s.Primary ? " [Осн.]" : "";
                    parts.Add(s.Bounds.Width + "x" + s.Bounds.Height + tag);
                }
                if (parts.Count > 0) r.ScreenResolution = string.Join(" / ", parts);
            }
            catch { }
        }

        private static void TryFillNetwork(InventoryRecord r)
        {
            try
            {
                var ips = new List<string>();
                var macs = new List<string>();
                var dhcps = new List<string>();
                using (var s = new ManagementObjectSearcher("SELECT IPAddress, MACAddress, DHCPEnabled FROM Win32_NetworkAdapterConfiguration WHERE IPEnabled = TRUE"))
                {
                    foreach (var o in s.Get())
                    {
                        var ipArr = o["IPAddress"] as string[];
                        if (ipArr != null)
                            foreach (var ip in ipArr)
                                if (ip != null && ip.Contains(".")) ips.Add(ip);
                        if (o["MACAddress"] != null) macs.Add(o["MACAddress"].ToString());
                        if (o["DHCPEnabled"] != null) dhcps.Add((bool)o["DHCPEnabled"] ? "Да" : "Нет");
                    }
                }
                r.IpAddresses = string.Join(" / ", ips);
                r.MacAddresses = string.Join(" / ", macs);
                r.Dhcp = string.Join(" / ", dhcps);
            }
            catch { }
        }

        private static void TryFillVipNet(InventoryRecord r)
        {
            r.VipNetNetworkId = "Не найдено";
            r.VipNetNodeId = "Не найдено";
            r.VipNetNodeName = "Не найдено";
            r.VipNetVersion = "Не найдено";

            var vipDir = @"C:\Program Files (x86)\InfoTeCS\ViPNet Client";
            if (!Directory.Exists(vipDir)) vipDir = @"C:\Program Files\InfoTeCS\ViPNet Client";
            if (!Directory.Exists(vipDir)) return;

            var exe = Path.Combine(vipDir, "Monitor.exe");
            if (!File.Exists(exe)) exe = Path.Combine(vipDir, "iplircmd.exe");
            if (File.Exists(exe))
            {
                var ver = FileVersionInfo.GetVersionInfo(exe);
                r.VipNetVersion = ver.ProductVersion ?? ver.FileVersion ?? "Не найдено";
            }

            foreach (var ini in EnumerateIplirIni(vipDir))
            {
                foreach (var line in File.ReadAllLines(ini, System.Text.Encoding.GetEncoding(1251)))
                {
                    var t = line.Trim();
                    if (t.StartsWith("netid=", StringComparison.OrdinalIgnoreCase) || t.StartsWith("network=", StringComparison.OrdinalIgnoreCase))
                    {
                        var val = t.Substring(t.IndexOf('=') + 1).Trim();
                        if (val.Length > 0) { r.VipNetNetworkId = val; break; }
                    }
                }
            }
        }

        private static IEnumerable<string> EnumerateIplirIni(string vipDir)
        {
            var list = new List<string>();
            var main = Path.Combine(vipDir, "iplir.ini");
            if (File.Exists(main)) list.Add(main);
            var pd = @"C:\ProgramData\InfoTeCS";
            if (Directory.Exists(pd))
            {
                foreach (var sub in Directory.GetDirectories(pd))
                {
                    var ini = Path.Combine(sub, "iplir.ini");
                    if (File.Exists(ini)) list.Add(ini);
                }
            }
            return list;
        }

        private static void TryFillSecretNet(InventoryRecord r)
        {
            var hit = FindUninstallDisplay("Secret", "Security Code");
            if (hit == null)
            {
                r.SecretNetInstalled = "Нет";
                r.SecretNetVersion = "Не найдено";
                return;
            }
            r.SecretNetInstalled = "Да";
            r.SecretNetVersion = hit.DisplayVersion ?? "Не найдено";
        }

        private static void TryFillCryptoPro(InventoryRecord r)
        {
            var hit = FindUninstallDisplay("Crypto Pro", "КриптоПро");
            if (hit == null)
            {
                try
                {
                    using (var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Crypto Pro\Settings")
                        ?? Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\Crypto Pro\Settings"))
                    {
                        if (k != null)
                        {
                            r.CryptoProInstalled = "Да";
                            r.CryptoProVersion = k.GetValue("ProductVersion") as string ?? "Не найдено";
                            return;
                        }
                    }
                }
                catch { }
                r.CryptoProInstalled = "Нет";
                r.CryptoProVersion = "Не найдено";
                return;
            }
            r.CryptoProInstalled = "Да";
            r.CryptoProVersion = hit.DisplayVersion ?? "Не найдено";
        }

        private sealed class UninstallHit { public string DisplayVersion; }

        private static UninstallHit FindUninstallDisplay(params string[] needles)
        {
            foreach (var hive in new[] { Registry.LocalMachine })
            {
                foreach (var path in new[]
                {
                    @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall",
                    @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall"
                })
                {
                    try
                    {
                        using (var root = hive.OpenSubKey(path))
                        {
                            if (root == null) continue;
                            foreach (var subName in root.GetSubKeyNames())
                            {
                                using (var sub = root.OpenSubKey(subName))
                                {
                                    var disp = sub?.GetValue("DisplayName") as string;
                                    if (disp == null) continue;
                                    if (needles.Any(n => disp.IndexOf(n, StringComparison.OrdinalIgnoreCase) >= 0))
                                    {
                                        return new UninstallHit
                                        {
                                            DisplayVersion = sub.GetValue("DisplayVersion") as string
                                                ?? sub.GetValue("DisplayVersionString") as string
                                        };
                                    }
                                }
                            }
                        }
                    }
                    catch { }
                }
            }
            return null;
        }
    }
}