# Notch para Windows — Plan de implementación

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** App de escritorio tipo notch (arriba al centro) con música, clima y notas, personalizable por temas, distribuida como un `.exe` único.

**Architecture:** Dos proyectos: `Notch.Core` (lógica pura y probable: ajustes, temas, notas, clima) y `Notch` (WPF: ventanas, APIs de Windows, módulos). Cada módulo implementa `INotchModule` y la ventana los apila según los ajustes.

**Tech Stack:** .NET 10, WPF (+ WinForms solo para `NotifyIcon`), `System.Text.Json`, xUnit, Open-Meteo, `Windows.Media.Control` (WinRT).

**Spec:** `docs/superpowers/specs/2026-12-08-notch-windows-design.md`

## Global Constraints
- TFM de la app: `net10.0-windows10.0.19041.0`; Core y tests: `net10.0`.
- Sin dependencias NuGet fuera de xUnit y el SDK de pruebas.
- Datos en `%APPDATA%\Notch\`: `settings.json`, `notes.json`, `weather-cache.json`, `themes\`.
- Atajo por defecto `Ctrl+Alt+N`; cierre a 400 ms de que sale el mouse, nunca mientras el foco está en una nota.
- Clima: refresco cada 30 min; sin red se muestra el caché.
- Texto de la interfaz en español, en `Resources/Strings.resx`.
- Meta en reposo: < 80 MB de RAM, ~0 % de CPU (sin timers por debajo de 1 s salvo la barra de progreso mientras está expandida).
- Prerrequisito: `winget install Microsoft.DotNet.SDK.10`.

## Review Focus
1. `settings.json` corrupto o de una versión vieja → arrancar con valores por defecto y conservar el archivo malo como `settings.bad.json` (test en Task 1).
2. Primer arranque sin internet y sin caché → el módulo de clima muestra "Sin datos del clima" y no lanza excepción (test en Task 3).
3. Ciudad que Open-Meteo no encuentra → error legible en Ajustes y se mantiene la ciudad anterior (test en Task 3).
4. El monitor configurado ya no existe → usar el principal (test en Task 1, `ScreenPicker`).
5. El atajo ya está ocupado por otra app → seguir funcionando con hover y avisar por globo de la bandeja (verificación manual en Task 4).

---

### Task 1: Esqueleto, ajustes y temas

**Files:**
- Create: `Notch.sln`, `src/Notch.Core/Notch.Core.csproj`, `src/Notch/Notch.csproj`, `tests/Notch.Core.Tests/Notch.Core.Tests.csproj`, `.gitignore`
- Create: `src/Notch.Core/AppSettings.cs`, `src/Notch.Core/Theme.cs`, `src/Notch.Core/JsonStore.cs`, `src/Notch.Core/ScreenPicker.cs`
- Test: `tests/Notch.Core.Tests/SettingsTests.cs`

**Interfaces:**
- Produces:
  - `record Theme(double Width, double Height, double ExpandedWidth, double ExpandedHeight, double CornerRadius, string Background, double Opacity, string Accent, string FontFamily, int AnimationMs)` con `static Theme Default` (360×36, expandida 520×260, radio 18, `#000000`, 0.92, `#4F8CFF`, `Segoe UI Variable`, 220).
  - `record AppSettings(Theme Theme, int MonitorIndex, double OffsetX, string[] Modules, bool OpenOnHover, string Hotkey, string City, double Latitude, double Longitude, bool Fahrenheit, bool HideInFullscreen, bool StartWithWindows)` con `static AppSettings Default` (monitor 0, offset 0, módulos `["music","weather","notes"]`, hover true, `"Ctrl+Alt+N"`, ciudad vacía, °C, ocultar true, inicio false).
  - `static class JsonStore { T Load<T>(string path, T fallback); void Save<T>(string path, T value); }` — guardado atómico (escribe `.tmp` y `File.Move` con overwrite).
  - `static class ThemeFile { Theme Import(string path); void Export(string path, Theme theme); }` — `Import` lanza `InvalidDataException` si falta algún campo o el JSON no es válido.
  - `static int ScreenPicker.Pick(int requested, int screenCount)` → `requested` si está en rango, si no `0`.
  - `static string Paths.Root` = `%APPDATA%\Notch`.

- [ ] **Step 1: `git init`, crear solución y proyectos** (`dotnet new sln`, `classlib`, `wpf`, `xunit`; referencias Core←App, Core←Tests). App con `<UseWPF>true</UseWPF><UseWindowsForms>true</UseWindowsForms>`. `.gitignore` de `dotnet new gitignore`.
- [ ] **Step 2: Tests que fallan**

