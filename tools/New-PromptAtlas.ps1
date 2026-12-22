using namespace System.Drawing
using namespace System.Drawing.Drawing2D
using namespace System.Reflection.Metadata
using namespace System.Reflection.PortableExecutable

param([string]$Assembly, [string]$Build)
$ErrorActionPreference = 'Stop'

# Draw missing keycaps once at build time. Only the PNG and its index ship
# inside the plugin. The Unity player does not need System.Drawing or fonts.
$captions = @{
    Backquote = '`'; Minus = '-'; Equals = '='; Backspace = 'Bksp'; Escape = 'Esc'
    LeftBracket = '['; RightBracket = ']'; Backslash = '\'; Semicolon = ';'; Quote = "'"
    Return = 'Enter'; Comma = ','; Period = '.'; Slash = '/'; Insert = 'Ins'; Delete = 'Del'
    LeftArrow = '←'; RightArrow = '→'; UpArrow = '↑'; DownArrow = '↓'; PageUp = 'PgUp'; PageDown = 'PgDn'
    LeftShift = 'L Shift'; RightShift = 'R Shift'; Control = 'Ctrl'; LeftControl = 'L Ctrl'; RightControl = 'R Ctrl'
    LeftCommand = 'L Win'; RightCommand = 'R Win'; Command = 'Win'; LeftAlt = 'L Alt'; RightAlt = 'R Alt'
    PadDivide = 'N /'; PadMultiply = 'N *'; PadMinus = 'N -'; PadPlus = 'N +'; PadEnter = 'N Ent'
    PadPeriod = 'N .'; PadEquals = 'N ='; Numlock = 'Num'
    LeftButton = 'M1'; RightButton = 'M2'; MiddleButton = 'M3'
    NegativeX = 'M ←'; PositiveX = 'M →'; NegativeY = 'M ↓'; PositiveY = 'M ↑'
    PositiveScrollWheel = 'Wh ↑'; NegativeScrollWheel = 'Wh ↓'
}
$icons = [ordered]@{ Unbound = '–' }
$reader = [PEReader]::new([IO.File]::OpenRead($Assembly))
try {
    $metadata = [PEReaderExtensions]::GetMetadataReader($reader)
    foreach ($handle in $metadata.TypeDefinitions) {
        $type = $metadata.GetTypeDefinition($handle)
        $name = $metadata.GetString($type.Name)
        if ($name -notin 'Key','Mouse' -or $metadata.GetString($type.Namespace) -ne 'InControl') { continue }
        foreach ($field in $type.GetFields()) {
            $code = $metadata.GetString($metadata.GetFieldDefinition($field).Name)
            if ($code -in 'value__','None') { continue }
            $caption = $code -replace '^Key(\d)$','$1' -replace '^Pad(\d)$','N $1' -replace '^Button(\d)$','M$1'
            if ($captions.ContainsKey($code)) { $caption = $captions[$code] }
            $icons["$name.$code"] = $caption
        }
    }
} finally { $reader.Dispose() }

$buttons = [ordered]@{
    Action1 = 'A','×'; Action2 = 'B','○'; Action3 = 'X','□'; Action4 = 'Y','△'
    LeftBumper = 'LB','L1'; RightBumper = 'RB','R1'; LeftTrigger = 'LT','L2'; RightTrigger = 'RT','R2'
    LeftStickButton = 'LS','L3'; RightStickButton = 'RS','R3'
    DPadUp = 'D ↑','D ↑'; DPadDown = 'D ↓','D ↓'; DPadLeft = 'D ←','D ←'; DPadRight = 'D →','D →'
}
foreach ($button in $buttons.Keys) {
    $icons["Xbox.$button"] = $buttons[$button][0]
    $icons["PS.$button"] = $buttons[$button][1]
}

function New-KeyOutline([int]$Inset, [int]$Radius) {
    $path = [GraphicsPath]::new()
    $size = 2 * $Radius
    $far = 100 - $Inset - $size
    $path.AddArc($Inset, $Inset, $size, $size, 180, 90)
    $path.AddArc($far, $Inset, $size, $size, 270, 90)
    $path.AddArc($far, $far, $size, $size, 0, 90)
    $path.AddArc($Inset, $far, $size, $size, 90, 90)
    $path.CloseFigure()
    return $path
}

$image = [Bitmap]::new(1600, [int](100 * [Math]::Ceiling($icons.Count / 16.0)))
$g = [Graphics]::FromImage($image)
$g.SmoothingMode = [SmoothingMode]::AntiAlias
$g.TextRenderingHint = [Drawing.Text.TextRenderingHint]::AntiAliasGridFit
$format = [StringFormat]::new()
$format.Alignment = $format.LineAlignment = [StringAlignment]::Center
$key = New-KeyOutline 11 12
$rim = [Pen]::new([Color]::FromArgb(160,175,190), 3)
$ink = [SolidBrush]::new([Color]::FromArgb(32,35,41))
$i = 0
foreach ($item in $icons.GetEnumerator()) {
    $g.ResetTransform()
    $g.TranslateTransform(100 * ($i % 16), 100 * [Math]::Floor($i / 16))
    $i++
    $face = $item.Key -match '\.Action\d$|StickButton$'
    if ($face) {
        $g.FillEllipse($ink, 7, 7, 86, 86)
        $g.DrawEllipse($rim, 7, 7, 86, 86)
    } else {
        $g.FillPath($ink, $key)
        $g.DrawPath($rim, $key)
    }
    $fontName = if ($item.Value -match '[△○□×↑↓←→]') { 'Segoe UI Symbol' } else { 'Segoe UI' }
    $brush = switch ($item.Key) {
        'Xbox.Action4' { [Brushes]::Gold }
        'PS.Action4' { [Brushes]::Aquamarine }
        default { [Brushes]::White }
    }
    $font = [Font]::new($fontName, 58, [FontStyle]::Bold, [GraphicsUnit]::Pixel)
    $width = $g.MeasureString($item.Value, $font, 999, [StringFormat]::GenericTypographic).Width
    if ($width -gt 68) {
        $font.Dispose()
        $font = [Font]::new($fontName, [float](58 * 68 / $width), [FontStyle]::Bold, [GraphicsUnit]::Pixel)
    }
    $g.DrawString($item.Value, $font, $brush, [PointF]::new(50, 49), $format)
    $font.Dispose()
}
$image.Save((Join-Path $Build 'Prompts.png'), [Imaging.ImageFormat]::Png)
[IO.File]::WriteAllLines((Join-Path $Build 'Prompts.txt'), [string[]]$icons.Keys)
foreach ($resource in $g, $image, $key, $rim, $ink, $format) { $resource.Dispose() }
