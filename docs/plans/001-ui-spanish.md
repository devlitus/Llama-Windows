# Traducción de la interfaz al español

- **Tipo:** feat(ui)
- **Estado:** en revisión
- **Rama:** `feat/001-ui-spanish`

## Contexto

La interfaz se traduce con textos en español escritos directamente en el código
(no hay recursos `.resw`). Ya están traducidos (commit `4ff4f9a`): notificaciones
de `App.xaml.cs`, los `Views/*Presentation.cs`, la mayoría de XAML,
`Package.appxmanifest`, los fallos de arranque e instalación del servidor, los
mensajes de descarga y los clasificadores de fallos.

**No se traduce:** logs (`Log.*`), claves del INI y JSON, patrones que leen la
salida de llama.cpp (`ServerLaunch.IsBindFailure`, `FitParamsQuery`,
`Devices.Header`), excepciones internas que el usuario no ve (p. ej. "must be
created on the UI thread") y `LlamaManager.StreamChatAsync` (no lo usa ninguna
pantalla).

## Tareas

### T1 — Medir el punto de partida (Claude)
Depende de: — · Paralela con: —
- [x] T1.1 Compilar y ejecutar `LlamaApp.LlamaCpp.Tests`: 1123 OK, 0 fallos, 12 omitidos.
- [x] T1.2 Ejecutar `LlamaApp.Tests`: 510 OK, 8 fallos, 79 omitidos; la app compila.
- [x] T1.3 Inventariar los textos en inglés que quedan en C#.

### T2 — Traducir los mensajes del núcleo visibles para el usuario (llama-dev)
Depende de: T1 · Paralela con: T4
Objetivo: que ningún mensaje que llega a la interfaz desde las librerías siga en inglés.
- [x] T2.1 `LlamaManager.FormatStartFailureMessage` y "Last server output" — `LlamaApp.LlamaCpp/LlamaManager.cs`
- [x] T2.2 Errores de instalación (`InstallAsync`, `DownloadAndRunInstallerAsync`) — `LlamaApp.LlamaCpp/LlamaManager.cs`
- [x] T2.3 Mensajes de descarga "Server is not running" y "Server rejected the request" — `LlamaApp.LlamaCpp/LlamaManager.cs` (`DownloadModelAsync`)
- [x] T2.4 Errores de `LocalModelImport.Import` (llegan a la notificación "No se ha podido abrir…" vía `ex.Message` en `App.xaml.cs`) — `LlamaApp.LlamaCpp/LocalModelImport.cs`
- [x] T2.5 Detalles de `MemoryFit`: confirmar si llegan a la interfaz y, si es así, traducirlos — `LlamaApp.LlamaCpp/MemoryFit.cs`
- [x] T2.6 `OverlayPromptInjection.ComposerPlaceholder` ("Ask anything...") y su test — `Views/OverlayPromptInjection.cs`, `LlamaApp.Tests/OverlayPromptInjectionTests.cs`
- [x] T2.7 Revisar los mensajes de `UserModelOverrides` y `InstallScriptIntegrity.Describe` que llegan a la interfaz y traducirlos — `LlamaApp.LlamaCpp/UserModelOverrides.cs`, `LlamaApp.Common/InstallScriptIntegrity.cs`
Verificar: `dotnet test LlamaApp.LlamaCpp.Tests/LlamaApp.LlamaCpp.Tests.csproj -c Release` sin fallos nuevos.
Commit: `feat(ui): translate remaining core messages to Spanish`
Resultado: T2.5 y T2.6 se dejan en inglés a propósito: los `Details` de `MemoryFit` solo van al log, y `ComposerPlaceholder` ("Ask anything...") tiene que coincidir con el placeholder en inglés de la web UI de llama.cpp para encontrar el cuadro de texto.

### T3 — Mantener las cadenas emparejadas (llama-dev)
Depende de: T2 · Paralela con: —
Objetivo: que ninguna clasificación por texto se rompa con la traducción.
- [x] T3.1 `DownloadFailureClassifier.ServerNotRunningPatterns` reconoce el mensaje en español y conserva el inglés — `LlamaApp.Common/DownloadFailureClassifier.cs`
- [x] T3.2 Buscar otros clasificadores o comparaciones de texto (`HubSearchFailureClassifier`, `Contains`/`StartsWith` sobre mensajes) que dependan de un mensaje traducido.
Verificar: `dotnet test LlamaApp.LlamaCpp.Tests/LlamaApp.LlamaCpp.Tests.csproj -c Release`.
Commit: `fix(ui): keep message classifiers in step with the Spanish text`
Resultado: T3.2 no necesitó cambios en producción: los demás patrones comparan texto de llama.cpp, Hugging Face o .NET, que sigue en inglés, y `HubSearchFailureClassifier` solo usa el código HTTP y el tipo de excepción. Solo se pasaron al español las muestras de test que imitan el mensaje "servidor no en marcha" de la app; las que no influyen en la clasificación se dejan en inglés.

