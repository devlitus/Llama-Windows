using LlamaApp.Llama;

namespace LlamaApp.Views
{
    /// <summary>
    /// Pure mapping from the llama server's state to the Available section's
    /// empty-state text — the placeholder shown while there are no local
    /// models. Kept separate from <see cref="MainWindow"/> so the wording
    /// rules are unit-testable (no XAML objects involved), mirroring
    /// <see cref="ServerStatusPresentation"/>.
    /// </summary>
    public static class EmptyStatePresentation
    {
        /// <summary>
        /// Returns the empty-state text for the current server/install state.
        /// Every state gets an honest message: previously anything but
        /// <see cref="LlamaManager.ServerState.Running"/> read "Starting the
        /// llama server…" forever — including a crashed server, a failed
        /// install, and the 5-minute give-up path.
        /// </summary>
        public static string Describe(
            LlamaManager.ServerState status,
            LlamaManager.InstallState installState,
            bool runtimeAlreadyInstalled,
            bool initialModelLoadCompleted) => status switch
        {
            // Running alone doesn't mean /models has answered yet. Keep a
            // loading message until the first populate completes; only then is
            // an empty list authoritative enough to say "No models installed".
            LlamaManager.ServerState.Running when !initialModelLoadCompleted =>
                "Cargando los modelos instalados…",
            LlamaManager.ServerState.Running =>
                "Todavía no hay modelos instalados: elige uno de abajo para empezar",
            LlamaManager.ServerState.Starting =>
                "Iniciando el servidor llama…",
            // Crashed / failed to start: say so and point at the footer's
            // relaunch button (visible in exactly this state).
            LlamaManager.ServerState.Failed =>
                "El servidor llama no se está ejecutando: reinícialo con el botón de abajo",
            _ => installState switch
            {
                // First-run binary install can pull hundreds of MB with no
                // other progress indication — say what's happening.
                LlamaManager.InstallState.Installing when runtimeAlreadyInstalled =>
                    "Actualizando el servidor llama…",
                LlamaManager.InstallState.Installing =>
                    "Instalando el servidor llama: la primera vez puede tardar unos minutos…",
                LlamaManager.InstallState.Failed =>
                    "No se ha podido instalar el servidor llama: reinícialo con el botón de abajo",
                // Stopped + Idle: the brief moment before the ensure pipeline
                // runs at startup.
                _ => "Iniciando el servidor llama…",
            },
        };
    }
}
