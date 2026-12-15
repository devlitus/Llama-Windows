# Modo agente en el chat: herramientas, agentes y MCP

- **Tipo:** feat(settings)
- **Estado:** terminado
- **Rama:** `feat/003-chat-mcp-toggle`

## Contexto
El chat es la web UI de llama.cpp (`b12970`). Solo muestra las pestañas Herramientas y Agentes, y solo conecta servidores MCP, si `BB.enabled` es verdadero. En el bundle `BhIcIoID.js` esa condición es `serverHasTools || props.cors_proxy_enabled || props.ui_agent`. Hoy `GET /props` devuelve `"cors_proxy_enabled":false,"ui_agent":false`.

Flags de `llama serve --help` que importan aquí:
- **`--ui-agent`:** solo el modo agente del chat. Usa las herramientas que corren en el navegador (`run_javascript`, `get_datetime`, `read_media`, `search_chats`) y los servidores MCP que el navegador alcanza por sí mismo. No activa nada en el servidor y no tiene forma negativa.
- **`--tools a,b|all`:** experimental, con el aviso "do not enable in untrusted environments". Las herramientas corren en el host con los permisos del usuario. Son `read_file`, `file_glob_search`, `grep_search`, `get_info`, `write_file`, `edit_file` y `exec_shell_command`.
- **`--ui-mcp-proxy`:** experimental. Es un proxy CORS para servidores MCP públicos y rechaza direcciones privadas salvo con `--ui-mcp-proxy-allow-private-urls` ("anyone who can reach the proxy can then reach your local network").
- **`--agent`:** el proxy más todas las herramientas.
- **`--allow-unauthenticated-tools`:** permite herramientas, servidores MCP o el proxy en una dirección no local sin API key.
- **Efecto sobre CORS:** `--tools`, `--ui-mcp-proxy` y `--agent` limitan `--cors-origins` a `localhost`, es decir, a peticiones del mismo origen.
- **Fuera de alcance:** `--tools-runtime` (docker, podman, ssh) y `--mcp-servers-config` / `--mcp-servers-json`. Quien los necesite los pone en los argumentos personalizados.

Diseño: el ajuste sigue el mismo camino que `CacheTypeK`:
- `Settings` → `App.BuildLaunchSettings` → `LlamaManager.LaunchSettings`.
- `ApplyLaunchSettings` / `LaunchDiffers` → `RestartServerAsync`, que solo reinicia el servidor de la app.
- `LlamaManager.BuildServeArguments` emite los flags.

Habrá una tarjeta nueva en Configuración > Llama, con la lógica de la interfaz en una clase pura `Views/ChatAgentSettingsPresentation.cs`. Nunca se emiten `--agent`, `--tools all` ni `--allow-unauthenticated-tools`: con una dirección de escucha no local la app ya exige la API key (`ServerAuth.IsApiKeyRequired`). En la app de Mac no hay ningún ajuste equivalente referenciado.

## Preguntas abiertas
1. **Forma en Configuración.** Decidido (2026-12-15): tarjeta en la página Llama. Propuesta original: una tarjeta en la página Llama, tras «Caché de claves/valores».
   - Una casilla principal, «Modo agente en el chat (herramientas y MCP)», que emite `--ui-agent`.
   - Un panel que solo se habilita con la casilla principal y contiene:
     - Un grupo «Herramientas del servidor» con una casilla por herramienta.
     - «Proxy MCP» y, dependiendo de él, «Permitir direcciones locales y de la red».
     - Un aviso dinámico.
   - ¿O una página propia «Chat» en el `NavigationView`?
2. **Valores por defecto.** Decidido (2026-12-15): todo desactivado y ninguna herramienta marcada. Propuesta original: todo desactivado.
   - Al activar la casilla principal no se marca ninguna herramienta del servidor.
   - ¿Preseleccionar las de solo lectura (`read_file`, `file_glob_search`, `grep_search`, `get_info`)?
3. **¿Qué herramientas se ofrecen?** Decidido (2026-12-15): las 7, con aviso en las de escritura y ejecución. Propuesta original: las 7. Las de escritura y ejecución (`write_file`, `edit_file`, `exec_shell_command`) llevan aviso.
   - ¿Se ocultan `exec_shell_command` o las de escritura?
   - ¿Hace falta un botón «Todas» (siempre con lista explícita, nunca `all`)?
