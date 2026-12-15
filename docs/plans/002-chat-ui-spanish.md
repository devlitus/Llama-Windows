# Traducción al español del panel de ajustes del chat

- **Tipo:** feat(ui)
- **Estado:** terminado
- **Rama:** `feat/002-chat-ui-spanish`

## Contexto

El chat (`Views/OverlayWindow.xaml.cs`) muestra en un `WebView2` (`ModelWebUi`) la web UI de llama.cpp. Esa web UI no tiene i18n: los textos están escritos en inglés en el bundle (`<html lang="en">`) y no existe ninguna opción de idioma. Por decisión del usuario solo se traduce la página **Settings**: título, pestañas, etiquetas, textos de ayuda, placeholders y botones o diálogos de confirmación. Nada más de la web UI se traduce ("New chat" y "Ask anything..." siguen en inglés), y no se toca el idioma del WebView2.

Se analizó el bundle del runtime `b12970` (`BhIcIoID.js`, servido por `llama serve`). Esto es lo que condiciona el diseño:
- **No es un diálogo, es una ruta** (`Eb.SETTINGS = "/settings"`, nodo `7.*.js`). Su raíz es un `<div>` con la clase `[--settings-tabs-top:…]`, que contiene el `<h1>Settings</h1>` y las 8 pestañas. Los mensajes del chat no están en el DOM en esa ruta. La barra lateral (títulos de conversación) sí está, pero **fuera** de esa raíz.
- **Los textos salen de una tabla declarativa** (`mS`): 8 secciones y 94 `label` + 87 `help` + 4 `placeholder`, más las constantes `nC` (página y diálogo de restablecer), `ty` (pestaña Tools) y las de Import/Export. En total, unas 215 cadenas.
- **Forma en el DOM:**
  - Las etiquetas son nodos de texto `"${label} "`, con un espacio final.
  - La ayuda va en línea, en un `<p>` debajo de cada opción. No hay popovers.
  - La ayuda de "API Key" se inserta como HTML: `…using <code> --api-key </code> option…` queda partida en dos nodos de texto.
  - Los placeholders son atributos.
  - Las opciones de los `select` (Theme: System/Light/Dark), el diálogo "Reset Settings to Default"/"Delete All" y los tooltips de restablecer cada campo ("Reset {label} to default") se renderizan en portales fuera de la raíz: `[data-slot="select-content"]`, `[data-slot="alert-dialog-content"]`, `[data-slot="tooltip-content"]`.

Diseño: un script, inyectado con `AddScriptToExecuteOnDocumentCreatedAsync`, que solo actúa si existe la raíz de la página de ajustes. Recorre esa raíz y esos portales y sustituye texto por coincidencia exacta (tras recortar espacios) con un diccionario cerrado. La lógica va en una clase pura de `Views/`, con tests en `LlamaApp.Tests`.

Del Mac no hay código en este repo para comparar. Por lo que dicen los comentarios, muestra la web UI sin traducir.

## Preguntas abiertas

1. ~~**Diálogo "Manage MCP servers"**~~: decidido (2026-12-15), se queda en inglés; solo se traduce el botón que lo abre.
2. **Criterio para los nombres técnicos**: aprobado (2026-12-15) junto con el anexo.
   - Si la etiqueta es una palabra, se traduce y se añade entre paréntesis la clave real de la API: «Temperatura (temperature)», «Penalización por repetición (repeat_penalty)».
   - Si la etiqueta ya es el nombre del parámetro, se deja igual: Top K, Top P, Min P, Typical P.
   - Los textos de ayuda se traducen siempre.
   - No se traducen los términos que se entienden igual en inglés: API Key, MCP, Markdown, JSON, CSS, KV, LLM, prompt.
   - Los nombres de elementos de la web UI que quedan en inglés (Models, Discover Models, el botón "Continue") se citan en inglés para que el usuario los reconozca.

## Tareas

### T1 — Generar el script de traducción de Settings como clase pura (llama-dev)
Depende de: — · Paralela con: —
Objetivo: un script, probado con tests, que traduce solo la página Settings y sus portales, con un diccionario cerrado y aprobado.
- [x] T1.1 Que el usuario apruebe el anexo (inglés → español) y el criterio de la pregunta 2 (coordinador)
- [x] T1.2 Registrar `Dictionary<string, string>` en el contexto JSON — `Views/ViewsJsonContext.cs` (`ViewsJsonContext`)
- [x] T1.3 Crear la clase con el diccionario aprobado y un comentario que diga que el inventario es de la web UI `b12970` y que hay que repasarlo al subir `LlamaVersion.LLAMA_VERSION` — `Views/WebUiSettingsTranslation.cs` (`WebUiSettingsTranslation.Strings`)
- [x] T1.4 Añadir las plantillas con un argumento: `Reset {0} to default` → `Restablecer {0}`, `{0} tools` → `Herramientas de {0}`, `Default ({0})` → `Predeterminado ({0})`. El argumento también se traduce si está en `Strings` — `Views/WebUiSettingsTranslation.cs` (`WebUiSettingsTranslation.Templates`)
- [x] T1.5 Escribir `BuildScript()` — `Views/WebUiSettingsTranslation.cs` (`WebUiSettingsTranslation.BuildScript`):
  - Incrusta `Strings` y `Templates` serializados con `ViewsJsonContext`, sin reflexión.
  - Tras `DOMContentLoaded`, instala un `MutationObserver` sobre `documentElement` (`childList`, `subtree`, `characterData`, `attributeFilter: placeholder/title/aria-label`), agrupando los cambios en un solo pase con `requestAnimationFrame`.
  - En cada pase, si no existe `div[class*="--settings-tabs-top"]` no hace nada. Si existe, recorre esa raíz y los portales `[data-slot="select-content"]`, `[data-slot="alert-dialog-content"]` y `[data-slot="tooltip-content"]`.
  - Sustituye los nodos de texto y esos atributos cuyo texto recortado coincide, conservando los espacios de los extremos.
  - Ignora `textarea`, `input` (su valor), `[contenteditable]`, `code` y `pre`.
