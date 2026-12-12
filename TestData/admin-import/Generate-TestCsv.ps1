# Generates UTF-8 BOM CSV (34 columns) for admin import tests.
$ErrorActionPreference = "Stop"
$dir = $PSScriptRoot
$utf8Bom = New-Object System.Text.UTF8Encoding $true

$header = @(
    "ФИО", "Кабинет", "Адрес отделения", "Состав АРМ",
    "Инв. № компьютера", "Инв. № монитора", "Инв. № принтера", "Модель печати", "Тип подключения",
    "Имя ПК", "Название ОС", "Версия ОС", "Разрядность", "Объем ОЗУ", "Тип и частота ОЗУ",
    "Домен / Группа", "Пользователь", "Процессор", "Накопители", "Видеокарта", "Мониторы Windows",
    "IP-адрес", "MAC-адрес", "DHCP",
    "Номер сети ViPNet", "Node ID ViPNet", "Node Name ViPNet", "Версия ViPNet", "Назначение ViPNet",
    "Secret Net", "Версия Secret Net", "КриптоПро CSP", "Версия КриптоПро CSP", "Дата сбора"
) -join ";"

function Inv([string]$aa, [string]$bb, [int]$tail) {
    return ("{0}.{1}.{2:D4}" -f $aa, $bb, $tail)
}

function Row {
    param(
        [string]$Fio, [string]$Kab, [string]$Pc, [string]$Mon,
        [string]$Prn = "", [string]$PrnModel = "", [string]$PrnConn = "",
        [string]$PcName, [string]$VipNode, [string]$VipId, [string]$ScanDate,
        [string]$ExtraUnit = ""
    )
    $addr = "Ухта, ул. Примерная, д. 1"
    $comp = "Компьютер | $Pc | Dell OptiPlex 7090"
    $monU = "Монитор | $Mon | Dell U2419H"
    $arm = "$comp || $monU"
    if ($Prn) { $arm += " || Принтер | $Prn | $PrnModel" }
    if ($ExtraUnit) { $arm += " || $ExtraUnit" }
    $ip = "10.10." + ([int]($Pc.Split(".")[-1] / 10)) + "." + ($Pc.Split(".")[-1] % 256)
    $fields = @(
        $Fio, $Kab, $addr, $arm,
        $Pc, $Mon, $Prn, $PrnModel, $PrnConn,
        $PcName, "Microsoft Windows 10 Корпоративная", "10.0.19045", "x64-based PC", "16 ГБ", "DDR4 2666 МГц",
        "TEST", ($PcName + '\user'), "Intel Core i5-10400", "SSD 256 ГБ", "Intel UHD Graphics 630", "Dell U2419H / 1920x1080",
        $ip, "11-22-33-44-55-66", "Да",
        "NET-UHTA", $VipId, $VipNode, "4.5.1", "Тестовое АРМ",
        "Да", "7.0", "Да", "5.0", $ScanDate
    )
    return ($fields -join ";")
}

function Write-CsvFile([string]$name, [string[]]$rows) {
    $path = Join-Path $dir $name
    $lines = @($header) + $rows
    [System.IO.File]::WriteAllLines($path, $lines, $utf8Bom)
    Write-Host "Wrote $($rows.Count) rows -> $name"
}

# --- 01 baseline: 10 ARMs ---
$r01 = @()
$people = @(
    @("Иванов Тестов Иванович", "101", 1001, "UH-ARM-101", "PC-UH-101"),
    @("Петров Тестов Пётр", "102", 2001, "UH-ARM-102", "PC-UH-102"),
    @("Сидоров Тестов Сидор", "103", 3001, "UH-ARM-103", "PC-UH-103"),
    @("Козлова Анна Сергеевна", "201", 4001, "UH-ARM-201", "PC-UH-201"),
    @("Новиков Дмитрий Алексеевич", "202", 5001, "UH-ARM-202", "PC-UH-202"),
    @("Волкова Елена Петровна", "203", 6001, "UH-ARM-203", "PC-UH-203"),
    @("Морозов Игорь Викторович", "301", 7001, "UH-ARM-301", "PC-UH-301"),
    @("Лебедева Ольга Николаевна", "302", 8001, "UH-ARM-302", "PC-UH-302"),
    @("Соколов Павел Олегович", "303", 9001, "UH-ARM-303", "PC-UH-303"),
    @("Вакансия", "304", 9101, "UH-ARM-304", "PC-UH-304")
)
foreach ($p in $people) {
    $tail = [int]$p[2]
    $grp = if ([int]$p[1] -lt 200) { @("12", "34") } elseif ([int]$p[1] -lt 300) { @("12", "45") } else { @("12", "56") }
    $pc = Inv $grp[0] $grp[1] $tail
    $mon = Inv $grp[0] $grp[1] ($tail + 1)
    $prn = Inv $grp[0] $grp[1] ($tail + 2)
    $r01 += Row $p[0] $p[1] $pc $mon $prn "HP LaserJet Pro" "USB" $p[4] $p[3] ("ID-" + $p[3]) "12.12.2026 10:00"
}
Write-CsvFile "test_import_01_baseline.csv" $r01