4. **Proxy MCP.** Decidido (2026-12-15): se incluyen el proxy y la opción de direcciones locales y de la red. Pregunta original: ¿se incluyen el proxy y la opción de direcciones privadas, o solo el proxy?
5. **Textos.** Propuesta (que el usuario apruebe o cambie):
   - Título: «Modo agente en el chat».
   - Descripción: «Activa las pestañas Herramientas y Agentes del chat: el modelo puede usar herramientas del navegador y los servidores MCP que añadas en el chat (Ajustes > Agentes > Activar MCP). Los servidores MCP se conectan desde el chat y deben admitir CORS, salvo que actives el proxy. Si el servidor está en marcha, Llama lo reinicia para aplicar el cambio; si lo iniciaste tú fuera de Llama, añade tú los flags.»
   - Herramientas:
     - «Leer archivos (read_file)»
     - «Buscar archivos por nombre (file_glob_search)»
     - «Buscar texto en archivos (grep_search)»
     - «Información del entorno (get_info)»: qué devuelve no está verificado.
     - «Crear y sobrescribir archivos (write_file)»
     - «Editar archivos (edit_file)»
     - «Ejecutar órdenes en la consola (exec_shell_command)»
   - Proxy:
     - «Proxy MCP (experimental)»: «Permite conectar servidores MCP públicos sin CORS a través del servidor llama».
     - «Permitir direcciones locales y de la red».
   - Avisos:
     - Herramientas peligrosas: «El modelo podrá ejecutar órdenes y modificar archivos con tus permisos de usuario. El chat pide confirmación salvo para las herramientas marcadas como "Permitir siempre".»
     - Direcciones privadas: «Cualquiera que pueda llegar al servidor podrá alcanzar tu red local a través del proxy.»
     - Herramientas o proxy activos: «Las peticiones a la API desde otras webs (CORS) quedan limitadas al propio servidor.»
6. **Servidor adoptado** (iniciado por el usuario). Propuesta: no se toca, igual que los demás flags; la descripción lo explica. Leer `/props` para mostrar el estado real queda fuera del plan.
7. **¿Reservar estos flags en `ServeArgumentPolicy`?** Afecta a `--agent`/`-ag`, `--tools`, `--ui-agent`, `--ui-mcp-proxy*` y `--allow-unauthenticated-tools`. Propuesta: no reservarlos, para no romper a quien ya los use en los argumentos personalizados, que van al final y ganan. Excepción posible: reservar solo `--allow-unauthenticated-tools`.

## Tareas

### T1 — Emitir los flags de agente en el lanzamiento (llama-dev)
Depende de: — · Paralela con: T2
Objetivo: `LlamaManager` traduce las cuatro opciones a flags con una lista de herramientas normalizada, y un cambio en ellas cuenta como ajuste de lanzamiento.
- [x] T1.1 Añadir `internal static readonly IReadOnlyList<string> SupportedServerTools` con las 7 herramientas en el orden de la ayuda. Comentario *why*: lista explícita, nunca `all`, para que una subida del runtime no active herramientas nuevas sin aviso — `LlamaApp.LlamaCpp/LlamaManager.cs` (`LlamaManager.SupportedServerTools`)
- [x] T1.2 Añadir `internal static string NormalizeServerTools(string? csv)`: separa por comas, recorta, descarta lo que no esté en la lista, quita duplicados y devuelve un CSV en orden canónico (`""` si no queda nada) — `LlamaApp.LlamaCpp/LlamaManager.cs` (`LlamaManager.NormalizeServerTools`)
- [x] T1.3 Añadir las propiedades `ChatAgentMode`, `ServerTools`, `McpProxy` y `McpProxyAllowPrivateUrls`, con doc-comment al estilo de `CacheTypeK` (solo servidores lanzados por la app) — `LlamaApp.LlamaCpp/LlamaManager.cs`
- [x] T1.4 Añadir al final del record `bool ChatAgentMode = false, string? ServerTools = null, bool McpProxy = false, bool McpProxyAllowPrivateUrls = false` — `LlamaApp.LlamaCpp/LlamaManager.cs` (`LlamaManager.LaunchSettings`)
- [x] T1.5 Normalizar `ServerTools` con `NormalizeServerTools` — `LlamaApp.LlamaCpp/LlamaManager.cs` (`LlamaManager.ApplyLaunchSettings`, bloque `next = next with`)
- [x] T1.6 Comparar los cuatro campos nuevos — `LlamaApp.LlamaCpp/LlamaManager.cs` (`LlamaManager.LaunchDiffers`)
- [x] T1.7 Incluir los cuatro campos en el snapshot — `LlamaApp.LlamaCpp/LlamaManager.cs` (`LlamaManager.CurrentLaunchSettings`)
- [x] T1.8 Copiar los cuatro valores a las propiedades — `LlamaApp.LlamaCpp/LlamaManager.cs` (`LlamaManager.ApplyLaunchSettings`)
- [x] T1.9 Añadir los parámetros opcionales equivalentes tras `modelsDir` y emitir los flags antes de `--models-preset` — `LlamaApp.LlamaCpp/LlamaManager.cs` (`LlamaManager.BuildServeArguments`):
  - Con el modo apagado no se emite nada.
  - Con el modo encendido, `--ui-agent`.
  - `--tools <csv normalizado>` si la lista no queda vacía.
  - `--ui-mcp-proxy` si está activo.
  - `--ui-mcp-proxy-allow-private-urls` solo junto con el proxy.
  - Comentario: nunca `--agent` ni `--allow-unauthenticated-tools`.
