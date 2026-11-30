using HarmonyLib;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Unlocks;
using STS2_Tomorin_Mod.Events;
using STS2_Tomorin_Mod.Stage;
using StageAct = STS2_Tomorin_Mod.Acts.Stage;

namespace STS2_Tomorin_Mod.Patch;

// 原版从全部 Boss 遭遇随机抽取，随后只在新手引导中应用发现顺序。
[HarmonyPatch(typeof(ActModel), nameof(ActModel.GenerateRooms),
    typeof(Rng), typeof(UnlockState), typeof(bool), typeof(bool))]
internal static class StageDefaultBossGenerationPatch
{
    [HarmonyPostfix]
    private static void Postfix(ActModel __instance)
    {
        if (__instance is StageAct)
            __instance.SetBossEncounter(StageAct.DefaultBoss);
    }
}

[HarmonyPatch(typeof(RunState), nameof(RunState.FromSerializable))]
internal static class StageDefaultBossSavePatch
{
    [HarmonyPostfix]
    private static void Postfix(RunState __result)
    {
        for (int index = __result.CurrentActIndex; index < __result.Acts.Count; index++)
        {
            if (__result.Acts[index] is StageAct stage &&
                (index != __result.CurrentActIndex || HasPendingFateChoice(__result)))
            {
                stage.SetBossEncounter(StageAct.DefaultBoss);
            }
        }
    }

    private static bool HasPendingFateChoice(RunState runState)
    {
        int fateRow = StageRouteDefinition.Nodes.TakeWhile(node => node.Kind != StageRouteNodeKind.FateGuidance).Count();
        if (runState.CurrentMapCoord is { } coord && coord.row > fateRow)
            return false;

        // 进入事件时原版先存档。只有已提交的选择才会出现在事件历史里。
        var fateId = ModelDb.GetId<FateGuidance>();
        var stageHistory = runState.MapPointHistory.ElementAtOrDefault(runState.CurrentActIndex);
        return stageHistory == null || !stageHistory.Any(point =>
            point.Rooms.Any(room => room.ModelId == fateId) &&
            point.PlayerStats.Any(player => player.EventChoices.Count > 0));
    }
}
