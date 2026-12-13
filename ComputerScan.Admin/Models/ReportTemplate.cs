using System;

namespace ComputerScan.Admin.Models
{
    public sealed class ReportTemplate
    {
        public string Id { get; set; }
        public string Title { get; set; }
        public string Sql { get; set; }
        /// <summary>Спецобработчик: person_full — выбор сотрудника, блок в Excel.</summary>
        public string Handler { get; set; }
        public int[] ColumnWidths { get; set; }

        public bool IsPersonFullHandler =>
            string.Equals(Handler, "person_full", StringComparison.OrdinalIgnoreCase)
            || string.Equals(Id, "person_full_export", StringComparison.OrdinalIgnoreCase);

        public bool IsEquipmentFullHandler =>
            string.Equals(Handler, "equipment_full", StringComparison.OrdinalIgnoreCase)
            || string.Equals(Id, "equipment_full_export", StringComparison.OrdinalIgnoreCase);

        public bool IsOutOfArmImportTemplateHandler =>
            string.Equals(Handler, "out_of_arm_import_template", StringComparison.OrdinalIgnoreCase)
            || string.Equals(Id, "out_of_arm_import_template", StringComparison.OrdinalIgnoreCase);
    }
}