- [x] T1.6 Test: `BuildScript()` incrusta el diccionario como JSON válido y escapado (comillas, `</script>`, saltos de línea) — `LlamaApp.Tests/WebUiSettingsTranslationTests.cs`
- [x] T1.7 Test: el script solo actúa bajo la raíz `--settings-tabs-top` y los tres portales, y excluye `textarea`/`contenteditable`/`code` — `LlamaApp.Tests/WebUiSettingsTranslationTests.cs`
- [x] T1.8 Test: `Strings` no contiene textos fuera de alcance (`OverlayPromptInjection.ComposerPlaceholder`, "New chat") y ninguna traducción está vacía ni es igual a su clave — `LlamaApp.Tests/WebUiSettingsTranslationTests.cs`
- [x] T1.9 Test: cada plantilla de `Templates` tiene exactamente un `{0}` en el texto de origen y en el de destino — `LlamaApp.Tests/WebUiSettingsTranslationTests.cs`
Verificar: `dotnet test LlamaApp.Tests/LlamaApp.Tests.csproj -c Release --filter "FullyQualifiedName~WebUiSettingsTranslationTests"`
Commit: `feat(ui): add a Spanish translation script for the chat WebUI settings page`

### T2 — Inyectar el script en el WebView2 del chat (llama-dev)
Depende de: T1 · Paralela con: —
Objetivo: que la página Settings del chat se vea en español desde la primera carga, sin afectar al resto del chat.
- [x] T2.1 Llamar a `await core.AddScriptToExecuteOnDocumentCreatedAsync(WebUiSettingsTranslation.BuildScript())` antes de la primera navegación. Va en su propio `try/catch` con `Common.Log.Warn`, para que un fallo de la traducción nunca impida mostrar el chat — `Views/OverlayWindow.xaml.cs` (`OverlayWindow.ConfigureWebViewThenNavigateAsync`)
- [x] T2.2 Añadir un comentario que explique el *porqué*: la web UI de llama.cpp no tiene i18n, solo se traduce Settings por decisión del usuario y la traducción falla sin romper nada si cambia el DOM — `Views/OverlayWindow.xaml.cs` (`OverlayWindow.ConfigureWebViewThenNavigateAsync`)
Verificar:
- `dotnet test LlamaApp.Tests/LlamaApp.Tests.csproj -c Release` (compila la app).
- Manual, con Alt+Espacio:
  - Abrir Settings y recorrer las 8 pestañas: etiquetas, ayudas y placeholders en español. La ayuda de API Key queda «Indica la API key si usas la opción `--api-key` del servidor.»
  - Abrir el desplegable Theme: Sistema/Claro/Oscuro.
  - El tooltip de restablecer un campo y el diálogo "Restablecer los ajustes" están en español.
  - La barra lateral, "New chat", el placeholder "Ask anything..." y los mensajes del chat siguen en inglés y sin cambios.
  - Compartir texto e imagen sigue llegando al cuadro de texto, y este recibe el foco al abrir.
  - Con `RequireServerApiKey` activo, el chat sigue autenticando.
Commit: `feat(ui): translate the chat WebUI settings page to Spanish`

### T4 — Traducir también el diálogo de Settings (llama-dev)
Depende de: T2 · Paralela con: —
Objetivo: que los ajustes se traduzcan en la ventana que se abre con el botón Settings de la barra lateral, que es la que ve el usuario.
Contexto: la prueba manual del usuario (2026-12-15) mostró Settings en inglés. En escritorio, el botón Settings no navega a `/settings`: abre un diálogo (`c7e` en el bundle `b12970`, `[data-slot="dialog-content"]` con el título `<span>Settings</span>`) que contiene el mismo contenido (`L5`) sin la raíz `--settings-tabs-top`. El script solo buscaba esa raíz.
- [x] T4.1 Detectar también el diálogo de Settings como raíz, sin incluir otros diálogos (en particular "Manage MCP servers", que se queda en inglés) — `Views/WebUiSettingsTranslation.cs` (`WebUiSettingsTranslation.BuildScript`)
- [x] T4.2 Test del nuevo selector de raíz — `LlamaApp.Tests/WebUiSettingsTranslationTests.cs`
- [x] T4.3 Comprobar el script contra el DOM real de la web UI servida en `http://127.0.0.1:9931/` (diálogo abierto), no solo leyendo el bundle  (comprobado por el usuario en la app el 2026-12-15: Settings en español)
Verificar: `dotnet test LlamaApp.Tests/LlamaApp.Tests.csproj -c Release`. Manual: Alt+Espacio → botón Settings de la barra lateral → pestañas y opciones en español.
Commit: `fix(ui): translate the chat WebUI settings dialog, not only the /settings page`

