namespace LlamaApp.Views;

/// <summary>
/// Pure rules for the "Modo agente en el chat" card on the Llama settings page:
/// which controls are enabled and which warning text is shown. Kept out of the
/// XAML code-behind so it is testable without the Windows App SDK runtime.
/// No Mac counterpart: the macOS app has no equivalent setting.
/// </summary>
public static class ChatAgentSettingsPresentation
{
    /// <summary>
    /// Tool id to Spanish label, in the order of
    /// <c>LlamaManager.SupportedServerTools</c> (the order of
    /// <c>llama serve --help</c>) so the UI list matches the canonical
    /// launch-argument order. Unlisted ids are never offered.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, string> ToolLabels =
        new List<KeyValuePair<string, string>>
        {
            new("read_file", "Leer archivos (read_file)"),
            new("file_glob_search", "Buscar archivos por nombre (file_glob_search)"),
            new("grep_search", "Buscar texto en archivos (grep_search)"),
            new("exec_shell_command", "Ejecutar órdenes en la consola (exec_shell_command)"),
            new("write_file", "Crear y sobrescribir archivos (write_file)"),
            new("edit_file", "Editar archivos (edit_file)"),
            new("get_info", "Información del entorno (get_info)"),
        }.ToDictionary(p => p.Key, p => p.Value);

    // Tools that write files or run commands with the user's permissions.
    private static readonly string[] DangerousTools = ["write_file", "edit_file", "exec_shell_command"];

    /// <summary>Tool checkboxes and the proxy toggle only apply with agent mode on.</summary>
    public static bool ToolsAndProxyEnabled(bool agentMode) => agentMode;

    /// <summary>
    /// The private-addresses option only makes sense for the proxy, which in
    /// turn only exists with agent mode on.
    /// </summary>
    public static bool PrivateUrlsEnabled(bool agentMode, bool proxy) => agentMode && proxy;

    /// <summary>
    /// Dynamic warning for the card, or null when nothing applies. Warnings are
    /// joined by a blank line in a fixed order (dangerous tools, private
    /// addresses, CORS). Nothing is shown while agent mode is off because no
    /// flag is emitted then, whatever the stored sub-settings say.
    /// </summary>
    public static string? Warning(bool agentMode, IReadOnlyCollection<string> tools, bool proxy, bool privateUrls)
    {
        if (!agentMode) return null;

        var parts = new List<string>();
        if (tools.Any(t => DangerousTools.Contains(t)))
            parts.Add("El modelo podrá ejecutar órdenes y modificar archivos con tus permisos de usuario. El chat pide confirmación salvo para las herramientas marcadas como \"Permitir siempre\".");
        if (proxy && privateUrls)
            parts.Add("Cualquiera que pueda llegar al servidor podrá alcanzar tu red local a través del proxy.");
        if (tools.Count > 0 || proxy)
            parts.Add("Las peticiones a la API desde otras webs (CORS) quedan limitadas al propio servidor.");

        return parts.Count == 0 ? null : string.Join("\n\n", parts);
    }
}
