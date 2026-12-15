namespace LlamaApp.Views;

/// <summary>
/// Wording for failed model loads — pure so the mapping stays unit-testable.
/// The server reports a failed load as a dead child process (an exit code,
/// no message): turning that into something a user can act on is the whole
/// job here. The exit codes are NTSTATUS values (the child is a Windows
/// process); the known ones map to plain language, everything else reports
/// the raw code so bug reports carry it.
/// </summary>
public static class LoadFailurePresentation
{
    /// <summary>0xC0000409 — the process aborted via __fastfail. On model
    /// loads this is most often the CUDA backend's hard abort on a GPU
    /// out-of-memory (verified against a live repro).</summary>
    private const long FailFastAbort = -1073740791; // 0xC0000409

    /// <summary>0xC0000005 — access violation.</summary>
    private const long AccessViolation = -1073741819; // 0xC0000005

    /// <summary>0xC000013A — killed from the console (not a crash).</summary>
    private const long CtrlCExit = -1073741510; // 0xC000013A

    /// <summary>
    /// The tooltip for a failed load: the plain-language cause when the exit
    /// code is one we know, the raw code (signed and hex) otherwise — always
    /// ending with the hint to retry smaller (a smaller quant or a smaller
    /// context), which is the actionable path for the common case.
    /// </summary>
    public static string Describe(long? exitCode)
    {
        var cause = exitCode switch
        {
            FailFastAbort => "el proceso del modelo se detuvo de forma inesperada; lo más habitual es que el modelo no quepa en la memoria de la GPU",
            AccessViolation => "el proceso del modelo se bloqueó (infracción de acceso); puede que el archivo del modelo esté dañado o que el runtime no funcione bien con este modelo",
            CtrlCExit => "la carga se interrumpió",
            null => "el servidor nunca confirmó la carga",
            _ => $"el proceso del modelo se detuvo con el código de salida {exitCode} (0x{unchecked((uint)exitCode.Value):X8})",
        };
        return $"No se ha podido cargar el modelo: {cause}. Vuelve a intentarlo; si se quedó sin memoria, usa una cuantización o un contexto más pequeños.";
    }
}
