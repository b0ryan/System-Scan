using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Management;
using System.Net;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;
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

            var hit = FindUninstallDisplay(
                name => name.IndexOf("ViPNet Client", StringComparison.OrdinalIgnoreCase) >= 0,
                name => string.Equals(name.Trim(), "ViPNet Client", StringComparison.OrdinalIgnoreCase) ? 100 : 50);
            if (hit != null && !string.IsNullOrWhiteSpace(hit.DisplayVersion))
                r.VipNetVersion = hit.DisplayVersion;

            var vipDirs = new List<string>();
            if (hit != null && !string.IsNullOrWhiteSpace(hit.InstallLocation))
            {
                vipDirs.Add(Path.Combine(hit.InstallLocation, "ViPNet Client"));
                vipDirs.Add(hit.InstallLocation);
            }
            vipDirs.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), @"InfoTeCS\ViPNet Client"));
            vipDirs.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"InfoTeCS\ViPNet Client"));

            var vipDir = vipDirs.FirstOrDefault(Directory.Exists);
            if (!string.IsNullOrWhiteSpace(vipDir))
            {
                var exe = Path.Combine(vipDir, "Monitor.exe");
                if (!File.Exists(exe)) exe = Path.Combine(vipDir, "iplircmd.exe");
                if (r.VipNetVersion == "Не найдено" && File.Exists(exe))
                {
                    var ver = FileVersionInfo.GetVersionInfo(exe);
                    r.VipNetVersion = ver.ProductVersion ?? ver.FileVersion ?? "Не найдено";
                }

                TryFillVipNetFromSessionLog(vipDir, r);
                if (IsUnavailableVipNetValue(r.VipNetNodeId) || IsUnavailableVipNetValue(r.VipNetNodeName))
                    TryFillVipNetFromCommandLine(vipDir, r);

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

            if (r.VipNetNetworkId == "Не найдено")
                r.VipNetNetworkId = ReadVipNetNetworkIdFromDataDirectory();
        }

        private static void TryFillVipNetFromSessionLog(string vipDir, InventoryRecord r)
        {
            var sessionDir = Path.Combine(vipDir, "log", "data", "ses");
            if (!Directory.Exists(sessionDir)) return;

            FileInfo latestLog;
            string content;
            try
            {
                latestLog = Directory.GetFiles(sessionDir, "ses-*.log")
                    .Select(path => new FileInfo(path))
                    .OrderByDescending(file => file.LastWriteTimeUtc)
                    .FirstOrDefault();
                if (latestLog == null) return;

                content = File.ReadAllText(latestLog.FullName, new UTF8Encoding(false));
                if (content.IndexOf('\uFFFD') >= 0)
                    content = File.ReadAllText(latestLog.FullName, Encoding.GetEncoding(1251));
            }
            catch (IOException) { return; }
            catch (UnauthorizedAccessException) { return; }
            catch (System.Security.SecurityException) { return; }

            var nodeId = GetLastSessionTag(content, "ses-user-id");
            var nodeName = GetLastSessionTag(content, "ses-user-name");
            if (string.IsNullOrWhiteSpace(nodeId))
                nodeId = GetLastSessionTag(content, "ses-ws-id");
            if (string.IsNullOrWhiteSpace(nodeName))
                nodeName = GetLastSessionTag(content, "ses-ws-name");

            if (IsUnavailableVipNetValue(r.VipNetNodeId) && !string.IsNullOrWhiteSpace(nodeId))
                r.VipNetNodeId = nodeId;
            if (IsUnavailableVipNetValue(r.VipNetNodeName) && !string.IsNullOrWhiteSpace(nodeName))
                r.VipNetNodeName = nodeName;
        }

        private static string GetLastSessionTag(string content, string tagName)
        {
            var pattern = "<" + Regex.Escape(tagName) + ">(.*?)</" + Regex.Escape(tagName) + ">";
            var matches = Regex.Matches(content, pattern, RegexOptions.IgnoreCase | RegexOptions.Singleline);
            if (matches.Count == 0) return string.Empty;
            return WebUtility.HtmlDecode(matches[matches.Count - 1].Groups[1].Value).Trim();
        }

        private static void TryFillVipNetFromCommandLine(string vipDir, InventoryRecord r)
        {
            var exe = Path.Combine(vipDir, "iplircmd.exe");
            if (!File.Exists(exe)) return;

            try
            {
                using (var process = new Process())
                {
                    process.StartInfo = new ProcessStartInfo
                    {
                        FileName = exe,
                        Arguments = "-I",
                        WorkingDirectory = vipDir,
                        UseShellExecute = false,
                        CreateNoWindow = true,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        StandardOutputEncoding = Encoding.GetEncoding(1251),
                        StandardErrorEncoding = Encoding.GetEncoding(1251)
                    };
                    if (!process.Start()) return;

                    var outputTask = process.StandardOutput.ReadToEndAsync();
                    var errorTask = process.StandardError.ReadToEndAsync();
                    if (!process.WaitForExit(5000))
                    {
                        process.Kill();
                        process.WaitForExit();
                        return;
                    }

                    var output = outputTask.GetAwaiter().GetResult();
                    errorTask.GetAwaiter().GetResult();
                    var node = Regex.Match(output, @"(?im)^\s*Node:\s*(\S+)\s+(.+?)\s*$");
                    if (!node.Success) return;

                    var nodeId = node.Groups[1].Value.Trim();
                    var nodeName = node.Groups[2].Value.Trim();
                    if (nodeId.Length == 7 && nodeId.All(char.IsDigit))
                        nodeId = "0" + nodeId;

                    if (IsUnavailableVipNetValue(r.VipNetNodeId)) r.VipNetNodeId = nodeId;
                    if (IsUnavailableVipNetValue(r.VipNetNodeName)) r.VipNetNodeName = nodeName;
                }
            }
            catch (System.ComponentModel.Win32Exception) { }
            catch (InvalidOperationException) { }
            catch (System.Security.SecurityException) { }
            catch (UnauthorizedAccessException) { }
            catch (IOException) { }
        }

        private static bool IsUnavailableVipNetValue(string value)
        {
            return string.IsNullOrWhiteSpace(value)
                || string.Equals(value, "Не найдено", StringComparison.OrdinalIgnoreCase);
        }

        private static IEnumerable<string> EnumerateIplirIni(string vipDir)
        {
            var list = new List<string>();
            var main = Path.Combine(vipDir, "iplir.ini");
            if (File.Exists(main)) list.Add(main);
            var pd = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "InfoTeCS");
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
            var hit = FindUninstallDisplay(
                name => name.IndexOf("Secret Net", StringComparison.OrdinalIgnoreCase) >= 0
                    || name.IndexOf("Security Code", StringComparison.OrdinalIgnoreCase) >= 0,
                name => string.Equals(name.Trim(), "Secret Net Studio", StringComparison.OrdinalIgnoreCase) ? 100 : 50);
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
            var hit = FindUninstallDisplay(IsCryptoProCspDisplayName, GetCryptoProDisplayPriority);
            if (hit == null)
            {
                try
                {
                    foreach (var view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
                    {
                        using (var baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view))
                        using (var k = baseKey.OpenSubKey(@"SOFTWARE\Crypto Pro\Settings"))
                        {
                            if (k == null) continue;
                            r.CryptoProInstalled = "Да";
                            r.CryptoProVersion = k.GetValue("ProductVersion") as string ?? "Не найдено";
                            return;
                        }
                    }
                }
                catch (ArgumentException) { }
                catch (System.Security.SecurityException) { }
                catch (UnauthorizedAccessException) { }
                catch (IOException) { }
                r.CryptoProInstalled = "Нет";
                r.CryptoProVersion = "Не найдено";
                return;
            }
            r.CryptoProInstalled = "Да";
            r.CryptoProVersion = hit.DisplayVersion ?? "Не найдено";
        }

        private static bool IsCryptoProCspDisplayName(string name)
        {
            return name.IndexOf("КриптоПро CSP", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("CryptoPro CSP", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("Crypto Pro CSP", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("Crypto-Pro CSP", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static int GetCryptoProDisplayPriority(string name)
        {
            return string.Equals(name.Trim(), "КриптоПро CSP", StringComparison.OrdinalIgnoreCase)
                || string.Equals(name.Trim(), "CryptoPro CSP", StringComparison.OrdinalIgnoreCase)
                || string.Equals(name.Trim(), "Crypto Pro CSP", StringComparison.OrdinalIgnoreCase)
                || string.Equals(name.Trim(), "Crypto-Pro CSP", StringComparison.OrdinalIgnoreCase)
                ? 100
                : 50;
        }

        private static string ReadVipNetNetworkIdFromDataDirectory()
        {
            var infoTecsDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "InfoTeCS");
            if (!Directory.Exists(infoTecsDir)) return "Не найдено";

            try
            {
                var networkIds = Directory.GetDirectories(infoTecsDir)
                    .Select(Path.GetFileName)
                    .Where(name => !string.IsNullOrWhiteSpace(name) && name.All(char.IsDigit))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();
                return networkIds.Count == 1 ? networkIds[0] : "Не найдено";
            }
            catch (IOException) { return "Не найдено"; }
            catch (UnauthorizedAccessException) { return "Не найдено"; }
            catch (System.Security.SecurityException) { return "Не найдено"; }
        }

        private sealed class UninstallHit
        {
            public string DisplayVersion;
            public string DisplayName;
            public string InstallLocation;
        }

        private static UninstallHit FindUninstallDisplay(Func<string, bool> matches, Func<string, int> priority)
        {
            var hits = new List<UninstallHit>();
            foreach (var hive in new[] { RegistryHive.LocalMachine, RegistryHive.CurrentUser })
            {
                foreach (var view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
                {
                    try
                    {
                        using (var baseKey = RegistryKey.OpenBaseKey(hive, view))
                        using (var root = baseKey.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall"))
                        {
                            if (root == null) continue;
                            foreach (var subName in root.GetSubKeyNames())
                            {
                                using (var sub = root.OpenSubKey(subName))
                                {
                                    var displayName = sub?.GetValue("DisplayName") as string;
                                    if (string.IsNullOrWhiteSpace(displayName) || !matches(displayName)) continue;
                                    hits.Add(new UninstallHit
                                    {
                                        DisplayName = displayName,
                                        DisplayVersion = sub.GetValue("DisplayVersion") as string
                                            ?? sub.GetValue("DisplayVersionString") as string,
                                        InstallLocation = sub.GetValue("InstallLocation") as string
                                    });
                                }
                            }
                        }
                    }
                    catch (ArgumentException) { }
                    catch (System.Security.SecurityException) { }
                    catch (UnauthorizedAccessException) { }
                    catch (IOException) { }
                }
            }

            return hits
                .OrderByDescending(hit => priority(hit.DisplayName))
                .ThenByDescending(hit => !string.IsNullOrWhiteSpace(hit.DisplayVersion))
                .FirstOrDefault();
        }
    }
}