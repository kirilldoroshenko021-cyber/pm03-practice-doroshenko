param(
    [int]$Rows = 100000,
    [string]$OutputPath = ""
)

if ([string]::IsNullOrWhiteSpace($OutputPath)) {
    $OutputPath = Join-Path $PSScriptRoot "benchmark-$Rows.csv"
}

$categories = @("Продукты", "Транспорт", "Жильё", "Связь", "Развлечения", "Одежда", "Здоровье", "Образование")
$comments = @("Покупка", "Оплата", "Перевод", "Подписка", "Прочее")
$start = [datetime]'2025-01-01'
$rnd = [System.Random]::new(42)

$utf8 = [System.Text.UTF8Encoding]::new($false)
$sw = [System.Diagnostics.Stopwatch]::StartNew()
$writer = [System.IO.StreamWriter]::new($OutputPath, $false, $utf8)

$writer.WriteLine("Дата;Категория;Сумма;Комментарий")
$inv = [System.Globalization.CultureInfo]::InvariantCulture

for ($i = 0; $i -lt $Rows; $i++) {
    $date = $start.AddDays($rnd.Next(0, 365)).ToString("dd.MM.yyyy")
    $cat = $categories[$rnd.Next(0, $categories.Count)]
    $amount = [math]::Round($rnd.NextDouble() * 5000 + 10, 2).ToString("F2", $inv).Replace(".", ",")
    $comment = $comments[$rnd.Next(0, $comments.Count)]
    $writer.WriteLine("$date;$cat;$amount;$comment")
}

$writer.Close()
$sw.Stop()
$sizeMb = [math]::Round((Get-Item $OutputPath).Length / 1MB, 2)
Write-Host "Создан файл: $OutputPath ($Rows строк, $sizeMb МБ) за $($sw.ElapsedMilliseconds) мс"