### T3 — Verificar y entregar (Claude)
Depende de: T2 · Paralela con: —
- [x] T3.1 Ejecutar `dotnet test LlamaApp.LlamaCpp.Tests/LlamaApp.LlamaCpp.Tests.csproj -c Release` y `dotnet test LlamaApp.Tests/LlamaApp.Tests.csproj -c Release` sin fallos nuevos
- [x] T3.2 Compilar `-r win-x64 -p:Platform=x64` y `-r win-arm64 -p:Platform=ARM64`
- [x] T3.3 Revisar con `llama-reviewer` y abrir la PR en `devlitus/Llama-Windows` (con la aprobación del usuario)

## Riesgos

- **Subidas del runtime:** con un nuevo `LLAMA_VERSION`, llama.cpp puede renombrar textos o la clase raíz `--settings-tabs-top`. Si pasa, la traducción falla sin dar error: vuelve a aparecer el inglés y no se rompe nada. Ningún test lo detecta, así que hay que repasar el inventario en cada subida del pin (el comentario de T1.3).
- **Portales globales:** mientras Settings está abierta, un tooltip de la barra lateral cuyo texto esté en el diccionario también se traduce (p. ej. "Settings" → "Ajustes"). Es aceptable y solo ocurre en esa ruta.
- **Coste durante el chat:** el observador se dispara con cada token que llega mientras se genera una respuesta. El pase agrupado con `requestAnimationFrame` y la salida inmediata si no existe la raíz de ajustes lo mantienen barato.
- **Svelte vuelve a escribir los nodos** cuando cambia un valor. El observador vuelve a traducirlos (`characterData`). Como las traducciones no son claves del diccionario, no hay bucles.
- **Paridad con Mac:** traducir Settings es una diferencia frente a la app de Mac.
- **Privacidad:** sin cambios. El script es local y no hace peticiones.

## Anexo — Textos propuestos (inglés → español), web UI `b12970`

No se incluyen las ayudas de los campos internos (`standaloneField:!1`), que no se muestran en pantalla (p. ej. "Counterpart of the conversation title radio…"). Se omiten los textos que quedan iguales (General, App, API Key, Top K, Top P, Min P, Typical P).

### Página y diálogos
| Inglés | Español |
|---|---|
| Settings | Ajustes |
| How the app looks, chats and talks to the server. | Cómo se ve la app, cómo chatea y cómo se comunica con el servidor. |
| Display | Visualización |
| Voice | Voz |
| Tools | Herramientas |
| Agentic | Agentes |
| Import/Export | Importar/Exportar |
| Sampling & Penalties | Muestreo y penalizaciones |
| Developer | Desarrollador |
| Appearance | Apariencia |
| Cancel | Cancelar |
| Custom JSON is not valid JSON, so it was not saved | El JSON personalizado no es válido y no se ha guardado |
| MCP servers | Servidores MCP |
| Manage MCP servers | Gestionar servidores MCP |
| Reload app | Recargar la app |
| Reset settings to default | Restablecer los ajustes predeterminados |
| Reset Settings to Default | Restablecer los ajustes |
| Reset to Default | Restablecer |
| All settings go back to their default values: the server's /props values where it has them. Your conversations are kept. | Todos los ajustes vuelven a sus valores predeterminados (los de /props del servidor cuando los tiene). Tus conversaciones se conservan. |
| Settings reset to their defaults | Ajustes restablecidos |
| Settings are saved in this browser. | Los ajustes se guardan en este navegador. |
| Show system message in conversations | Mostrar el mensaje de sistema en las conversaciones |
| Tool | Herramienta |
| Reset {0} to default *(plantilla)* | Restablecer {0} |

