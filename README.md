# Notch para Windows

Una barra flotante arriba al centro de la pantalla, estilo notch, con **mÃºsica**, **clima** y **notas rÃ¡pidas**. Se abre al pasar el mouse, con un clic o con `Ctrl+Alt+N`.

## Instalar
- **Instalador:** `Notch-win-Setup.exe`. Crea el acceso en el menÃº Inicio, se desinstala desde *ConfiguraciÃ³n â†’ Aplicaciones* y se actualiza solo.
- **PortÃ¡til:** `Notch-win-Portable.zip`. Descomprime y abre `Notch.exe`; no se actualiza sola.

No hace falta instalar .NET. Como el ejecutable no estÃ¡ firmado, Windows puede mostrar "Windows protegiÃ³ tu PC": pulsa *MÃ¡s informaciÃ³n â†’ Ejecutar de todas formas*.

## Usar
- Clic derecho en el Ã­cono de la bandeja â†’ **Ajustes**: ciudad, colores, tamaÃ±o, mÃ³dulos, atajo e inicio con Windows.
- Ajustes → **Módulos → Distribución**: *Automática* (columnas hasta 3 módulos, luego pestañas), *Columnas* o *Pestañas*.
- `Notch.exe --settings` abre los Ajustes (tambiÃ©n si la notch ya estÃ¡ abierta).
- **MÃºsica:** cualquier app que muestre controles de medios en Windows (Spotify, YouTube en el navegador, Apple Musicâ€¦).
- **Clima:** datos de [Open-Meteo](https://open-meteo.com), sin cuenta ni clave. Sin conexiÃ³n muestra el Ãºltimo dato.
- **Notas:** se guardan solas al escribir.

## Temas
Ajustes â†’ **Temas** â†’ *Exportar temaâ€¦* crea un `.json` con tamaÃ±o, colores, fuente y animaciÃ³n. CompÃ¡rtelo; otros lo cargan con *Importar temaâ€¦*.

## Datos
Ajustes y notas viven en `%APPDATA%\Notch\` (`settings.json`, `notes.json`, `weather-cache.json`, `themes\`, y `error.log` si algo falla). La app instalada vive en `%LOCALAPPDATA%\Notch\`.

## Desarrollo
Requiere el SDK de .NET 10 y la herramienta `vpk`:

```powershell
winget install Microsoft.DotNet.SDK.10
dotnet tool install -g vpk
```

```powershell
dotnet test                            # pruebas de la lÃ³gica
dotnet run --project src/Notch         # ejecutar
./release.ps1 -Version 1.0.0           # genera dist\releases (instalador, portÃ¡til y paquetes de actualizaciÃ³n)
powershell -File tools/make-icon.ps1   # regenera el Ã­cono
```

### Publicar actualizaciones
1. Pon la fuente en `Updates.RepoUrl` (`src/Notch/Updates.cs`): un repositorio de GitHub, una web o una carpeta compartida.
2. Sube el nÃºmero de versiÃ³n en cada publicaciÃ³n: `./release.ps1 -Version 1.0.1`.
3. GitHub: `$env:GITHUB_TOKEN = "<token>"; ./release.ps1 -Version 1.0.1 -Upload`. Otra fuente: copia el contenido de `dist\releases` allÃ­.

Las copias instaladas buscan actualizaciones al arrancar y cada 24 h, las descargan en segundo plano y las instalan al cerrar la notch (o desde *Reiniciar para actualizar* en la bandeja).

### AÃ±adir un mÃ³dulo
Implementa `INotchModule` en `src/Notch/Modules/` y regÃ­stralo en `App.CreateModules()` y en la lista de nombres de `SettingsWindow`.
