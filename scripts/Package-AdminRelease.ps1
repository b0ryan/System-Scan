# Сборка Release и упаковка релиза:
#   корень — ComputerScan.Admin.exe и его .config
#   resources — DLL, x86/x64 SQLite и клиентский exe
#   examples — из example/, admin.settings.example, .env.example
#   docs — инструкции (txt/docx/pdf) и database-schema.md
param(
    [string]$Version = "1.6.0",
    [string]$Configuration = "Release",
    [switch]$SkipZip
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
$outName = "ComputerScan-Admin-$Version"
$stage = Join-Path $root "release\$outName"
$zipPath = Join-Path $root "release\$outName.zip"

Write-Host "==> Build solution ($Configuration)..."
Push-Location $root
try {
    dotnet build (Join-Path $root "ComputerScan.sln") -c $Configuration --no-incremental
} finally {
    Pop-Location
}

$adminBin = Join-Path $root "ComputerScan.Admin\bin\$Configuration\net462"
$clientBin = Join-Path $root "ComputerScan.Client\bin\$Configuration"

if (-not (Test-Path (Join-Path $adminBin "ComputerScan.Admin.exe"))) {
    throw "Не найден $adminBin\ComputerScan.Admin.exe — проверьте сборку."
}
if (-not (Test-Path (Join-Path $clientBin "ComputerScan.Client.exe"))) {
    throw "Не найден $clientBin\ComputerScan.Client.exe — проверьте сборку."
}

$adminConfig = Join-Path $adminBin "ComputerScan.Admin.exe.config"
if (-not (Select-String -Path $adminConfig -Pattern 'privatePath="resources"' -Quiet)) {
    throw "В $adminConfig нет probing privatePath=resources. Проверьте ComputerScan.Admin\App.config."
}

Write-Host "==> Stage $stage ..."
if (Test-Path $stage) { Remove-Item -Recurse -Force $stage }
$resources = Join-Path $stage "resources"
$examples = Join-Path $stage "examples"
New-Item -ItemType Directory -Path $resources | Out-Null
New-Item -ItemType Directory -Path $examples | Out-Null

Copy-Item (Join-Path $adminBin "ComputerScan.Admin.exe") $stage
Copy-Item $adminConfig $stage

Get-ChildItem -Path $adminBin -File -Filter "*.dll" | ForEach-Object {
    Copy-Item $_.FullName $resources
}
foreach ($arch in @("x64", "x86")) {
    $srcArch = Join-Path $adminBin $arch
    if (Test-Path $srcArch) {
        Copy-Item $srcArch (Join-Path $resources $arch) -Recurse
    }
}
if (Test-Path (Join-Path $adminBin "ReportTemplates")) {
    Copy-Item (Join-Path $adminBin "ReportTemplates") (Join-Path $stage "ReportTemplates") -Recurse
}

foreach ($f in @("ComputerScan.Client.exe", "ComputerScan.Client.exe.config")) {
    $src = Join-Path $clientBin $f
    if (-not (Test-Path $src)) { throw "Не найден $src" }
    Copy-Item $src (Join-Path $resources $f)
}

$exampleFiles = @(
    @{ Src = (Join-Path $root "example\справочник.example.csv"); Name = "справочник.example.csv" },
    @{ Src = (Join-Path $root "ComputerScan.Admin\admin.settings.example"); Name = "admin.settings.example" },
    @{ Src = (Join-Path $clientBin ".env.example"); Name = ".env.example" }
)
foreach ($item in $exampleFiles) {
    if (Test-Path $item.Src) { Copy-Item $item.Src (Join-Path $examples $item.Name) }
}

$testSrc = Join-Path $root "example\TestData"
if (Test-Path $testSrc) {
    Copy-Item $testSrc (Join-Path $examples "TestData") -Recurse
    Get-ChildItem (Join-Path $examples "TestData") -Recurse -File |
        Where-Object { $_.Name -match '_journal_' } |
        Remove-Item -Force
}

@"
# ComputerScan.Admin — комплект $Version
DATABASE_PATH=inventory.db
CLIENT_EXE_PATH=resources\ComputerScan.Client.exe
REFERENCE_EXPORT_FOLDER=
DEFAULT_SMB_PATH=
"@ | Set-Content -Path (Join-Path $stage "admin.settings") -Encoding UTF8

$readme = Join-Path $root "release\README-RELEASE.md"
if (Test-Path $readme) { Copy-Item $readme (Join-Path $stage "README-RELEASE.md") }

$docsSrc = Join-Path $root "docs"
if (Test-Path $docsSrc) {
    $docsStage = Join-Path $stage "docs"
    New-Item -ItemType Directory -Path $docsStage | Out-Null
    $releaseDocNames = @(
        "README.md",
        "database-schema.md",
        "Инструкция-приложение-сотрудника.txt",
        "Инструкция-приложение-сотрудника.docx",
        "Инструкция-приложение-сотрудника.pdf",
        "Инструкция-приложение-администратора.txt",
        "Инструкция-приложение-администратора-1.6.md",
        "Инструкция-приложение-администратора-1.6.txt",
        "Инструкция-приложение-администратора-подробная.md",
        "Инструкция-приложение-администратора(незаконченная).docx"
    )
    foreach ($name in $releaseDocNames) {
        $src = Join-Path $docsSrc $name
        if (Test-Path $src) {
            Copy-Item $src (Join-Path $docsStage $name)
        } else {
            Write-Warning "Нет файла документации для релиза: docs\$name"
        }
    }
    $helpImagesSrc = Join-Path $docsSrc "client-help\images"
    if (Test-Path $helpImagesSrc) {
        $helpImagesDest = Join-Path $docsStage "client-help\images"
        New-Item -ItemType Directory -Path $helpImagesDest -Force | Out-Null
        Copy-Item (Join-Path $helpImagesSrc "*.png") $helpImagesDest
    }
}

$clientDocsDest = Join-Path $resources "docs"
if (Test-Path $docsSrc) {
    New-Item -ItemType Directory -Path $clientDocsDest -Force | Out-Null
    foreach ($name in @(
        "Инструкция-приложение-сотрудника.txt",
        "Инструкция-приложение-сотрудника.pdf",
        "Инструкция-приложение-сотрудника.docx"
    )) {
        $src = Join-Path $docsSrc $name
        if (Test-Path $src) { Copy-Item $src (Join-Path $clientDocsDest $name) }
    }
    $helpImagesSrc = Join-Path $docsSrc "client-help\images"
    if (Test-Path $helpImagesSrc) {
        $helpImagesDest = Join-Path $clientDocsDest "client-help\images"
        New-Item -ItemType Directory -Path $helpImagesDest -Force | Out-Null
        Copy-Item (Join-Path $helpImagesSrc "*.png") $helpImagesDest
    }
}

if (-not $SkipZip) {
    Write-Host "==> Zip $zipPath ..."
    if (Test-Path $zipPath) { Remove-Item -Force $zipPath }
    Compress-Archive -Path (Join-Path $stage "*") -DestinationPath $zipPath -CompressionLevel Optimal
}

Write-Host "Done."
Write-Host "  Folder: $stage"
if (-not $SkipZip) {
    Write-Host "  Zip:    $zipPath"
}
