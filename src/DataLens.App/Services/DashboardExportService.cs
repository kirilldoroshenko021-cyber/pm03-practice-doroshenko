using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DataLens.App.Services;

public class DashboardExportService
{
    public void ExportPng(string path, string title, IReadOnlyList<BitmapSource> images, bool dark)
    {
        const int width = 1000;
        const int margin = 30;
        const int headerHeight = 70;
        const int gap = 18;

        var imageHeight = 500;
        if (images.Count > 0)
            imageHeight = (int)Math.Round((width - margin * 2) * (double)images[0].PixelHeight / images[0].PixelWidth);

        var totalHeight = headerHeight + images.Count * (imageHeight + gap) + margin;
        if (totalHeight < 200) totalHeight = 200;

        var background = dark ? Color.FromRgb(11, 18, 32) : Color.FromRgb(243, 245, 249);
        var titleBrush = new SolidColorBrush(dark ? Color.FromRgb(243, 244, 246) : Color.FromRgb(17, 24, 39));

        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawRectangle(new SolidColorBrush(background), null, new Rect(0, 0, width, totalHeight));

            var dpi = VisualTreeHelper.GetDpi(visual).PixelsPerDip;
            var ft = new FormattedText(
                title ?? string.Empty,
                CultureInfo.CurrentCulture,
                FlowDirection.LeftToRight,
                new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal),
                24, titleBrush, dpi);
            dc.DrawText(ft, new Point(margin, 22));

            var y = headerHeight;
            foreach (var image in images)
            {
                dc.DrawImage(image, new Rect(margin, y, width - margin * 2, imageHeight));
                y += imageHeight + gap;
            }
        }

        var rtb = new RenderTargetBitmap(width, totalHeight, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(visual);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(rtb));
        using var fs = File.Create(path);
        encoder.Save(fs);
    }

    public void ExportPdf(string path, string title, IReadOnlyList<BitmapSource> images)
    {
        const double pageW = 842.0;
        const double pageH = 595.0;
        const double margin = 20.0;

        var pageCount = Math.Max(1, images.Count);
        var objects = new byte[2 + pageCount * 3 + 1][];
        var kids = new List<string>();

        objects[1] = Ascii("<< /Type /Catalog /Pages 2 0 R >>");

        if (images.Count == 0)
        {
            var emptyPageId = 3;
            var emptyContentId = 4;
            var content = Ascii("q Q");
            objects[emptyPageId] = Ascii($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {Format(pageW)} {Format(pageH)}] /Resources << >> /Contents {emptyContentId} 0 R >>");
            objects[emptyContentId] = StreamObject(content);
            objects[5] = Ascii("");
        }
        else
        {
            for (var i = 0; i < images.Count; i++)
            {
                var pageId = 3 + i * 3;
                var contentId = 4 + i * 3;
                var imageId = 5 + i * 3;

                var image = images[i];
                var jpeg = EncodeJpeg(image, 90);

                var drawW = pageW - margin * 2;
                var drawH = drawW * image.PixelHeight / image.PixelWidth;
                if (drawH > pageH - margin * 2)
                {
                    drawH = pageH - margin * 2;
                    drawW = drawH * image.PixelWidth / image.PixelHeight;
                }
                var x = (pageW - drawW) / 2;
                var y = (pageH - drawH) / 2;

                var contentText =
                    $"q\n{Format(drawW)} 0 0 {Format(drawH)} {Format(x)} {Format(y)} cm\n/Im0 Do\nQ\n";
                objects[pageId] = Ascii(
                    $"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {Format(pageW)} {Format(pageH)}] " +
                    $"/Resources << /XObject << /Im0 {imageId} 0 R >> >> /Contents {contentId} 0 R >>");
                objects[contentId] = StreamObject(Encoding.ASCII.GetBytes(contentText));
                objects[imageId] = ImageObject(image.PixelWidth, image.PixelHeight, jpeg);
                kids.Add($"{pageId} 0 R");
            }
        }

        objects[2] = Ascii($"<< /Type /Pages /Kids [{string.Join(" ", kids)}] /Count {pageCount} >>");

        using var fs = File.Create(path);
        WriteAscii(fs, "%PDF-1.4\n");

        var offsets = new long[objects.Length];
        for (var id = 1; id < objects.Length; id++)
        {
            if (objects[id] is null) continue;
            offsets[id] = fs.Position;
            WriteAscii(fs, $"{id} 0 obj\n");
            fs.Write(objects[id], 0, objects[id].Length);
            WriteAscii(fs, "\nendobj\n");
        }

        var xrefPos = fs.Position;
        var size = objects.Length;
        WriteAscii(fs, $"xref\n0 {size}\n");
        WriteAscii(fs, "0000000000 65535 f \n");
        for (var id = 1; id < size; id++)
        {
            if (objects[id] is null)
                WriteAscii(fs, "0000000000 65535 f \n");
            else
                WriteAscii(fs, $"{offsets[id]:D10} 00000 n \n");
        }

        WriteAscii(fs, $"trailer\n<< /Size {size} /Root 1 0 R >>\nstartxref\n{xrefPos}\n%%EOF\n");
    }

    private static byte[] ImageObject(int width, int height, byte[] jpeg)
    {
        var header = Encoding.ASCII.GetBytes(
            $"<< /Type /XObject /Subtype /Image /Width {width} /Height {height} " +
            $"/ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /DCTDecode /Length {jpeg.Length} >>\nstream\n");
        var footer = Encoding.ASCII.GetBytes("\nendstream");
        var result = new byte[header.Length + jpeg.Length + footer.Length];
        Buffer.BlockCopy(header, 0, result, 0, header.Length);
        Buffer.BlockCopy(jpeg, 0, result, header.Length, jpeg.Length);
        Buffer.BlockCopy(footer, 0, result, header.Length + jpeg.Length, footer.Length);
        return result;
    }

    private static byte[] StreamObject(byte[] body)
    {
        var header = Encoding.ASCII.GetBytes($"<< /Length {body.Length} >>\nstream\n");
        var footer = Encoding.ASCII.GetBytes("\nendstream");
        var result = new byte[header.Length + body.Length + footer.Length];
        Buffer.BlockCopy(header, 0, result, 0, header.Length);
        Buffer.BlockCopy(body, 0, result, header.Length, body.Length);
        Buffer.BlockCopy(footer, 0, result, header.Length + body.Length, footer.Length);
        return result;
    }

    private static byte[] Ascii(string text) => Encoding.ASCII.GetBytes(text);

    private static void WriteAscii(Stream stream, string text)
    {
        var bytes = Encoding.ASCII.GetBytes(text);
        stream.Write(bytes, 0, bytes.Length);
    }

    private static string Format(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);

    private static byte[] EncodeJpeg(BitmapSource source, int quality)
    {
        var encoder = new JpegBitmapEncoder { QualityLevel = quality };
        encoder.Frames.Add(BitmapFrame.Create(source));
        using var ms = new MemoryStream();
        encoder.Save(ms);
        return ms.ToArray();
    }
}