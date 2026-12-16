param(
    [ValidateSet('backup', 'list', 'verify', 'restore')]
    [string]$Action = 'backup',
    [string]$InstallDir = (Join-Path $env:LOCALAPPDATA 'Programs\DataLens'),
    [string]$BackupDir = (Join-Path $env:USERPROFILE 'Documents\DataLensBackups'),
    [string]$Archive = ''
)

$ErrorActionPreference = 'Stop'
$logPath = Join-Path $PSScriptRoot 'log-rezervnogo-kopirovaniya.txt'
Start-Transcript -Path $logPath -Append | Out-Null

function Get-LatestArchive {
    if (-not (Test-Path $BackupDir)) { return $null }
    return Get-ChildItem $BackupDir -Filter 'datalens-backup-*.zip' |
        Sort-Object LastWriteTime -Descending | Select-Object -First 1
}

try {
    Write-Host "=== DataLens backup tool ==="
    Write-Host "Дата: $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')  Действие: $Action"
    Write-Host "Каталог установки: $InstallDir"
    Write-Host "Каталог копий: $BackupDir"

    $dataDir = Join-Path $InstallDir 'data'
    $configPath = Join-Path $InstallDir 'appsettings.json'
    $dbPath = Join-Path $dataDir 'datalens.db'

    switch ($Action) {
        'backup' {
            if (-not (Test-Path $dbPath)) { throw "База данных не найдена: $dbPath" }
            $running = Get-Process -Name 'DataLens.App' -ErrorAction SilentlyContinue
            if ($running) { throw "Приложение DataLens запущено. Закройте его перед резервным копированием." }

            $stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
            $temp = Join-Path $env:TEMP "datalens-backup-$stamp"
            New-Item -ItemType Directory -Path $temp -Force | Out-Null

            Copy-Item $dbPath (Join-Path $temp 'datalens.db') -Force
            foreach ($extra in 'datalens.db-wal', 'datalens.db-shm') {
                $p = Join-Path $dataDir $extra
                if (Test-Path $p) { Copy-Item $p (Join-Path $temp $extra) -Force }
            }
            if (Test-Path $configPath) { Copy-Item $configPath (Join-Path $temp 'appsettings.json') -Force }

            @"
Backup created: $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')
Computer: $env:COMPUTERNAME
User: $env:USERNAME
Source: $InstallDir
"@ | Set-Content (Join-Path $temp 'backup-info.txt') -Encoding UTF8

            New-Item -ItemType Directory -Path $BackupDir -Force | Out-Null
            $zip = Join-Path $BackupDir "datalens-backup-$stamp.zip"
            Compress-Archive -Path (Join-Path $temp '*') -DestinationPath $zip -Force
            Remove-Item $temp -Recurse -Force

            $hash = (Get-FileHash $zip -Algorithm SHA256).Hash
            "$(Get-Date -Format 'yyyy-MM-dd HH:mm:ss');$zip;$hash" |
                Add-Content (Join-Path $BackupDir 'backup-log.txt')

            Get-ChildItem $BackupDir -Filter 'datalens-backup-*.zip' |
                Sort-Object LastWriteTime -Descending |
                Select-Object -Skip 7 |
                Remove-Item -Force

            Write-Host "Создан архив: $zip"
            Write-Host "SHA256: $hash"
            Write-Host "Размер: $([math]::Round((Get-Item $zip).Length / 1KB, 1)) КБ"
        }

        'list' {
            $items = Get-ChildItem $BackupDir -Filter 'datalens-backup-*.zip' -ErrorAction SilentlyContinue |
                Sort-Object LastWriteTime -Descending
            if (-not $items) { Write-Host "Резервных копий нет."; break }
            foreach ($item in $items) {
                $hash = (Get-FileHash $item.FullName -Algorithm SHA256).Hash
                Write-Host "$($item.LastWriteTime.ToString('yyyy-MM-dd HH:mm:ss'))  $([math]::Round($item.Length / 1KB, 1)) КБ  $($item.Name)  SHA256=$hash"
            }
        }

        'verify' {
            if (-not $Archive) {
                $latest = Get-LatestArchive
                if (-not $latest) { throw "Резервные копии не найдены." }
                $Archive = $latest.FullName
            }
            if (-not (Test-Path $Archive)) { throw "Архив не найден: $Archive" }

            $hash = (Get-FileHash $Archive -Algorithm SHA256).Hash
            Write-Host "Архив: $Archive"
            Write-Host "SHA256: $hash"

            $logFile = Join-Path (Split-Path $Archive) 'backup-log.txt'
            $line = Select-String -Path $logFile -Pattern ([IO.Path]::GetFileName($Archive)) -ErrorAction SilentlyContinue |
                Select-Object -Last 1
            if ($line -and $line.Line -match '([0-9A-Fa-f]{64})') {
                if ($hash -eq $Matches[1]) { Write-Host "Проверка целостности: OK" }
                else { throw "SHA256 не совпадает с журналом." }
            }
            else {
                Write-Host "Запись в журнале не найдена."
            }

            $temp = Join-Path $env:TEMP "datalens-verify-$(Get-Random)"
            Expand-Archive -Path $Archive -DestinationPath $temp -Force
            Write-Host "Состав архива:"
            Get-ChildItem $temp -Recurse -File | ForEach-Object {
                Write-Host "  $($_.FullName.Substring($temp.Length + 1)) ($($_.Length) байт)"
            }
            if (-not (Test-Path (Join-Path $temp 'datalens.db'))) { throw "В архиве нет datalens.db" }
            Remove-Item $temp -Recurse -Force
            Write-Host "Проверка архива завершена успешно."
        }

        'restore' {
            if (-not $Archive) {
                $latest = Get-LatestArchive
                if (-not $latest) { throw "Резервные копии не найдены." }
                $Archive = $latest.FullName
            }
            if (-not (Test-Path $Archive)) { throw "Архив не найден: $Archive" }

            $running = Get-Process -Name 'DataLens.App' -ErrorAction SilentlyContinue
            if ($running) { throw "Приложение DataLens запущено. Закройте его перед восстановлением." }

            $temp = Join-Path $env:TEMP "datalens-restore-$(Get-Date -Format 'yyyyMMdd-HHmmss')"
            Expand-Archive -Path $Archive -DestinationPath $temp -Force
            if (-not (Test-Path (Join-Path $temp 'datalens.db'))) { throw "В архиве нет datalens.db" }

            if (-not (Test-Path $InstallDir)) { New-Item -ItemType Directory -Path $InstallDir -Force | Out-Null }
            if (Test-Path $dataDir) {
                $old = Join-Path $InstallDir "data-before-restore-$(Get-Date -Format 'yyyyMMdd-HHmmss')"
                Move-Item $dataDir $old
                Write-Host "Текущие данные сохранены в: $old"
            }

            New-Item -ItemType Directory -Path $dataDir -Force | Out-Null
            Copy-Item (Join-Path $temp 'datalens.db') (Join-Path $dataDir 'datalens.db') -Force
            if (Test-Path (Join-Path $temp 'appsettings.json')) {
                Copy-Item (Join-Path $temp 'appsettings.json') $configPath -Force
            }
            Remove-Item $temp -Recurse -Force

            Write-Host "Восстановление выполнено из: $Archive"
            Write-Host "Файлы в каталоге данных:"
            Get-ChildItem $dataDir -File | ForEach-Object {
                Write-Host "  $($_.Name) ($($_.Length) байт)"
            }
        }
    }
}
catch {
    Write-Host "ОШИБКА: $($_.Exception.Message)"
    throw
}
finally {
    Stop-Transcript | Out-Null
}