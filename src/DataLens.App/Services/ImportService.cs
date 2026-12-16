using System.Data;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Diagnostics;
using DataLens.App.Infrastructure;
using Dapper;
using DataLens.App.Data;
using DataLens.App.Models;
using ExcelDataReader;

namespace DataLens.App.Services;

public class ImportService
{
    private readonly Database _db;
    private readonly AuditService _audit;

    private static readonly string[] DateFormats =
    {
        "dd.MM.yyyy", "d.M.yyyy", "dd.MM.yyyy HH:mm", "dd.MM.yyyy HH:mm:ss",
        "yyyy-MM-dd", "yyyy-MM-dd HH:mm:ss", "yyyy-MM-ddTHH:mm:ss",
        "dd/MM/yyyy", "dd/MM/yyyy HH:mm"
    };

    static ImportService()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    }

    public ImportService(Database db, AuditService audit)
    {
        _db = db;
        _audit = audit;
    }

    public ImportPreview Preview(ImportOptions options, int maxRows = 20)
    {
        var preview = new ImportPreview();
        try
        {
            var raw = ReadRaw(options);
            preview.Headers = raw.Headers;
            preview.DetectedDelimiter = raw.Delimiter;
            preview.DetectedEncoding = raw.EncodingName;
            preview.TotalRowsInFile = raw.Rows.Count;

            var sample = raw.Rows.Take(200).ToList();
            var clean = CleanAndNormalize(raw.Headers, sample, options);
            preview.Rows = clean.Rows.Take(maxRows).ToList();
        }
        catch (Exception ex)
        {
            preview.Error = ex.Message;
        }
        return preview;
    }

    public ImportReport Import(ImportOptions options, long userId, Action<int>? progress = null)
    {
        var startedAt = DateTime.Now;
        var stopwatch = Stopwatch.StartNew();
        progress?.Invoke(0);

        var raw = ReadRaw(options);
        var clean = CleanAndNormalize(raw.Headers, raw.Rows, options);

        var datasetName = string.IsNullOrWhiteSpace(options.DatasetName)
            ? Path.GetFileNameWithoutExtension(options.FilePath)
            : options.DatasetName.Trim();

        var report = new ImportReport
        {
            DatasetName = datasetName,
            RowsTotal = raw.Rows.Count,
            RowsImported = clean.Rows.Count,
            EmptyRowsRemoved = clean.EmptyRowsRemoved,
            DuplicatesRemoved = clean.DuplicatesRemoved,
            CellsTrimmed = clean.CellsTrimmed,
            NumbersNormalized = clean.NumbersNormalized,
            DatesNormalized = clean.DatesNormalized,
            Columns = raw.Headers
        };
        report.RowsSkipped = report.RowsTotal - report.RowsImported;

        using var connection = _db.OpenConnection();
        using var transaction = connection.BeginTransaction();

        connection.Execute(
            @"INSERT INTO datasets(name, original_file_name, rows_count, columns_count, created_by, created_at)
              VALUES(@Name, @OriginalFileName, @RowsCount, @ColumnsCount, @CreatedBy, @CreatedAt)",
            new
            {
                Name = datasetName,
                OriginalFileName = Path.GetFileName(options.FilePath),
                RowsCount = report.RowsImported,
                ColumnsCount = raw.Headers.Count,
                CreatedBy = userId,
                CreatedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")
            }, transaction);

        report.DatasetId = connection.ExecuteScalar<long>(
            "SELECT last_insert_rowid()", transaction: transaction);

        for (var i = 0; i < raw.Headers.Count; i++)
        {
            connection.Execute(
                @"INSERT INTO dataset_columns(dataset_id, name, data_type, ordinal)
                  VALUES(@DatasetId, @Name, @DataType, @Ordinal)",
                new
                {
                    DatasetId = report.DatasetId,
                    Name = raw.Headers[i],
                    DataType = clean.ColumnTypes[i],
                    Ordinal = i
                }, transaction);
        }

        var batchSize = AppConfig.BatchSize;
        for (var offset = 0; offset < clean.Rows.Count; offset += batchSize)
        {
            var count = Math.Min(batchSize, clean.Rows.Count - offset);
            var batch = new List<object>(count);
            for (var i = 0; i < count; i++)
            {
                batch.Add(new
                {
                    DatasetId = report.DatasetId,
                    RowNo = offset + i + 1,
                    DataJson = JsonSerializer.Serialize(clean.Rows[offset + i])
                });
            }

            connection.Execute(
                @"INSERT INTO dataset_rows(dataset_id, row_no, data_json)
                  VALUES(@DatasetId, @RowNo, @DataJson)",
                batch, transaction);

            progress?.Invoke((int)((offset + count) * 100.0 / Math.Max(1, clean.Rows.Count)));
        }

        connection.Execute(
            @"INSERT INTO import_runs(dataset_id, user_id, file_name, file_size, rows_total,
                rows_imported, rows_fixed, status, started_at, finished_at, report_json)
              VALUES(@DatasetId, @UserId, @FileName, @FileSize, @RowsTotal,
                @RowsImported, @RowsFixed, 'success', @StartedAt, @FinishedAt, @ReportJson)",
            new
            {
                report.DatasetId,
                UserId = userId,
                FileName = Path.GetFileName(options.FilePath),
                FileSize = new FileInfo(options.FilePath).Length,
                report.RowsTotal,
                report.RowsImported,
                RowsFixed = report.EmptyRowsRemoved + report.DuplicatesRemoved
                            + report.NumbersNormalized + report.DatesNormalized,
                StartedAt = startedAt,
                FinishedAt = DateTime.Now,
                ReportJson = JsonSerializer.Serialize(report)
            }, transaction);

        transaction.Commit();

        stopwatch.Stop();
        report.DurationMs = stopwatch.ElapsedMilliseconds;
        Serilog.Log.Information("Импорт {File}: {Rows} строк за {Ms} мс",
            Path.GetFileName(options.FilePath), report.RowsImported, report.DurationMs);

        _audit.Log(userId, "import_dataset", "dataset", report.DatasetId,
            $"Импортирован файл {Path.GetFileName(options.FilePath)}: {report.RowsImported} строк за {report.DurationMs} мс");

        progress?.Invoke(100);
        return report;
    }

    private sealed class RawData
    {
        public List<string> Headers { get; set; } = new();
        public List<string[]> Rows { get; set; } = new();
        public string Delimiter { get; set; } = string.Empty;
        public string EncodingName { get; set; } = string.Empty;
    }

    private sealed class CleanResult
    {
        public List<string[]> Rows { get; set; } = new();
        public List<string> ColumnTypes { get; set; } = new();
        public int EmptyRowsRemoved { get; set; }
        public int DuplicatesRemoved { get; set; }
        public int CellsTrimmed { get; set; }
        public int NumbersNormalized { get; set; }
        public int DatesNormalized { get; set; }
    }

    private RawData ReadRaw(ImportOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.FilePath) || !File.Exists(options.FilePath))
            throw new FileNotFoundException("Файл не найден.");

        var fileSize = new FileInfo(options.FilePath).Length;
        var maxBytes = AppConfig.MaxFileSizeMb * 1024L * 1024L;
        if (fileSize > maxBytes)
            throw new InvalidOperationException(
                $"Файл больше допустимого размера ({AppConfig.MaxFileSizeMb} МБ). " +
                "Измените параметр Import.MaxFileSizeMb в appsettings.json.");

        var extension = Path.GetExtension(options.FilePath).ToLowerInvariant();
        return extension is ".xlsx" or ".xls" ? ReadExcel(options) : ReadCsv(options);
    }

    private RawData ReadCsv(ImportOptions options)
    {
        var (encoding, encodingName) = ResolveEncoding(options.FilePath, options.EncodingName);

        string text;
        using (var stream = new FileStream(options.FilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        using (var reader = new StreamReader(stream, encoding, detectEncodingFromByteOrderMarks: true))
        {
            text = reader.ReadToEnd();
        }

        string delimiter;
        if (options.Delimiter == "auto")
        {
            var firstLine = text
                .Split(new[] { "\r\n", "\n", "\r" }, StringSplitOptions.RemoveEmptyEntries)
                .FirstOrDefault() ?? string.Empty;
            delimiter = DetectDelimiter(firstLine);
        }
        else
        {
            delimiter = options.Delimiter;
        }

        var records = ParseDelimited(text, delimiter);
        if (records.Count == 0)
            throw new InvalidOperationException("Файл пуст.");

        var data = new RawData { Delimiter = delimiter, EncodingName = encodingName };
        data.Headers = NormalizeHeaders(records[0]);

        for (var r = 1; r < records.Count; r++)
        {
            var record = records[r];
            var row = new string[data.Headers.Count];
            for (var c = 0; c < row.Length; c++)
                row[c] = c < record.Count ? record[c] : string.Empty;
            data.Rows.Add(row);
        }

        return data;
    }

    private RawData ReadExcel(ImportOptions options)
    {
        using var stream = new FileStream(options.FilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var reader = ExcelReaderFactory.CreateReader(stream);

        var dataSet = reader.AsDataSet(new ExcelDataSetConfiguration
        {
            ConfigureDataTable = _ => new ExcelDataTableConfiguration { UseHeaderRow = true }
        });

        if (dataSet.Tables.Count == 0)
            throw new InvalidOperationException("В файле нет листов.");

        var table = dataSet.Tables[0];
        var data = new RawData { EncodingName = "XLSX" };
        data.Headers = NormalizeHeaders(
            table.Columns.Cast<DataColumn>().Select(c => c.ColumnName).ToList());

        foreach (DataRow row in table.Rows)
        {
            var values = new string[data.Headers.Count];
            for (var i = 0; i < values.Length; i++)
                values[i] = i < row.ItemArray.Length ? row.ItemArray[i]?.ToString() ?? string.Empty : string.Empty;
            data.Rows.Add(values);
        }

        return data;
    }

    private static (Encoding Encoding, string Name) ResolveEncoding(string path, string option)
    {
        if (option == "utf-8")
            return (new UTF8Encoding(false), "UTF-8");
        if (option == "windows-1251")
            return (Encoding.GetEncoding(1251), "Windows-1251");

        var buffer = new byte[64 * 1024];
        int read;
        using (var stream = File.OpenRead(path))
            read = stream.Read(buffer, 0, buffer.Length);

        if (read >= 3 && buffer[0] == 0xEF && buffer[1] == 0xBB && buffer[2] == 0xBF)
            return (new UTF8Encoding(true), "UTF-8 (BOM)");

        if (read == buffer.Length && read > 4)
            read -= 4;

        try
        {
            new UTF8Encoding(false, true).GetString(buffer, 0, read);
            return (new UTF8Encoding(false), "UTF-8");
        }
        catch (DecoderFallbackException)
        {
            return (Encoding.GetEncoding(1251), "Windows-1251");
        }
    }

    private static string DetectDelimiter(string line)
    {
        if (string.IsNullOrWhiteSpace(line))
            return ";";

        var candidates = new[] { ";", ",", "\t", "|" };
        var best = ";";
        var bestCount = 0;

        foreach (var candidate in candidates)
        {
            var count = CountOutsideQuotes(line, candidate[0]);
            if (count > bestCount)
            {
                best = candidate;
                bestCount = count;
            }
        }

        return best;
    }

    private static List<List<string>> ParseDelimited(string text, string delimiter)
    {
        var results = new List<List<string>>();
        var currentRow = new List<string>();
        var field = new StringBuilder();
        var inQuotes = false;
        var delimiterChar = string.IsNullOrEmpty(delimiter) ? ';' : delimiter[0];

        var i = 0;
        while (i < text.Length)
        {
            var ch = text[i];

            if (inQuotes)
            {
                if (ch == '"')
                {
                    if (i + 1 < text.Length && text[i + 1] == '"')
                    {
                        field.Append('"');
                        i += 2;
                        continue;
                    }
                    inQuotes = false;
                    i++;
                    continue;
                }
                field.Append(ch);
                i++;
                continue;
            }

            if (ch == '"' && field.Length == 0)
            {
                inQuotes = true;
                i++;
                continue;
            }

            if (ch == delimiterChar)
            {
                currentRow.Add(field.ToString());
                field.Clear();
                i++;
                continue;
            }

            if (ch == '\r' || ch == '\n')
            {
                currentRow.Add(field.ToString());
                field.Clear();
                results.Add(currentRow);
                currentRow = new List<string>();

                if (ch == '\r' && i + 1 < text.Length && text[i + 1] == '\n')
                    i += 2;
                else
                    i++;
                continue;
            }

            field.Append(ch);
            i++;
        }

        if (field.Length > 0 || currentRow.Count > 0)
        {
            currentRow.Add(field.ToString());
            results.Add(currentRow);
        }

        return results;
    }

    private static int CountOutsideQuotes(string text, char symbol)
    {
        var count = 0;
        var inQuotes = false;
        foreach (var ch in text)
        {
            if (ch == '"') inQuotes = !inQuotes;
            else if (ch == symbol && !inQuotes) count++;
        }
        return count;
    }

    private static List<string> NormalizeHeaders(List<string> raw)
    {
        var result = new List<string>();
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        for (var i = 0; i < raw.Count; i++)
        {
            var name = (raw[i] ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(name))
                name = $"Колонка {i + 1}";

            var baseName = name;
            var suffix = 2;
            while (!used.Add(name))
                name = $"{baseName}_{suffix++}";

            result.Add(name);
        }

        return result;
    }

    private static CleanResult CleanAndNormalize(List<string> headers, List<string[]> rawRows,
        ImportOptions options)
    {
        var result = new CleanResult();

        if (!options.CleanData)
        {
            result.ColumnTypes = DetectTypes(rawRows, headers.Count);
            foreach (var raw in rawRows)
            {
                var row = new string[headers.Count];
                for (var i = 0; i < headers.Count; i++)
                    row[i] = i < raw.Length ? raw[i] ?? string.Empty : string.Empty;
                result.Rows.Add(row);
            }
            return result;
        }

        var trimmedRows = new List<string[]>(rawRows.Count);

        foreach (var raw in rawRows)
        {
            var row = new string[headers.Count];
            for (var i = 0; i < headers.Count; i++)
            {
                var value = i < raw.Length ? raw[i] ?? string.Empty : string.Empty;
                var trimmed = value.Trim();
                if (trimmed != value)
                    result.CellsTrimmed++;
                row[i] = trimmed;
            }

            if (row.All(string.IsNullOrWhiteSpace))
            {
                result.EmptyRowsRemoved++;
                continue;
            }

            trimmedRows.Add(row);
        }

        if (options.RemoveDuplicates)
        {
            var seen = new HashSet<string>();
            var unique = new List<string[]>(trimmedRows.Count);
            foreach (var row in trimmedRows)
            {
                var key = string.Join("\u001f", row);
                if (seen.Add(key))
                    unique.Add(row);
                else
                    result.DuplicatesRemoved++;
            }
            trimmedRows = unique;
        }

        result.ColumnTypes = DetectTypes(trimmedRows, headers.Count);

        foreach (var row in trimmedRows)
        {
            for (var i = 0; i < headers.Count; i++)
            {
                var value = row[i];
                if (string.IsNullOrWhiteSpace(value))
                    continue;

                if (result.ColumnTypes[i] == "number" && TryParseNumber(value, out var number))
                {
                    var normalized = number.ToString(CultureInfo.InvariantCulture);
                    if (normalized != value) result.NumbersNormalized++;
                    row[i] = normalized;
                }
                else if (result.ColumnTypes[i] == "date" && TryParseDate(value, out var date))
                {
                    var normalized = date.TimeOfDay == TimeSpan.Zero
                        ? date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                        : date.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
                    if (normalized != value) result.DatesNormalized++;
                    row[i] = normalized;
                }
            }
            result.Rows.Add(row);
        }

        return result;
    }

    private static List<string> DetectTypes(List<string[]> rows, int columnCount)
    {
        var types = new List<string>();
        const int sampleSize = 200;

        for (var column = 0; column < columnCount; column++)
        {
            var nonEmpty = 0;
            var numbers = 0;
            var dates = 0;

            foreach (var row in rows.Take(sampleSize))
            {
                var value = row[column];
                if (string.IsNullOrWhiteSpace(value)) continue;

                nonEmpty++;
                if (TryParseNumber(value, out _))
                    numbers++;
                else if (TryParseDate(value, out _))
                    dates++;
            }

            if (nonEmpty == 0) types.Add("text");
            else if (numbers == nonEmpty) types.Add("number");
            else if (dates == nonEmpty) types.Add("date");
            else types.Add("text");
        }

        return types;
    }

    private static bool TryParseNumber(string text, out decimal value)
    {
        value = 0;
        if (string.IsNullOrWhiteSpace(text)) return false;

        var cleaned = text
            .Replace(" ", string.Empty)
            .Replace("\u00A0", string.Empty)
            .Replace(",", ".");

        return decimal.TryParse(cleaned, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }

    private static bool TryParseDate(string text, out DateTime value)
    {
        return DateTime.TryParseExact(text, DateFormats, CultureInfo.InvariantCulture,
            DateTimeStyles.AllowWhiteSpaces, out value);
    }
}