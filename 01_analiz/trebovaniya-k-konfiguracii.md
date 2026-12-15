# Требования к конфигурации

## 1. Минимальные и рекомендуемые требования

| Параметр | Минимум | Рекомендуется |
|---|---|---|
| ОС | Windows 10 22H2 x64 / Windows 11 x64 | Windows 10/11 x64 |
| Процессор | x64, 2 ядра, 1.6 ГГц | x64, 4 ядра, 2.0 ГГц |
| ОЗУ | 4 ГБ | 8 ГБ |
| Диск | 500 МБ свободно | 1 ГБ, SSD |
| Экран | 1366×768 | 1920×1080 |
| Интернет | не требуется (работа офлайн) | не требуется |

## 2. Зависимости

- .NET Desktop Runtime 9.0.x — для framework-dependent запуска; при self-contained публикации не требуется.
- SQLite через пакет Microsoft.Data.Sqlite — отдельных установок не требует.
- NuGet-пакеты: Dapper, CommunityToolkit.Mvvm, ScottPlot.WPF, CsvHelper, ExcelDataReader, Serilog (+ File sink), BCrypt.Net-Next, Microsoft.Extensions.Configuration.Json, Microsoft.Extensions.DependencyInjection.
- Для разработки: .NET SDK 9.0.304, Git 2.56.1, Visual Studio Code.
- Для запуска на другом ПК: .NET Desktop Runtime 9.0.x или self-contained сборка.

## 3. Текущая конфигурация рабочего места

- ОС: Windows 10 Домашняя, 22H2, 10.0.19045, x64.
- ОЗУ: 8 ГБ.
- Процессор: [модель процессора].
- Свободно на C:: [свободно, ГБ] ГБ.
- .NET SDK: 9.0.304; .NET Desktop Runtime: 9.0.8 (также 8.0.19).
- Git: 2.56.1.windows.2.
- VS Code: [версия].

## 4. Вывод

Текущая конфигурация соответствует рекомендуемым требованиям DataLens 1.0.
Критических зависимостей от внешних сервисов нет.