- [x] T1.10 Pasar los cuatro valores — `LlamaApp.LlamaCpp/LlamaManager.cs` (`LlamaManager.StartServerCoreAsync`, llamada a `BuildServeArguments`)
- [x] T1.11 Añadir los flags a la línea del log `starting llama server:` — `LlamaApp.LlamaCpp/LlamaManager.cs` (`LlamaManager.StartServerCoreAsync`)
- [x] T1.12 Test: por defecto no se emite `--ui-agent`, `--tools`, `--ui-mcp-proxy*`, `--agent` ni `--allow-unauthenticated-tools` — `LlamaApp.LlamaCpp.Tests/LlamaManagerArgumentsTests.cs`
- [x] T1.13 Test: con el modo apagado, herramientas y proxy se ignoran — `LlamaApp.LlamaCpp.Tests/LlamaManagerArgumentsTests.cs`
- [x] T1.14 Test: el modo encendido emite `--ui-agent` antes de `--models-preset` — `LlamaApp.LlamaCpp.Tests/LlamaManagerArgumentsTests.cs`
- [x] T1.15 Test: `--tools` lleva el CSV normalizado y nunca `all` — `LlamaApp.LlamaCpp.Tests/LlamaManagerArgumentsTests.cs`
- [x] T1.16 Test: `--ui-mcp-proxy-allow-private-urls` solo aparece con `--ui-mcp-proxy` — `LlamaApp.LlamaCpp.Tests/LlamaManagerArgumentsTests.cs`
- [x] T1.17 Test: los argumentos personalizados siguen al final con todo activo — `LlamaApp.LlamaCpp.Tests/LlamaManagerArgumentsTests.cs`
- [x] T1.18 Test (`[Theory]`): `NormalizeServerTools` con nulo/vacío, nombres desconocidos, espacios, duplicados, desorden y `all` → CSV canónico — `LlamaApp.LlamaCpp.Tests/LlamaManagerArgumentsTests.cs`
- [x] T1.19 Test: cada campo nuevo hace verdadero `LaunchDiffers` y deja falso `EndpointDiffers` — `LlamaApp.LlamaCpp.Tests/LlamaManagerLaunchSettingsTests.cs`
- [x] T1.20 Test: dos CSV equivalentes en otro orden no cuentan como cambio tras `ApplyLaunchSettings` — `LlamaApp.LlamaCpp.Tests/LlamaManagerLaunchSettingsTests.cs`
Verificar: `dotnet test LlamaApp.LlamaCpp.Tests/LlamaApp.LlamaCpp.Tests.csproj -c Release --filter "FullyQualifiedName~LlamaManagerArgumentsTests|FullyQualifiedName~LlamaManagerLaunchSettingsTests"`
Commit: `feat(runtime): launch the server with chat agent mode, server tools and MCP proxy flags`

