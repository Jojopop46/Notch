# Genera una versión de Notch con Velopack:
#   dist\releases\Notch-win-Setup.exe     instalador (menú Inicio, desinstalar desde Configuración, actualizaciones)
#   dist\releases\Notch-win-Portable.zip  versión portátil (sin instalar, sin actualizaciones)
# Uso:
#   ./release.ps1 -Version 1.0.0
#   ./release.ps1 -Version 1.0.1 -Upload    # sube a GitHub Releases (requiere $env:GITHUB_TOKEN y Updates.RepoUrl)
# Requisitos: SDK de .NET 10 y la herramienta vpk (dotnet tool install -g vpk).
param(
    [Parameter(Mandatory)][string]$Version,
    [switch]$Upload
)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

$source = (Select-String -Path src/Notch/Updates.cs -Pattern 'RepoUrl = @?"(.*)"').Matches[0].Groups[1].Value
$repo = if ($source -like 'https://github.com/*') { $source } else { '' }
if ($Upload -and (-not $repo -or -not $env:GITHUB_TOKEN)) { throw 'Para -Upload hace falta un Updates.RepoUrl de GitHub y $env:GITHUB_TOKEN. Con otra fuente, copia dist\releases allí.' }

Remove-Item dist\publish -Recurse -Force -ErrorAction SilentlyContinue
dotnet publish src/Notch -c Release -r win-x64 --self-contained -p:Version=$Version -p:DebugType=none -o dist\publish
if ($LASTEXITCODE -ne 0) { throw 'dotnet publish falló' }

# Con repositorio: bajar la versión anterior para que vpk genere una actualización delta (descarga pequeña).
if ($repo) { vpk download github --repoUrl $repo -o dist\releases }

vpk pack --runtime win-x64 --packId Notch --packVersion $Version --packDir dist\publish --mainExe Notch.exe `
    --packTitle Notch --packAuthors Notch --icon src\Notch\Assets\notch.ico -o dist\releases
if ($LASTEXITCODE -ne 0) { throw 'vpk pack falló' }

if ($Upload) {
    vpk upload github --repoUrl $repo --token $env:GITHUB_TOKEN -o dist\releases --publish --releaseName "Notch $Version" --tag "v$Version"
    if ($LASTEXITCODE -ne 0) { throw 'vpk upload falló' }
}
Write-Host "Listo: dist\releases (versión $Version)"
