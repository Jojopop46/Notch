# Notch para Windows

Una barra flotante arriba al centro de la pantalla, estilo notch, con **música**, **clima** y **notas rápidas**. Se abre al pasar el mouse o con `Ctrl+Alt+N`.

## Usar
1. Descarga `Notch.zip`, descomprímelo y abre `Notch.exe` (no necesita instalar nada).
2. Clic derecho en el ícono de la bandeja → **Ajustes**: elige tu ciudad, colores, tamaño, módulos y atajo.
3. `Notch.exe --settings` abre los Ajustes directamente.

- **Música**: funciona con cualquier app que muestre controles de medios en Windows (Spotify, YouTube en el navegador, Apple Music…).
- **Clima**: datos de [Open-Meteo](https://open-meteo.com), sin cuenta ni clave. Sin conexión muestra el último dato.
- **Notas**: se guardan solas al escribir.

## Temas
Ajustes → **Temas** → *Exportar tema…* crea un `.json` con tamaño, colores, fuente y animación. Compártelo; otros lo cargan con *Importar tema…*.

## Datos
Todo vive en `%APPDATA%\Notch\`: `settings.json`, `notes.json`, `weather-cache.json`, `themes\` y `error.log` si algo falla.

## Desarrollo
Requiere el SDK de .NET 10 (`winget install Microsoft.DotNet.SDK.10`).

```powershell
dotnet test                       # pruebas de la lógica
dotnet run --project src/Notch    # ejecutar
./publish.ps1                     # genera dist\Notch.exe y dist\Notch.zip
```

Para añadir un módulo nuevo: implementa `INotchModule` en `src/Notch/Modules/` y regístralo en `App.CreateModules()` y en la lista de nombres de `SettingsWindow`.
