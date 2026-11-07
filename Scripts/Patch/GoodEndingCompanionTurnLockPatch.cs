using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Nodes.Combat;
using STS2_Tomorin_Mod.Powers;

namespace STS2_Tomorin_Mod.Patch;

/// <summary>按钮提交与权威结束回合入口共同读取玩家自己的隐藏能力。</summary>
[HarmonyPatch]
public static class GoodEndingCompanionTurnLockPatch
{
    public static IEnumerable<MethodBase> TargetMethods() =>
    [AccessTools.Method(typeof(PlayerCmd), nameof(PlayerCmd.EndTurn)),
     AccessTools.Method(typeof(CombatManager), nameof(CombatManager.SetReadyToEndTurn))];

    public static bool Prefix(Player player) => !GoodEndingCompanionTurnLockPower.BlocksEndTurn(player);
}

[HarmonyPatch]
public static class GoodEndingCompanionTurnLockButtonPatch
{
    public static IEnumerable<MethodBase> TargetMethods() =>
    [AccessTools.Method(typeof(NEndTurnButton), nameof(NEndTurnButton.CallReleaseLogic)),
     AccessTools.Method(typeof(NEndTurnButton), nameof(NEndTurnButton.SecretEndTurnLogicViaFtue))];

    public static bool Prefix(CombatState? ____combatState) =>
        ____combatState is null || !GoodEndingCompanionTurnLockPower.BlocksEndTurn(LocalContext.GetMe(____combatState));
}
