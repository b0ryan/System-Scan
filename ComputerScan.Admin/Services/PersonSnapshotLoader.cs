namespace ComputerScan.Admin.Services
{
    public sealed class PersonSnapshot
    {
        public string Fio { get; set; }
        public string Kabinet { get; set; }
        public string Address { get; set; }
        public string VipNetPurpose { get; set; }
        public string LastScanDate { get; set; }
        public bool HasPcSnapshot { get; set; }
        public string PcName { get; set; }
        public string OsName { get; set; }
        public string OsVersion { get; set; }
        public string Architecture { get; set; }
        public string RamTotal { get; set; }
        public string RamDetails { get; set; }
        public string Processor { get; set; }
        public string Disks { get; set; }
        public string Gpu { get; set; }
        public string Monitors { get; set; }
        public string Domain { get; set; }
        public string UserName { get; set; }
        public string IpAddresses { get; set; }
        public string MacAddresses { get; set; }
        public string Dhcp { get; set; }
        public string VipNetNetworkId { get; set; }
        public string VipNetNodeId { get; set; }
        public string VipNetNodeName { get; set; }
        public string VipNetVersion { get; set; }
        public string SecretNetInstalled { get; set; }
        public string SecretNetVersion { get; set; }
        public string CryptoProInstalled { get; set; }
        public string CryptoProVersion { get; set; }
        public string ScanDate { get; set; }
    }

    public static class PersonSnapshotLoader
    {
        public static PersonSnapshot Load(string databasePath, int personId) =>
            EquipmentSnapshotService.LoadPersonView(databasePath, personId);
    }
}