### T4 — Traducir lo que queda en XAML y code-behind (llama-dev)
Depende de: T1 · Paralela con: T2
Objetivo: ningún texto visible en inglés en las ventanas.
- [x] T4.1 Repasar `Text`, `Content`, `Header`, `PlaceholderText`, `Title` y tooltips en todos los `.xaml`.
- [x] T4.2 Repasar textos asignados desde code-behind (`Views/MainWindow.xaml.cs`, `SettingsWindow.xaml.cs`, `Views/OverlayWindow.xaml.cs`, `TrayIconManager.cs`).
- [x] T4.3 Escribir el atajo como `Alt+Espacio` en la tarjeta del atajo (decisión del usuario, 2026-12-15: igual que las notificaciones de `App.xaml.cs`) — `SettingsWindow.xaml` (`Run Text="Alt+Space"`)
Verificar: `dotnet test LlamaApp.Tests/LlamaApp.Tests.csproj -c Release` (compila la app).
Resultado: auditoría sin cambios; todo el texto visible ya estaba en español (comprobado también por el coordinador).
Commit: `feat(ui): translate remaining window text to Spanish`

### T5 — Formatear cantidades y tamaños con punto decimal (llama-dev)
Depende de: — · Paralela con: T2, T4
Objetivo: que `FormatCount`/`FormatBytes` den un resultado estable; hoy dependen de la cultura del sistema y 8 tests fallan en un Windows en español.
- [x] T5.1 Decisión del usuario (2026-12-15): la UI muestra `1.2 GB` / `1.2M`, con punto decimal, sea cual sea el idioma de Windows (como ya esperan los tests `*_Like_The_Catalog`).
- [x] T5.2 Formatear con `CultureInfo.InvariantCulture` en `HubRowPresentation.FormatCount` — `Views/HubRowPresentation.cs`
- [x] T5.3 Formatear con `CultureInfo.InvariantCulture` en `DownloadProgressPresentation.FormatBytes` — `Views/DownloadProgressPresentation.cs`
- [x] T5.4 Buscar otros formateos de números visibles con `:0.#`/`:F1` que dependan de la cultura y alinearlos.
- [x] T5.5 Formatear con `CultureInfo.InvariantCulture` el espacio libre del aviso "sin espacio" (hallado en T5.4; fuera de los archivos de T5 mientras T2/T4 trabajaban en paralelo) — `Views/MainWindow.xaml.cs` (`ShowInsufficientSpaceFlyout`)
Verificar: `dotnet test LlamaApp.Tests/LlamaApp.Tests.csproj -c Release` sin esos 8 fallos, con los tests sin cambios (ya esperan punto).
Commit: `fix(ui): format counts and sizes with a fixed culture`

### T6 — Reactivar los tests desactivados por la traducción (llama-dev)
Depende de: T2, T3, T4, T5 · Paralela con: —
Objetivo: ningún `Skip = "Pendiente: el texto esperado está en inglés…"`.
- [x] T6.1 Quitar los `Skip` de traducción de `LlamaApp.LlamaCpp.Tests` y poner el texto esperado en español.
- [x] T6.2 Quitar los `Skip` de traducción de `LlamaApp.Tests` y poner el texto esperado en español.
Verificar: las dos suites sin fallos y sin `Skip` de traducción (`grep -rn "Pendiente: el texto esperado" LlamaApp*Tests` vacío).
Commit: `test(ui): re-enable tests with Spanish expectations`

### T7 — Verificar y entregar (Claude)
Depende de: T6 · Paralela con: —
- [x] T7.1 Ejecutar las dos suites sin fallos ni `Skip` de traducción.
- [x] T7.2 Compilar x64 y ARM64.
- [ ] T7.3 Revisión de toda la rama con `llama-reviewer` y PR a `devlitus/Llama-Windows` (con aprobación del usuario).

## Riesgos

- Mensajes que vienen de .NET o de llama.cpp (`ex.Message` de `HttpRequestException`, salida del servidor) seguirán en inglés u otro idioma: no se traducen.
- Cambiar un texto que se compara en otro sitio rompe la clasificación sin avisar; por eso T3.2.

## Pendientes

- ~~Unificar `Alt+Space` / `Alt+Espacio`~~: decidido `Alt+Espacio` (2026-12-15), pasa a T4.3.
- ~~Detalle menor (revisión de T2)~~: los `ArgumentException` traducidos de `LocalModelImport` y `UserModelOverrides` muestran en la interfaz el sufijo en inglés de .NET " (Parameter 'sourcePath')". Solo en casos raros; arreglarlo cambiaría el tipo de excepción que esperan los tests. Decidido (2026-12-15): se deja como está; no es necesario quitarlo.
