$ErrorActionPreference = "Stop"

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$dist = Join-Path $root "dist"
$src = Join-Path $root "src"
$build = Join-Path $root ".build"
$iconPng = Join-Path $root "icon.png"
$squareIconPng = Join-Path $build "app-icon.png"
$iconIco = Join-Path $build "app-icon.ico"
$csc = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319\csc.exe"

if (-not (Test-Path $csc)) {
    throw "C# compiler not found: $csc"
}

New-Item -ItemType Directory -Force -Path $dist | Out-Null
New-Item -ItemType Directory -Force -Path $build | Out-Null

function New-SquareIconPng {
    param(
        [string]$SourcePath,
        [string]$TargetPath
    )

    Add-Type -AssemblyName System.Drawing

    $sourceImage = [System.Drawing.Image]::FromFile($SourcePath)
    try {
        $canvas = New-Object System.Drawing.Bitmap -ArgumentList 256, 256, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
        try {
            $graphics = [System.Drawing.Graphics]::FromImage($canvas)
            try {
                $graphics.Clear([System.Drawing.Color]::Transparent)
                $graphics.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
                $graphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::HighQuality
                $graphics.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality

                $scale = [Math]::Min(256.0 / $sourceImage.Width, 256.0 / $sourceImage.Height)
                $width = [int][Math]::Round($sourceImage.Width * $scale)
                $height = [int][Math]::Round($sourceImage.Height * $scale)
                $x = [int][Math]::Round((256 - $width) / 2.0)
                $y = [int][Math]::Round((256 - $height) / 2.0)

                $graphics.DrawImage($sourceImage, $x, $y, $width, $height)
            }
            finally {
                $graphics.Dispose()
            }

            $canvas.Save($TargetPath, [System.Drawing.Imaging.ImageFormat]::Png)
        }
        finally {
            $canvas.Dispose()
        }
    }
    finally {
        $sourceImage.Dispose()
    }
}

function New-IcoFromPng {
    param(
        [string]$SourcePath,
        [string]$TargetPath
    )

    $pngBytes = [System.IO.File]::ReadAllBytes($SourcePath)
    $stream = [System.IO.File]::Create($TargetPath)
    try {
        $writer = New-Object System.IO.BinaryWriter($stream)
        try {
            $writer.Write([UInt16]0)
            $writer.Write([UInt16]1)
            $writer.Write([UInt16]1)
            $writer.Write([Byte]0)
            $writer.Write([Byte]0)
            $writer.Write([Byte]0)
            $writer.Write([Byte]0)
            $writer.Write([UInt16]1)
            $writer.Write([UInt16]32)
            $writer.Write([UInt32]$pngBytes.Length)
            $writer.Write([UInt32]22)
            $writer.Write($pngBytes)
        }
        finally {
            $writer.Dispose()
        }
    }
    finally {
        $stream.Dispose()
    }
}

$iconArgs = @()
if (Test-Path $iconPng) {
    New-SquareIconPng -SourcePath $iconPng -TargetPath $squareIconPng
    New-IcoFromPng -SourcePath $squareIconPng -TargetPath $iconIco
    $iconArgs += "/win32icon:$iconIco"
    $iconArgs += "/resource:$iconPng,PBRMaterialLibrary.App.icon.png"
}

$sources = Get-ChildItem -Path $src -Filter *.cs -Recurse | ForEach-Object { $_.FullName }
if (-not $sources) {
    throw "No C# source files found under $src"
}

$output = Join-Path $dist "PBRMaterialLibrary.exe"
$framework = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319"
$wpf = Join-Path $framework "WPF"

& $csc `
    /nologo `
    /target:winexe `
    "/out:$output" `
    /main:PBRMaterialLibrary.App.Program `
    $iconArgs `
    "/reference:$(Join-Path $wpf "PresentationCore.dll")" `
    "/reference:$(Join-Path $wpf "PresentationFramework.dll")" `
    "/reference:$(Join-Path $wpf "WindowsBase.dll")" `
    "/reference:$(Join-Path $framework "System.Xaml.dll")" `
    "/reference:$(Join-Path $framework "System.Drawing.dll")" `
    "/reference:$(Join-Path $framework "System.Windows.Forms.dll")" `
    "/reference:$(Join-Path $framework "System.Configuration.dll")" `
    $sources

if ($LASTEXITCODE -ne 0) {
    throw "Build failed with exit code $LASTEXITCODE"
}

Write-Host "Built dist\PBRMaterialLibrary.exe"
