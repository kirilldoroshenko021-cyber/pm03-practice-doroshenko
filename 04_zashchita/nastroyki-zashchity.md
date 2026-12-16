# Настройки защиты DataLens 1.0

## 1. Реализованные меры

| Мера | Где реализовано | Проверка |
|---|---|---|
| Пароли хранятся как BCrypt-хеш (cost 12) | `AuthService`, `UserService`, `Database` | В БД нет открытых паролей |
| Первичный пароль администратора генерируется случайно и показывается один раз | `Database.SeedAdminIfNeeded` | При повторном запуске не выводится |
| Блокировка после 5 неудачных попыток на 10 минут | `AuthService`, `appsettings.json → Security` | Журнал действий: `login_failed`, `login_locked` |
| Ролевая модель: администратор, аналитик, зритель | `roles`, `permissions`, `role_permissions`, `PermissionService` | Матрица в `politika-dostupa.md` |
| Журналирование действий | `audit_log`, окно «Журнал действий» | Вход, импорт, экспорт, изменения пользователей и дашбордов |
| Параметризованные SQL-запросы | `Dapper`, параметры `@...` | Нет конкатенации пользовательского ввода в SQL |
| Защита от CSV-инъекций | `ExportService.Escape` | Ячейки, начинающиеся с `= + - @`, экранируются апострофом |
| Ограничение размера импортируемого файла | `appsettings.json → Import.MaxFileSizeMb` | При превышении выводится ошибка |
| Права ОС на каталоги данных и бэкапов | `skript-ustanovki.ps1` (`icacls`, SID) | Лог проверки `log-proverki-zashchity.txt` |
| Работа офлайн, без сетевых подключений | Приложение не использует сеть | По коду и зависимостям |
| Антивирус и брандмауэр Windows | Windows Defender, брандмауэр | Отчёт `log-proverki-zashchity.txt` |
| Логирование приложения с ротацией | Serilog, каталог `logs` | Файлы `datalens-ГГГГММДД.log` |
| Резервное копирование и восстановление | `backup-datalens.ps1`, `rezervnoe-kopirovanie.md` | Лог `log-rezervnogo-kopirovaniya.txt` |

## 2. Результаты проверки средств защиты (16.12.2026 16:31)

- ОС: Windows 10 Домашняя, 10.0.19045, 64-разрядная.
- Windows Defender: `AMServiceEnabled = True`, `AntivirusEnabled = True`,
  `RealTimeProtectionEnabled = True`, `AntispywareEnabled = True`.
- Брандмауэр Windows: профили Domain, Private, Public — `Enabled = True`.
- Права на `%LOCALAPPDATA%\Programs\DataLens\data`: полный доступ только у
  `NT AUTHORITY\СИСТЕМА`, `BUILTIN\Администраторы` и `DESKTOP-LPS8RVM\serge`.
- В репозитории отсутствуют `.env`, `*.db`, реальные пароли и токены.

Подробный вывод: `log-proverki-zashchity.txt`.

## 3. Ограничения версии 1.0
- База SQLite не шифруется на уровне файла; защита достигается правами ОС
  и рекомендацией включить BitLocker.
- Таймаут неактивной сессии не реализован; вынесен в реестр рисков.