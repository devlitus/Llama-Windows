using LlamaApp.Llama;
using LlamaApp.Views;
using Xunit;

namespace LlamaApp.Tests;

/// <summary>
/// Unit tests for <see cref="ServerStatusPresentation"/> — the pure mapping
/// from the llama server's state to the footer's status dot color, tooltip,
/// pulsing, and relaunch-button visibility. The relaunch rules matter most:
/// the button must appear when the server is down for good (crash, failed
/// install) but never flash during the startup Stopped → Starting → Running
/// sequence. The pulse has exactly one trigger — an active in-place llama.cpp
/// runtime update — which also outranks a stale server snapshot. Also covers <see cref="OverrideApplyPresentation"/> — the
/// Settings → Llama Model Overrides "Apply" outcome mapping, where an
/// adopted external server must read as deferred configuration, never as
/// overrides applied to a running server.
/// </summary>
public class ServerStatusPresentationTests
{
    [Fact]
    public void Running_Is_Green_Without_Relaunch()
    {
        var d = ServerStatusPresentation.Describe(
            LlamaManager.ServerState.Running, LlamaManager.InstallState.Idle);

        Assert.Equal(0x3F, d.Dot.R);
        Assert.Equal(0xB9, d.Dot.G);
        Assert.Equal(0x50, d.Dot.B);
        Assert.False(d.CanRelaunch);
        Assert.False(d.ShouldPulse); // steady: only an update pulses
        Assert.Contains("en ejecución", d.ToolTip);
    }

    [Fact]
    public void Starting_Is_Amber_Without_Relaunch()
    {
        var d = ServerStatusPresentation.Describe(
            LlamaManager.ServerState.Starting, LlamaManager.InstallState.Idle);

        Assert.Equal(0xD2, d.Dot.R);
        Assert.False(d.CanRelaunch);
        Assert.False(d.ShouldPulse); // steady: only an update pulses
        Assert.Contains("iniciando", d.ToolTip);
    }

    [Fact]
    public void Failed_Is_Red_With_Relaunch()
    {
        // The crash case: red dot, and the relaunch button must show — this
        // is the state a server dies into mid-download / mid-load.
        var d = ServerStatusPresentation.Describe(
            LlamaManager.ServerState.Failed, LlamaManager.InstallState.Idle);

        Assert.Equal(0xF8, d.Dot.R);
        Assert.Equal(0x51, d.Dot.G);
        Assert.Equal(0x49, d.Dot.B);
        Assert.True(d.CanRelaunch);
        Assert.False(d.ShouldPulse); // steady even when it crashed
    }

    [Fact]
    public void Stopped_At_Startup_Hides_Relaunch()
    {
        // Startup transient (Stopped, install state still Idle): the ensure
        // pipeline is about to move to Starting — the button must not flash.
        var d = ServerStatusPresentation.Describe(
            LlamaManager.ServerState.Stopped, LlamaManager.InstallState.Idle);

        Assert.False(d.CanRelaunch);
        Assert.False(d.ShouldPulse);
    }

    [Fact]
    public void Stopped_While_Installing_Is_Amber_And_Says_So()
    {
        // First-run binary install: hundreds of MB with no other progress
        // indication — the dot must not read a plain gray "stopped".
        var d = ServerStatusPresentation.Describe(
            LlamaManager.ServerState.Stopped, LlamaManager.InstallState.Installing);

        Assert.Equal(0xD2, d.Dot.R); // amber
        Assert.False(d.CanRelaunch);
        Assert.False(d.ShouldPulse); // fresh install is not an update
        Assert.Contains("instalando", d.ToolTip);
    }

    // ----- In-place llama.cpp runtime update (the one pulsing state) -------

    [Fact]
    public void Update_Of_Existing_Runtime_Pulses_Warm_YellowOrange()
    {
        // Not a first-run install and not an app update: the llama.cpp runtime
        // is being replaced under a server that already ran. The dot pulses a
        // warm yellow-orange (#FFB020) — the only state that pulses — and the
        // tooltip must say "updating", never "installing"/"first run".
        var d = ServerStatusPresentation.Describe(
            LlamaManager.ServerState.Stopped, LlamaManager.InstallState.Installing,
            failureMessage: null, runtimeAlreadyInstalled: true);

        Assert.Equal(0xFF, d.Dot.R); // #FFB020 warm yellow-orange
        Assert.Equal(0xB0, d.Dot.G);
        Assert.Equal(0x20, d.Dot.B);
        Assert.True(d.ShouldPulse);
        Assert.False(d.CanRelaunch);
        Assert.Contains("actualizando", d.ToolTip);
        Assert.DoesNotContain("instalando", d.ToolTip);
        Assert.DoesNotContain("la primera vez", d.ToolTip);
    }

