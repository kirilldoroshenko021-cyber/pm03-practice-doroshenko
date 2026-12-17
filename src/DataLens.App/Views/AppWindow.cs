using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shell;

namespace DataLens.App.Views;

public class AppWindow : Window
{
    private bool _chromeApplied;
    private TextBlock? _titleBlock;

    public AppWindow()
    {
        WindowStyle = WindowStyle.None;
        SetResourceReference(BackgroundProperty, "BackgroundBrush");
        WindowChrome.SetWindowChrome(this, new WindowChrome
        {
            CaptionHeight = 0,
            ResizeBorderThickness = new Thickness(6),
            GlassFrameThickness = new Thickness(0),
            CornerRadius = new CornerRadius(0),
            UseAeroCaptionButtons = false
        });
        SourceInitialized += (_, _) => ApplyChrome();
    }

    protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.Property == TitleProperty && _titleBlock is not null)
            _titleBlock.Text = Title ?? string.Empty;
    }

    private void ApplyChrome()
    {
        if (_chromeApplied) return;
        _chromeApplied = true;

        var canResize = ResizeMode != ResizeMode.NoResize;
        WindowChrome.SetWindowChrome(this, new WindowChrome
        {
            CaptionHeight = 0,
            ResizeBorderThickness = canResize ? new Thickness(6) : new Thickness(0),
            GlassFrameThickness = new Thickness(0),
            CornerRadius = new CornerRadius(0),
            UseAeroCaptionButtons = false
        });

        var original = Content;
        if (original is not UIElement originalElement) return;

        Content = null;

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(36) });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        var titleBar = BuildTitleBar(canResize);
        Grid.SetRow(titleBar, 0);
        root.Children.Add(titleBar);

        Grid.SetRow(originalElement, 1);
        root.Children.Add(originalElement);

        Content = root;
    }

    private Border BuildTitleBar(bool canResize)
    {
        var bar = new Border
        {
            Background = Brushes.Transparent,
            Padding = new Thickness(10, 0, 0, 0)
        };
        bar.MouseLeftButtonDown += TitleBar_MouseLeftButtonDown;

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var titlePanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center
        };

        try
        {
            titlePanel.Children.Add(new Image
            {
                Width = 14,
                Height = 14,
                Source = new BitmapImage(new Uri("pack://application:,,,/Assets/datalens.ico", UriKind.Absolute)),
                Margin = new Thickness(0, 0, 7, 0),
                VerticalAlignment = VerticalAlignment.Center
            });
        }
        catch
        {
            // иконка не критична
        }

        _titleBlock = new TextBlock
        {
            Text = Title ?? string.Empty,
            FontSize = 12,
            VerticalAlignment = VerticalAlignment.Center
        };
        _titleBlock.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondaryBrush");
        titlePanel.Children.Add(_titleBlock);

        Grid.SetColumn(titlePanel, 0);
        grid.Children.Add(titlePanel);

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Right
        };

        if (canResize)
        {
            var minButton = CreateCaptionButton("\uE921", false);
            minButton.Click += (_, _) => WindowState = WindowState.Minimized;
            buttons.Children.Add(minButton);

            var maxButton = CreateCaptionButton("\uE922", false);
            maxButton.Click += (_, _) => WindowState =
                WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
            StateChanged += (_, _) =>
            {
                if (maxButton.Content is TextBlock glyphBlock)
                    glyphBlock.Text = WindowState == WindowState.Maximized ? "\uE923" : "\uE922";
            };
            buttons.Children.Add(maxButton);
        }

        var closeButton = CreateCaptionButton("\uE8BB", true);
        closeButton.Click += (_, _) => Close();
        buttons.Children.Add(closeButton);

        Grid.SetColumn(buttons, 1);
        grid.Children.Add(buttons);
        bar.Child = grid;
        return bar;
    }

    private Button CreateCaptionButton(string glyph, bool isClose)
    {
        var style = (Style)FindResource(isClose ? "WindowCaptionCloseButton" : "WindowCaptionButton");
        return new Button
        {
            Style = style,
            Content = new TextBlock
            {
                Text = glyph,
                FontFamily = new FontFamily("Segoe MDL2 Assets"),
                FontSize = 9,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center
            }
        };
    }

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject dep && IsInsideButton(dep)) return;

        if (ResizeMode == ResizeMode.NoResize)
        {
            if (e.LeftButton == MouseButtonState.Pressed) DragMove();
            return;
        }

        if (e.ClickCount == 2)
        {
            WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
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
}