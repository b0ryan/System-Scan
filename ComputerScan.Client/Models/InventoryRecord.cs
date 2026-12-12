namespace ComputerScan.Client.Models
{
    public sealed class InventoryRecord
    {
        public string Fio { get; set; }
        public string Kabinet { get; set; }
        public string Address { get; set; }
        public string ArmComposition { get; set; }
        /// <summary>Дублирует инв. № строки «Компьютер» из состава АРМ (для CSV).</summary>
        public string PcInventoryNumber { get; set; }
        /// <summary>Дублирует инв. № строки «Монитор» из состава АРМ (для CSV).</summary>
        public string MonitorInventoryNumber { get; set; }
        /// <summary>Инв. № строки «Принтер» или «МФУ».</summary>
        public string PrinterInventoryNumber { get; set; }
        public string PrinterModel { get; set; }
        public string PrinterConnection { get; set; }
        /// <summary>Устаревший общий снимок (CSV из 33 столбцов).</summary>
        public string PrinterSnapshot { get; set; }

        public string PcName { get; set; }
        public string OsName { get; set; }
        public string OsVersion { get; set; }
        public string Architecture { get; set; }
        public string RamTotal { get; set; }
        public string RamDetails { get; set; }
        public string Domain { get; set; }
        public string UserName { get; set; }
        public string Processor { get; set; }
        public string Disks { get; set; }
        public string Gpu { get; set; }
        public string Monitors { get; set; }
        public string ScreenResolution { get; set; }
        public string IpAddresses { get; set; }
        public string MacAddresses { get; set; }
        public string Dhcp { get; set; }

        public string VipNetNetworkId { get; set; }
        public string VipNetNodeId { get; set; }
        public string VipNetNodeName { get; set; }
        public string VipNetVersion { get; set; }
        public string VipNetPurpose { get; set; }

        public string SecretNetInstalled { get; set; }
        public string SecretNetVersion { get; set; }
        public string CryptoProInstalled { get; set; }
        public string CryptoProVersion { get; set; }

        public string ScanDate { get; set; }
    }
}