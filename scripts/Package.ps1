param([string]$Output = '')
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
Set-Location $root
$project = 'src/POE2Radar.ExpeditionOnly/POE2Radar.ExpeditionOnly.csproj'
$version = ([xml](Get-Content $project -Raw)).Project.PropertyGroup.Version
if (!$Output) { $Output = Join-Path $root "artifacts/v$version" }
$outputPath = [IO.Path]::GetFullPath($Output)
New-Item -ItemType Directory -Path $outputPath -Force | Out-Null
dotnet run --project tests/ExpeditionOnly/ExpeditionOnly.Tests.csproj -c Release
if ($LASTEXITCODE -ne 0) { throw 'Falha nos testes do planejador.' }
dotnet run --project tests/Updates/Updates.Tests.csproj -c Release
if ($LASTEXITCODE -ne 0) { throw 'Falha nos testes do atualizador.' }
dotnet publish $project -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o $outputPath
if ($LASTEXITCODE -ne 0) { throw 'Falha no publish.' }
Copy-Item LICENSE (Join-Path $outputPath 'LICENSE.txt') -Force
Copy-Item LEIA-ME.txt $outputPath -Force
Copy-Item FARM_RULES.md $outputPath -Force
$exe = Join-Path $outputPath 'ExpeditionPather.exe'
$zip = Join-Path $outputPath "ExpeditionPather-v$version-win-x64.zip"
Compress-Archive -Path $exe,(Join-Path $outputPath 'LICENSE.txt'),(Join-Path $outputPath 'LEIA-ME.txt'),(Join-Path $outputPath 'FARM_RULES.md') -DestinationPath $zip -Force
$lines = @($exe,$zip) | ForEach-Object { '{0}  {1}' -f (Get-FileHash -LiteralPath $_ -Algorithm SHA256).Hash.ToLowerInvariant(),(Split-Path $_ -Leaf) }
[IO.File]::WriteAllLines((Join-Path $outputPath 'SHA256SUMS.txt'), $lines)
Write-Host "Pacote pronto: $outputPath"