    [Fact]
    public void Update_Entry_Wins_Over_A_Stale_Server_Snapshot()
    {
        // Mid-update the server snapshot is stale: still Failed from the crash
        // the update replaces, or still Running from the old binary. The
        // update outranks both — pulsing warm dot, updating tooltip, no
        // relaunch, and none of the crash text.
        foreach (var status in new[]
        {
            LlamaManager.ServerState.Failed,
            LlamaManager.ServerState.Running,
        })
        {
            var d = ServerStatusPresentation.Describe(
                status, LlamaManager.InstallState.Installing,
                "The llama server stopped responding.", runtimeAlreadyInstalled: true);

            Assert.Equal(0xFF, d.Dot.R);
            Assert.Equal(0xB0, d.Dot.G);
            Assert.Equal(0x20, d.Dot.B);
            Assert.True(d.ShouldPulse);
            Assert.False(d.CanRelaunch);
            Assert.Contains("actualizando llama.cpp", d.ToolTip);
            Assert.DoesNotContain("reiniciar", d.ToolTip);
            Assert.DoesNotContain("stopped responding", d.ToolTip);
        }
    }

    [Fact]
    public void Update_Keeps_The_Warning_Suffix_And_Still_Pulses()
    {
        // The suspended-preset warning is orthogonal to the update: it rides
        // along in the tooltip while the dot keeps pulsing the update.
        var d = ServerStatusPresentation.Describe(
            LlamaManager.ServerState.Failed, LlamaManager.InstallState.Installing,
            runtimeAlreadyInstalled: true, suspendedPresetOption: "contxt-size");

        Assert.True(d.ShouldPulse);
        Assert.Contains("actualizando llama.cpp", d.ToolTip);
        Assert.Contains("contxt-size", d.ToolTip);
        Assert.Contains("models.user.ini", d.ToolTip);
    }

    [Fact]
    public void Update_Exit_Keeps_Post_Update_Outcomes_Distinct()
    {
        // When installState leaves Installing the pulse must stop and the
        // outcomes must stay distinct: steady green when the server came back,
        // red with relaunch when it crashed, gray with relaunch when the
        // update itself failed.
        var running = ServerStatusPresentation.Describe(
            LlamaManager.ServerState.Running, LlamaManager.InstallState.Idle,
            runtimeAlreadyInstalled: true);

        Assert.Equal(0x3F, running.Dot.R); // green, not the update orange
        Assert.False(running.ShouldPulse);
        Assert.False(running.CanRelaunch);

        var failed = ServerStatusPresentation.Describe(
            LlamaManager.ServerState.Failed, LlamaManager.InstallState.Idle,
            runtimeAlreadyInstalled: true);

        Assert.Equal(0xF8, failed.Dot.R); // red again, relaunch offered
        Assert.False(failed.ShouldPulse);
        Assert.True(failed.CanRelaunch);

        var updateFailed = ServerStatusPresentation.Describe(
            LlamaManager.ServerState.Stopped, LlamaManager.InstallState.Failed,
            runtimeAlreadyInstalled: true);

        Assert.False(updateFailed.ShouldPulse);
        Assert.True(updateFailed.CanRelaunch);
    }

    [Fact]
    public void Stopped_After_Failed_Install_Shows_Relaunch()
    {
        // First-run install failure leaves the server Stopped (never
        // reached Failed) — the button is the only way to retry.
        var d = ServerStatusPresentation.Describe(
            LlamaManager.ServerState.Stopped, LlamaManager.InstallState.Failed);

        Assert.True(d.CanRelaunch);
    }

    // ----- FailureMessage surfacing ----------------------------------------

    [Fact]
    public void Failed_Without_Message_Keeps_The_Generic_Tooltip()
    {
        var d = ServerStatusPresentation.Describe(
            LlamaManager.ServerState.Failed, LlamaManager.InstallState.Idle, null);

        Assert.Contains("se bloqueó o no pudo iniciarse", d.ToolTip);
    }

    [Fact]
    public void Failed_With_Message_Includes_The_Reason()
    {
        // LlamaManager.FailureMessage was set but never read anywhere — the
        // dot's tooltip is where a user asks "why is it red?".
        var d = ServerStatusPresentation.Describe(
            LlamaManager.ServerState.Failed, LlamaManager.InstallState.Idle,
            "The llama server stopped responding.");

        Assert.Contains("The llama server stopped responding.", d.ToolTip);
        Assert.Contains("reiniciar", d.ToolTip);
    }

