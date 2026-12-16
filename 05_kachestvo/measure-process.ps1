param(
    [ValidateSet('startup', 'sample')]
    [string]$Action = 'sample'
)

$exe = Join-Path $env:LOCALAPPDATA 'Programs\DataLens\DataLens.App.exe'

if ($Action -eq 'startup') {
    Get-Process DataLens.App -ErrorAction SilentlyContinue | Stop-Process -Force
    Start-Sleep -Milliseconds 500

    $sw = [System.Diagnostics.Stopwatch]::StartNew()
    $p = Start-Process $exe -PassThru
    try { $p.WaitForInputIdle(15000) | Out-Null } catch {}
    $sw.Stop()
    Start-Sleep -Seconds 2
    $p.Refresh()

    Write-Host "=== Startup ==="
    Write-Host ("Время запуска до готовности окна: {0} мс" -f $sw.ElapsedMilliseconds)
    Write-Host ("WorkingSet: {0} МБ" -f [math]::Round($p.WorkingSet64 / 1MB, 1))
    Write-Host ("PrivateMemory: {0} МБ" -f [math]::Round($p.PrivateMemorySize64 / 1MB, 1))
    Write-Host ("CPU TotalProcessorTime: {0} с" -f [math]::Round($p.TotalProcessorTime.TotalSeconds, 2))
}
else {
    $p = Get-Process DataLens.App -ErrorAction SilentlyContinue |
        Sort-Object StartTime -Descending | Select-Object -First 1
    if (-not $p) {
        Write-Host "DataLens.App не запущен."
        return
    }
    $p.Refresh()
    Write-Host "=== Sample ==="
    Write-Host ("Процесс Id: {0}" -f $p.Id)
    Write-Host ("WorkingSet: {0} МБ" -f [math]::Round($p.WorkingSet64 / 1MB, 1))
    Write-Host ("PrivateMemory: {0} МБ" -f [math]::Round($p.PrivateMemorySize64 / 1MB, 1))
    Write-Host ("CPU TotalProcessorTime: {0} с" -f [math]::Round($p.TotalProcessorTime.TotalSeconds, 2))
}