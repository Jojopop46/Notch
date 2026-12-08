# Sin EnableCompressionInSingleFile: reduce el .exe pero duplica la RAM (151 MB vs 64 MB).
# Genera dist\Notch.exe (un solo archivo, no requiere .NET instalado) y dist\Notch.zip para compartir.
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
dotnet publish src/Notch -c Release -r win-x64 --self-contained `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none -o dist
if ($LASTEXITCODE -ne 0) { throw "dotnet publish falló" }
Compress-Archive -Path dist\Notch.exe -DestinationPath dist\Notch.zip -Force
Write-Host "Listo: dist\Notch.exe y dist\Notch.zip"