    [Fact]
    public void Failed_Install_With_Message_Includes_The_Reason()
    {
        var d = ServerStatusPresentation.Describe(
            LlamaManager.ServerState.Stopped, LlamaManager.InstallState.Failed,
            "Install script exited with code 1");

        Assert.Contains("La instalación falló: Install script exited with code 1.", d.ToolTip);
        Assert.True(d.CanRelaunch);
    }

    [Fact]
    public void Message_Is_Sanitized_For_A_Tooltip()
    {
        // Multi-line exception text collapses to its first line; a missing
        // trailing period is added so the relaunch hint reads as its own
        // sentence.
        var d = ServerStatusPresentation.Describe(
            LlamaManager.ServerState.Failed, LlamaManager.InstallState.Idle,
            "first line of the error\nsecond line with a stack trace");

        Assert.Contains("first line of the error.", d.ToolTip);
        Assert.DoesNotContain("second line", d.ToolTip);
    }

    [Fact]
    public void Blank_Message_Falls_Back_To_The_Generic_Tooltip()
    {
        var d = ServerStatusPresentation.Describe(
            LlamaManager.ServerState.Failed, LlamaManager.InstallState.Idle, "   ");

        Assert.Contains("se bloqueó o no pudo iniciarse", d.ToolTip);
    }

    // ----- Suspended preset override warning -------------------------------

    [Fact]
    public void Running_With_Suspended_Preset_Is_Amber_And_Says_No_Relaunch()
    {
        // The overrides are suspended but the server IS running (without
        // them): amber, and the tooltip must say the server keeps running as
        // is — a relaunch suggestion here would be actively wrong, since the
        // fix is an edit in Settings → Llama, not a restart.
        var d = ServerStatusPresentation.Describe(
            LlamaManager.ServerState.Running, LlamaManager.InstallState.Idle,
            suspendedPresetOption: "contxt-size");

        Assert.Equal(0xD2, d.Dot.R); // amber, not the running green
        Assert.Equal(0x99, d.Dot.G);
        Assert.Equal(0x22, d.Dot.B);
        Assert.False(d.CanRelaunch);
        Assert.Contains("en ejecución", d.ToolTip);
        Assert.Contains("contxt-size", d.ToolTip); // names the refused option
        Assert.Contains("models.user.ini", d.ToolTip); // and the file
        Assert.Contains("sin reiniciarse", d.ToolTip);
    }

    [Fact]
    public void Failed_With_Message_And_Suspended_Preset_Includes_Both()
    {
        // The warning is separate from FailureMessage: both are user-relevant
        // ("why is it red?" vs "why are my overrides missing?") and both land
        // in the tooltip without one replacing the other.
        var d = ServerStatusPresentation.Describe(
            LlamaManager.ServerState.Failed, LlamaManager.InstallState.Idle,
            "The llama server stopped responding.",
            suspendedPresetOption: "cache-type-k");

        Assert.Equal(0xF8, d.Dot.R); // still red — the warning is not a state
        Assert.True(d.CanRelaunch);
        Assert.Contains("The llama server stopped responding.", d.ToolTip);
        Assert.Contains("cache-type-k", d.ToolTip);
        Assert.Contains("models.user.ini", d.ToolTip);
        Assert.Contains("reiniciar", d.ToolTip);
    }

