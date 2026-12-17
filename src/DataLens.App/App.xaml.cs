using System.IO;
using System.Windows;
using DataLens.App.Data;
using DataLens.App.Infrastructure;
using DataLens.App.Services;
using DataLens.App.Views;
using Microsoft.Extensions.Configuration;
using Serilog;
using MessageBox = DataLens.App.Views.AppDialog;

namespace DataLens.App;

public partial class App : Application
{
    private Database? _database;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        ThemeManager.Initialize();
        EventManager.RegisterClassHandler(typeof(Window), FrameworkElement.LoadedEvent,
            new RoutedEventHandler((sender, _) =>
            {
                if (sender is Window window)
                    WindowTheme.Apply(window);
            }));
        ShutdownMode = ShutdownMode.OnExplicitShutdown;

        var config = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: false, reloadOnChange: false)
            .Build();

        var appDataRoot = AppPaths.RootDirectory;
        Directory.CreateDirectory(appDataRoot);

        var logDirectory = Path.Combine(
            appDataRoot,
            config["AppLogging:LogDirectory"] ?? "logs");
        Directory.CreateDirectory(logDirectory);

        var logLevel = Enum.Parse<Serilog.Events.LogEventLevel>(
            config["AppLogging:MinimumLevel"] ?? "Information", true);

        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Is(logLevel)
            .WriteTo.File(
                Path.Combine(logDirectory, "datalens-.log"),
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: int.Parse(config["AppLogging:RetainedFileCount"] ?? "7"))
            .CreateLogger();

        try
        {
            var dbPath = Path.Combine(
                appDataRoot,
                config["Storage:DatabasePath"] ?? "data/datalens.db");

            var db = new Database(dbPath);
            _database = db;
            var initialPassword = db.Initialize();

            if (e.Args.Any(a => a.Equals("--reset-admin", StringComparison.OrdinalIgnoreCase)))
            {
                var newPassword = db.ResetAdminPassword();
                MessageBox.Show(
                    $"Пароль администратора сброшен.\n\n" +
                    $"Логин: admin\n" +
                    $"Новый пароль: {newPassword}\n\n" +
                    $"База данных: {db.DatabasePath}\n\n" +
                    "Пароль показан один раз — сохраните его.",
                    "DataLens — сброс пароля администратора",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                Shutdown();
                return;
            }

            if (initialPassword is not null)
            {
                MessageBox.Show(
                    $"Создана учётная запись администратора.\n\nЛогин: admin\nПароль: {initialPassword}\n\n" +
                    "Сохраните пароль — он показывается только один раз.",
                    "Первый запуск DataLens",
                    MessageBoxButton.OK, MessageBoxImage.Information);
            }

            var audit = new AuditService(db);
            var permissions = new PermissionService(db);
            var auth = new AuthService(
                db, audit,
                int.Parse(config["Security:LockoutAfterAttempts"] ?? "5"),
                int.Parse(config["Security:LockoutMinutes"] ?? "10"));

            var login = new LoginWindow(auth);
            if (login.ShowDialog() != true || login.AuthenticatedUser is null)
            {
                Shutdown();
                return;
            }

            var main = new MainWindow(login.AuthenticatedUser, db, audit, permissions, auth)
            {
                ShowQuickStart = initialPassword is not null
            };
            MainWindow = main;
            ShutdownMode = ShutdownMode.OnMainWindowClose;
            main.Show();
        }
        catch (Exception ex)
        {
            Log.Fatal(ex, "Ошибка запуска приложения");
            MessageBox.Show(
                $"Не удалось запустить приложение:\n{ex.Message}",
                "DataLens — ошибка",
                MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        try
        {
            if (_database is not null)
            {
                var backupService = new BackupService(_database);
                if (backupService.IsAutoBackupEnabled)
                    backupService.CreateBackup();
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Ошибка автоматического резервного копирования");
        }

        Log.CloseAndFlush();
        base.OnExit(e);
    }
}