### General
| Inglés | Español |
|---|---|
| Theme | Tema |
| Choose the color theme for the interface. You can choose between System (follows your device settings), Light, or Dark. | Elige el tema de color de la interfaz: Sistema (sigue la configuración del dispositivo), Claro u Oscuro. |
| System / Light / Dark | Sistema / Claro / Oscuro |
| Set the API Key if you are using *(fragmento)* | Indica la API key si usas la opción |
| option for the server. *(fragmento)* | del servidor. |
| System Message | Mensaje de sistema |
| The starting message that defines how model should behave. | El mensaje inicial que define cómo debe comportarse el modelo. |
| You are a helpful assistant. Answer briefly and ask when something is unclear. *(placeholder)* | Eres un asistente útil. Responde de forma breve y pregunta cuando algo no esté claro. |
| Show system message | Mostrar el mensaje de sistema |
| Display the system message at the top of each conversation. | Muestra el mensaje de sistema al principio de cada conversación. |
| Paste long text to file length | Longitud para pegar texto largo como archivo |
| On pasting long text, it will be converted to a file. You can control the file length by setting the value of this parameter. Value 0 means disable. | Al pegar un texto largo se convierte en un archivo. Este valor fija a partir de qué longitud. 0 lo desactiva. |
| Send message on Enter | Enviar el mensaje con Intro |
| Use Enter to send messages, and Shift + Enter or Ctrl/Cmd + Enter for new lines. When disabled, and always on a touch screen, Enter adds a line and Ctrl/Cmd + Enter sends. | Intro envía el mensaje; Mayús + Intro o Ctrl/Cmd + Intro añaden una línea. Si se desactiva (y siempre en pantallas táctiles), Intro añade una línea y Ctrl/Cmd + Intro envía. |
| Live markdown preview in the message input | Vista previa de Markdown al escribir |
| Render the markdown in the message input as you write it: every line but the one you are on shows as it will look in the conversation. When disabled, the input shows the plain markdown text. | Muestra el Markdown del cuadro de mensaje formateado mientras escribes: todas las líneas menos la actual se ven como quedarán en la conversación. Si se desactiva, se ve el Markdown sin formato. |
| Show microphone on empty input | Mostrar el micrófono con el mensaje vacío |
| Show the microphone beside the send button while the message is empty, whenever voice input is available (see Voice). | Muestra el micrófono junto al botón de enviar mientras el mensaje está vacío, si hay entrada de voz (ver Voz). |
| Enable "Continue" button | Activar el botón "Continue" |
| Enable "Continue" button for assistant messages, including reasoning models. | Muestra el botón "Continue" (continuar) en los mensajes del asistente, también con modelos de razonamiento. |
| Show Models | Mostrar Models |
| Show Models in the sidebar and "Manage models" in the model selector, to see, load and configure the models on the server. | Muestra Models en la barra lateral y "Manage models" en el selector de modelos, para ver, cargar y configurar los modelos del servidor. |
| Enable Discover Models | Activar Discover Models |
| Show Discover Models on the Models page, to browse and download HuggingFace GGUF models. Turns Models and the Hugging Face Hub API on while it is enabled. Only available in router mode. | Muestra Discover Models en la página Models para explorar y descargar modelos GGUF de Hugging Face. Mientras está activo, activa también Models y la API de Hugging Face Hub. Solo en modo router. |
| Use the Hugging Face Hub API | Usar la API de Hugging Face Hub |
| Fetch model display data (avatars, context length, chat template) and everything in the Discover Models view from the Hugging Face Hub API. Locked on while Discover Models is enabled; can be turned on alone for just the display data. | Obtiene de la API de Hugging Face Hub los datos que se muestran de cada modelo (avatar, longitud de contexto, plantilla de chat) y todo lo de Discover Models. No se puede desactivar mientras Discover Models esté activo; se puede activar solo para esos datos. |
| Conversation title | Título de la conversación |
| Choose how conversation titles are generated. The first non-empty line uses a fast deterministic rule; the LLM option uses a model-generated title from the first message exchange. | Elige cómo se generan los títulos: la primera línea no vacía usa una regla rápida y fija; la opción LLM pide al modelo un título a partir del primer intercambio. |
| Use first non-empty line for the conversation title | Usar la primera línea no vacía como título |
| Generate title with LLM | Generar el título con el LLM |
| LLM title generation prompt | Prompt para generar el título |
| Optional template for the title generation prompt. Use {{USER}} for the user message and {{ASSISTANT}} for the assistant message. | Plantilla opcional del prompt que genera el título. Usa {{USER}} para el mensaje del usuario y {{ASSISTANT}} para el del asistente. |
| Compaction prompt | Prompt de compactación |
| Optional override for the instruction sent to the model when compacting a conversation. | Sustituye, si quieres, la instrucción que se envía al modelo al compactar una conversación. |
| Compaction preserved steps | Pasos conservados al compactar |
| Last steps a compaction keeps as written after the summary: a user message, or an assistant message with its tool results. | Últimos pasos que la compactación conserva tal cual tras el resumen: un mensaje del usuario, o uno del asistente con los resultados de sus herramientas. |
| Copy text attachments as plain text | Copiar los adjuntos de texto como texto plano |
| When copying a message with text attachments, combine them into a single plain text string instead of a special format that can be pasted back as attachments. | Al copiar un mensaje con adjuntos de texto, los une en un solo texto plano en lugar de un formato especial que se puede volver a pegar como adjuntos. |
| Parse PDF as image | Procesar los PDF como imagen |
| Parse PDF as image instead of text. Automatically falls back to text processing for non-vision models. | Procesa los PDF como imágenes en lugar de texto. Con modelos sin visión se usa texto automáticamente. |
| PDF image DPI | PPP de la imagen del PDF |
| Pixels per inch each PDF page renders as when it is parsed as images. 108 is the default; 216 is a good fit for dense tables. | Píxeles por pulgada de cada página del PDF al procesarla como imagen. 108 es el valor predeterminado; 216 va bien para tablas densas. |
| Maximum image resolution (megapixels) | Resolución máxima de imagen (megapíxeles) |
| Images larger than this will be resized before sending to server. Set to 0 to disable. | Las imágenes más grandes se reducen antes de enviarlas al servidor. 0 lo desactiva. |

