using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using DataLens.App.Infrastructure;
using DataLens.App.Models;

namespace DataLens.App.Controls;

public class ChartCanvas : FrameworkElement
{
    private static readonly Brush[] Palette =
    {
        CreateBrush("#3B82F6"), CreateBrush("#22C55E"), CreateBrush("#F59E0B"),
        CreateBrush("#EF4444"), CreateBrush("#8B5CF6"), CreateBrush("#06B6D4"),
        CreateBrush("#EC4899"), CreateBrush("#84CC16"), CreateBrush("#F97316"),
        CreateBrush("#6366F1"), CreateBrush("#14B8A6"), CreateBrush("#A855F7")
    };

    private const double AnimationDurationMs = 800;

    private DispatcherTimer? _timer;
    private Stopwatch? _watch;
    private double _progress = 1;
    private bool _pendingAnimation;

    public List<ChartPoint> Points { get; private set; } = new();
    public string ChartType { get; private set; } = "bar";
    public string Title { get; private set; } = string.Empty;

    public ChartCanvas()
    {
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        ThemeManager.ThemeChanged += OnThemeChanged;
        if (_pendingAnimation)
            StartAnimation();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        ThemeManager.ThemeChanged -= OnThemeChanged;
        _timer?.Stop();
    }

    private void OnThemeChanged() => InvalidateVisual();

    public void SetData(IEnumerable<ChartPoint> points, string chartType, string title)
    {
        Points = points.ToList();
        ChartType = string.IsNullOrWhiteSpace(chartType) ? "bar" : chartType;
        Title = title ?? string.Empty;
        _progress = 0;
        _pendingAnimation = true;

        if (IsLoaded)
            StartAnimation();

        InvalidateVisual();
    }

