using System.IO;
using System.Windows;

namespace DataLens.App.Infrastructure;

public static class ThemeManager
{
    public static string CurrentTheme { get; private set; } = "Light";
    public static bool IsDark => CurrentTheme == "Dark";
    public static event Action? ThemeChanged;

    private static string ThemeFilePath =>
        Path.Combine(AppPaths.DataDirectory, "theme.txt");

    public static void Initialize()
    {
        try
        {
            if (File.Exists(ThemeFilePath))
            {
                var saved = File.ReadAllText(ThemeFilePath).Trim();
                if (saved is "Dark" or "Light")
                    CurrentTheme = saved;
            }
        }
        catch
        {
            CurrentTheme = "Light";
        }

        ApplyDictionary(CurrentTheme);
    }

    public static void Toggle() => Apply(CurrentTheme == "Dark" ? "Light" : "Dark");

    public static void Apply(string theme)
    {
        CurrentTheme = theme == "Dark" ? "Dark" : "Light";
        ApplyDictionary(CurrentTheme);

        try
        {
            var dir = Path.GetDirectoryName(ThemeFilePath);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);
            File.WriteAllText(ThemeFilePath, CurrentTheme);
        }
        catch
        {
            // сохранение темы не критично
        }

        ThemeChanged?.Invoke();
    }

    private static void ApplyDictionary(string theme)
    {
        var app = Application.Current;
        if (app is null) return;

        var dictionary = new ResourceDictionary
        {
            Source = new Uri(
                $"pack://application:,,,/DataLens.App;component/Themes/{theme}Theme.xaml",
                UriKind.Absolute)
        };

        var merged = app.Resources.MergedDictionaries;
        if (merged.Count > 1)
            merged[0] = dictionary;
        else
            merged.Insert(0, dictionary);
    }
}