### Display
| Inglés | Español |
|---|---|
| Show message generation statistics | Mostrar estadísticas de generación |
| Display generation statistics (tokens/second, token count, duration) below each assistant message. | Muestra estadísticas de generación (tokens/segundo, número de tokens, duración) bajo cada mensaje del asistente. |
| Show statistics for individual agentic turns | Mostrar estadísticas de cada turno de agente |
| Display per-turn statistics (tokens, duration) under each turn in agentic responses. Shown only when "Show message generation statistics" is enabled. | Muestra estadísticas (tokens, duración) bajo cada turno de las respuestas de agente. Solo si «Mostrar estadísticas de generación» está activo. |
| Always show message statistics | Mostrar siempre las estadísticas |
| Keep the generation statistics under every message in view. When off, they show under the latest exchange and appear on earlier messages when you point at them. Message actions always work that way. | Mantiene visibles las estadísticas bajo todos los mensajes. Si se desactiva, se ven bajo el último intercambio y en los anteriores al pasar el puntero. Las acciones de los mensajes funcionan siempre así. |
| Show thought in progress | Mostrar el razonamiento en curso |
| Expand thought process by default when generating messages. | Despliega por defecto el razonamiento mientras se genera el mensaje. |
| Show tool call in progress | Mostrar las llamadas a herramientas en curso |
| Expand tool call details while the call is being generated and executed, and collapse them again once its result is in. Mirrors "Show thought in progress". Tool calls you expand or collapse by hand keep your choice. | Despliega los detalles de la llamada mientras se genera y ejecuta, y los pliega al llegar el resultado, igual que «Mostrar el razonamiento en curso». Las llamadas que despliegues o pliegues a mano conservan tu elección. |
| Always show tool call content | Mostrar siempre el contenido de las llamadas a herramientas |
| Keep tool call details expanded after completion. Takes precedence over "Show tool call in progress", which only covers the in-flight phases. | Mantiene desplegados los detalles de la llamada al terminar. Tiene prioridad sobre «Mostrar las llamadas a herramientas en curso», que solo cubre la llamada mientras está en curso. |
| Tool call argument to show | Argumento a mostrar en las llamadas |
| A tool call's line shows this argument when the call has it, for any tool, built-in or MCP. Calls without it read as a plain sentence, e.g. "Read package.json". Settings > Tools can pick another argument for each tool. Leave it empty to always use the sentence. | La línea de cada llamada a una herramienta (integrada o MCP) muestra este argumento cuando la llamada lo tiene. Las que no lo tienen se leen como una frase, p. ej. "Read package.json". En Ajustes > Herramientas puedes elegir otro argumento por herramienta. Déjalo vacío para usar siempre la frase. |
| None *(placeholder y opción)* | Ninguno |
| Render user content as Markdown | Mostrar los mensajes del usuario como Markdown |
| Render user messages using markdown formatting in the chat. Turn this off to keep a message exactly as typed; @-mention badges show either way. | Formatea con Markdown los mensajes del usuario en el chat. Desactívalo para verlos tal como se escribieron; las menciones con @ se muestran igual. |
| Render thinking as Markdown | Mostrar el razonamiento como Markdown |
| Render the reasoning/thinking block content as formatted Markdown instead of plain text. | Formatea con Markdown el bloque de razonamiento en lugar de mostrarlo como texto plano. |
| Use full height code blocks | Bloques de código a altura completa |
| Always display code blocks at their full natural height, overriding any height limits. | Muestra siempre los bloques de código a su altura natural, sin límite de altura. |
| Disable automatic scroll | Desactivar el desplazamiento automático |
| Stop the view from following new content while messages stream, so you control the viewport position yourself. | Evita que la vista siga el contenido nuevo mientras llegan los mensajes, para que controles tú la posición. |
| Single-row chat form for short messages | Cuadro de mensaje en una fila para mensajes cortos |
| On desktop, keep a one-line message on the same row as the + button, the model selector and the send button. A second line, or a line too long for the row, brings back the two-row form. | En escritorio, un mensaje de una línea se queda en la misma fila que el botón +, el selector de modelo y el botón de enviar. Una segunda línea, o una demasiado larga, vuelve al formato de dos filas. |
| Always show sidebar on desktop | Mostrar siempre la barra lateral en escritorio |
| Always keep the sidebar visible on desktop instead of auto-hiding it. | Mantiene la barra lateral visible en escritorio en lugar de ocultarla automáticamente. |
| Conversation tabs | Pestañas de conversación |
| Show open chats as browser-style tabs above the conversation, one per open chat. When disabled, only one chat is shown at a time. | Muestra los chats abiertos como pestañas de navegador sobre la conversación, una por chat. Si se desactiva, solo se ve un chat a la vez. |
| Show raw model names | Mostrar los nombres de modelo sin procesar |
| Display full raw model identifiers (e.g. "ggml-org/GLM-4.7-Flash-GGUF:Q8_0") instead of parsed names with badges. | Muestra los identificadores completos (p. ej. "ggml-org/GLM-4.7-Flash-GGUF:Q8_0") en lugar del nombre simplificado con etiquetas. |
| Show model quantization information | Mostrar la cuantización del modelo |
| Display quantization badges (e.g. Q8_0, Q4_K_M) next to model names throughout the interface. | Muestra la cuantización (p. ej. Q8_0, Q4_K_M) junto a los nombres de modelo en toda la interfaz. |
| Show model tags | Mostrar las etiquetas del modelo |
| Display model tags (e.g. "vision", "reasoning") next to model names throughout the interface. | Muestra las etiquetas del modelo (p. ej. "vision", "reasoning") junto a su nombre en toda la interfaz. |
| Show model modalities & capabilities in models selector | Mostrar modalidades y capacidades en el selector de modelos |
| Show the modality and capability icons (vision, audio, reasoning, tools) on the models selector rows. | Muestra los iconos de modalidad y capacidad (visión, audio, razonamiento, herramientas) en las filas del selector de modelos. |
| Show organization name in model selector | Mostrar la organización en el selector de modelos |
| Display the organization name alongside model names in the model selector, in the trigger and in the model rows. | Muestra la organización junto al nombre del modelo en el selector, tanto en el botón como en las filas. |
| Show organization name on mobile | Mostrar la organización en el móvil |
| Keep the organization name on a phone too, where the model selector is narrow. Applies only while the organization name is shown. | Mantiene la organización también en el móvil, donde el selector es estrecho. Solo se aplica si se muestra la organización. |
| Show build version information | Mostrar la versión de la compilación |
| Display the current build version in the bottom-right corner of the interface. | Muestra la versión de la compilación en la esquina inferior derecha. |
| Show full path in mentions | Mostrar la ruta completa en las menciones |
| Display the full file system path inside file and folder @-mention badges instead of just the file or folder name. | Muestra la ruta completa en las menciones @ de archivos y carpetas en lugar de solo el nombre. |
| Group models by family | Agrupar los modelos por familia |
| Group models into families (e.g. "Qwen") in the model picker and the models manager. Turn it off to list every model on its own. | Agrupa los modelos por familia (p. ej. "Qwen") en el selector y en el gestor de modelos. Desactívalo para listar cada modelo por separado. |

