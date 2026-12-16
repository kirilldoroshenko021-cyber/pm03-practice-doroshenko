$logPath = Join-Path $PSScriptRoot 'log-proverki-zashchity.txt'
Start-Transcript -Path $logPath -Force | Out-Null
try {
    Write-Host "=== Проверка средств защиты рабочей станции ==="
    Write-Host "Дата: $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')"
    $os = Get-CimInstance Win32_OperatingSystem
    Write-Host "ОС: $($os.Caption) $($os.Version) ($($os.OSArchitecture))"
    Write-Host "Пользователь: $env:USERDOMAIN\$env:USERNAME"

    Write-Host "--- Windows Defender ---"
    try {
        Get-MpComputerStatus | Select-Object AMServiceEnabled, AntivirusEnabled, RealTimeProtectionEnabled, AntispywareEnabled |
            Format-List
    } catch {
        Write-Host "Не удалось получить статус Defender: $($_.Exception.Message)"
    }

    Write-Host "--- Брандмауэр Windows ---"
    try {
        Get-NetFirewallProfile | Select-Object Name, Enabled, DefaultInboundAction, DefaultOutboundAction |
            Format-Table -AutoSize
    } catch {
        Write-Host "Не удалось получить статус брандмауэра: $($_.Exception.Message)"
    }

    Write-Host "--- Права на каталог данных DataLens ---"
    $dataDir = Join-Path $env:LOCALAPPDATA 'Programs\DataLens\data'
    if (Test-Path $dataDir) {
        icacls $dataDir
    } else {
        Write-Host "Каталог не найден."
    }

    Write-Host "--- Проверка секретов в репозитории ---"
    Write-Host "В репозитории не должно быть .env, *.db, реальных паролей и токенов."
}
catch {
    Write-Host "ОШИБКА: $($_.Exception.Message)"
}
finally {
    Stop-Transcript | Out-Null
}