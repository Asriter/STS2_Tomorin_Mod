using MegaCrit.Sts2.Core.DevConsole;
using MegaCrit.Sts2.Core.DevConsole.ConsoleCommands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Debug;
using STS2_Tomorin_Mod.Vfx;

namespace STS2_Tomorin_Mod.Commands;

/// <summary>Discovered by the game's normal mod command scan; no registration patch is needed.</summary>
public sealed class ScreenBreakConsoleCmd : AbstractConsoleCmd
{
    public override string CmdName => "tomorin_screenbreak";
    public override string Args => "[status|cancel]";
    public override string Description => "Test snapshot slash, cracks, shatter, 1s blackout and recovery. Esc cancels.";
    public override bool IsNetworked => false;
    public override bool DebugOnly => false;

    public override CmdResult Process(Player? issuingPlayer, string[] args)
    {
        if (args.Length == 1 && args[0].Equals("status", StringComparison.OrdinalIgnoreCase))
            return new CmdResult(true, ScreenBreakFx.Active is { } active
                ? $"{active.Phase}; captures={active.CapturedFrames}; fragments={active.FragmentCount}"
                : "Screen break is idle.");
        if (args.Length == 1 && args[0].Equals("cancel", StringComparison.OrdinalIgnoreCase))
        {
            ScreenBreakFx.CancelCurrent();
            return new CmdResult(true, "Screen break cancelled.");
        }
        if (args.Length != 0) return new CmdResult(false, "Usage: tomorin_screenbreak [status|cancel]");
        if (NGame.Instance is not { } game) return new CmdResult(false, "The game viewport is not ready.");
        if (ScreenBreakFx.Active != null) return new CmdResult(false, "A screen break is already playing.");

        if (NDevConsole.IsConsoleVisible) NDevConsole.Instance.HideConsole();
        // Binding to the run also cancels/cleans up if that run is unloaded during the presentation.
        Godot.Node host = (Godot.Node?)NRun.Instance ?? game;
        return new CmdResult(ObservePlayback(ScreenBreakFx.PlayAsync(host)), true, "Playing screen break (local visual test). Esc cancels.");
    }

    private static async Task ObservePlayback(Task playback)
    {
        try { await playback; }
        catch (OperationCanceledException) { /* Esc/host exit is a normal test cancellation. */ }
        catch (Exception exception) { MainFile.Logger.Error($"Screen break test failed: {exception}"); }
    }
}