### Voice
| Inglés | Español |
|---|---|
| Voice input | Entrada de voz |
| Automatic sends your voice to a model that understands audio, as a voice message with its transcript, and turns it into text in the message input for any other model. Always dictate turns it into text for every model, so only the text reaches the chat. | Automático envía tu voz como mensaje de voz con su transcripción a los modelos que entienden audio, y la convierte en texto en el cuadro de mensaje para los demás. Dictar siempre la convierte en texto para todos los modelos, así que al chat solo llega el texto. |
| Automatic *(opción y placeholder)* | Automático |
| Always dictate | Dictar siempre |
| Transcription model | Modelo de transcripción |
| The model that turns speech into text when the chat model has no audio input. Automatic uses a model with audio input that is already loaded, so dictating loads nothing. | El modelo que pasa la voz a texto cuando el del chat no admite audio. Automático usa un modelo con entrada de audio que ya esté cargado, así que dictar no carga nada. |
| Microphone | Micrófono |
| The microphone you record from. Automatic takes the system's default one, unless that is a Bluetooth headset's: recording from it switches the headset to its call mode, which plays music in low quality, so the built-in microphone is used instead. | El micrófono con el que grabas. Automático usa el predeterminado del sistema salvo que sea el de unos auriculares Bluetooth: grabar con él los pasa a modo llamada, que reproduce la música con baja calidad, así que en ese caso se usa el micrófono integrado. |
| Transcribe voice messages | Transcribir los mensajes de voz |
| Write down what was said in each voice message, to read under its waveform. The chat model writes it, and a model without audio input gets it in place of the audio. | Escribe lo que se dijo en cada mensaje de voz para leerlo bajo su forma de onda. Lo escribe el modelo del chat, y un modelo sin entrada de audio lo recibe en lugar del audio. |
| Collapse transcripts | Plegar las transcripciones |
| Show the transcript of a voice message folded under its waveform, to open on hover or with a tap, instead of open. | Muestra la transcripción plegada bajo la forma de onda, para abrirla al pasar el puntero o con un toque, en lugar de desplegada. |
| Boost quiet speech | Amplificar la voz baja |
| Raise quiet speech to a level the model hears well, up to eight times louder, so a quiet microphone or a voice from afar is still understood. Only speech is measured, never the silence around it, and loud speech is left as it is. | Sube la voz baja (hasta ocho veces) a un nivel que el modelo oiga bien, para que se entienda un micrófono débil o una voz lejana. Solo se mide la voz, nunca el silencio, y la voz alta se deja como está. |
| Noise suppression | Supresión de ruido |
| Let the browser filter background noise out of what the microphone records. Off, the model gets the raw signal, which speech models take well. | Deja que el navegador filtre el ruido de fondo de la grabación. Desactivado, el modelo recibe la señal sin tratar, que los modelos de voz manejan bien. |
| Echo cancellation | Cancelación de eco |
| Let the browser remove what your speakers play from the recording. It makes the system treat a recording as a call, which can lower or pause music and other sound while you record. | Deja que el navegador quite de la grabación lo que suena por los altavoces. El sistema trata entonces la grabación como una llamada, lo que puede bajar o pausar la música y otros sonidos mientras grabas. |
| Automatic gain | Ganancia automática |
| Let the browser even out how loud you sound. It fades the microphone in, so the first words of a recording can come out quiet. | Deja que el navegador iguale tu volumen. Sube el micrófono poco a poco, así que las primeras palabras pueden quedar bajas. |
| Transcription language | Idioma de transcripción |
| The language you speak, as a two-letter code such as en or de, passed to the transcription. Leave it empty to let the model tell. | El idioma que hablas, como código de dos letras (p. ej. es o en), que se pasa a la transcripción. Déjalo vacío para que lo detecte el modelo. |

### Tools
| Inglés | Español |
|---|---|
| Tool call argument to show, per tool | Argumento a mostrar, por herramienta |
| All tools | Todas las herramientas |
| Always allow | Permitir siempre |
| Always allowed | Permitida siempre |
| An always allowed tool runs without asking first. | Una herramienta permitida siempre se ejecuta sin preguntar. |
| Enabled | Activada |
| No tools available | No hay herramientas disponibles |
| Applies to this conversation. | Se aplica a esta conversación. |
| Applies to new conversations. Tool picks inside a chat only affect that chat. | Se aplica a las conversaciones nuevas. Lo que elijas dentro de un chat solo afecta a ese chat. |
| Shown argument | Argumento mostrado |
| Default | Predeterminado |
| The argument a call's line shows when the call has it. | El argumento que muestra la línea de una llamada cuando lo tiene. |
| {0} tools / Default ({0}) *(plantillas)* | Herramientas de {0} / Predeterminado ({0}) |

### Agentic
| Inglés | Español |
|---|---|
| Enable MCP | Activar MCP |
| Let chats use the tools, prompts and resources of MCP servers. While it is off, no MCP server is connected. | Permite que los chats usen las herramientas, prompts y recursos de los servidores MCP. Desactivado, no se conecta ningún servidor MCP. |
| Agentic turns | Turnos de agente |
| Maximum number of tool execution cycles before stopping (prevents infinite loops). | Número máximo de ciclos de ejecución de herramientas antes de parar (evita bucles infinitos). |
| MCP request timeout (seconds) | Tiempo de espera de MCP (segundos) |
| Timeout for individual MCP tool calls. | Tiempo máximo de cada llamada a una herramienta MCP. |
| Mention search depth | Profundidad de búsqueda de menciones |
| How many directory levels below the working directory the @-mention file search descends. Larger values surface deeply nested files but take longer on large trees. | Cuántos niveles de carpetas por debajo del directorio de trabajo recorre la búsqueda de archivos con @. Con valores más altos se encuentran archivos más anidados, pero se tarda más en árboles grandes. |

