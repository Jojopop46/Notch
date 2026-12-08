# Notch para Windows — Diseño

## Intención
Una barra flotante arriba al centro de la pantalla (estilo notch de Mac) que muestra de un vistazo la música, el clima y las notas, y se expande al pasar el mouse. Es para uso personal del autor, pero debe poder compartirse: fácil de instalar, ligera y muy personalizable.

## Objetivos (versión 1)
- **Notch compacta**: píldora pequeña siempre visible (canción actual o la hora y la temperatura).
- **Al expandirse** (hover o atajo de teclado), tres módulos:
  - **Música**: carátula, título, artista, barra de progreso y botones anterior/pausa/siguiente. Funciona con cualquier app que informe a Windows (Spotify, navegador, Apple Music…).
  - **Clima**: temperatura, ícono, máxima/mínima y pronóstico de 3 días para la ciudad configurada.
  - **Notas**: lista de notas rápidas: crear, editar, borrar. Se guardan solas.
- **Personalización** (ventana de ajustes + archivo `settings.json`):
  - tamaño, radio de esquinas, color de fondo, opacidad, color de acento y fuente
  - monitor y desplazamiento horizontal
  - qué módulos aparecen y en qué orden
  - abrir con hover o con un atajo (por defecto `Ctrl+Alt+N`)
  - velocidad de la animación
  - ciudad y unidades (°C/°F)
  - ocultar en pantalla completa
- **Ícono en la bandeja** con: Ajustes, Pausar/Mostrar, Iniciar con Windows y Salir.
- **Temas compartibles**: un tema es un archivo `.json` con los valores visuales; se importa y exporta desde Ajustes.

## Fuera de la versión 1 (siguientes candidatos, en orden)
Notificaciones de Windows, temporizador/Pomodoro, calendario, bandeja de archivos, estado del sistema, portapapeles, lanzador, plugins de terceros. La versión 1 organiza los módulos con una interfaz común para poder añadir estos sin rehacer nada.

## Anti-objetivos
- Que consuma mucha memoria o CPU estando en reposo (meta: < 80 MB y ~0 % de CPU).
- Que tape contenido: en pantalla completa se oculta, y compacta debe ser pequeña.
- Que dependa de cuentas o claves de API para funcionar.

## Restricciones
- Windows 10 (19041+) y Windows 11.
- Sin conexión, la notch sigue funcionando: el clima muestra el último dato guardado.

## Enfoques considerados
- **A) C# .NET + WPF** — acceso nativo a la música y al sistema, ligero, fluido. Temas por archivo de configuración. **Elegido** por el usuario.
- **B) Tauri (web + Rust)** — temas con CSS libre e instalador pequeño, pero requiere un puente en Rust para cada API de Windows.
- **Electron** — descartado por el consumo de memoria.

## Decisiones técnicas (propuestas por Claude)
- **.NET 10 (LTS)**, WPF, con destino `net10.0-windows10.0.19041.0` para usar las APIs de Windows sin paquetes extra.
- **Música**: `GlobalSystemMediaTransportControlsSessionManager` (API nativa).
- **Clima**: Open-Meteo (pronóstico + geocodificación por nombre de ciudad, sin clave). Se actualiza cada 30 min y se guarda en caché.
- **Bandeja**: `NotifyIcon` de WinForms (incluido en .NET).
- **Atajo global**: `RegisterHotKey` de Win32.
- **Datos**: `%APPDATA%\Notch\` → `settings.json`, `notes.json`, `weather-cache.json`, `themes\`.
- **Ventana**: sin bordes, transparente, siempre encima, fuera de la barra de tareas y de Alt+Tab.
- **Inicio con Windows**: entrada en `HKCU\...\Run`.
- **Distribución**: `.exe` único autocontenido (no hace falta instalar .NET) dentro de un `.zip`. Instalador o Microsoft Store más adelante.
- **Pruebas**: proyecto de pruebas para la lógica (ajustes, temas, notas, interpretar el clima). La interfaz se prueba a mano.

## Detalles decididos por Claude en la revisión
- Las notas son texto plano de varias líneas con fecha de modificación. No usan Markdown ni imágenes.
- La interfaz estará en español; el texto quedará en un archivo de recursos para traducirla después.
- La notch se cierra 400 ms después de que el mouse sale, y no se cierra si estás escribiendo una nota.
- La pantalla completa se detecta con `SHQueryUserNotificationState`.
- Si no hay música sonando, el módulo de música muestra "Nada en reproducción" y la notch compacta muestra la hora y la temperatura.

## Queda a criterio del constructor
Diseño visual exacto por defecto, íconos del clima, curvas de animación y estructura interna de carpetas.

## Nota del entorno
Esta PC no tiene el SDK de .NET instalado; hay que instalarlo (`winget install Microsoft.DotNet.SDK.10`) antes de compilar.
