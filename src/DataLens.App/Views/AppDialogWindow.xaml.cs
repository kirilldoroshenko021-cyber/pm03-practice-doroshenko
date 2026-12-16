using System.Windows;
using DataLens.App.Infrastructure;
using System.Windows.Input;
using System.Windows.Media;

namespace DataLens.App.Views;

public partial class AppDialogWindow : Window
{
    private MessageBoxResult _noResult = MessageBoxResult.No;

    public MessageBoxResult Result { get; private set; } = MessageBoxResult.OK;

    public AppDialogWindow(Window? owner, string message, string caption,
        MessageBoxButton button, MessageBoxImage icon)
    {
        InitializeComponent();
        SourceInitialized += (_, _) => WindowTheme.Apply(this);

        if (owner is not null && owner.IsVisible)
            Owner = owner;
        WindowStartupLocation = owner is not null
            ? WindowStartupLocation.CenterOwner
            : WindowStartupLocation.CenterScreen;

        TitleText.Text = caption;
        MessageText.Text = message;

        Brush iconBrush;
        switch (icon)
        {
            case MessageBoxImage.Warning:
                IconText.Text = "!";
                iconBrush = BrushFromHex("#F59E0B");
                break;
            case MessageBoxImage.Error:
                IconText.Text = "×";
                iconBrush = BrushFromHex("#DC2626");
                break;
            case MessageBoxImage.Question:
                IconText.Text = "?";
                iconBrush = BrushFromHex("#2563EB");
                break;
            default:
                IconText.Text = "i";
                iconBrush = BrushFromHex("#2563EB");
                break;
        }
        IconCircle.Background = iconBrush;

        NoButton.Visibility = Visibility.Collapsed;
        OkButton.Visibility = Visibility.Collapsed;
        YesButton.Visibility = Visibility.Collapsed;

        switch (button)
        {
            case MessageBoxButton.YesNo:
                YesButton.Visibility = Visibility.Visible;
                NoButton.Visibility = Visibility.Visible;
                NoButton.Content = "Нет";
                _noResult = MessageBoxResult.No;
                Result = MessageBoxResult.No;
                break;
            case MessageBoxButton.OKCancel:
                OkButton.Visibility = Visibility.Visible;
                NoButton.Visibility = Visibility.Visible;
                NoButton.Content = "Отмена";
                _noResult = MessageBoxResult.Cancel;
                Result = MessageBoxResult.Cancel;
                break;
            default:
                OkButton.Visibility = Visibility.Visible;
                Result = MessageBoxResult.OK;
                break;
        }

        KeyDown += Dialog_KeyDown;
    }

    private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed)
            DragMove();
    }

    private void OkButton_Click(object sender, RoutedEventArgs e)
    {
        Result = MessageBoxResult.OK;
        Close();
    }

    private void YesButton_Click(object sender, RoutedEventArgs e)
    {
        Result = MessageBoxResult.Yes;
        Close();
    }

    private void NoButton_Click(object sender, RoutedEventArgs e)
    {
        Result = _noResult;
        Close();
    }

    private void Dialog_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            if (NoButton.Visibility == Visibility.Visible)
                NoButton_Click(this, new RoutedEventArgs());
            else
                OkButton_Click(this, new RoutedEventArgs());
        }
        else if (e.Key == Key.Enter)
        {
            if (YesButton.Visibility == Visibility.Visible)
                YesButton_Click(this, new RoutedEventArgs());
            else if (OkButton.Visibility == Visibility.Visible)
                OkButton_Click(this, new RoutedEventArgs());
        }
    }

    private static Brush BrushFromHex(string hex)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        return brush;
    }
}