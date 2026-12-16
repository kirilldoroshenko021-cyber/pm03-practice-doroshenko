Add-Type -AssemblyName System.Drawing

$outDir = Join-Path $PSScriptRoot "grafiky"
New-Item -ItemType Directory -Path $outDir -Force | Out-Null

function Draw-BarChart {
    param(
        [string]$Title,
        [string[]]$Labels,
        [double[]]$Values,
        [string]$Unit,
        [string]$OutputPath,
        [double]$Limit = 0
    )

    $w = 980; $h = 560
    $bmp = [System.Drawing.Bitmap]::new($w, $h)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.TextRenderingHint = [System.Drawing.Text.TextRenderingHint]::AntiAliasGridFit
    $g.Clear([System.Drawing.Color]::White)

    $titleFont = [System.Drawing.Font]::new("Segoe UI", 18, [System.Drawing.FontStyle]::Bold, [System.Drawing.GraphicsUnit]::Pixel)
    $labelFont = [System.Drawing.Font]::new("Segoe UI", 11, [System.Drawing.FontStyle]::Regular, [System.Drawing.GraphicsUnit]::Pixel)
    $valueFont = [System.Drawing.Font]::new("Segoe UI", 11, [System.Drawing.FontStyle]::Bold, [System.Drawing.GraphicsUnit]::Pixel)

    $dark = [System.Drawing.Color]::FromArgb(17, 24, 39)
    $gray = [System.Drawing.Color]::FromArgb(107, 114, 128)
    $gridColor = [System.Drawing.Color]::FromArgb(229, 231, 235)
    $axisColor = [System.Drawing.Color]::FromArgb(156, 163, 175)
    $titleBrush = [System.Drawing.SolidBrush]::new($dark)
    $labelBrush = [System.Drawing.SolidBrush]::new($gray)
    $valueBrush = [System.Drawing.SolidBrush]::new($dark)

    $sf = [System.Drawing.StringFormat]::new()
    $sf.Alignment = [System.Drawing.StringAlignment]::Center
    $sf.LineAlignment = [System.Drawing.StringAlignment]::Center

    $g.DrawString($Title, $titleFont, $titleBrush, 24, 16)

    $left = 80; $right = 30; $top = 70; $bottom = 110
    $plotW = $w - $left - $right
    $plotH = $h - $top - $bottom

    $maxVal = ($Values | Measure-Object -Maximum).Maximum
    if ($Limit -gt 0) { $maxVal = [math]::Max($maxVal, $Limit) }
    $maxVal = $maxVal * 1.18
    if ($maxVal -le 0) { $maxVal = 1 }

    $gridPen = [System.Drawing.Pen]::new($gridColor, 1)
    $axisPen = [System.Drawing.Pen]::new($axisColor, 1.5)

    for ($i = 0; $i -le 4; $i++) {
        $val = $maxVal * $i / 4
        $y = $top + $plotH - ($plotH * $i / 4)
        $g.DrawLine($gridPen, $left, [single]$y, $w - $right, [single]$y)
        $text = if ($val -ge 1000) { "{0:N0}" -f $val } else { "{0:0.#}" -f $val }
        $r = [System.Drawing.RectangleF]::new(0, [single]($y - 10), $left - 12, 20)
        $g.DrawString($text, $labelFont, $labelBrush, $r, $sf)
    }

    $g.DrawLine($axisPen, $left, $top, $left, $top + $plotH)
    $g.DrawLine($axisPen, $left, $top + $plotH, $w - $right, $top + $plotH)

    $colors = @(
        [System.Drawing.Color]::FromArgb(37, 99, 235),
        [System.Drawing.Color]::FromArgb(22, 163, 74),
        [System.Drawing.Color]::FromArgb(245, 158, 11),
        [System.Drawing.Color]::FromArgb(220, 38, 38),
        [System.Drawing.Color]::FromArgb(124, 58, 237),
        [System.Drawing.Color]::FromArgb(8, 145, 178)
    )

    $count = $Labels.Count
    $slot = $plotW / $count
    $barW = $slot * 0.55
    $bottomY = $top + $plotH

    for ($i = 0; $i -lt $count; $i++) {
        $v = $Values[$i]
        $barH = $plotH * $v / $maxVal
        $x = $left + $slot * $i + ($slot - $barW) / 2
        $y = $bottomY - $barH
        $brush = [System.Drawing.SolidBrush]::new($colors[$i % $colors.Count])
        $g.FillRectangle($brush, [single]$x, [single]$y, [single]$barW, [single]$barH)
        $brush.Dispose()

        $valueText = if ($v -ge 1000) { "{0:N0} {1}" -f $v, $Unit } else { "{0:0.#} {1}" -f $v, $Unit }
        $vr = [System.Drawing.RectangleF]::new([single]($x - 20), [single]($y - 24), [single]($barW + 40), 20)
        $g.DrawString($valueText, $valueFont, $valueBrush, $vr, $sf)

        $lr = [System.Drawing.RectangleF]::new([single]($left + $slot * $i), [single]($bottomY + 8), [single]$slot, 44)
        $g.DrawString($Labels[$i], $labelFont, $labelBrush, $lr, $sf)
    }

    if ($Limit -gt 0) {
        $limitY = $bottomY - ($plotH * $Limit / $maxVal)
        $limitPen = [System.Drawing.Pen]::new([System.Drawing.Color]::FromArgb(220, 38, 38), 1.5)
        $limitPen.DashStyle = [System.Drawing.Drawing2D.DashStyle]::Dash
        $g.DrawLine($limitPen, $left, [single]$limitY, $w - $right, [single]$limitY)
        $limitBrush = [System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(220, 38, 38))
        $g.DrawString(("Лимит ТЗ: {0} {1}" -f $Limit, $Unit), $labelFont, $limitBrush, $left + 8, [single]($limitY - 22))
        $limitPen.Dispose()
        $limitBrush.Dispose()
    }

    $bmp.Save($OutputPath, [System.Drawing.Imaging.ImageFormat]::Png)
    $g.Dispose(); $bmp.Dispose()
    $gridPen.Dispose(); $axisPen.Dispose(); $titleBrush.Dispose(); $labelBrush.Dispose(); $valueBrush.Dispose()
    $titleFont.Dispose(); $labelFont.Dispose(); $valueFont.Dispose(); $sf.Dispose()
}

Draw-BarChart -Title "Среднее время импорта CSV, мс" `
    -Labels @("10 000 строк", "100 000 строк") `
    -Values @(630, 3524) -Unit "мс" `
    -OutputPath (Join-Path $outDir "import-time.png")

Draw-BarChart -Title "Операции на датасете 100 000 строк, мс" `
    -Labels @("Столбцы (Дата)", "Столбцы (Категория)", "Круг (Категория)", "Экспорт CSV") `
    -Values @(458, 660, 826, 562) -Unit "мс" `
    -OutputPath (Join-Path $outDir "operations-time.png")

Draw-BarChart -Title "Потребление памяти, МБ (лимит ТЗ 700 МБ)" `
    -Labels @("После запуска WS", "После запуска PM", "После операций WS", "После операций PM") `
    -Values @(111, 63.2, 271.4, 182.8) -Unit "МБ" `
    -OutputPath (Join-Path $outDir "memory.png") -Limit 700

Write-Host "Графики созданы в $outDir"