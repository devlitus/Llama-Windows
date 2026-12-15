namespace LlamaApp.Llama;

/// <summary>
/// The three-level verdict of a hardware fit check — the honest middle
/// ground between a binary "fits / doesn't fit" and a precise number nobody
/// can promise from catalog metadata:
/// <list type="bullet">
/// <item><see cref="Fit"/> — comfortably within this machine's memory
/// budget; download away.</item>
/// <item><see cref="Might"/> — tight, slightly over, or simply unknown;
/// it may run (smaller context, fewer background apps) or it may not.</item>
/// <item><see cref="NoWay"/> — past the budget by more than the
/// estimator's error bars; this machine cannot run it.</item>
/// </list>
/// </summary>
public enum HardwareFitLevel
{
    /// <summary>Comfortably within the memory budget — green.</summary>
    Fit,
    /// <summary>Tight, slightly over, or unknown — yellow.</summary>
    Might,
    /// <summary>Over the budget by more than the error bars — red.</summary>
    NoWay,
}

/// <summary>
/// The verdict of a <see cref="HardwareFitHeuristic"/> check: the level,
/// the numbers behind it (for logging), and the one-line user-facing note
/// (for tooltips) — same shape as <see cref="MemoryFitResult"/>.
/// </summary>
public sealed record HardwareFitVerdict
{
    /// <summary>The three-level verdict.</summary>
    public required HardwareFitLevel Level { get; init; }

    /// <summary>Estimated total footprint in bytes (0 when unknown).</summary>
    public ulong RequiredBytes { get; init; }

    /// <summary>The memory budget it was compared against, in bytes:
    /// free VRAM + the usable share of system RAM (0 when the hardware
    /// probe failed).</summary>
    public ulong BudgetBytes { get; init; }

    /// <summary>The accelerator devices the check saw (empty = CPU-only).</summary>
    public IReadOnlyList<LlamaDevice> Devices { get; init; } = [];

    /// <summary>One-line human summary — the tooltip text; also logged.</summary>
    public string Note { get; init; } = "";
}

/// <summary>
/// The heuristic behind the green/yellow/red fit coloring of model
/// variations (f32, q8_0, q4_0, …): from the catalog metadata alone
/// (params, quant, GGUF size) it says whether a build would fit this
/// machine — before anything is downloaded or loaded.
///
/// <para><b>The budget</b> is the combined pool llama.cpp can actually
/// use: the free VRAM summed across all accelerator devices (layers split
/// across devices) PLUS the usable share of free system RAM
/// (<see cref="MemoryFit.CpuRamBudgetFraction"/>) — a loaded model can
/// split its layers between GPU and host (partial offload), so the two
/// pools add up, exactly like <c>LlamaManager.ContextMemoryBudgetAsync</c>.</para>
///
/// <para><b>The bands</b> compare the estimated footprint
/// (<see cref="MemoryEstimate.TotalBytes"/>) against that budget:</para>
/// <list type="bullet">
/// <item><b>Fit</b> (green): footprint ≤ 90% of the budget — the 10%
/// slack covers the estimator's error bars and headroom for a longer
/// context. The note says where it will run (full GPU offload when it also
/// fits free VRAM, otherwise split/CPU).</item>
/// <item><b>Might</b> (yellow): ≤ 125% of the budget. Inside the budget
/// it's a tight squeeze (little headroom); just outside it, the footprint
/// is within the estimator's error bars — a smaller context or closing
/// background apps can still make it load, and swapping can make it crawl.
/// Unknowns (no parseable size, failed hardware probe) also land here:
/// "might" is the honest verdict for a guess we don't have, and it never
/// blocks (fail open, same convention as <c>DiskSpace</c>).</item>
/// <item><b>NoWay</b> (red): past even the optimistic band — more than
/// this machine can give by more than the estimate's margin of error.</item>
/// </list>
///
/// <para>The 125% ceiling on optimism is deliberate: the weights estimate
/// is accurate (it IS the file size when known), so a footprint far past
/// the budget is not an estimation artifact.</para>
///
/// <para>Pure and static so it stays unit-testable, mirroring
/// <see cref="MemoryFit"/>.</para>
/// </summary>
public static class HardwareFitHeuristic
{
    /// <summary>
    /// Fit when the footprint is at most this fraction of the budget —
    /// the slack below 100% absorbs estimator error and leaves the OS and
    /// the server itself room to breathe.
    /// </summary>
    public const double ComfortFactor = 0.9;

    /// <summary>
    /// Might (rather than NoWay) while the footprint is at most this
    /// fraction of the budget — the estimator's error bars, plus the
    /// tricks that can still save a tight load (smaller context, closing
    /// apps, letting the OS page out what it can).
    /// </summary>
    public const double OptimismFactor = 1.25;

    /// <summary>
    /// The band decision itself: <paramref name="requiredBytes"/> against
    /// <paramref name="budgetBytes"/> — one place for the thresholds, shared
    /// by the catalog-metadata check and the context-length ladder (whose
    /// estimates are per-context). An unknown requirement (0) or an unknown
    /// budget (0) lands on <see cref="HardwareFitLevel.Might"/>: never a hard
    /// "no way" on a guess we don't have.
    /// </summary>
    public static HardwareFitLevel Classify(ulong requiredBytes, ulong budgetBytes)
    {
        if (requiredBytes == 0 || budgetBytes == 0)
            return HardwareFitLevel.Might;
        if (requiredBytes <= budgetBytes * ComfortFactor)
            return HardwareFitLevel.Fit;
        if (requiredBytes <= budgetBytes * OptimismFactor)
            return HardwareFitLevel.Might;
        return HardwareFitLevel.NoWay;
    }

