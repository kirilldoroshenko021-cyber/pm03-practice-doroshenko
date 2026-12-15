# Журнал установки и настройки окружения

**Студент:** Дорошенко Кирилл, группа 9/3-РПО-24/1  
**Проект:** DataLens 1.0

| Дата | Шаг | Команда / действие | Результат | Ошибки и решения |
|---|---|---|---|---|
| 14.12.2026 | Выбор темы | Анализ задания ПМ.03, выбор темы DataLens | Тема зафиксирована | — |
| 15.12.2026 | Проверка ПК | `Get-CimInstance`, `dotnet --info` | Windows 10 22H2 19045 x64, 8 ГБ ОЗУ, .NET SDK 9.0.304, Git отсутствует | Git не установлен — установлен далее |
| 15.12.2026 | Установка Git | `winget install --id Git.Git -e` | Установлен Git 2.56.1.windows.2 | В терминале VS Code `git` не распознан: VS Code был открыт до установки Git → перезапуск VS Code, `git --version` успешно |
| 15.12.2026 | Запуск VS Code из терминала | `code .` | Ошибка: команда не найдена | `code` не добавлена в PATH → папка открыта через File → Open Folder; shell-команда необязательна |
| 15.12.2026 | Создание решения | `dotnet new sln -n DataLens`, `dotnet new wpf -n DataLens.App -o src/DataLens.App`, `dotnet new xunit -n DataLens.Tests -o tests/DataLens.Tests`, `dotnet sln add` | Созданы проект WPF и тестовый проект xUnit; target `net9.0-windows` | — |
| 15.12.2026 | Сборка | `dotnet build` | Успешно за 38,5 с, DataLens.App.dll и DataLens.Tests.dll собраны | — |
| 15.12.2026 | Структура портфолио | Созданы папки `01_analiz`–`07_dokumentaciya`, `progress`, `otchet`, `samples`, `screenshoty`; `.gitignore` | Структура готова; пустые папки отмечены `.gitkeep` | Пустые каталоги Git не отслеживает → добавлены `.gitkeep` |
| 15.12.2026 | Документация | README, ТЗ, модель данных, схема экранов | Файлы созданы | `model-dannyh.md` обрезался до 527 байт (только mermaid) → восстановлен полный текст, 1716 байт. Кракозябры в PowerShell при `Get-Content` — это UTF-8 без указания кодировки → читать с `-Encoding UTF8`, файл корректен |
| 15.12.2026 | Git | `git init -b main`, `git config`, коммиты `day02`, `git push -u origin main` | Репозиторий GitHub создан, 3 коммита, push успешен (27 объектов, 9,17 KiB) | Вход через Git Credential Manager выполнен через браузер |

## Итоговые версии

- Windows 10 Домашняя 22H2 (10.0.19045), x64
- .NET SDK 9.0.304
- .NET Desktop Runtime 9.0.8
- Git 2.56.1.windows.2
- Visual Studio Code [версия]