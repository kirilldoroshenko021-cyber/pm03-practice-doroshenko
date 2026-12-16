# Резервное копирование и восстановление DataLens 1.0

## 1. Что копируется
- база данных `data\datalens.db`;
- файл конфигурации `appsettings.json`;
- служебные файлы WAL/SHM при наличии;
- информационный файл `backup-info.txt`.

## 2. Где хранятся копии
`%USERPROFILE%\Documents\DataLensBackups\datalens-backup-ГГГГММДД-ЧЧММСС.zip`
(вне репозитория, в GitHub не попадает). Хранятся последние 7 архивов.

Для каждого архива в `backup-log.txt` записываются путь и SHA-256.

## 3. Команды управления копиями
Приложение должно быть закрыто.

```powershell
powershell -ExecutionPolicy Bypass -File .\04_zashchita\backup-datalens.ps1 -Action backup
powershell -ExecutionPolicy Bypass -File .\04_zashchita\backup-datalens.ps1 -Action list
powershell -ExecutionPolicy Bypass -File .\04_zashchita\backup-datalens.ps1 -Action verify
powershell -ExecutionPolicy Bypass -File .\04_zashchita\backup-datalens.ps1 -Action restore