using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using DataLens.App.Data;
using DataLens.App.Infrastructure;
using DataLens.App.Models;
using DataLens.App.Services;
using DataLens.App.Views;

namespace DataLens.App;

public partial class MainWindow : Window
{
    private readonly User _user;
    private readonly Database _db;
    private readonly AuditService _audit;
    private readonly PermissionService _permissions;
    private readonly AuthService _auth;
    private Button? _activeNav;
    private bool _updatingThemeToggle;

    public bool ShowQuickStart { get; set; }

    public MainWindow(User user, Database db, AuditService audit, PermissionService permissions, AuthService auth)
    {
        InitializeComponent();
        _user = user;
        _db = db;
        _audit = audit;
        _permissions = permissions;
        _auth = auth;

        UserInfoText.Text = $"{_user.Username} · {_user.RoleName}";
        WelcomeText.Text = _user.RoleCode switch
        {
            "admin" => "Вы вошли как администратор: доступны датасеты, импорт, пользователи и настройки.",
            "analyst" => "Вы вошли как аналитик: доступны импорт данных, датасеты и графики.",
            "auditor" => "Вы вошли как аудитор: доступен только просмотр журнала действий.",
            _ => "Вы вошли как зритель: доступен просмотр дашбордов."
        };

        DatasetsButton.IsEnabled = _permissions.Has(_user.RoleId, "view_datasets");
        ImportButton.IsEnabled = _permissions.Has(_user.RoleId, "import_datasets");
        DashboardsButton.IsEnabled = _permissions.Has(_user.RoleId, "view_dashboards");
        UsersButton.IsEnabled = _permissions.Has(_user.RoleId, "manage_users");
        AuditButton.IsEnabled = _permissions.Has(_user.RoleId, "view_audit");
        MaintenanceButton.IsEnabled = _permissions.Has(_user.RoleId, "backup_restore");

        ThemeManager.ThemeChanged += OnThemeChanged;
        Closed += (_, _) => ThemeManager.ThemeChanged -= OnThemeChanged;
        UpdateThemeButton();

        Loaded += (_, _) =>
        {
            if (!ShowQuickStart) return;
            var quick = new QuickStartWindow { Owner = this };
            if (quick.ShowDialog() == true && quick.StartImport)
                ImportButton_Click(this, new RoutedEventArgs());
        };

        if (DatasetsButton.IsEnabled)
            ShowDatasets();
        else if (DashboardsButton.IsEnabled)
            ShowDashboards();
    }

    private void UpdateThemeButton()
    {
        _updatingThemeToggle = true;
        ThemeToggle.IsChecked = ThemeManager.IsDark;
        _updatingThemeToggle = false;
    }

    private void OnThemeChanged()
    {
        UpdateThemeButton();
        HighlightNav(_activeNav);
        WindowTheme.Apply(this);
    }

    private void ThemeToggle_Click(object sender, RoutedEventArgs e)
    {
        if (_updatingThemeToggle) return;
        ThemeManager.Toggle();
    }

    private void HighlightNav(Button? active)
    {
        _activeNav = active;
        var textPrimary = (Brush)FindResource("TextPrimaryBrush");
        var primary = (Brush)FindResource("PrimaryBrush");
        var primaryLight = (Brush)FindResource("PrimaryLightBrush");

        foreach (var button in new[]
                 {
                     DatasetsButton, ImportButton, DashboardsButton,
                     UsersButton, AuditButton, MaintenanceButton
                 })
        {
            button.Background = Brushes.Transparent;
            button.Foreground = textPrimary;
        }

        if (active is not null)
        {
            active.Background = primaryLight;
            active.Foreground = primary;
        }
    }

    private void ShowDatasets()
    {
        WelcomePanel.Visibility = Visibility.Collapsed;
        ContentHost.Content = new DatasetsPage(_db, _audit, _user, _permissions);
        HighlightNav(DatasetsButton);
    }

    private void ShowDashboards()
    {
        WelcomePanel.Visibility = Visibility.Collapsed;
        ContentHost.Content = new DashboardsPage(_db, _audit, _user, _permissions);
        HighlightNav(DashboardsButton);
    }

    private void DatasetsButton_Click(object sender, RoutedEventArgs e) => ShowDatasets();
    private void DashboardsButton_Click(object sender, RoutedEventArgs e) => ShowDashboards();

    private void ImportButton_Click(object sender, RoutedEventArgs e)
    {
        var window = new ImportWindow(_db, _audit, _user) { Owner = this };
        if (window.ShowDialog() == true)
        {
            if (ContentHost.Content is DatasetsPage page)
                page.Refresh();
            else
                ShowDatasets();
        }
    }

    private void UsersButton_Click(object sender, RoutedEventArgs e)
    {
        var window = new UsersWindow(_db, _audit, _user) { Owner = this };
        window.ShowDialog();
    }

    private void AuditButton_Click(object sender, RoutedEventArgs e)
    {
        if (!_permissions.Has(_user.RoleId, "view_audit")) return;
        var window = new AuditWindow(_db) { Owner = this };
        window.ShowDialog();
    }

    private void MaintenanceButton_Click(object sender, RoutedEventArgs e)
    {
        var window = new MaintenanceWindow(_db, _audit, _user) { Owner = this };
        window.ShowDialog();
    }

    private void ChangePasswordButton_Click(object sender, RoutedEventArgs e)
    {
        var window = new ChangePasswordWindow(_db, _audit, _user) { Owner = this };
        window.ShowDialog();
    }

    private void LogoutButton_Click(object sender, RoutedEventArgs e)
    {
        var login = new LoginWindow(_auth);
        if (login.ShowDialog() == true && login.AuthenticatedUser is not null)
        {
            var newMain = new MainWindow(login.AuthenticatedUser, _db, _audit, _permissions, _auth);
            Application.Current.MainWindow = newMain;
            newMain.Show();
            Close();
        }
        else
        {
            Close();
        }
    }

    private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject dep && IsInsideButton(dep)) return;
        if (e.ClickCount == 2)
        {
            ToggleMaximize();
            return;
        }
        if (e.LeftButton == MouseButtonState.Pressed)
            DragMove();
    }

    private static bool IsInsideButton(DependencyObject source)
    {
        DependencyObject? current = source;
        while (current is not null)
        {
            if (current is ButtonBase) return true;
            current = VisualTreeHelper.GetParent(current);
        }
        return false;
    }

    private void MinimizeButton_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void MaximizeButton_Click(object sender, RoutedEventArgs e) => ToggleMaximize();
    private void CloseCaptionButton_Click(object sender, RoutedEventArgs e) => Close();

    private void ToggleMaximize()
    {
        WindowState = WindowState == WindowState.Maximized
            ? WindowState.Normal
            : WindowState.Maximized;
    }

    private void MainWindow_StateChanged(object? sender, EventArgs e)
    {
        if (MaximizeIcon is null) return;
        MaximizeIcon.Text = WindowState == WindowState.Maximized ? "\uE923" : "\uE922";
    }
}