### T2 — Guardar las opciones en Settings (llama-dev)
Depende de: — · Paralela con: T1
Objetivo: cuatro ajustes persistidos, desactivados por defecto (`Settings` ya está en `SettingsJsonContext` y `List<string>` ya se serializa en `ModelFolders`).
- [x] T2.1 Añadir `public bool EnableChatAgentMode { get; set; } = false;` con doc-comment *why* — `Settings.cs`
- [x] T2.2 Añadir `public List<string> ChatServerTools { get; set; } = [];` con un doc-comment: se filtra al lanzar y la lista se reemplaza al guardar, no se modifica — `Settings.cs`
- [x] T2.3 Añadir `public bool EnableMcpProxy { get; set; } = false;` — `Settings.cs`
- [x] T2.4 Añadir `public bool McpProxyAllowPrivateUrls { get; set; } = false;` — `Settings.cs`
- [x] T2.5 Test: los cuatro valores por defecto (false y lista vacía) — `LlamaApp.Tests/SettingsChatAgentTests.cs`
- [x] T2.6 Test: un JSON antiguo sin las propiedades da los valores por defecto — `LlamaApp.Tests/SettingsChatAgentTests.cs`
- [x] T2.7 Test: round-trip JSON con todo activo y dos herramientas — `LlamaApp.Tests/SettingsChatAgentTests.cs`
Verificar: `dotnet test LlamaApp.Tests/LlamaApp.Tests.csproj -c Release --filter "FullyQualifiedName~SettingsChatAgentTests"`
Commit: `feat(settings): persist chat agent mode, server tools and MCP proxy preferences`

### T3 — Lógica pura de la tarjeta (llama-dev)
Depende de: T1 · Paralela con: T2
Objetivo: los textos, la habilitación de los controles y los avisos, probados sin WinUI.
- [x] T3.1 Crear la clase estática con `ToolLabels` (en el orden real de `LlamaManager.SupportedServerTools`, el de `llama serve --help`: read_file, file_glob_search, grep_search, exec_shell_command, write_file, edit_file, get_info), un diccionario ordenado de id de herramienta → etiqueta en español aprobada en la pregunta 5 — `Views/ChatAgentSettingsPresentation.cs` (`ChatAgentSettingsPresentation.ToolLabels`)
- [x] T3.2 Añadir `ToolsAndProxyEnabled(bool agentMode)` — `Views/ChatAgentSettingsPresentation.cs`
- [x] T3.3 Añadir `PrivateUrlsEnabled(bool agentMode, bool proxy)` — `Views/ChatAgentSettingsPresentation.cs`
- [x] T3.4 Añadir `Warning(bool agentMode, IReadOnlyCollection<string> tools, bool proxy, bool privateUrls)`, que devuelve `string?` y concatena los avisos de la pregunta 5 (null si no aplica ninguno) — `Views/ChatAgentSettingsPresentation.cs`
- [x] T3.5 Test: las claves de `ToolLabels` coinciden, en el mismo orden, con `LlamaManager.SupportedServerTools`, y ninguna etiqueta está vacía — `LlamaApp.Tests/ChatAgentSettingsPresentationTests.cs`
- [x] T3.6 Test: la habilitación de los controles en función de la casilla principal y del proxy — `LlamaApp.Tests/ChatAgentSettingsPresentationTests.cs`
- [x] T3.7 Test: `Warning` es null con todo apagado o solo con el modo agente activo — `LlamaApp.Tests/ChatAgentSettingsPresentationTests.cs`
- [x] T3.8 Test: `Warning` incluye el aviso de herramientas peligrosas con `write_file`, `edit_file` o `exec_shell_command` — `LlamaApp.Tests/ChatAgentSettingsPresentationTests.cs`
- [x] T3.9 Test: `Warning` incluye el aviso de direcciones privadas solo si el proxy está activo — `LlamaApp.Tests/ChatAgentSettingsPresentationTests.cs`
- [x] T3.10 Test: `Warning` incluye el aviso de CORS con cualquier herramienta o con el proxy — `LlamaApp.Tests/ChatAgentSettingsPresentationTests.cs`
Verificar: `dotnet test LlamaApp.Tests/LlamaApp.Tests.csproj -c Release --filter "FullyQualifiedName~ChatAgentSettingsPresentationTests"`
Commit: `feat(settings): add presentation logic for the chat agent mode card`