### Import/Export
| Inglés | Español |
|---|---|
| Conversations | Conversaciones |
| Pick which ones: one is saved as a JSONL file, several as a ZIP. | Elige cuáles: una se guarda como archivo JSONL; varias, como ZIP. |
| Your chat settings and preferences as a JSON file. | Tus ajustes y preferencias del chat en un archivo JSON. |
| Everything | Todo |
| All conversations and settings in one ZIP, to restore in one drop. | Todas las conversaciones y ajustes en un ZIP, para restaurarlos de una vez. |
| Export | Exportar |
| Import | Importar |
| Bring in one or more conversations, your settings, or both at once. You see what each file holds before anything changes; conversations already in your library are left as they are. | Importa una o varias conversaciones, tus ajustes o ambos a la vez. Verás qué contiene cada archivo antes de que cambie nada; las conversaciones que ya tienes se quedan como están. |
| Conversations, your settings or both, from a .jsonl, a .zip or a .json. You see what each file holds before anything changes. | Conversaciones, tus ajustes o ambos, desde un .jsonl, un .zip o un .json. Verás qué contiene cada archivo antes de que cambie nada. |
| Include API keys and MCP server headers | Incluir las API keys y las cabeceras de los servidores MCP |
| The file will hold your credentials: share it with no one you do not trust. | El archivo contendrá tus credenciales: no lo compartas con nadie de quien no te fíes. |
| Left out by default to keep your credentials safe. | Se excluyen por defecto para proteger tus credenciales. |
| Delete | Eliminar |
| Delete all conversations | Eliminar todas las conversaciones |
| Delete All | Eliminar todo |
| Permanently delete all conversations and their messages. This action cannot be undone. Consider exporting your conversations first if you want to keep a backup. | Elimina para siempre todas las conversaciones y sus mensajes. No se puede deshacer. Si quieres conservar una copia, exporta antes tus conversaciones. |

### Sampling & Penalties
| Inglés | Español |
|---|---|
| Temperature | Temperatura (temperature) |
| Controls the randomness of the generated text by affecting the probability distribution of the output tokens. Higher = more random, lower = more focused. | Controla la aleatoriedad del texto generado modificando la distribución de probabilidad de los tokens. Más alta = más aleatorio; más baja = más centrado. |
| Dynamic temperature range | Rango de temperatura dinámica (dynatemp_range) |
| Addon for the temperature sampler. The added value to the range of dynamic temperature, which adjusts probabilities by entropy of tokens. | Complemento del muestreador de temperatura. Valor que se suma al rango de la temperatura dinámica, que ajusta las probabilidades según la entropía de los tokens. |
| Dynamic temperature exponent | Exponente de temperatura dinámica (dynatemp_exponent) |
| Addon for the temperature sampler. Smoothes out the probability redistribution based on the most probable token. | Complemento del muestreador de temperatura. Suaviza el reparto de probabilidad en función del token más probable. |
| Keeps only k top tokens. | Conserva solo los k tokens más probables. |
| Limits tokens to those that together have a cumulative probability of at least p | Limita los tokens a los que juntos suman una probabilidad acumulada de al menos p |
| Limits tokens based on the minimum probability for a token to be considered, relative to the probability of the most likely token. | Limita los tokens a los que superan una probabilidad mínima, relativa a la del token más probable. |
| XTC probability | Probabilidad XTC (xtc_probability) |
| XTC sampler cuts out top tokens; this parameter controls the chance of cutting tokens at all. 0 disables XTC. | El muestreador XTC descarta los tokens más probables; este parámetro controla la probabilidad de que descarte alguno. 0 desactiva XTC. |
| XTC threshold | Umbral XTC (xtc_threshold) |
| XTC sampler cuts out top tokens; this parameter controls the token probability that is required to cut that token. | El muestreador XTC descarta los tokens más probables; este parámetro fija la probabilidad que debe tener un token para descartarlo. |
| Sorts and limits tokens based on the difference between log-probability and entropy. | Ordena y limita los tokens según la diferencia entre su log-probabilidad y la entropía. |
| Max tokens | Máximo de tokens (max_tokens) |
| The maximum number of token per output. Use -1 for infinite (no limit). | Número máximo de tokens por respuesta. -1 = sin límite. |
| Samplers | Orden de muestreadores (samplers) |
| The order at which samplers are applied, in simplified way. Default is "top_k;typ_p;top_p;min_p;temperature": top_k->typ_p->top_p->min_p->temperature | Orden en que se aplican los muestreadores, en forma simplificada. El predeterminado es "top_k;typ_p;top_p;min_p;temperature": top_k->typ_p->top_p->min_p->temperature |
| Backend sampling | Muestreo en el backend (backend_sampling) |
| Enable backend-based samplers. When enabled, supported samplers run on the accelerator backend for faster sampling. | Activa el muestreo en el backend: los muestreadores compatibles se ejecutan en el acelerador para ir más rápido. |
| Repeat last N | Ventana de repetición (repeat_last_n) |
| Last n tokens to consider for penalizing repetition | Últimos n tokens que se tienen en cuenta para penalizar la repetición |
| Repeat penalty | Penalización por repetición (repeat_penalty) |
| Controls the repetition of token sequences in the generated text | Controla la repetición de secuencias de tokens en el texto generado |
| Presence penalty | Penalización por presencia (presence_penalty) |
| Limits tokens based on whether they appear in the output or not. | Limita los tokens según si ya aparecen en la respuesta o no. |
| Frequency penalty | Penalización por frecuencia (frequency_penalty) |
| Limits tokens based on how often they appear in the output. | Limita los tokens según cuántas veces aparecen en la respuesta. |
| DRY multiplier | Multiplicador DRY (dry_multiplier) |
| DRY sampling reduces repetition in generated text even across long contexts. This parameter sets the DRY sampling multiplier. | El muestreo DRY reduce la repetición incluso en contextos largos. Este parámetro fija su multiplicador. |
| DRY base | Base DRY (dry_base) |
| DRY sampling reduces repetition in generated text even across long contexts. This parameter sets the DRY sampling base value. | El muestreo DRY reduce la repetición incluso en contextos largos. Este parámetro fija su valor base. |
| DRY allowed length | Longitud permitida DRY (dry_allowed_length) |
| DRY sampling reduces repetition in generated text even across long contexts. This parameter sets the allowed length for DRY sampling. | El muestreo DRY reduce la repetición incluso en contextos largos. Este parámetro fija la longitud permitida. |
| DRY penalty last N | Ventana de penalización DRY (dry_penalty_last_n) |
| DRY sampling reduces repetition in generated text even across long contexts. This parameter sets DRY penalty for the last n tokens. | El muestreo DRY reduce la repetición incluso en contextos largos. Este parámetro fija la penalización DRY para los últimos n tokens. |

