namespace ComputerScan.Admin.Services
{
    public static class OutOfArmXlsxColumns
    {
        public static readonly string[] Headers =
        {
            "тип техники",
            "инв. №",
            "модель",
            "характеристики",
            "комментарий",
            "адрес",
            "кабинет",
            "склад"
        };

        public const int Type = 0;
        public const int Inv = 1;
        public const int Model = 2;
        public const int Characteristics = 3;
        public const int Comment = 4;
        public const int Address = 5;
        public const int Kabinet = 6;
        public const int Warehouse = 7;
        public const int Count = 8;

        public const string SheetImportName = "Импорт";
        public const string SheetListsName = "Списки";
        public const int TemplateDataRows = 500;
    }
}