    [Fact]
    public void No_Warning_Keeps_The_Legacy_Tooltips_Verbatim()
    {
        // Byte-for-byte compatibility: no warning (parameter omitted, null,
        // or blank) must not move a single character of the existing
        // tooltips — the warning is appended only when there is one.
        static string Tip(LlamaManager.ServerState s, LlamaManager.InstallState i,
            string? failure = null, bool installed = false)
            => ServerStatusPresentation.Describe(s, i, failure, installed).ToolTip;

        Assert.Equal("servidor llama: en ejecución",
            Tip(LlamaManager.ServerState.Running, LlamaManager.InstallState.Idle));
        Assert.Equal("servidor llama: iniciando…",
            Tip(LlamaManager.ServerState.Starting, LlamaManager.InstallState.Idle));
        Assert.Equal("servidor llama: detenido (se bloqueó o no pudo iniciarse). Usa el botón de reiniciar",
            Tip(LlamaManager.ServerState.Failed, LlamaManager.InstallState.Idle));
        Assert.Equal("servidor llama: detenido. The llama server stopped responding. Usa el botón de reiniciar.",
            Tip(LlamaManager.ServerState.Failed, LlamaManager.InstallState.Idle,
                "The llama server stopped responding."));
        Assert.Equal("servidor llama: detenido",
            Tip(LlamaManager.ServerState.Stopped, LlamaManager.InstallState.Idle));
        Assert.Equal("servidor llama: instalando llama.cpp; la primera vez puede tardar unos minutos…",
            Tip(LlamaManager.ServerState.Stopped, LlamaManager.InstallState.Installing));
        Assert.Equal("servidor llama: actualizando llama.cpp…",
            Tip(LlamaManager.ServerState.Stopped, LlamaManager.InstallState.Installing,
                installed: true));
        Assert.Equal("servidor llama: detenido (la instalación falló). Usa el botón de reiniciar",
            Tip(LlamaManager.ServerState.Stopped, LlamaManager.InstallState.Failed));

        // An explicitly blank warning is the same as none at all.
        Assert.Equal("servidor llama: en ejecución",
            ServerStatusPresentation.Describe(
                LlamaManager.ServerState.Running, LlamaManager.InstallState.Idle,
                suspendedPresetOption: "   ").ToolTip);
    }

    // ----- Model Overrides Apply outcomes ----------------------------------

    [Fact]
    public void Apply_Failed_Reload_Reports_A_Failure()
    {
        var d = OverrideApplyPresentation.Describe(
            reloadSucceeded: false, suspendedOption: null,
            serverRunning: true, serverUsesModelPresets: true);

        Assert.Equal(OverrideApplyOutcome.Failed, d.Outcome);
        Assert.True(d.IsError);
        Assert.Contains("No se han podido aplicar", d.StatusText);
    }

    [Fact]
    public void Apply_Suspended_Overrides_Names_The_Refused_Option()
    {
        // A suspension is its own truthful outcome even when the reload
        // reported success (the recovery restart recovered it): the overrides
        // are NOT in effect, so "applied" would be a lie.
        var d = OverrideApplyPresentation.Describe(
            reloadSucceeded: true, suspendedOption: "contxt-size",
            serverRunning: true, serverUsesModelPresets: true);

        Assert.Equal(OverrideApplyOutcome.Suspended, d.Outcome);
        Assert.True(d.IsError);
        Assert.Contains("contxt-size", d.StatusText);
        Assert.Contains("en pausa", d.StatusText);
    }

    [Fact]
    public void Apply_On_A_Running_App_Managed_Server_Is_Applied()
    {
        // Only an app-managed server (it was launched with --models-preset)
        // actually reads the override file — this is the one branch that may
        // say "applied to the running llama server".
        var d = OverrideApplyPresentation.Describe(
            reloadSucceeded: true, suspendedOption: null,
            serverRunning: true, serverUsesModelPresets: true);

        Assert.Equal(OverrideApplyOutcome.AppliedToRunningServer, d.Outcome);
        Assert.False(d.IsError);
        Assert.Equal("Ajustes aplicados al servidor llama en ejecución.", d.StatusText);
    }

    [Fact]
    public void Apply_On_An_Applied_External_Server_Is_Deferred_Not_Applied()
    {
        // An adopted external server answers the reload (HTTP 200) but never
        // reads the app's --models-preset file. Reporting "applied to the
        // running llama server" here was the lie: the configuration is saved
        // and deferred to a future app-managed server instead.
        var d = OverrideApplyPresentation.Describe(
            reloadSucceeded: true, suspendedOption: null,
            serverRunning: true, serverUsesModelPresets: false);

        Assert.Equal(OverrideApplyOutcome.DeferredToFutureServer, d.Outcome);
        Assert.False(d.IsError);
        Assert.DoesNotContain("aplicados al servidor llama en ejecución", d.StatusText);
        Assert.Contains("se aplicarán cuando haya", d.StatusText);
        Assert.Contains("gestionado por la app", d.StatusText);
    }

    [Fact]
    public void Apply_With_No_Server_Running_Is_Deferred_To_The_Next_Run()
    {
        var d = OverrideApplyPresentation.Describe(
            reloadSucceeded: true, suspendedOption: null,
            serverRunning: false, serverUsesModelPresets: false);

        Assert.Equal(OverrideApplyOutcome.Deferred, d.Outcome);
        Assert.False(d.IsError);
        Assert.Contains("se aplicarán la próxima vez que se ejecute el servidor llama", d.StatusText);
    }
}