### Developer
| Inglés | Español |
|---|---|
| Pre-fill KV cache after response | Precargar la caché KV tras la respuesta |
| After each response, re-submit the conversation to pre-fill the server KV cache. Makes the next turn faster since the prompt is already encoded while you read the response. | Tras cada respuesta, reenvía la conversación para precargar la caché KV del servidor. El siguiente turno es más rápido porque el prompt se codifica mientras lees. |
| Disable reasoning content parsing | Desactivar el análisis del razonamiento |
| Send reasoning_format=none so the server returns thinking tokens inline instead of extracting them into a separate field. | Envía reasoning_format=none para que el servidor devuelva los tokens de razonamiento dentro del texto en lugar de en un campo aparte. |
| Exclude reasoning from context | Excluir el razonamiento del contexto |
| Strip thinking from previous messages before sending. When off, thinking is sent back via the reasoning_content field so the model sees its own chain-of-thought across turns. | Quita el razonamiento de los mensajes anteriores antes de enviarlos. Desactivado, se reenvía en el campo reasoning_content para que el modelo vea su propio razonamiento entre turnos. |
| Enable raw output toggle | Activar el botón de salida sin formato |
| Show toggle button to display messages as plain text instead of Markdown-formatted content | Muestra un botón para ver los mensajes como texto plano en lugar de con formato Markdown |
| Symbolic math (nerdamer) | Matemática simbólica (nerdamer) |
| Pre-load nerdamer in the run_javascript sandbox for symbolic computation: simplify, diff, integrate, solve, and more. | Precarga nerdamer en el entorno aislado de run_javascript para cálculo simbólico: simplificar, derivar, integrar, resolver y más. |
| Custom JSON | JSON personalizado |
| Custom JSON parameters to send to the API. Must be valid JSON format. | Parámetros JSON personalizados que se envían a la API. Debe ser JSON válido. |
| Custom CSS | CSS personalizado |
| CSS injected into the page at runtime. Set it here, or ship it server side via the --ui-config customCss field. | CSS que se inyecta en la página. Configúralo aquí o desde el servidor con el campo customCss de --ui-config. |

## Pendientes

Hallazgos no bloqueantes de la revisión de T1:
- El test de escapado añade claves al diccionario estático `WebUiSettingsTranslation.Strings` y las quita en un `finally`. Hoy es seguro, pero conviene exponer `Strings`/`Templates` como de solo lectura y añadir una sobrecarga `BuildScript(strings, templates)` para los tests.
- La plantilla `{0} tools` (`^(.+) tools$`) podría traducir un texto de terceros que acabe en " tools" (p. ej. la descripción de una herramienta MCP) dentro de la página Settings. No se ha confirmado que ocurra; se podría limitar el argumento a una palabra (`(\S+)`).
- `Strings_TranslationsAreNotKeys` no comprueba que ninguna traducción encaje con una plantilla (la otra vía por la que el observador podría entrar en bucle).

Detalle menor de la revisión de T2:
- El comentario de `_settingsTranslationRegistered` (`Views/OverlayWindow.xaml.cs`) describe un reintento con un CoreWebView2 superviviente que no puede ocurrir; el flag es solo una protección defensiva. Reescribir el comentario.

Hallazgo de la revisión final (baja gravedad):
- El `await RegisterSettingsTranslationAsync(core)` abre una ventana entre crear el `CoreWebView2` y la primera navegación. Si en ese momento entra `NavigateToModel` (invocación que coincide con el prewarm del arranque), puede haber una navegación doble y, en el peor caso, el primer documento sin el script (Settings en inglés hasta la siguiente navegación). Arreglo propuesto: un flag `_webViewConfigured` que `NavigateToModel` compruebe en lugar de `CoreWebView2 is null`, y actualizar su comentario.
