using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using DataLens.App.Models;

namespace DataLens.App.Controls;

public class ChartCanvas : FrameworkElement
{
    private static readonly Brush[] Palette =
    {
        CreateBrush("#2563EB"), CreateBrush("#16A34A"), CreateBrush("#F59E0B"),
        CreateBrush("#DC2626"), CreateBrush("#7C3AED"), CreateBrush("#0891B2"),
        CreateBrush("#DB2777"), CreateBrush("#65A30D"), CreateBrush("#EA580C"),
        CreateBrush("#4F46E5"), CreateBrush("#0D9488"), CreateBrush("#9333EA")
    };

    public List<ChartPoint> Points { get; private set; } = new();
    public string ChartType { get; private set; } = "bar";
    public string Title { get; private set; } = string.Empty;

    public void SetData(IEnumerable<ChartPoint> points, string chartType, string title)
    {
        Points = points.ToList();
        ChartType = string.IsNullOrWhiteSpace(chartType) ? "bar" : chartType;
        Title = title ?? string.Empty;
        InvalidateVisual();
    }

    public void SavePng(string path, int width = 1000, int height = 600)
    {
        var canvas = new ChartCanvas { Width = width, Height = height };
        canvas.SetData(Points, ChartType, Title);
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

    protected override void OnRender(DrawingContext dc)
    {
        var width = ActualWidth;
        var height = ActualHeight;
        if (width < 10 || height < 10) return;

        dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, width, height));
        var dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;

        if (!string.IsNullOrWhiteSpace(Title))
        {
            var titleText = MakeText(Title, 14, "#111827", FontWeights.SemiBold, dpi);
            dc.DrawText(titleText, new Point(12, 8));
        }

        if (Points.Count == 0)
        {
            var empty = MakeText("Нет данных для отображения", 13, "#6B7280", FontWeights.Normal, dpi);
            dc.DrawText(empty, new Point((width - empty.Width) / 2, (height - empty.Height) / 2));
            return;
        }

        switch (ChartType)
        {
            case "pie":
                DrawPie(dc, width, height, dpi);
                break;
            case "line":
                DrawCartesian(dc, width, height, dpi, true);
                break;
            default:
                DrawCartesian(dc, width, height, dpi, false);
                break;
        }
    }

    private void DrawCartesian(DrawingContext dc, double width, double height, double dpi, bool line)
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

        var gridBrush = CreateBrush("#D1D5DB");

        for (var i = 0; i <= 4; i++)
        {
            var value = maxValue * i / 4.0;
            var y = bottom - plotHeight * i / 4.0;
            dc.DrawLine(new Pen(gridBrush, 1), new Point(left, y), new Point(right, y));
            var label = MakeText(FormatNumber(value), 10, "#6B7280", FontWeights.Normal, dpi);
            dc.DrawText(label, new Point(left - label.Width - 6, y - label.Height / 2));
        }

        var axisPen = new Pen(CreateBrush("#9CA3AF"), 1.2);
        dc.DrawLine(axisPen, new Point(left, top), new Point(left, bottom));
        dc.DrawLine(axisPen, new Point(left, bottom), new Point(right, bottom));

        var count = Points.Count;

        if (line)
        {
            var step = count > 1 ? plotWidth / (count - 1) : 0;
            var geometry = new StreamGeometry();
            using (var ctx = geometry.Open())
            {
                for (var i = 0; i < count; i++)
                {
                    var x = count == 1 ? left + plotWidth / 2 : left + step * i;
                    var y = bottom - plotHeight * Math.Max(0, Points[i].Value) / maxValue;
                    if (i == 0) ctx.BeginFigure(new Point(x, y), false, false);
                    else ctx.LineTo(new Point(x, y), true, true);
                }
            }
            geometry.Freeze();
            dc.DrawGeometry(null, new Pen(Palette[0], 2), geometry);

            for (var i = 0; i < count; i++)
            {
                var x = count == 1 ? left + plotWidth / 2 : left + step * i;
                var y = bottom - plotHeight * Math.Max(0, Points[i].Value) / maxValue;
                dc.DrawEllipse(Brushes.White, new Pen(Palette[0], 2), new Point(x, y), 3.5, 3.5);
            }

            DrawXLabels(dc, dpi, true, left, plotWidth, bottom, count);
        }
        else
        {
            var slot = plotWidth / count;
            var barWidth = Math.Max(2, slot * 0.68);

            for (var i = 0; i < count; i++)
            {
                var x = left + slot * i + (slot - barWidth) / 2;
                var barHeight = plotHeight * Math.Max(0, Points[i].Value) / maxValue;
                dc.DrawRectangle(Palette[i % Palette.Length], null,
                    new Rect(x, bottom - barHeight, barWidth, barHeight));
            }

            DrawXLabels(dc, dpi, false, left, plotWidth, bottom, count);
        }
    }

    private void DrawXLabels(DrawingContext dc, double dpi, bool line, double left,
        double plotWidth, double bottom, int count)
    {
        var every = Math.Max(1, (int)Math.Ceiling(count / 10.0));
        for (var i = 0; i < count; i++)
        {
            if (i % every != 0 && i != count - 1) continue;

            var x = line
                ? (count == 1 ? left + plotWidth / 2 : left + plotWidth / (count - 1) * i)
                : left + plotWidth / count * i + plotWidth / count / 2;

            var text = MakeText(Truncate(Points[i].Label, 12), 10, "#4B5563", FontWeights.Normal, dpi);
            dc.DrawText(text, new Point(x - text.Width / 2, bottom + 6));
        }
    }

    private void DrawPie(DrawingContext dc, double width, double height, double dpi)
    {
        var total = Points.Sum(p => Math.Max(0, p.Value));
        if (total <= 0)
        {
            var empty = MakeText("Нет положительных значений", 13, "#6B7280", FontWeights.Normal, dpi);
            dc.DrawText(empty, new Point((width - empty.Width) / 2, (height - empty.Height) / 2));
            return;
        }

        var top = string.IsNullOrWhiteSpace(Title) ? 10.0 : 42.0;
        var availableHeight = height - top - 10;
        var radius = Math.Min(width * 0.42, availableHeight * 0.42);
        if (radius < 10) return;

        var center = new Point(24 + radius, top + availableHeight / 2);
        var startAngle = -90.0;

        for (var i = 0; i < Points.Count; i++)
        {
            var value = Math.Max(0, Points[i].Value);
            if (value <= 0) continue;

            var sweep = 360.0 * value / total;
            var brush = Palette[i % Palette.Length];

            if (sweep >= 359.99)
            {
                dc.DrawEllipse(brush, new Pen(Brushes.White, 1), center, radius, radius);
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
                dc.DrawGeometry(brush, new Pen(Brushes.White, 1), geometry);
            }

            startAngle += sweep;
        }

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
            var text = MakeText(label, 11, "#374151", FontWeights.Normal, dpi);
            dc.DrawText(text, new Point(legendX + 16, legendY));
            legendY += 22;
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

    private static FormattedText MakeText(string text, double size, string colorHex,
        FontWeight weight, double dpi)
    {
        return new FormattedText(
            text ?? string.Empty,
            CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight,
            new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, weight, FontStretches.Normal),
            size,
            CreateBrush(colorHex),
            dpi);
    }

    private static Brush CreateBrush(string hex)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        return brush;
    }
}