    private void StartAnimation()
    {
        _pendingAnimation = false;
        _progress = 0;
        _watch = Stopwatch.StartNew();

        if (_timer is null)
        {
            _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(15) };
            _timer.Tick += OnAnimationTick;
        }
        _timer.Start();
    }

    private void OnAnimationTick(object? sender, EventArgs e)
    {
        if (_watch is null)
        {
            _timer?.Stop();
            return;
        }

        var t = _watch.Elapsed.TotalMilliseconds / AnimationDurationMs;
        if (t >= 1)
        {
            _progress = 1;
            _timer?.Stop();
        }
        else
        {
            _progress = 1 - Math.Pow(1 - t, 3);
        }

        InvalidateVisual();
    }

    public void SavePng(string path, int width = 1000, int height = 600)
    {
        var canvas = new ChartCanvas { Width = width, Height = height };
        canvas.SetData(Points, ChartType, Title);
        canvas._progress = 1;
        canvas._pendingAnimation = false;
        canvas.Measure(new Size(width, height));
        canvas.Arrange(new Rect(0, 0, width, height));
        canvas.UpdateLayout();

        var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(canvas);

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(path);
        encoder.Save(stream);
    }

    private sealed class ThemeColors
    {
        public Brush Background { get; init; } = Brushes.White;
        public Brush TextPrimary { get; init; } = Brushes.Black;
        public Brush ChartText { get; init; } = Brushes.Gray;
        public Brush Grid { get; init; } = Brushes.LightGray;
        public Brush Axis { get; init; } = Brushes.Gray;
        public Brush CardBorder { get; init; } = Brushes.LightGray;

        public static ThemeColors Load() => new()
        {
            Background = ThemeBrush("ChartBackgroundBrush", "#FFFFFF"),
            TextPrimary = ThemeBrush("TextPrimaryBrush", "#111827"),
            ChartText = ThemeBrush("ChartTextBrush", "#6B7280"),
            Grid = ThemeBrush("ChartGridBrush", "#E5E7EB"),
            Axis = ThemeBrush("ChartAxisBrush", "#9CA3AF"),
            CardBorder = ThemeBrush("CardBorderBrush", "#E5E7EB")
        };
    }

    protected override void OnRender(DrawingContext dc)
    {
        var width = ActualWidth;
        var height = ActualHeight;
        if (width < 10 || height < 10) return;

        var colors = ThemeColors.Load();
        dc.DrawRectangle(colors.Background, null, new Rect(0, 0, width, height));
        var dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        var progress = Math.Clamp(_progress, 0, 1);

        if (!string.IsNullOrWhiteSpace(Title))
        {
            var titleText = MakeText(Title, 14, colors.TextPrimary, FontWeights.SemiBold, dpi);
            dc.DrawText(titleText, new Point(12, 8));
        }

        if (Points.Count == 0)
        {
            var empty = MakeText("Нет данных для отображения", 13, colors.ChartText, FontWeights.Normal, dpi);
            dc.DrawText(empty, new Point((width - empty.Width) / 2, (height - empty.Height) / 2));
            return;
        }

        switch (ChartType)
        {
            case "pie":
                DrawPie(dc, width, height, dpi, colors, progress);
                break;
            case "line":
                DrawCartesian(dc, width, height, dpi, colors, progress, true);
                break;
            default:
                DrawCartesian(dc, width, height, dpi, colors, progress, false);
                break;
        }
    }

    private void DrawCartesian(DrawingContext dc, double width, double height, double dpi,
        ThemeColors colors, double progress, bool line)
    {
        var left = 62.0;
        var top = string.IsNullOrWhiteSpace(Title) ? 16.0 : 42.0;
        var right = width - 16.0;
        var bottom = height - 44.0;
        var plotWidth = Math.Max(10, right - left);
        var plotHeight = Math.Max(10, bottom - top);

        var maxValue = Points.Max(p => p.Value);
        if (maxValue <= 0) maxValue = 1;
        maxValue *= 1.1;

        for (var i = 0; i <= 4; i++)
        {
            var value = maxValue * i / 4.0;
            var y = bottom - plotHeight * i / 4.0;
            dc.DrawLine(new Pen(colors.Grid, 1), new Point(left, y), new Point(right, y));
            var label = MakeText(FormatNumber(value), 10, colors.ChartText, FontWeights.Normal, dpi);
            dc.DrawText(label, new Point(left - label.Width - 6, y - label.Height / 2));
        }

        var axisPen = new Pen(colors.Axis, 1.2);
        dc.DrawLine(axisPen, new Point(left, top), new Point(left, bottom));
        dc.DrawLine(axisPen, new Point(left, bottom), new Point(right, bottom));

        var count = Points.Count;
        var labelOpacity = Math.Clamp((progress - 0.25) / 0.75, 0, 1);

        if (line)
        {
            var step = count > 1 ? plotWidth / (count - 1) : 0;

            if (count == 1)
            {
                var x = left + plotWidth / 2;
                var y = bottom - plotHeight * Math.Max(0, Points[0].Value) * progress / maxValue;
                dc.DrawEllipse(colors.Background, new Pen(Palette[0], 2), new Point(x, y), 3.5, 3.5);
            }
            else
            {
                var segmentProgress = progress * (count - 1);
                var fullSegments = (int)Math.Floor(segmentProgress);
                var partial = segmentProgress - fullSegments;
                if (fullSegments > count - 1) fullSegments = count - 1;

                var geometry = new StreamGeometry();
                using (var ctx = geometry.Open())
                {
                    var firstY = bottom - plotHeight * Math.Max(0, Points[0].Value) / maxValue;
                    ctx.BeginFigure(new Point(left, firstY), false, false);

                    for (var i = 1; i <= fullSegments; i++)
                    {
                        var x = left + step * i;
                        var y = bottom - plotHeight * Math.Max(0, Points[i].Value) / maxValue;
                        ctx.LineTo(new Point(x, y), true, true);
                    }

                    if (partial > 0 && fullSegments < count - 1)
                    {
                        var fromX = left + step * fullSegments;
                        var fromY = bottom - plotHeight * Math.Max(0, Points[fullSegments].Value) / maxValue;
                        var toX = left + step * (fullSegments + 1);
                        var toY = bottom - plotHeight * Math.Max(0, Points[fullSegments + 1].Value) / maxValue;
                        ctx.LineTo(new Point(fromX + (toX - fromX) * partial,
                            fromY + (toY - fromY) * partial), true, true);
                    }
                }
                geometry.Freeze();
                dc.DrawGeometry(null, new Pen(Palette[0], 2.2), geometry);

                for (var i = 0; i <= Math.Min(count - 1, fullSegments); i++)
                {
                    var x = left + step * i;
                    var y = bottom - plotHeight * Math.Max(0, Points[i].Value) / maxValue;
                    dc.DrawEllipse(colors.Background, new Pen(Palette[0], 2), new Point(x, y), 3.5, 3.5);
                }
            }

            dc.PushOpacity(labelOpacity);
            DrawXLabels(dc, dpi, colors, true, left, plotWidth, bottom, count);
            dc.Pop();
        }
        else
        {
            var slot = plotWidth / count;
            var barWidth = Math.Max(2, slot * 0.68);

            for (var i = 0; i < count; i++)
            {
                var x = left + slot * i + (slot - barWidth) / 2;
                var barHeight = plotHeight * Math.Max(0, Points[i].Value) * progress / maxValue;
                var radius = Math.Min(4, Math.Min(barWidth / 2, Math.Max(0, barHeight / 2)));
                dc.DrawRoundedRectangle(Palette[i % Palette.Length], null,
                    new Rect(x, bottom - barHeight, barWidth, barHeight), radius, radius);

                if (count <= 12 && progress > 0.5)
                {
                    dc.PushOpacity(Math.Clamp((progress - 0.5) / 0.5, 0, 1));
                    var valueText = MakeText(FormatNumber(Points[i].Value), 9, colors.ChartText, FontWeights.Normal, dpi);
                    dc.DrawText(valueText, new Point(x + barWidth / 2 - valueText.Width / 2,
                        bottom - barHeight - valueText.Height - 2));
                    dc.Pop();
                }
            }

            dc.PushOpacity(labelOpacity);
            DrawXLabels(dc, dpi, colors, false, left, plotWidth, bottom, count);
            dc.Pop();
        }
    }

    private void DrawXLabels(DrawingContext dc, double dpi, ThemeColors colors, bool line,
        double left, double plotWidth, double bottom, int count)
    {
        var every = Math.Max(1, (int)Math.Ceiling(count / 10.0));
        for (var i = 0; i < count; i++)
        {
            if (i % every != 0 && i != count - 1) continue;

            var x = line
                ? (count == 1 ? left + plotWidth / 2 : left + plotWidth / (count - 1) * i)
                : left + plotWidth / count * i + plotWidth / count / 2;

            var text = MakeText(Truncate(Points[i].Label, 12), 10, colors.ChartText, FontWeights.Normal, dpi);
            dc.DrawText(text, new Point(x - text.Width / 2, bottom + 6));
        }
    }

    private void DrawPie(DrawingContext dc, double width, double height, double dpi,
        ThemeColors colors, double progress)
    {
        var total = Points.Sum(p => Math.Max(0, p.Value));
        if (total <= 0)
        {
            var empty = MakeText("Нет положительных значений", 13, colors.ChartText, FontWeights.Normal, dpi);
            dc.DrawText(empty, new Point((width - empty.Width) / 2, (height - empty.Height) / 2));
            return;
        }

        var top = string.IsNullOrWhiteSpace(Title) ? 10.0 : 42.0;
        var availableHeight = height - top - 10;
        var radius = Math.Min(width * 0.42, availableHeight * 0.42);
        if (radius < 10) return;

        var center = new Point(24 + radius, top + availableHeight / 2);
        var startAngle = -90.0;
        var totalSweep = 360.0 * progress;

        for (var i = 0; i < Points.Count; i++)
        {
            var value = Math.Max(0, Points[i].Value);
            if (value <= 0) continue;

            var sweep = totalSweep * value / total;
            if (sweep <= 0) continue;
            var brush = Palette[i % Palette.Length];

            if (sweep >= 359.99)
            {
                dc.DrawEllipse(brush, new Pen(colors.Background, 1), center, radius, radius);
            }
            else
            {
                var endAngle = startAngle + sweep;
                var startPoint = PointOnCircle(center, radius, startAngle);
                var endPoint = PointOnCircle(center, radius, endAngle);

                var figure = new PathFigure { StartPoint = center, IsClosed = true };
                figure.Segments.Add(new LineSegment(startPoint, true));
                figure.Segments.Add(new ArcSegment(endPoint, new Size(radius, radius), 0,
                    sweep > 180, SweepDirection.Clockwise, true));
                figure.Segments.Add(new LineSegment(center, true));

                var geometry = new PathGeometry();
                geometry.Figures.Add(figure);
                dc.DrawGeometry(brush, new Pen(colors.Background, 1), geometry);
            }

            startAngle += sweep;
        }

        dc.DrawEllipse(colors.Background, new Pen(colors.CardBorder, 1), center, radius * 0.55, radius * 0.55);

        var centerOpacity = Math.Clamp((progress - 0.35) / 0.65, 0, 1);
        if (centerOpacity > 0)
        {
            dc.PushOpacity(centerOpacity);
            var captionText = MakeText("Всего", 10, colors.ChartText, FontWeights.Normal, dpi);
            var totalText = MakeText(FormatNumber(total), 15, colors.TextPrimary, FontWeights.SemiBold, dpi);
            var blockHeight = captionText.Height + totalText.Height;
            var startY = center.Y - blockHeight / 2;
            dc.DrawText(captionText, new Point(center.X - captionText.Width / 2, startY));
            dc.DrawText(totalText, new Point(center.X - totalText.Width / 2, startY + captionText.Height));
            dc.Pop();
        }

        var legendOpacity = Math.Clamp((progress - 0.4) / 0.6, 0, 1);
        if (legendOpacity > 0)
        {
            dc.PushOpacity(legendOpacity);
            var legendX = center.X + radius + 24;
            var legendY = top + 8;

            for (var i = 0; i < Points.Count && i < 12; i++)
            {
                var value = Math.Max(0, Points[i].Value);
                if (value <= 0) continue;
                if (legendY + 22 > height) break;

                dc.DrawRectangle(Palette[i % Palette.Length], null,
                    new Rect(legendX, legendY + 3, 10, 10));

                var percent = value / total * 100.0;
                var label = $"{Truncate(Points[i].Label, 18)} — {FormatNumber(value)} ({percent:0.#}%)";
                var text = MakeText(label, 11, colors.ChartText, FontWeights.Normal, dpi);
                dc.DrawText(text, new Point(legendX + 16, legendY));
                legendY += 22;
            }
            dc.Pop();
        }
    }

    private static Point PointOnCircle(Point center, double radius, double angleDegrees)
    {
        var radians = angleDegrees * Math.PI / 180.0;
        return new Point(center.X + radius * Math.Cos(radians), center.Y + radius * Math.Sin(radians));
    }

    private static string FormatNumber(double value)
    {
        var culture = CultureInfo.GetCultureInfo("ru-RU");
        return Math.Abs(value) >= 1000
            ? value.ToString("N0", culture)
            : value.ToString("0.##", culture);
    }

    private static string Truncate(string? text, int max)
    {
        text ??= string.Empty;
        return text.Length <= max ? text : text[..(max - 1)] + "…";
    }

    private static FormattedText MakeText(string text, double size, Brush brush,
        FontWeight weight, double dpi)
    {
        return new FormattedText(
            text ?? string.Empty,
            CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight,
            new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, weight, FontStretches.Normal),
            size,
            brush,
            dpi);
    }

    private static Brush ThemeBrush(string key, string fallbackHex)
    {
        if (Application.Current?.TryFindResource(key) is Brush brush)
            return brush;
        return CreateBrush(fallbackHex);
    }

    private static Brush CreateBrush(string hex)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        return brush;
    }
}