```csharp
[Fact] void Load_MissingFile_ReturnsDefault() => Assert.Equal(AppSettings.Default, JsonStore.Load(tmp("x.json"), AppSettings.Default));
[Fact] void SaveThenLoad_RoundTrips() { var s = AppSettings.Default with { City = "Lima" }; JsonStore.Save(p, s); Assert.Equal("Lima", JsonStore.Load(p, AppSettings.Default).City); }
[Fact] void Load_Corrupt_ReturnsDefault_AndKeepsBadCopy() { File.WriteAllText(p, "{oops"); Assert.Equal(AppSettings.Default, JsonStore.Load(p, AppSettings.Default)); Assert.True(File.Exists(Path.ChangeExtension(p, ".bad.json"))); }
[Fact] void ThemeImport_MissingField_Throws() { File.WriteAllText(p, "{\"Width\":100}"); Assert.Throws<InvalidDataException>(() => ThemeFile.Import(p)); }
[Fact] void ThemeExportImport_RoundTrips() { ThemeFile.Export(p, Theme.Default); Assert.Equal(Theme.Default, ThemeFile.Import(p)); }
[Fact] void ScreenPicker_OutOfRange_ReturnsPrimary() { Assert.Equal(0, ScreenPicker.Pick(3, 1)); Assert.Equal(1, ScreenPicker.Pick(1, 2)); }
```
  Nota: `AppSettings` contiene un array; definir igualdad o comparar campos para que `Assert.Equal` funcione (override de `Equals` comparando `Modules` con `SequenceEqual`).
- [ ] **Step 3: `dotnet test`** → FAIL (tipos no existen).
- [ ] **Step 4: Implementar** los tipos de arriba. `ThemeFile.Import` valida con `JsonSerializerOptions { RespectRequiredConstructorParameters = true }`.
- [ ] **Step 5: `dotnet test`** → PASS. **Commit** `feat: esqueleto, ajustes y temas`.

### Task 2: Notas

**Files:** Create `src/Notch.Core/NotesStore.cs`; Test `tests/Notch.Core.Tests/NotesTests.cs`

**Interfaces:**
- Consumes: `JsonStore`.
- Produces: `record Note(Guid Id, string Text, DateTime Modified)`; `class NotesStore(string path) { IReadOnlyList<Note> All { get; } Note Add(string text); void Update(Guid id, string text); void Delete(Guid id); }` — ordenadas por `Modified` descendente; cada cambio guarda en disco.

- [ ] **Step 1: Tests que fallan:** `Add_PersistsAcrossInstances` (añadir en una instancia y leer `All.Count == 1` en otra nueva con el mismo path); `Update_ChangesTextAndMovesToTop`; `Delete_Removes`; `Update_UnknownId_DoesNothing`.
- [ ] **Step 2: `dotnet test`** → FAIL.
- [ ] **Step 3: Implementar `NotesStore`.**
- [ ] **Step 4: `dotnet test`** → PASS. **Commit** `feat: almacén de notas`.

### Task 3: Clima (Open-Meteo)

**Files:** Create `src/Notch.Core/Weather.cs`; Test `tests/Notch.Core.Tests/WeatherTests.cs` (+ `tests/Notch.Core.Tests/Fixtures/forecast.json`, `geocode.json`, `geocode-empty.json` con respuestas reales recortadas)

**Interfaces:**
- Consumes: `JsonStore`.
- Produces:
  - `record DayForecast(DateOnly Date, double Max, double Min, int Code)`; `record WeatherNow(double Temp, int Code, DayForecast[] Days, DateTime Fetched)`.
  - `static class OpenMeteo { WeatherNow ParseForecast(string json); (string Name, double Lat, double Lon)? ParseGeocode(string json); }`
  - `class WeatherService(HttpClient http, string cachePath) { Task<WeatherNow?> GetAsync(double lat, double lon, bool fahrenheit); Task<(string Name,double Lat,double Lon)?> FindCityAsync(string name); }` — `GetAsync` devuelve el caché si la red falla, `null` si no hay ni red ni caché. `FindCityAsync` devuelve `null` si no hay resultados.
  - `static string WeatherIcon.For(int code)` → glifo de Segoe Fluent Icons para códigos WMO (0 despejado, 1–3 nubes, 45/48 niebla, 51–67 lluvia, 71–77 nieve, 80–82 chubascos, 95–99 tormenta).
