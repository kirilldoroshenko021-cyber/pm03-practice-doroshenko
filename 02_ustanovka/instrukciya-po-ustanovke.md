# Инструкция по установке DataLens 1.0

## 1. Что понадобится
- Компьютер с Windows 10/11 x64.
- Репозиторий с исходным кодом или готовая папка `publish` (self-contained).
- PowerShell 5.1 или новее.

## 2. Сборка приложения (если есть исходники)
Откройте PowerShell в корне репозитория и выполните:

```powershell
dotnet publish src\DataLens.App -c Release -r win-x64 --self-contained true -p:PublishSingleFile=false -o publish

## Скачать установщик (Windows 10/11 x64)

[DataLens-Setup-1.0.1.exe](https://github.com/kirilldoroshenko021-cyber/pm03-practice-doroshenko/releases/latest) — один установщик, без PowerShell и без прав администратора.