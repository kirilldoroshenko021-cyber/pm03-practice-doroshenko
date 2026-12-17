using System.Windows;
using DataLens.App.Infrastructure;

namespace DataLens.App.Views;

public partial class QuickStartWindow : AppWindow
{
    public bool StartImport { get; private set; }

    public QuickStartWindow()
    {
        InitializeComponent();
        SourceInitialized += (_, _) => WindowTheme.Apply(this);
    }

    private void ImportButton_Click(object sender, RoutedEventArgs e)
    {
        StartImport = true;
        DialogResult = true;
    }

    private void LaterButton_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}