# --- 02 changes ---
$pcI = Inv "12" "34" 1001
$monIr = Inv "12" "34" 1011
$monIold = Inv "12" "34" 1002
$pcP = Inv "12" "34" 2001
$monP = Inv "12" "34" 2002
$prn1 = Inv "12" "34" 1003
$r02 = @(
    Row "Иванов Тестов Иванович" "101" $pcI $monIr $prn1 "HP LaserJet Pro" "USB" "PC-UH-101" "UH-ARM-101" "ID-UH-ARM-101" "15.12.2026 14:00" "МФУ | $(Inv '12' '34' 1012) | HP LaserJet"
    Row "Петров Тестов Пётр" "102" $pcP $monIold "" "" "" "PC-UH-102" "UH-ARM-102" "ID-UH-ARM-102" "15.12.2026 14:05"
    Row "Фёдоров Кирилл Михайлович" "104" (Inv "12" "34" 3001) (Inv "12" "34" 3002) "" "" "" "PC-UH-104" "UH-ARM-104" "ID-UH-ARM-104" "15.12.2026 15:00"
    Row "Иванов Тестов Иванович" "101" $pcI $monIr $prn1 "HP LaserJet Pro" "USB" "PC-UH-101" "UH-ARM-101" "ID-UH-ARM-101" "15.12.2026 14:00"
    Row "Иванов Тестов Иванович" "101" $pcI $monIr $prn1 "HP LaserJet Pro" "USB" "PC-UH-101" "UH-ARM-101" "ID-UH-ARM-101" "10.12.2026 09:00"
)
Write-CsvFile "test_import_02_changes.csv" $r02

# --- 03 transfers ---
$r03 = @(
    Row "Петров Тестов Пётр" "102" $pcP (Inv "12" "34" 2011) "" "" "" "PC-UH-102" "UH-ARM-102" "ID-UH-ARM-102" "20.12.2026 08:55"
    Row "Кузнецов Артём Сергеевич" "105" $pcP (Inv "12" "34" 2002) "" "" "" "PC-UH-105" "UH-ARM-105" "ID-UH-ARM-105" "20.12.2026 09:00"
    Row "Иванов Тестов Иванович" "101" $pcI $monIr $prn1 "HP LaserJet Pro" "USB" "PC-UH-101" "UH-ARM-101" "ID-UH-ARM-101" "15.12.2026 14:00"
)
Write-CsvFile "test_import_03_transfers_and_skips.csv" $r03

# --- 04 incomplete arm ---
$armBad = "Компьютер | $pcI | Dell OptiPlex 7090"
$line4 = @(
    "Иванов Тестов Иванович", "101", "Ухта, ул. Примерная, д. 1", $armBad,
    $pcI, "", "", "", "",
    "PC-UH-101", "Microsoft Windows 10 Корпоративная", "10.0.19045", "x64-based PC", "16 ГБ", "DDR4 2666 МГц",
    "TEST", 'PC-UH-101\user', "Intel Core i5-10400", "SSD 256 ГБ", "Intel UHD Graphics 630", "Dell U2419H / 1920x1080",
    "10.10.1.10", "11-22-33-44-55-66", "Да",
    "NET-UHTA", "ID-UH-ARM-101", "UH-ARM-101", "4.5.1", "Тестовое АРМ",
    "Да", "7.0", "Да", "5.0", "25.12.2026 11:00"
) -join ";"
$r04 = @()
$r04 += $line4
$r04 += (Row "Петров Тестов Пётр" "102" $pcP (Inv "12" "34" 2002) "" "" "" "PC-UH-102" "UH-ARM-102" "ID-UH-ARM-102" "25.12.2026 11:05")
Write-CsvFile "test_import_04_incomplete_arm.csv" $r04

# --- 05 arm uniqueness (12.56 prefix) ---
$r05 = @(
    Row "Вакансия" "305" (Inv "12" "56" 1001) (Inv "12" "56" 1002) "" "" "" "PC-V305A" "UH-ARM-305A" "ID-305A" "28.12.2026 10:00"
    Row "Вакансия" "305" (Inv "12" "56" 1011) (Inv "12" "56" 1012) "" "" "" "PC-V305B" "UH-ARM-305B" "ID-305B" "28.12.2026 10:05"
    Row "Иванов Тестов Иванович" "106" (Inv "12" "56" 2001) (Inv "12" "56" 2002) "" "" "" "PC-UH-106" "UH-ARM-106" "ID-106" "28.12.2026 11:00"
    Row "Строка без кабинета" "" (Inv "12" "56" 3001) (Inv "12" "56" 3002) "" "" "" "PC-SKIP" "UH-ARM-SKIP" "ID-SKIP" "28.12.2026 12:00"
)
Write-CsvFile "test_import_05_arm_uniqueness.csv" $r05

# --- 06 integrity: duplicate ViPNet node on two PCs ---
$dupNode = "UH-DUP-VIPNET-01"
$r06 = @(
    Row "Журавлёв Степан Иванович" "401" (Inv "12" "78" 1001) (Inv "12" "78" 1002) "" "" "" "PC-UH-401" $dupNode "ID-DUP-A" "30.12.2026 10:00"
    Row "Орлова Мария Андреевна" "402" (Inv "12" "78" 2001) (Inv "12" "78" 2002) "" "" "" "PC-UH-402" $dupNode "ID-DUP-B" "30.12.2026 10:05"
    Row "Панин Роман Владимирович" "403" (Inv "12" "78" 3001) (Inv "12" "78" 3002) "" "" "" "PC-UH-403" "UH-ARM-403" "ID-403" "30.12.2026 10:10"
)
Write-CsvFile "test_import_06_integrity_vipnet_dup.csv" $r06

Write-Host "Done."