### T4 — Conectar la tarjeta y el arranque (llama-dev)
Depende de: T1, T2, T3 · Paralela con: —
Objetivo: el usuario configura el modo agente en Configuración > Llama y el servidor de la app se reinicia con los flags.
- [x] T4.1 Pasar `EnableChatAgentMode`, `string.Join(",", ChatServerTools ?? [])` (un settings.json editado a mano puede traer `null`), `EnableMcpProxy` y `McpProxyAllowPrivateUrls` — `App.xaml.cs` (`App.BuildLaunchSettings`)
- [x] T4.2 Añadir una `RowDefinition` «Chat agent mode» tras «Key/Value cache» — `SettingsWindow.xaml` (página Llama)
- [x] T4.3 Renumerar a `Grid.Row` 5/6/7 las tarjetas «Custom serve arguments», «Model overrides» e «Installation folder» — `SettingsWindow.xaml`
- [x] T4.4 Añadir en `Grid.Row="4"` (`Grid.ColumnSpan="2"`) la tarjeta con título, descripción y `CheckBox x:Name="ChatAgentModeBox"` (`Click="ChatAgentOption_Click"`) — `SettingsWindow.xaml`
- [x] T4.5 Añadir dentro de la tarjeta `StackPanel x:Name="ServerToolsPanel"` con un encabezado «Herramientas del servidor (experimental)». Las casillas se generan desde el código — `SettingsWindow.xaml`
- [x] T4.6 Añadir `CheckBox x:Name="McpProxyBox"` y `CheckBox x:Name="McpProxyPrivateUrlsBox"`, ambos con `Click="ChatAgentOption_Click"` — `SettingsWindow.xaml`
- [x] T4.7 Añadir `TextBlock x:Name="ChatAgentWarningText"` (mismo estilo que `CustomArgsErrorText`, colapsado por defecto) — `SettingsWindow.xaml`
- [x] T4.8 Generar una casilla por cada entrada de `ChatAgentSettingsPresentation.ToolLabels` (`Tag` = id, `Click="ChatAgentOption_Click"`) dentro de `ServerToolsPanel` — `SettingsWindow.xaml.cs` (constructor o inicialización de la ventana)
- [x] T4.9 Escribir `UpdateChatAgentPanel()`, que aplica `ToolsAndProxyEnabled`, `PrivateUrlsEnabled` y `Warning` a los controles — `SettingsWindow.xaml.cs`
- [x] T4.10 Escribir `ChatAgentOption_Click`, que llama a `UpdateChatAgentPanel()` — `SettingsWindow.xaml.cs`
- [x] T4.11 Cargar los cuatro valores en las casillas y llamar a `UpdateChatAgentPanel()` — `SettingsWindow.xaml.cs` (bloque de carga junto a `CustomArgsBox.Text`)
- [x] T4.12 Guardar los cuatro valores — `SettingsWindow.xaml.cs` (bloque de guardado junto a `s.CacheTypeK`):
  - `ChatServerTools` se asigna como lista nueva con los `Tag` marcados.
  - Comentario «launch flags, applied via the post-save restart».
Verificar:
- `dotnet test LlamaApp.Tests/LlamaApp.Tests.csproj -c Release` (compila la app).
- Manual:
  - Con la casilla principal apagada, el panel está deshabilitado.
  - Al marcar `exec_shell_command` aparece el aviso.
  - Al guardar llega el toast «Servidor llama reiniciado» y el log muestra los flags.
  - Verificar `/props` con `curl http://127.0.0.1:9931/props`:
    - Solo el modo agente: `"ui_agent":true`.
    - Con el proxy: `"cors_proxy_enabled":true`.
  - Al recargar el chat (Alt+Espacio) aparecen las pestañas Herramientas y Agentes, y las herramientas marcadas salen en Herramientas.
Commit: `feat(settings): add the chat agent mode card with server tools and MCP proxy options`

### T5 — Verificar y entregar (Claude)
Depende de: T4 · Paralela con: —
- [x] T5.1 Ejecutar `dotnet test LlamaApp.LlamaCpp.Tests/LlamaApp.LlamaCpp.Tests.csproj -c Release` sin fallos nuevos
- [x] T5.2 Ejecutar `dotnet test LlamaApp.Tests/LlamaApp.Tests.csproj -c Release` sin fallos nuevos
- [x] T5.3 Compilar `-r win-x64 -p:Platform=x64` y `-r win-arm64 -p:Platform=ARM64`
- [x] T5.4 Comprobar a mano que, en modo router, una herramienta del servidor (`read_file`) funciona desde el chat y pide confirmación (comprobado por el usuario en la app el 2026-12-15)
- [x] T5.5 Comprobar a mano que `--ui-agent` junto con `--tools` arranca sin error (comprobado por el usuario en la app el 2026-12-15)
- [x] T5.6 Revisar con `llama-reviewer` y abrir la PR en `devlitus/Llama-Windows` (con la aprobación del usuario)

