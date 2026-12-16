# Руководство администратора DataLens 1.0

## 1. Установка и обновление
Сборка и установка из корня репозитория:

```powershell
dotnet publish src\DataLens.App -c Release -r win-x64 --self-contained true -p:PublishSingleFile=false -o publish
powershell -ExecutionPolicy Bypass -File .\02_ustanovka\skript-ustanovki.ps1
```

- Приложение: `%LOCALAPPDATA%\Programs\DataLens\DataLens.App.exe`.
- Общие данные, логи и тема: `%LOCALAPPDATA%\DataLens\data`, `...\logs`, `data\theme.txt`.
- База данных: `%LOCALAPPDATA%\DataLens\data\datalens.db`.
- Резервные копии: `%USERPROFILE%\Documents\DataLensBackups`.
- Журнал установки: `02_ustanovka\log-ustanovki.txt`.
- Обновление: повторить publish и скрипт установки — данные и пользователи сохраняются.

## 2. Конфигурация
Файл: `%LOCALAPPDATA%\Programs\DataLens\appsettings.json`.
Снимки «до/после»: `03_nastroyka/config/appsettings.before.json` и `appsettings.after.json`.
Основные параметры:
- `Import.MaxFileSizeMb` — максимальный размер файла (200 МБ);
- `Import.BatchSize` — размер пакета вставки (5000);
- `Ui.PageSize` — строк на странице (200);
- `Ui.MaxExportRows` — лимит строк экспорта (100000);
- `Ui.ChartBuckets` — максимум точек линейного графика (90);
- `Security.MinPasswordLength` — минимальная длина пароля (10);
- `Security.LockoutAfterAttempts` / `LockoutMinutes` — блокировка 5 попыток / 10 минут;
- `AppLogging.MinimumLevel` / `RetainedFileCount` — уровень и число файлов логов.

После правки файла перезапустите приложение. Откат: скопировать `appsettings.before.json`
поверх `appsettings.json` и перезапустить; база данных не затрагивается.

## 3. Пользователи и роли
Раздел **Пользователи** (администратор):
- создание пользователя: логин, пароль (от 10 символов), роль;
- отключение/включение учётной записи;
- сброс пароля — генерируется новый случайный пароль (показывается один раз).
Роли: администратор, аналитик, зритель, аудитор, аудитор (только журнал действий).
Матрица прав — `04_zashchita/politika-dostupa.md`.

## 4. Сброс пароля администратора
Закройте приложение и выполните:

```powershell
Start-Process "$env:LOCALAPPDATA\Programs\DataLens\DataLens.App.exe" -ArgumentList "--reset-admin" -Wait
```

Появится окно с новым паролем `admin` и путём к базе. Аккаунт разблокируется,
счётчик неудачных попыток сбрасывается.

## 5. Резервное копирование и восстановление
Приложение должно быть закрыто.

```powershell
powershell -ExecutionPolicy Bypass -File .\04_zashchita\backup-datalens.ps1 -Action backup
powershell -ExecutionPolicy Bypass -File .\04_zashchita\backup-datalens.ps1 -Action verify
powershell -ExecutionPolicy Bypass -File .\04_zashchita\backup-datalens.ps1 -Action restore
```

Скрипт копирует `datalens.db`, `appsettings.json`, метаданные в zip, ведёт SHA-256
в `backup-log.txt`, хранит 7 последних копий. Проверка восстановления описана в
`04_zashchita/rezervnoe-kopirovanie.md`.

## 6. Защита и журналирование
- Пароли хранятся в виде BCrypt-хешей; после 5 ошибок — блокировка на 10 минут.
- Журнал действий: раздел «Журнал действий», таблица `audit_log` (входы, импорт,
  экспорт, изменения пользователей/дашбордов/датасетов).
- Права на каталоги данных устанавливаются скриптом установки (`icacls`, SID).
- Проверка средств защиты: `04_zashchita/proverka-zashchity.ps1`
  (Defender и брандмауэр должны быть включены).
- Логи приложения: `%LOCALAPPDATA%\DataLens\logs\datalens-ГГГГММДД.log`.
- Рекомендуется включить BitLocker и регулярно обновлять Windows.

## 7. Диагностика
- **Приложение не запускается** — проверьте `logs` и запустите из PowerShell,
  чтобы увидеть возможное сообщение; при необходимости переустановите.
- **Не открывается база** — проверьте права на `%LOCALAPPDATA%\DataLens\data`,
  восстановите из последней резервной копии.
- **Неверный пароль/блокировка** — используйте `--reset-admin`.