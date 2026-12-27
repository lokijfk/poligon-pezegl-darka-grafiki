param(
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Debug',
    [switch]$NoRestore,
    [switch]$SkipGallery
)

$ErrorActionPreference = 'Stop'
$previousBenchmark = $env:POLIGON_BENCHMARK
Push-Location $PSScriptRoot
try {
    # Rozszerzony test 10 000 plików uruchamiamy wyłącznie osobno.
    $env:POLIGON_BENCHMARK = $null
    $restoreOptions = @()
    if ($NoRestore) { $restoreOptions += '--no-restore' }

    dotnet test BasicOperations/BasicOperations.csproj -c $Configuration -m:1 @restoreOptions
    if ($LASTEXITCODE -ne 0) { throw 'BasicOperations' }

    dotnet run --project FileSafety.csproj -c $Configuration @restoreOptions
    if ($LASTEXITCODE -ne 0) { throw 'FileSafety' }

    if (!$SkipGallery) {
        dotnet run --project GallerySmoke/GallerySmoke.csproj -c $Configuration @restoreOptions
        if ($LASTEXITCODE -ne 0) { throw 'GallerySmoke' }
    }
}
finally {
    $env:POLIGON_BENCHMARK = $previousBenchmark
    Pop-Location
}