- URL de pronóstico: `https://api.open-meteo.com/v1/forecast?latitude={lat}&longitude={lon}&current=temperature_2m,weather_code&daily=weather_code,temperature_2m_max,temperature_2m_min&forecast_days=3&timezone=auto` (+ `&temperature_unit=fahrenheit`). Geocodificación: `https://geocoding-api.open-meteo.com/v1/search?name={name}&count=1&language=es`.

- [ ] **Step 1: Tests que fallan:** `ParseForecast_ReadsTempAnd3Days` (valores del fixture); `ParseGeocode_Empty_ReturnsNull`; `GetAsync_NetworkFails_ReturnsCache` (HttpClient con un `HttpMessageHandler` falso que lanza `HttpRequestException`, caché pre-guardado); `GetAsync_NoNetworkNoCache_ReturnsNull`; `FindCityAsync_Unknown_ReturnsNull`.
- [ ] **Step 2: `dotnet test`** → FAIL.
- [ ] **Step 3: Implementar.** Timeout del HttpClient: 10 s.
- [ ] **Step 4: `dotnet test`** → PASS. **Commit** `feat: servicio de clima con caché`.

### Task 4: Ventana notch, bandeja y atajo

**Files:** Create `src/Notch/App.xaml(.cs)`, `src/Notch/NotchWindow.xaml(.cs)`, `src/Notch/INotchModule.cs`, `src/Notch/Win32.cs`, `src/Notch/Tray.cs`, `src/Notch/Resources/Strings.resx`

**Interfaces:**
- Consumes: `AppSettings`, `Theme`, `JsonStore`, `ScreenPicker`, `Paths`.
- Produces:
  - `interface INotchModule { string Id { get; } UIElement Compact { get; } UIElement Expanded { get; } bool HasCompactContent { get; } bool KeepsOpen { get; } void Start(); void Stop(); }` — `KeepsOpen` es true mientras el módulo tiene el foco de teclado (notas).
  - `NotchWindow(AppSettings s, IReadOnlyList<INotchModule> modules)` con `void ApplySettings(AppSettings s)`, `void Expand()`, `void Collapse()`. Compacta muestra el `Compact` del primer módulo con `HasCompactContent`; si ninguno, la hora.
  - `Win32`: `RegisterHotKey`/`UnregisterHotKey`, `SHQueryUserNotificationState`, estilo `WS_EX_TOOLWINDOW` (fuera de Alt+Tab).
  - `Tray(Action openSettings, Action<bool> setPaused, Action exit)` — menú: Ajustes, Pausar/Mostrar, Iniciar con Windows (check), Salir; `void Balloon(string text)`.
- Ventana: `WindowStyle=None`, `AllowsTransparency=True`, `Topmost=True`, `ShowInTaskbar=False`; centrada en `Screen.AllScreens[ScreenPicker.Pick(...)]` + `OffsetX`, pegada arriba. Animar ancho/alto con `Theme.AnimationMs`. Cierre con `DispatcherTimer` de 400 ms en `MouseLeave`, cancelado en `MouseEnter` o si algún `KeepsOpen`. Comprobar pantalla completa cada 2 s y ocultar si `HideInFullscreen`. Una sola instancia (Mutex `Notch.SingleInstance`).

- [ ] **Step 1: Implementar** con un módulo de prueba que solo muestra texto.
- [ ] **Step 2: Verificación manual** (`dotnet run --project src/Notch`): aparece arriba al centro; se expande con el mouse y con `Ctrl+Alt+N`; se cierra a los ~400 ms; no sale en Alt+Tab ni en la barra de tareas; se oculta con un video en pantalla completa; con `MonitorIndex: 5` en `settings.json` aparece en el principal; con el atajo ocupado (registrar `Ctrl+Alt+N` antes con otra instancia de prueba o AutoHotkey) muestra el globo y el hover sigue funcionando.
- [ ] **Step 3: Commit** `feat: ventana notch, bandeja y atajo`.

### Task 5: Módulo de música

**Files:** Create `src/Notch/Modules/MusicModule.cs`, `src/Notch/Modules/MusicView.xaml(.cs)`

