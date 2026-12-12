namespace ComputerScan.Admin.Services
{
    public static class ReferenceListNames
    {
        public const string EquipmentType = "Тип техники";
        public const string Address = "Адрес отделения";
        public const string Warehouse = "Склад";

        /// <summary>Списки, попадающие в CSV для клиента.</summary>
        public static readonly string[] ClientExportLists = { EquipmentType, Address };
    }
}