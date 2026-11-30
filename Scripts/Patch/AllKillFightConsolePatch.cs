using HarmonyLib;
using MegaCrit.Sts2.Core.DevConsole;
using MegaCrit.Sts2.Core.DevConsole.ConsoleCommands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Runs;
using STS2_Tomorin_Mod.Encounters;
using STS2_Tomorin_Mod.Relics.AllKill;

namespace STS2_Tomorin_Mod.Patch;

/// <summary>只在原版 fight 直跳皆杀时先补齐遗物栏，供正式遭遇生成和遗物损坏使用。</summary>
[HarmonyPatch(typeof(FightConsoleCmd), nameof(FightConsoleCmd.Process))]
internal static class AllKillFightConsolePatch
{
    [HarmonyPrefix]
    private static bool Prefix(FightConsoleCmd __instance, Player? issuingPlayer, string[] args, ref CmdResult __result)
    {
        if (!FightConsoleCmd.TryParseFightArgs(args, out var parsed, out _) ||
            !string.Equals(parsed.EncounterId, ModelDb.GetId<BandAllKillBoss>().Entry, StringComparison.OrdinalIgnoreCase))
            return true;

        RunManager manager = RunManager.Instance;
        RunState? run = manager.DebugOnlyGetState();
        if (run is null)
            return true;

        if (run.Players.Count != 1 || !manager.IsSingleplayerOrFakeMultiplayer)
        {
            __result = new CmdResult(false, "皆杀直跳仅支持单人游戏。");
            return false;
        }

        if (manager.IsChangingRooms || manager.IsCleaningUp || manager.HasRunEnded)
        {
            __result = new CmdResult(false, "当前无法切换战斗房间。");
            return false;
        }

        Player player = run.Players[0];
        if (!AllKillInstrumentSetup.TryGetMissing(player, out var missing, out var duplicate))
        {
            __result = new CmdResult(false, $"皆杀直跳无法使用有重复乐器家族的遗物栏（{duplicate}）。");
            return false;
        }

        if (missing.Length == 0)
            return true;

        __result = new CmdResult(
            AddMissingInstrumentsAndFight(__instance, issuingPlayer, args, run, player, missing),
            true, "补齐皆杀测试用乐器并进入遭遇。");
        return false;
    }

    private static async Task AddMissingInstrumentsAndFight(
        FightConsoleCmd command, Player? issuingPlayer, string[] args, RunState run, Player player, RelicModel[] missing)
    {
        await AllKillInstrumentSetup.ObtainMissing(player, missing);

        if (!ReferenceEquals(RunManager.Instance.DebugOnlyGetState(), run))
            return;

        if (missing.Any(relic => !player.Relics.Any(owned => owned.Id == relic.Id)))
            throw new InvalidOperationException("未能补齐皆杀测试用乐器。");

        // 遗物已齐全，重入后让原生命令处理随机种子和进入房间。
        CmdResult result = command.Process(issuingPlayer, args);
        if (result.task is { } entry)
            await entry;
    }
}
