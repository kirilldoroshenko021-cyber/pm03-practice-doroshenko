param(
    [string]$SourceDir = (Join-Path $PSScriptRoot '..\publish'),
    [string]$InstallDir = (Join-Path $env:LOCALAPPDATA 'Programs\DataLens'),
    [switch]$NoShortcut
)

$ErrorActionPreference = 'Stop'
$logPath = Join-Path $PSScriptRoot 'log-ustanovki.txt'
Start-Transcript -Path $logPath -Force | Out-Null

try {
    Write-Host "=== Установка DataLens 1.0 ==="
    Write-Host "Дата: $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')"
    Write-Host "Пользователь: $env:USERDOMAIN\$env:USERNAME"
    Write-Host "ОС: $((Get-CimInstance Win32_OperatingSystem).Caption) $((Get-CimInstance Win32_OperatingSystem).Version)"
    Write-Host "PowerShell: $($PSVersionTable.PSVersion)"
    Write-Host "Источник: $SourceDir"
    Write-Host "Каталог установки: $InstallDir"

    $SourceDir = [System.IO.Path]::GetFullPath($SourceDir)
    if (-not (Test-Path $SourceDir)) {
        throw "Папка со сборкой не найдена: $SourceDir. Сначала выполните dotnet publish."
    }
    $exeSource = Join-Path $SourceDir 'DataLens.App.exe'
    if (-not (Test-Path $exeSource)) {
        throw "Файл DataLens.App.exe не найден в $SourceDir"
    }

    $running = Get-Process -Name 'DataLens.App' -ErrorAction SilentlyContinue
    if ($running) {
        Write-Host "Приложение запущено — закрываем процесс..."
        $running | Stop-Process -Force
        Start-Sleep -Seconds 1
    }

    Write-Host "[1/6] Создание каталога установки..."
    New-Item -ItemType Directory -Path $InstallDir -Force | Out-Null

    Write-Host "[2/6] Копирование файлов..."
    Copy-Item -Path (Join-Path $SourceDir '*') -Destination $InstallDir -Recurse -Force
    $exePath = Join-Path $InstallDir 'DataLens.App.exe'

    Write-Host "[3/6] Создание каталогов данных, логов и резервных копий..."
    $appDataRoot = Join-Path $env:LOCALAPPDATA 'DataLens'
    $dataDir = Join-Path $appDataRoot 'data'
    $backupDir = Join-Path $appDataRoot 'backups'
    $logsDir = Join-Path $appDataRoot 'logs'
    New-Item -ItemType Directory -Path $dataDir, $backupDir, $logsDir -Force | Out-Null

    Write-Host "[4/6] Настройка прав доступа к каталогам данных..."
    $user = "$env:USERDOMAIN\$env:USERNAME"
    try {
        icacls $dataDir /inheritance:r /grant:r "${user}:(OI)(CI)F" "*S-1-5-18:(OI)(CI)F" "*S-1-5-32-544:(OI)(CI)F" | Out-Null
        icacls $backupDir /inheritance:r /grant:r "${user}:(OI)(CI)F" "*S-1-5-18:(OI)(CI)F" "*S-1-5-32-544:(OI)(CI)F" | Out-Null
        Write-Host "ACL применены к data и backups."
    }
    catch {
        Write-Host "Предупреждение: не удалось применить ACL: $($_.Exception.Message)"
    }

    Write-Host "[5/6] Создание ярлыка..."
    if (-not $NoShortcut) {
        $ws = New-Object -ComObject WScript.Shell
        $desktop = [Environment]::GetFolderPath('Desktop')
        $shortcut = $ws.CreateShortcut((Join-Path $desktop 'DataLens 1.0.lnk'))
        $shortcut.TargetPath = $exePath
        $shortcut.WorkingDirectory = $InstallDir
        $shortcut.Description = 'DataLens 1.0 — локальная аналитика табличных данных'
        $shortcut.Save()
        Write-Host "Ярлык создан: $desktop\DataLens 1.0.lnk"
    }

    Write-Host "[6/6] Проверка установки..."
    $version = (Get-Item $exePath).VersionInfo.FileVersion
    $sizeMb = [math]::Round(((Get-ChildItem $InstallDir -Recurse -File | Measure-Object Length -Sum).Sum / 1MB), 1)
    Write-Host "DataLens.App.exe найден, версия: $version"
    Write-Host "Размер установленного каталога: $sizeMb МБ"
    Write-Host "Установка завершена успешно."
    Write-Host "Запуск: $exePath"
    Write-Host "Данные: $dataDir"
}
catch {
    Write-Host "ОШИБКА УСТАНОВКИ: $($_.Exception.Message)"
    throw
}
finally {
    Stop-Transcript | Out-Null
}