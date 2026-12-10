# Notch para Windows

Una barra flotante arriba al centro de la pantalla, estilo notch, con **música**, **clima** y **notas rápidas**. Se abre al pasar el mouse, con un clic o con `Ctrl+Alt+N`.

## Instalar
- **Instalador:** `Notch-win-Setup.exe`. Crea el acceso en el menú Inicio, se desinstala desde *Configuración → Aplicaciones* y se actualiza solo.
- **Portátil:** `Notch-win-Portable.zip`. Descomprime y abre `Notch.exe`; no se actualiza sola.

No hace falta instalar .NET. Como el ejecutable no está firmado, Windows puede mostrar "Windows protegió tu PC": pulsa *Más información → Ejecutar de todas formas*.

## Usar
- El engranaje de la notch abierta muestra los **ajustes rápidos**: tema, módulos activos y distribución. Desde ahí, *Todos los ajustes…* abre la ventana completa.
- Con cada aviso (canción nueva, fin del Pomodoro, notificación) la notch cerrada crece un momento. Se desactiva en Ajustes → Comportamiento.
- Clic derecho en el ícono de la bandeja → **Ajustes**: ciudad, colores, tamaño, módulos, atajo e inicio con Windows.
- Ajustes → **Módulos → Distribución**: *Automática* (columnas hasta 3 módulos, luego pestañas), *Columnas* o *Pestañas*.
- `Notch.exe --settings` abre los Ajustes (también si la notch ya está abierta).
- **Música:** cualquier app que muestre controles de medios en Windows (Spotify, YouTube en el navegador, Apple Music…). Clic en la barra para saltar a ese punto (si la app lo permite), volumen de Windows debajo de los controles, y la barra toma el color de la carátula.
- **Clima:** datos de [Open-Meteo](https://open-meteo.com), sin cuenta ni clave. Muestra las próximas 6 horas y avisa si es probable que llueva en las 3 siguientes. Sin conexión muestra el último dato.
- **Notas:** se guardan solas al escribir. La lupa busca (sin importar mayúsculas ni acentos). En el editor puedes fijar la nota arriba y añadir casillas de tarea (líneas que empiezan con `[ ]`), que se marcan desde la lista. La flecha exporta todas a `Documentos\Notas de Notch.txt`.
- **Pomodoro** (actívalo en Ajustes → Módulos): temporizador de trabajo y descanso; mientras corre, la notch cerrada muestra la cuenta atrás. En Ajustes → Módulos eliges las duraciones y si trabajo y descanso se encadenan sin pausa. Cuenta las sesiones de trabajo terminadas en el día.
- **Sistema** (actívalo en Ajustes → Módulos): uso de CPU, memoria y batería.
- **Notificaciones** (actívalo en Ajustes → Módulos): los avisos de Windows aparecen unos segundos en la notch cerrada, y al abrirla ves los últimos y puedes descartarlos, abrir su app con un clic o silenciar esa app (se reactiva en Ajustes → Comportamiento). Si Windows no da permiso: *Configuración → Privacidad y seguridad → Notificaciones*. Ojo al compartir pantalla: el texto del aviso se ve.
- **Portapapeles** (actívalo en Ajustes → Módulos): los últimos 8 textos copiados; un clic los vuelve a copiar. Solo vive en memoria (se borra al cerrar Notch) e ignora lo que los gestores de contraseñas marcan como privado.
- **Lanzador** (actívalo en Ajustes → Módulos): arrastra apps, accesos directos o carpetas a la notch para tenerlos a un clic. Clic derecho en uno para quitarlo.
- **Bandeja** (actívalo en Ajustes → Módulos): arrastra archivos a la notch para tenerlos a mano y después arrástralos a otra carpeta o app. Guarda solo la ruta (no copia el archivo) y se vacía al cerrar Notch.
- **Posición:** arriba o abajo (sobre la barra de tareas), a la izquierda, al centro o a la derecha, en Ajustes → Posición. También puedes arrastrar la notch con el mouse: al soltarla se pega al borde y la zona más cercanos.
- **Forma:** notch pegada al borde, isla flotante o barra de lado a lado, con borde luminoso y sombra opcionales del color de acento (Ajustes → Apariencia).
- **Calendario:** en Ajustes → Calendario pega la *dirección secreta en formato iCal* de tu calendario. En Google Calendar (web) está en Configuración → tu calendario → Integrar el calendario; también sirve la de Outlook u otros. Notch muestra los eventos de hoy y mañana y, cuando falta menos de una hora para uno, la notch cerrada enseña cuánto falta (y crece un momento 5 minutos antes). La dirección se guarda cifrada con tu usuario de Windows; no la compartas, porque permite leer tu calendario.
- **Micrófono y cámara** (actívalo en Ajustes → Módulos): cuando una app los usa, la notch cerrada lo muestra con un punto naranja (micrófono) o verde (cámara) y el nombre de la app.

## Temas
Hay 7 estilos listos (Oscuro, Translúcido, Neón, Medianoche, Bosque, Atardecer y Claro) en Ajustes → **Temas** y en los ajustes rápidos. Cambian colores, color de texto y esquinas; conservan tus tamaños y fuente. El color de texto también se elige a mano en Ajustes → Apariencia. Los temas exportados con versiones anteriores siguen funcionando (con texto blanco).

Ajustes → **Temas** → *Exportar tema…* crea un `.json` con tamaño, colores, fuente y animación. Compártelo; otros lo cargan con *Importar tema…*.

## Datos
Ajustes y notas viven en `%APPDATA%\Notch\` (`settings.json`, `notes.json`, `weather-cache.json`, `themes\`, y `error.log` si algo falla). La app instalada vive en `%LOCALAPPDATA%\Notch\`.

## Desarrollo
Requiere el SDK de .NET 10 y la herramienta `vpk`:

```powershell
winget install Microsoft.DotNet.SDK.10
dotnet tool install -g vpk
```

```powershell
dotnet test                            # pruebas (lógica en Notch.Core.Tests, app en Notch.Tests)
dotnet run --project src/Notch         # ejecutar
./release.ps1 -Version 1.0.0           # genera dist\releases (instalador, portátil y paquetes de actualización)
powershell -File tools/make-icon.ps1   # regenera el ícono
```

### Publicar actualizaciones
1. Pon la fuente en `Updates.RepoUrl` (`src/Notch/Updates.cs`): un repositorio de GitHub, una web o una carpeta compartida.
2. Sube el número de versión en cada publicación: `./release.ps1 -Version 1.0.1`.
3. GitHub: `$env:GITHUB_TOKEN = "<token>"; ./release.ps1 -Version 1.0.1 -Upload`. Otra fuente: copia el contenido de `dist\releases` allí.

Las copias instaladas buscan actualizaciones al arrancar y cada 24 h, las descargan en segundo plano y las instalan al cerrar la notch (o desde *Reiniciar para actualizar* en la bandeja).

### Añadir un módulo
Implementa `INotchModule` en `src/Notch/Modules/` y regístralo en `App.CreateModules()` y en la lista de nombres de `SettingsWindow`.
### Textos e idiomas
Los textos de la interfaz están en `src/Notch/Strings.resx` (y los nombres de temas y del clima en `src/Notch.Core/CoreText.resx`); el español es el idioma base. Para traducir, copia el archivo como `Strings.en.resx` (o el código del idioma) y traduce los valores: Notch usa el idioma de Windows.
