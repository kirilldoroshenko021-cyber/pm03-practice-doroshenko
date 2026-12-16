using System.Windows;
using DataLens.App.Infrastructure;
using System.Windows.Input;
using DataLens.App.Models;
using DataLens.App.Services;

namespace DataLens.App.Views;

public partial class LoginWindow : Window
{
    private readonly AuthService _authService;

    public User? AuthenticatedUser { get; private set; }

    public LoginWindow(AuthService authService)
    {
        InitializeComponent();
        SourceInitialized += (_, _) => WindowTheme.Apply(this);
        _authService = authService;
        Loaded += (_, _) => UsernameBox.Focus();
        KeyDown += LoginWindow_KeyDown;
    }

    private void LoginWindow_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            TryLogin();
        }
    }

    private void LoginButton_Click(object sender, RoutedEventArgs e) => TryLogin();

    private void TryLogin()
    {
        ErrorText.Text = string.Empty;
        var username = UsernameBox.Text.Trim();
        var password = PasswordBox.Password;

        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrEmpty(password))
        {
            ErrorText.Text = "Введите логин и пароль.";
            return;
        }

        var (user, error) = _authService.Login(username, password);
        if (user is null)
        {
            ErrorText.Text = error;
            PasswordBox.Clear();
            PasswordBox.Focus();
            return;
        }

        AuthenticatedUser = user;
        DialogResult = true;
    }
}