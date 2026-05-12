$ErrorActionPreference = "Stop"

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$dist = Join-Path $root "dist"
$src = Join-Path $root "src"
$csc = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319\csc.exe"

if (-not (Test-Path $csc)) {
    throw "C# compiler not found: $csc"
}

New-Item -ItemType Directory -Force -Path $dist | Out-Null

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