    /// <summary>
    /// Classifies <paramref name="estimate"/> against
    /// <paramref name="devices"/> (accelerator probe) and
    /// <paramref name="availableSystemBytes"/> (null when the RAM probe
    /// failed). See the type docs for the decision rules.
    /// </summary>
    public static HardwareFitVerdict Classify(
        MemoryEstimate estimate,
        IReadOnlyList<LlamaDevice> devices,
        ulong? availableSystemBytes)
        => Classify(estimate, devices, availableSystemBytes, deviceProbeSucceeded: true);

    /// <summary>
    /// Probe-aware counterpart used by the app. A failed or unavailable device
    /// query is not proof of a CPU-only machine (notably on first launch,
    /// before llama.cpp has been installed), so it produces an unknown verdict
    /// rather than claiming the model will run in system memory.
    /// </summary>
    public static HardwareFitVerdict Classify(
        MemoryEstimate estimate,
        DeviceProbe probe,
        ulong? availableSystemBytes)
        => Classify(estimate, probe.Devices, availableSystemBytes, probe.Succeeded);

    private static HardwareFitVerdict Classify(
        MemoryEstimate estimate,
        IReadOnlyList<LlamaDevice> devices,
        ulong? availableSystemBytes,
        bool deviceProbeSucceeded)
    {
        var vram = MemoryFit.SumFreeVram(devices);
        var ramBudget = availableSystemBytes is { } ram
            ? (ulong)(ram * MemoryFit.CpuRamBudgetFraction)
            : 0UL;
        var budget = vram + ramBudget;

        // Unknown model size: "might" is the honest verdict — fail open,
        // never block a download on a guess we don't have.
        if (estimate.IsUnknown)
        {
            return new HardwareFitVerdict
            {
                Level = HardwareFitLevel.Might,
                BudgetBytes = budget,
                Devices = devices,
                Note = "Podría caber: el catálogo no indica el tamaño de este modelo.",
            };
        }

        if (!deviceProbeSucceeded)
        {
            return new HardwareFitVerdict
            {
                Level = HardwareFitLevel.Might,
                RequiredBytes = estimate.TotalBytes,
                BudgetBytes = budget,
                Devices = devices,
                Note = "Podría caber: aún no se ha podido comprobar la GPU, " +
                       "así que todavía no se conocen el uso de memoria ni el rendimiento.",
            };
        }

        // Nothing to compare against (no devices AND a failed RAM probe):
        // unknown hardware, same fail-open rule.
        if (budget == 0)
        {
            return new HardwareFitVerdict
            {
                Level = HardwareFitLevel.Might,
                RequiredBytes = estimate.TotalBytes,
                Devices = devices,
                Note = "Podría caber: no se ha podido medir la memoria libre de este equipo.",
            };
        }

        var required = estimate.TotalBytes;
        var level = Classify(required, budget);

        if (level == HardwareFitLevel.Fit)
        {
            var where = devices.Count > 0 && required <= vram
                ? $"se ejecuta entero en {MemoryFit.FormatBytes(vram)} de memoria de GPU"
                : devices.Count > 0
                    ? "se reparte entre la memoria de GPU y la RAM del sistema; " +
                      "la carga y las respuestas pueden ser más lentas que con todo en la GPU"
                    : "se ejecuta en la memoria del sistema; sin aceleración GPU " +
                      "la carga y las respuestas pueden ser lentas";
            return new HardwareFitVerdict
            {
                Level = HardwareFitLevel.Fit,
                RequiredBytes = required,
                BudgetBytes = budget,
                Devices = devices,
                Note = $"Cabe: necesita unos {MemoryFit.FormatBytes(required)} y {where}.",
            };
        }

        if (level == HardwareFitLevel.Might)
        {
            var tight = required <= budget;
            var performanceNote = required > vram
                ? " Si usa la memoria del sistema, la carga y las respuestas pueden ser lentas."
                : "";
            return new HardwareFitVerdict
            {
                Level = HardwareFitLevel.Might,
                RequiredBytes = required,
                BudgetBytes = budget,
                Devices = devices,
                Note = (tight
                    ? $"Cabe justo: necesita unos {MemoryFit.FormatBytes(required)} y solo hay " +
                      $"{MemoryFit.FormatBytes(budget)} disponibles; poco margen para conversaciones largas."
                    : $"Podría caber: necesita unos {MemoryFit.FormatBytes(required)} y solo hay " +
                      $"{MemoryFit.FormatBytes(budget)} disponibles; con una versión más pequeña " +
                      "o cerrando otras apps podría caber.") + performanceNote,
            };
        }

        return new HardwareFitVerdict
        {
            Level = HardwareFitLevel.NoWay,
            RequiredBytes = required,
            BudgetBytes = budget,
            Devices = devices,
            Note = $"No cabe: necesita unos {MemoryFit.FormatBytes(required)}, " +
                   $"pero en este equipo solo hay {MemoryFit.FormatBytes(budget)} disponibles.",
        };
    }
}
