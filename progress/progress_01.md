# Прогресс, неделя 1

Студент: Дорошенко Кирилл, группа 9/3-РПО-24/1
Дата: 16.12.2026  
Ссылка на портфолио: https://github.com/kirilldoroshenko021-cyber/pm03-practice-doroshenko

## 1. Что сделано

| Задача | Артефакт | Статус |
|---|---|---|
| Выбор темы, ТЗ и прототип | `README.md`, `01_analiz/tehnicheskoe-zadanie.md`, `model-dannyh.md`, `ekrany.md` | Готово |
| Каркас решения WPF + xUnit | `src/DataLens.App`, `tests/DataLens.Tests`, `DataLens.sln` | Готово, сборка успешна |
| База SQLite, роли, вход, блокировка | `Database.cs`, `AuthService.cs`, `LoginWindow` | Готово |
| Импорт CSV/XLSX и автоочистка | `ImportService.cs`, `ImportWindow`, датасеты с пагинацией | Готово |
| Управление пользователями и журнал аудита | `UserService.cs`, `UsersWindow`, `AuditWindow` | Готово |
| Графики и дашборды | `ChartCanvas`, `AnalyticsService`, `DashboardService`, `DashboardsPage`, `DashboardWindow` | Готово |
| Экспорт PNG/CSV и параметры конфигурации | `ExportService.cs`, `AppConfig.cs`, `appsettings.json` | Готово |
| Установка с нуля | `02_ustanovka/plan-installyacii.md`, `instrukciya-po-ustanovke.md`, `skript-ustanovki.ps1`, `log-ustanovki.txt` | Готово |
| Резервное копирование и восстановление | `04_zashchita/backup-datalens.ps1`, `rezervnoe-kopirovanie.md`, `log-rezervnogo-kopirovaniya.txt` | Готово, целостность и восстановление проверены |
| Проверка защиты | `04_zashchita/model-ugroz.md`, `politika-dostupa.md`, `nastroyki-zashchity.md`, `log-proverki-zashchity.txt` | Готово: Defender и брандмауэр включены, ACL настроены |

## 2. Что в работе

- Скриншоты с датой и версией ПО для папки `screenshoty`.
- Финальная вычитка README и документов перед Сбором №2.
- Подготовка тест-кейсов и плана измерений на вторую неделю.

## 3. Проблемы и вопросы

- C# Dev Kit в VS Code требовал .NET 10 и ломал сборку — отключён, оставлено расширение C#.
- Пакет Microsoft.Data.Sqlite 11 требовал .NET 10 — установлена версия 9.0.8.
- CsvHelper 34 сменил пространство имён — заменён собственным CSV-парсером.
- Windows PowerShell 5.1 читал `.ps1` с кириллицей без BOM как ANSI — скрипты сохранены в UTF-8 with BOM.
- В локализованной Windows `icacls` не принял `BUILTIN\Administrators` — заменено на SID `*S-1-5-32-544` и `*S-1-5-18`.

## 4. План до пятницы

- **Четверг 17.12:** сделать скриншоты основных экранов (вход, импорт, график, дашборд, лог проверки), проверить запуск установленной версии после перезапуска, вычитать README и документы.
- **Пятница 18.12 до начала сбора:** финальная проверка чек-листа, коммит и push, подготовить короткий показ за 3–5 минут: что за продукт, что настроено, что показали проверки.

## 5. Самооценка

- **ПК 4.1** — инсталляция, настройка и обслуживание ПО: приложение собирается, устанавливается с нуля скриптом, настройки вынесены в конфигурацию, ведётся журнал установки.
- **ПК 4.4** — защита ПО: реализованы роли и права, хеширование паролей, блокировка входа, журнал аудита, ограничения файлов и CSV-инъекций, ACL, резервное копирование с проверкой восстановления, проверены Defender и брандмауэр.