# Wymaga PowerShell 7 dla Windows x64 i SDK .NET 10 lub nowszego.
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
if (-not $IsWindows -or [Runtime.InteropServices.RuntimeInformation]::ProcessArchitecture -ne 'X64') {
    throw 'Zbuduj pakiet w PowerShellu x64 dla Windows.'
}
$name = 'poligon przeglądarka grafiki V2'
$project = Join-Path $PSScriptRoot "$name\$name.csproj"
$version = ([xml](Get-Content -Raw -LiteralPath $project)).Project.PropertyGroup.Version
$directory = Join-Path $PSScriptRoot ("artifacts\release-" + [guid]::NewGuid().ToString('N'))
$publish = Join-Path $directory 'publish'
$archive = Join-Path $directory "Poligon-V$version-win-x64.zip"
dotnet publish $project -c Release -r win-x64 -o $publish --self-contained false -p:DebugType=None -p:DebugSymbols=false -warnaserror
if ($LASTEXITCODE) { throw 'Błąd kompilacji wydania.' }

$required = @("$name.exe", "$name.dll", "$name.deps.json", "$name.runtimeconfig.json",
    'SharpCompress.dll', 'pdfium.dll', 'PDFium.Licenses.zip',
    'Config\default.ini', 'CommunityToolkit.Mvvm.dll',
    'Magick.NET.Core.dll', 'Magick.NET-Q8-x64.dll', 'Magick.Native-Q8-x64.dll', 'Magick.Notice.txt',
    'MaterialDesignColors.dll', 'MaterialDesignThemes.Wpf.dll', 'Microsoft.Xaml.Behaviors.dll')
$required += @('en-US', 'pl-PL', 'uk-UA', 'ja-JP', 'Template') | ForEach-Object { "Languages\$_.txt" }
foreach ($file in $required) {
    if (-not (Test-Path -LiteralPath (Join-Path $publish $file) -PathType Leaf)) { throw "Brak pliku: $file" }
}
$extra = Get-ChildItem -LiteralPath $publish -Recurse -File -Force | Where-Object {
    [IO.Path]::GetRelativePath($publish, $_.FullName) -notin ($required + @('img\73042biohazard_109537(1).ico'))
}
if ($extra) { throw "Sprawdź nieoczekiwane pliki: $($extra.FullName -join ', ')" }
if ([Reflection.AssemblyName]::GetAssemblyName((Join-Path $publish "$name.dll")).Version.ToString(3) -ne $version) {
    throw 'Nieprawidłowa wersja biblioteki programu.'
}
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'RELEASE-NOTES.md') -Destination (Join-Path $publish 'INSTRUKCJA.txt')
[IO.Compression.ZipFile]::CreateFromDirectory($publish, $archive)
$hash = (Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash.ToLowerInvariant()
"$hash  $([IO.Path]::GetFileName($archive))" | Set-Content -LiteralPath "$archive.sha256" -Encoding ascii
Write-Host "ZIP: $archive"
Write-Host "SHA-256: $hash"
