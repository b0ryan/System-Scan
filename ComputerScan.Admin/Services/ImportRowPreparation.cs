using System;
using System.Collections.Generic;
using ComputerScan.Client.Models;

namespace ComputerScan.Admin.Services
{
    public enum ImportRowKind
    {
        DispositionOnly,
        ArmMissingFio,
        ArmMissingKabinet,
        ArmOk
    }

    public static class ImportRowPreparation
    {
        public const string ArmWithoutEmployeeFio = "АРМ без сотрудника";

        /// <summary>Ключ дедупликации ImportedRow для строк без карточки АРМ.</summary>
        public const string OrphanImportDedupPrefix = "«техника вне состава»";

        public static ImportRowKind Classify(InventoryRecord rec)
        {
            if (rec == null) return ImportRowKind.DispositionOnly;
            var noFio = string.IsNullOrWhiteSpace(rec.Fio);
            var noKab = string.IsNullOrWhiteSpace(rec.Kabinet);
            if (noFio && noKab) return ImportRowKind.DispositionOnly;
            if (noFio) return ImportRowKind.ArmMissingFio;
            if (noKab) return ImportRowKind.ArmMissingKabinet;
            return ImportRowKind.ArmOk;
        }

        public static void ApplyFioSubstitution(InventoryRecord rec, ImportRowKind kind)
        {
            if (rec == null || kind != ImportRowKind.ArmMissingFio) return;
            rec.Fio = ArmWithoutEmployeeFio;
        }

        public static string DedupFio(InventoryRecord rec, ImportRowKind kind)
        {
            if (kind == ImportRowKind.DispositionOnly)
            {
                var inv = FirstInventoryNumber(rec);
                return string.IsNullOrEmpty(inv)
                    ? OrphanImportDedupPrefix
                    : OrphanImportDedupPrefix + " " + inv;
            }

            if (kind == ImportRowKind.ArmMissingFio)
                return ArmWithoutEmployeeFio;

            return PersonArmIdentity.NormalizeFio(rec.Fio);
        }

        public static string RowLabel(InventoryRecord rec)
        {
            if (rec == null) return "";
            if (!string.IsNullOrWhiteSpace(rec.Fio)) return rec.Fio.Trim();
            if (!string.IsNullOrWhiteSpace(rec.Kabinet)) return "каб. " + rec.Kabinet.Trim();
            return FirstInventoryNumber(rec) ?? "строка CSV";
        }

        public static void AddImportWarnings(ImportResult result, InventoryRecord rec, ImportRowKind kind)
        {
            var label = RowLabel(rec);
            switch (kind)
            {
                case ImportRowKind.DispositionOnly:
                    result.Warnings.Add(
                        "Строка «" + label + "»: нет ФИО и кабинета — техника помещена в «Техника вне состава».");
                    break;
                case ImportRowKind.ArmMissingFio:
                    result.Warnings.Add(
                        "Строка (каб. " + PersonArmIdentity.NormalizeKabinet(rec.Kabinet) +
                        "): не указано ФИО — АРМ заведён как «" + ArmWithoutEmployeeFio + "».");
                    break;
                case ImportRowKind.ArmMissingKabinet:
                    result.Warnings.Add(
                        "Строка «" + PersonArmIdentity.NormalizeFio(rec.Fio) +
                        "»: не указан кабинет — АРМ заведён с пустым кабинетом.");
                    break;
            }

            if (kind != ImportRowKind.DispositionOnly &&
                string.IsNullOrWhiteSpace(rec.Address))
            {
                result.Warnings.Add(
                    "Строка «" + (kind == ImportRowKind.ArmMissingFio ? ArmWithoutEmployeeFio : PersonArmIdentity.NormalizeFio(rec.Fio)) +
                    "»: не указан адрес отделения.");
            }
        }

        public static string FirstInventoryNumber(InventoryRecord rec)
        {
            if (rec == null) return null;
            var pc = (rec.PcInventoryNumber ?? "").Trim();
            if (pc.Length > 0) return pc;
            foreach (var u in ArmCompositionParser.Parse(rec.ArmComposition))
            {
                if (!string.IsNullOrWhiteSpace(u.InventoryNumber))
                    return u.InventoryNumber.Trim();
            }

            var mon = (rec.MonitorInventoryNumber ?? "").Trim();
            if (mon.Length > 0) return mon;
            var prn = (rec.PrinterInventoryNumber ?? "").Trim();
            return prn.Length > 0 ? prn : null;
        }

        public static List<ArmUnit> CollectArmUnits(InventoryRecord rec)
        {
            var list = new List<ArmUnit>();
            if (rec == null) return list;
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var u in ArmCompositionParser.Parse(rec.ArmComposition))
            {
                if (string.IsNullOrWhiteSpace(u.InventoryNumber)) continue;
                if (seen.Add(u.InventoryNumber.Trim()))
                    list.Add(u);
            }

            TryAddColumnUnit(list, seen, rec.PcInventoryNumber, "Компьютер", rec);
            TryAddColumnUnit(list, seen, rec.MonitorInventoryNumber, "Монитор", rec);
            TryAddColumnUnit(list, seen, rec.PrinterInventoryNumber,
                string.IsNullOrWhiteSpace(rec.PrinterModel) ? "Принтер" : "МФУ", rec);
            return list;
        }

        private static void TryAddColumnUnit(List<ArmUnit> list, HashSet<string> seen, string inv, string defaultType,
            InventoryRecord rec)
        {
            inv = (inv ?? "").Trim();
            if (inv.Length == 0 || !seen.Add(inv)) return;
            list.Add(new ArmUnit
            {
                InventoryNumber = inv,
                EquipmentType = defaultType,
                Model = ""
            });
        }
    }
}