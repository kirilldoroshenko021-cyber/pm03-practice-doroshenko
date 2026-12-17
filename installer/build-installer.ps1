param(
    [string]$Version = "1.0.1",
    [string]$Configuration = "Release"
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$publishDir = Join-Path $root 'publish'
$distDir = Join-Path $root 'dist'
$iss = Join-Path $PSScriptRoot 'DataLens.iss'

Write-Host "[1/3] Публикация приложения..."
Push-Location $root
try {
    dotnet publish "src\DataLens.App\DataLens.App.csproj" -c $Configuration -r win-x64 --self-contained true -p:PublishSingleFile=false -o $publishDir
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish завершился с ошибкой." }
}
finally {
    Pop-Location
}

if (-not (Test-Path (Join-Path $publishDir 'DataLens.App.exe'))) {
    throw "DataLens.App.exe не найден в publish."
}

Write-Host "[2/3] Поиск Inno Setup (ISCC.exe)..."
$iscc = $null
$roots = @("$env:ProgramFiles", "${env:ProgramFiles(x86)}") | Where-Object { $_ -and (Test-Path $_) }
foreach ($root in $roots) {
    $found = Get-ChildItem -Path $root -Directory -Filter "Inno Setup *" -ErrorAction SilentlyContinue |
        Sort-Object Name -Descending |
        ForEach-Object { Join-Path $_.FullName 'ISCC.exe' } |
        Where-Object { Test-Path $_ } |
        Select-Object -First 1
    if ($found) { $iscc = $found; break }
}
if (-not $iscc) {
    $cmd = Get-Command ISCC.exe -ErrorAction SilentlyContinue
    if ($cmd) { $iscc = $cmd.Source }
}
if (-not $iscc) {
    throw "ISCC.exe не найден. Установите Inno Setup: winget install --id JRSoftware.InnoSetup -e"
}
Write-Host "ISCC: $iscc"

New-Item -ItemType Directory -Path $distDir -Force | Out-Null

Write-Host "[3/3] Сборка установщика..."
& $iscc "/DMyAppVersion=$Version" $iss
if ($LASTEXITCODE -ne 0) { throw "ISCC завершился с ошибкой." }

$setup = Join-Path $distDir "DataLens-Setup-$Version.exe"
if (-not (Test-Path $setup)) { throw "Установщик не найден: $setup" }

$sizeMb = [math]::Round((Get-Item $setup).Length / 1MB, 1)
$hash = (Get-FileHash $setup -Algorithm SHA256).Hash
"$hash  DataLens-Setup-$Version.exe" | Set-Content (Join-Path $distDir 'SHA256SUMS.txt') -Encoding ASCII

Write-Host ""
Write-Host "Готово: $setup"
Write-Host "Размер: $sizeMb МБ"
Write-Host "SHA256: $hash"