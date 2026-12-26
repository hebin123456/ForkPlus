# ForkPlus

[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](LICENSE)
[![Build](https://github.com/hebin123456/ForkPlus/actions/workflows/build.yml/badge.svg)](https://github.com/hebin123456/ForkPlus/actions/workflows/build.yml)
[![Release](https://img.shields.io/github/v/release/hebin123456/ForkPlus)](https://github.com/hebin123456/ForkPlus/releases)
[![Pages](https://img.shields.io/badge/docs-GitHub%20Pages-blue?logo=githubpages&logoColor=white)](https://hebin123456.github.io/ForkPlus/)

ForkPlus es un cliente Git para Windows, Linux y macOS desarrollado con .NET 10, Avalonia 12 y Rust. Permite explorar el grafo de commits, comparar archivos, gestionar árboles de trabajo y obtener cambios de varios repositorios. Desde la misma ventana puedes preparar cambios parciales, revisar diferencias, resolver conflictos y deshacer operaciones.

**[Descargar](https://github.com/hebin123456/ForkPlus/releases/latest)** · [Notas de la versión](RELEASE_NOTE.md) · [ForkPlus-Plugins](https://github.com/hebin123456/ForkPlus-Plugins/releases/latest)

> Para el entorno de compilación y los pasos de build, consulte [BUILDING.md](BUILDING.md).

[English](README.en.md) | [简体中文](README.md) | [繁體中文](README.zh-Hant.md) | [日本語](README.ja.md) | [한국어](README.ko.md) | [Français](README.fr.md) | [Deutsch](README.de.md) | [Español](README.es.md)

## Características principales

- **Multiplataforma**: capa de UI multiplataforma basada en Avalonia 12; la CI produce en paralelo builds para Windows x64 / Windows ARM64 / Linux x64 / Linux ARM64 / macOS arm64 / macOS x64, publicados como autónomos (self-contained, sin necesidad de instalar el runtime de .NET)
- **Soporte multilingüe**: 8 idiomas integrados (inglés, chino simplificado, chino tradicional, japonés, coreano, francés, alemán, español), ampliables con más idiomas mediante archivos JSON
- **Múltiples temas**: 22 pieles predefinidas integradas (Light/Dark, Solarized, GitHub, Dracula, Monokai, así como rojo/naranja/amarillo/verde/cian/azul/púrpura, cada uno en variante clara y oscura) más anulaciones de color personalizadas aplicadas al instante
- **[Resumen del espacio de trabajo](docs/evidence/e2e/workspace-overview/01-workspace.png)** Compara los cambios, conflictos y diferencias con la rama remota en repositorios, árboles de trabajo vinculados y subrepositorios Git MM. Cerrar una pestaña conserva el repositorio en el espacio de trabajo.
- **Fetch por lotes** actualiza los remotos de los repositorios marcados sin fusionar cambios. Puedes detener el proceso o reintentar solo los fallidos.
- **Sincronización con Git MM** Revisa los repositorios locales detectados, incluidos los ocultos. Consulta los cambios en HEAD, commits y archivos incluso tras una interrupción. Cada sincronización forzada requiere confirmación.
- **Tareas** Agrupa archivos por tarea y guarda borradores de commit en cada árbol de trabajo. Puedes pedir sugerencias a la IA. El filtro mantiene visibles todos los archivos preparados. Cambia de árbol de trabajo desde el menú de ramas.
- **Git 2.56+** Consulta las ramas locales fusionadas y los directorios compartidos o propios de cada árbol de trabajo. Añade al índice solo los archivos seleccionados cuyos conflictos estén resueltos.
- **Mapa de calor de contribuciones**: mapa de calor de commits estilo GitHub de 53 semanas × 7 días, con leyenda de escala de color y resumen estadístico (commits totales / racha más larga / día más activo); al pasar el cursor se muestran los commits del día y el Top 3 de autores
- **Seguimiento de ramas remotas**: la acción «Seguir» del clic derecho pasa a ser un menú de dos niveles agrupado por remoto, con un cuadro de búsqueda fijo para localizar rápidamente ramas entre muchos remotos
- Instala `git-ai` para la atribución y las estadísticas del código generado con IA. La revisión, los mensajes de commit y la asistencia al desarrollo usan el servicio de modelos configurado en las preferencias.

## Herramientas e instalación

| Herramienta | Disponibilidad | Función |
| --- | --- | --- |
| Git 2.56.1 | Incluida | Ejecuta commits, fetch, pull, push y operaciones con árboles de trabajo. |
| Git LFS | Con el Git incluido | Gestiona archivos grandes. Si usas el Git del sistema, comprueba que funcione `git lfs version`. |
| [Biturbo](https://github.com/hebin123456/Biturbo) | Incluida | Lee commits y referencias, almacena el grafo en caché, calcula mapas de árbol e inicia algunos subprocesos de Git. |
| [tokei](https://github.com/hebin123456/tokei) | Incluida | Cuenta líneas de código, comentarios y líneas en blanco por lenguaje para el árbol de trabajo, una rama o una etiqueta. En Mac con chip de Apple esta herramienta requiere Rosetta 2. |
| [gitflow-avh](https://github.com/petervanderdoes/gitflow-avh) | Instalación aparte | ForkPlus usa `git flow` para iniciar y finalizar ramas de Git Flow. |
| [`git-mm` 3.0+](gitmm/README.es.md) | Instalación aparte | Inicializa el espacio de trabajo a partir de un manifiesto y sincroniza varios repositorios. |
| [`git-ai`](https://github.com/hebin123456/git-ai-release/releases) | Instalación aparte | Muestra las contribuciones de IA y sus estadísticas por commit y por cambio. |
| [ForkPlus-Plugins](https://github.com/hebin123456/ForkPlus-Plugins/releases/latest) | Instalación aparte | Amplía la comparación de archivos. Las vistas de imágenes y hexadecimal están incluidas. Elige los complementos según tu plataforma. |

### Selección de Git y credenciales

Los seis paquetes incluyen Git 2.56.1. La variable `forkgitinstance` y las rutas personalizadas válidas tienen prioridad. Selecciona **ForkPlus Git** en Preferencias para usar la versión incluida.

Gestiona las cuentas HTTP(S) en **Preferencias → Credenciales**. Indica el puerto cuando sea necesario, por ejemplo `git.example.com:8443`. Git MM usa ForkPlus.AskPass al inicializar y sincronizar. Volver a activar las preguntas elimina la contraseña guardada y conserva el nombre de usuario. Las respuestas sin servidor solo se reutilizan en la sesión actual. Protege `credentials.json`, donde se guardan las contraseñas en texto plano.

## Estructura del proyecto

```
ForkPlus/
├── src/
│   ├── ForkPlus/              # Código fuente de la aplicación principal (UI multiplataforma Avalonia 12), XAML, recursos
│   │   ├── Biturbo/           # Enlaces P/Invoke para la biblioteca nativa biturbo
│   │   ├── Languages/         # Archivos de traducción multilingües (JSON)
│   │   │   ├── zh-Hans.json   # Chino simplificado
│   │   │   ├── zh-Hant.json   # Chino tradicional
│   │   │   ├── ja-JP.json     # Japonés
│   │   │   ├── ko-KR.json     # Coreano
│   │   │   ├── fr-FR.json     # Francés
│   │   │   ├── de-DE.json     # Alemán
│   │   │   ├── es-ES.json     # Español
│   │   │   └── README.md      # Descripción del formato de archivo de idioma
│   │   └── ...
│   ├── ForkPlus.AskPass/      # Programa auxiliar para contraseñas Git/SSH
│   ├── ForkPlus.RI/           # Programa auxiliar para el editor de rebase interactivo
│   ├── ForkPlus.AutoUpdater/  # Programa auxiliar de actualización automática (descarga, verificación, reemplazo del directorio de instalación y reinicio de la aplicación principal)
│   ├── ForkPlus.Plugins.Abstractions/ # Contratos de complementos (IDiffViewPlugin / IPluginMetadata, etc., compartidos entre el host y los complementos)
│   ├── ForkPlus.Plugins.Ui/   # Componentes de UI de la vista de comparación compartidos entre el host y los complementos integrados
│   ├── ForkPlus.Plugins.Image/# Complemento integrado de comparación de imágenes (distribuido en el directorio plugins/<AssemblyName>/)
│   ├── ForkPlus.Plugins.Hex/  # Complemento integrado de comparación de binario / Hex (igual que el anterior)
│   ├── ForkPlus.Tests/        # Pruebas unitarias xUnit (incluye pruebas de humo de UI con Avalonia.Headless)
│   ├── ForkPlus.AskPass.Tests/# Pruebas unitarias del auxiliar AskPass
│   ├── ForkPlus.RI.Tests/     # Pruebas unitarias del auxiliar RI
│   ├── ForkPlus.AutoUpdaterTests/ # Pruebas unitarias del programa auxiliar de actualización automática
│   └── ForkPlus.Plugins.Tests/# Pruebas unitarias de los contratos de complementos y los complementos integrados
├── third_party/               # Binarios nativos obtenidos en tiempo de compilación (véase «Biblioteca nativa biturbo» más abajo)
├── gitmm/                     # Documentación de referencia del flujo de trabajo git mm
└── .github/workflows/         # Configuración de CI con GitHub Actions
```

## Compilación

### Requisitos del entorno

- Windows 10 o superior / Linux / macOS (soporte multiplataforma)
- .NET 10 SDK
- IDE (opcional): Visual Studio 2026 (Windows; puede abrir la solución con un clic mediante `OpenForkPlusInVS2026.cmd` en la raíz del repositorio), Rider o VS Code
- Si instalas [Git](https://github.com/hebin123456/git-release/releases) por tu cuenta, necesitas la versión 2.31 o posterior. Recomendamos la 2.40 o posterior. Git MM requiere instalar `git-mm` 3.0 o posterior por separado. Puedes indicar la ruta en Preferencias.

### Pasos de compilación

La primera compilación requiere acceso a NuGet y GitHub. Ejecuta este comando en la raíz del repositorio.

```bash
dotnet build ForkPlus.sln -c Release
```

Al publicar se descarga el archivo de Git desde [desktop/dugite-native](https://github.com/desktop/dugite-native/releases) y se verifica su SHA-256 con [BundledGit.props](src/ForkPlus/Git/BundledGit.props). Una compilación normal con `dotnet build` no incluye Git.

También puede abrir `ForkPlus.sln` en la raíz del repositorio directamente con Visual Studio 2026.

### Biblioteca nativa biturbo

El componente nativo biturbo (Rust) proporciona el diseño del treemap del repositorio, la caché del grafo de commits, el análisis de cabeceras de revisión y más. **El binario no se sube a este repositorio**, sino que se descarga automáticamente en tiempo de compilación desde la última versión del [repositorio Biturbo](https://github.com/hebin123456/Biturbo), eligiendo el archivo según la plataforma:

| Plataforma | Archivo |
|------|------|
| Windows x64 | `third_party/biturbo.dll` |
| Windows ARM64 | `biturbo-arm64.dll` → `third_party/biturbo.dll` |
| Linux x64 | `third_party/libbiturbo.so` |
| Linux arm64 | `third_party/libbiturbo.so` (descargar el recurso `libbiturbo-arm64.so` de la release de Biturbo y renombrarlo) |
| macOS arm64 | `third_party/libbiturbo.dylib` |
| macOS x64 | `libbiturbo-x64.dylib` → `third_party/libbiturbo.dylib` |

Mecanismo concreto (véase [ForkPlus.csproj](src/ForkPlus/ForkPlus.csproj)):

- Target `RestoreBiturbo` (`BeforeTargets=Build`): descarga automáticamente la biblioteca nativa que falte para la plataforma actual (PowerShell en Windows, bash + curl en Linux/macOS eligiendo `.so` / `.dylib` según `uname -s`, con derivación aarch64 en Linux según `uname -m`, con reintentos)
- Targets `CopyHelperExecutables` / `PublishHelperExecutables` (`AfterTargets=Build` / `Publish`): copian la biblioteca nativa y los productos de los subprocesos AskPass/RI a los directorios Build / Publish
- `.gitignore` ya ignora estos archivos bajo `third_party/`

Por eso la primera compilación necesita acceso de red a GitHub; en la CI, el workflow los descarga y verifica explícitamente (no vacío y >1 MB), siendo `RestoreBiturbo` del csproj la red de seguridad.

### tokei

[tokei](https://github.com/XAMPPRocky/tokei) (licencia MIT) alimenta el panel de «líneas de código». En tiempo de compilación se obtiene el **binario precompilado** de la última versión del repositorio [hebin123456/tokei](https://github.com/hebin123456/tokei), sin necesidad de una cadena de herramientas Rust local:

- Windows x64 / ARM64 → exe único, guardado como `third_party/tokei.exe`
- Linux x64 / Linux arm64 / macOS → tar.gz (contiene el binario `tokei` único), extraído a `third_party/tokei`
- Linux arm64 usa el recurso `tokei-aarch64-unknown-linux-gnu.tar.gz`; el recurso de macOS es x86_64 y se ejecuta en Apple Silicon mediante Rosetta 2

Mecanismo idéntico a biturbo: el target `RestoreTokei` (`BeforeTargets=Build`) lo obtiene automáticamente, la CI lo descarga y verifica explícitamente, y `.gitignore` ignora los productos.

### Fuente de OxyPlot.Avalonia

La biblioteca de gráficos [OxyPlot.Avalonia](https://github.com/oxyplot/oxyplot-avalonia) (licencia MIT) alimenta los controles de trazado del panel de estadísticas. **El repositorio oficial está estancado en Avalonia 11 y no publica binarios**; este repositorio consume el **paquete NuGet precompilado** publicado por el fork [hebin123456/oxyplot-avalonia](https://github.com/hebin123456/oxyplot-avalonia) (compilado de forma nativa contra Avalonia 12.1.1, doble objetivo net8.0 / net10.0):

- Las versiones del paquete llevan un sufijo de preliminar `-avalonia12.x` (p. ej. `2.1.2-avalonia12.1`) y nunca chocan con el `2.1.2` oficial de nuget.org (orientado a Avalonia 11); la restauración solo alcanza el paquete del fork
- En tiempo de compilación se descarga `OxyPlot.Avalonia.<versión>.nupkg` de la última Release del fork a `third_party/nuget/` (origen de directorio local registrado por el `nuget.config` de la raíz del repositorio) y se restaura vía `PackageReference`
- Mecanismo de obtención: target `RestoreOxyPlotAvalonia` de ForkPlus.csproj (`BeforeTargets=Restore;Build`, para desarrollo local) más un paso explícito de descarga en la CI (build.yml, para esquivar las diferencias de MSBuild Exec en los runners de macOS); `.gitignore` excluye los artefactos
- Actualizar = cambiar `AvaloniaVersion` en el fork, etiquetar con `v*` y publicar una nueva Release; este repositorio solo cambia el punto único `OxyPlotAvaloniaPackageVersion` de `ForkPlus.csproj`

### Integración continua

[GitHub Actions](.github/workflows/build.yml) · El flujo predeterminado compila seis plataformas y ejecuta las pruebas en Linux. Al subir una etiqueta `v*`, la versión se publica tras superar las compilaciones y las pruebas. La ejecución manual permite realizar solo pruebas.

| Matriz | Runner | RID |
|--------|--------|-----|
| windows-x64 | windows-latest | win-x64 |
| windows-arm64 | windows-11-arm | win-arm64 |
| linux-x64 | ubuntu-latest | linux-x64 |
| linux-arm64 | ubuntu-22.04-arm (runner ARM64 nativo, gratis para repositorios públicos) | linux-arm64 |
| macos-arm64 | macos-latest | osx-arm64 |
| macos-x64 | macos-latest | osx-x64 |

Los paquetes incluyen el entorno de ejecución .NET 10, Git, AskPass, RI, el actualizador, Biturbo, tokei, los archivos de idioma y los complementos Image y Hex. [Releases](https://github.com/hebin123456/ForkPlus/releases) · [Actions](https://github.com/hebin123456/ForkPlus/actions)

## Pruebas

- Pruebas unitarias: `dotnet test src/ForkPlus.Tests/ForkPlus.Tests.csproj` (incluye pruebas de humo y de extremo a extremo de UI con Avalonia.Headless, multiplataforma, se ejecutan junto con las unitarias)
- La CI ejecuta la suite completa (incluidas las pruebas de los auxiliares AskPass/RI) en un runner Ubuntu en los builds de tag y activaciones manuales; depende de gitflow-avh y git-lfs (véanse los comentarios del workflow)

## Soporte multilingüe

### Idiomas integrados

| Código de idioma | Nombre para mostrar | Estado |
|---------|---------|------|
| `en` | English | Idioma fuente |
| `zh-Hans` | 简体中文 | Completo |
| `zh-Hant` | 繁體中文 | Completo |
| `ja-JP` | 日本語 | Completo |
| `ko-KR` | 한국어 | Completo |
| `fr-FR` | Français | Completo |
| `de-DE` | Deutsch | Completo |
| `es-ES` | Español | Completo |

### Añadir un nuevo idioma

Cree un archivo `<código-de-idioma>.json` en el directorio `src/ForkPlus/Languages/`; no es necesario modificar el código. Formato del archivo:

```json
{
  "code": "ko",
  "name": "한국어",
  "translations": {
    "Preferences": "환경설정",
    "General": "일반",
    "Commit": "커밋"
  }
}
```

Consulte [src/ForkPlus/Languages/README.md](src/ForkPlus/Languages/README.md) para más detalles.

### API de internacionalización

La internacionalización se implementa en el código mediante las siguientes API:

- `PreferencesLocalization.Current("English text")` — traducción simple de cadenas
- `PreferencesLocalization.FormatCurrent("...{0}...", args)` — traducción de cadenas con parámetros
- `PreferencesLocalization.Translate(text, language)` — traducción a un idioma especificado

## Descarga

- Productos de build de la CI (ejecuciones manuales sin tag): página de [Actions](https://github.com/hebin123456/ForkPlus/actions) → la ejecución de build correspondiente → Artifacts (autónomos, incluyen el runtime de .NET 10, nada que instalar)
- Versiones oficiales: [página de Releases](https://github.com/hebin123456/ForkPlus/releases) (autónomos, incluyen el runtime de .NET 10, nada que instalar, zip de las seis plataformas)
- Para los cambios de cada versión, consulte las [Release Notes](RELEASE_NOTE.md) (incluye el historial de la edición WPF)

## Convenciones de desarrollo

- Al modificar la aplicación en sí, manténgase dentro del directorio `src/ForkPlus`; los binarios de tiempo de ejecución bajo `third_party/` (biblioteca nativa biturbo, tokei) se obtienen automáticamente en tiempo de compilación — no suba binarios manualmente
- La compilación reutiliza los archivos de `third_party/`. Para actualizar Biturbo o tokei, mueve el binario anterior antes de volver a compilar.
- OxyPlot.Avalonia se consume como nupkg precompilado del fork [hebin123456/oxyplot-avalonia](https://github.com/hebin123456/oxyplot-avalonia) (compilado contra Avalonia 12.1.1; el paquete oficial está detenido en Avalonia 11 y su XAML IL lanza MissingMethodException en 12 en tiempo de ejecución), y se obtiene en tiempo de compilación desde la última release de ese fork

## Licencia

Este proyecto es de código abierto bajo la [Licencia MIT](LICENSE).

Copyright (c) 2026 hebin123456