## Riesgos
- **Seguridad de las herramientas del servidor:**
  - `exec_shell_command`, `write_file` y `edit_file` corren en el host con los permisos del usuario. No se usa `--tools-runtime`.
  - El directorio de trabajo del servidor es la carpeta del binario (`psi.WorkingDirectory`); la web UI resuelve la «home» con `file_glob_search path:~`.
  - Mitigaciones: todo apagado por defecto, lista explícita en lugar de `all` y aviso en la interfaz. La confirmación por herramienta de la web UI no depende de nosotros.
- **Red:** con una dirección de escucha no local la API key es obligatoria (`ServerAuth`), y la app nunca emite `--allow-unauthenticated-tools`. Pero un cliente de la LAN con la clave puede invocar las herramientas, y con direcciones privadas activadas puede usar el proxy para llegar a la red local.
- **CORS:** `--tools` y `--ui-mcp-proxy` limitan `--cors-origins` al mismo origen. El chat (mismo origen) y el cliente HTTP de la app no se ven afectados; un cliente web de otro origen deja de funcionar. Si el usuario lo necesita, un `--cors-origins` en los argumentos personalizados gana porque va al final.
- **Modo router (sin verificar):** no se ha comprobado que `--tools` y `/tools` funcionen en modo router con modelos en procesos hijo. De ahí T5.4.
- **`/props` en caché del chat:** la web UI lee `ui_agent` y `cors_proxy_enabled` al cargar. Un overlay abierto puede necesitar recargarse tras el reinicio.
- **Servidor externo o adoptado:** `RestartServerAsync` no lo reinicia y los ajustes no tienen efecto hasta que el usuario lo relance con los flags.
- **Argumentos personalizados:** `--ui-agent` no tiene forma negativa, y un `--agent` o `--tools` en los argumentos personalizados gana al interruptor (ver la pregunta 7).
- **Subidas del runtime:** la lista de herramientas y los nombres de los flags pueden cambiar. Si se renombra un flag, el servidor lo rechaza y el motivo sale en el punto de estado. Hay que repasar `SupportedServerTools` al subir `LlamaVersion.LLAMA_VERSION`.
- **Paridad con Mac:** no hay ajuste equivalente referenciado; es una diferencia nueva.

## Pendientes

Hallazgos no bloqueantes de la revisión de T1:
- `LaunchDiffers` cuenta como cambio `ServerTools`/`McpProxy`/`McpProxyAllowPrivateUrls` aunque `ChatAgentMode` esté apagado (reinicio innecesario, solo editando settings.json a mano). Arreglo opcional: compararlos solo si el modo agente está activo en alguno de los dos snapshots.
- Falta un test directo de `LaunchDiffers` con dos CSV equivalentes en otro orden (el actual pasaría también sin normalizar).
- `EquivalentToolLists_InAnotherOrder_AreNotAChange` llama a `Reset()` al final sin `try/finally`.

Hallazgos no bloqueantes de la revisión de T3:
- `ChatAgentSettingsPresentation.Warning` muestra el aviso de CORS con `tools.Count > 0` sobre la lista sin filtrar; con ids desconocidos (settings.json editado a mano) avisaría sin que se emita `--tools`. T4 debe pasarle solo los `Tag` marcados.
- `ToolLabels` se construye con `ToDictionary`; el orden de iteración de `Dictionary` no está garantizado (el test lo fija). Opción estricta: `OrderedDictionary<,>`.

Fuera del alcance (revisión de T4):
- `SettingsWindow.Save_Click` modifica `Settings.Current` antes de las validaciones que pueden salir con `return` (cancelar el aviso de exposición a la red, error en argumentos personalizados). Los cambios quedan en memoria sin guardar y el siguiente `BuildLaunchSettings` o `Settings.Save()` los aplica. Ya pasaba con `CacheTypeK`, `IdleUnloadSeconds`, etc. Arreglo: validar antes de asignar, o trabajar sobre una copia.