**Interfaces:** Consumes `INotchModule`. Produces `MusicModule : INotchModule` (`Id = "music"`).
- `GlobalSystemMediaTransportControlsSessionManager.RequestAsync()`; seguir `CurrentSessionChanged`, `MediaPropertiesChanged`, `PlaybackInfoChanged`, `TimelinePropertiesChanged`. Carátula desde `Thumbnail` → `BitmapImage`. Botones: `TrySkipPreviousAsync`, `TryTogglePlayPauseAsync`, `TrySkipNextAsync`. Progreso interpolado con un timer de 1 s solo mientras está expandida y reproduciendo.
- Sin sesión: `HasCompactContent=false` y la vista expandida muestra "Nada en reproducción". Envolver cada evento en try/catch: la sesión puede cerrarse en medio de una llamada.

- [ ] **Step 1: Implementar.**
- [ ] **Step 2: Verificación manual:** con Spotify y con YouTube en el navegador, título/artista/carátula correctos, los botones funcionan, la compacta muestra la canción; cerrar Spotify mientras suena → "Nada en reproducción" sin crash.
- [ ] **Step 3: Commit** `feat: módulo de música`.

### Task 6: Módulos de clima y notas

**Files:** Create `src/Notch/Modules/WeatherModule.cs`, `WeatherView.xaml(.cs)`, `NotesModule.cs`, `NotesView.xaml(.cs)`

**Interfaces:**
- Consumes: `WeatherService`, `WeatherIcon`, `NotesStore`, `INotchModule`.
- Produces: `WeatherModule : INotchModule` (`Id="weather"`), `NotesModule : INotchModule` (`Id="notes"`).
- Clima: refresco cada 30 min con `DispatcherTimer`; vista expandida con temperatura, ícono, máx/mín y 3 días; `null` → "Sin datos del clima"; ciudad vacía → "Configura tu ciudad en Ajustes". Compacta: hora + ícono + temperatura (la usa la notch cuando no hay música, según el diseño "la hora y la temperatura").
- Notas: lista + editor de varias líneas; guardado al dejar de escribir 500 ms; botón nueva y borrar; `KeepsOpen` = el editor tiene el foco.

- [ ] **Step 1: Implementar** y registrar los tres módulos en `App` según `AppSettings.Modules` (ids desconocidos se ignoran).
- [ ] **Step 2: Verificación manual:** clima correcto para "Ciudad de México"; con el Wi‑Fi apagado al arrancar se ve el caché o "Sin datos del clima"; crear, editar y borrar notas, reiniciar y siguen ahí; escribiendo una nota, sacar el mouse no cierra la notch.
- [ ] **Step 3: Commit** `feat: módulos de clima y notas`.

### Task 7: Ajustes, temas, inicio con Windows y publicación

**Files:** Create `src/Notch/SettingsWindow.xaml(.cs)`, `src/Notch/Startup.cs`, `publish.ps1`, `README.md`

**Interfaces:**
- Consumes: todo lo anterior; `NotchWindow.ApplySettings`, `ThemeFile`, `WeatherService.FindCityAsync`.
- Produces: `static class Startup { bool IsEnabled(); void Set(bool on); }` sobre `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`, valor `Notch` = ruta del `.exe`.
- Ajustes, en pestañas: **Apariencia** (todos los campos de `Theme`, vista previa en vivo con `ApplySettings`), **Posición** (monitor, desplazamiento), **Módulos** (activar y ordenar con subir/bajar), **Comportamiento** (hover, atajo, ocultar en pantalla completa, inicio con Windows), **Clima** (ciudad con botón Buscar → guarda nombre/lat/lon; si `FindCityAsync` da `null`, mensaje "Ciudad no encontrada" y no cambia nada; °C/°F), **Temas** (Importar/Exportar `.json`; si `Import` lanza, mensaje "Tema no válido").
- `publish.ps1`: `dotnet publish src/Notch -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o dist` y comprimir `dist\Notch.exe` en `dist\Notch.zip`.

- [ ] **Step 1: Implementar.**
- [ ] **Step 2: Verificación manual:** cada control cambia la notch al instante y persiste tras reiniciar; exportar tema, cambiar colores, importarlo → vuelve; importar un `.json` roto → mensaje, nada cambia; ciudad "asdfgh" → "Ciudad no encontrada"; inicio con Windows crea y borra la entrada del registro.
- [ ] **Step 3: `./publish.ps1`**, y correr `dist\Notch.exe` en una carpeta limpia. Esperado: arranca sin .NET instalado; RAM en reposo < 80 MB en el Administrador de tareas.
- [ ] **Step 4: `dotnet test`** → todo PASS. **Commit** `feat: ajustes, temas y publicación`.
