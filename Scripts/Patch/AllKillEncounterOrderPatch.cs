using HarmonyLib;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Runs;
using STS2_Tomorin_Mod.Encounters;

namespace STS2_Tomorin_Mod.Patch;

/// <summary>将原生房间传入的 Run 提供给没有 Run 参数的皆杀敌人生成器。</summary>
[HarmonyPatch(typeof(EncounterModel), nameof(EncounterModel.GenerateMonstersWithSlots))]
internal static class AllKillEncounterOrderPatch
{
    /// <summary>仅为皆杀遭遇初始化顺序，普通进入与完成房恢复复用同一个入口。</summary>
    [HarmonyPrefix]
    private static void InitializeAllKillOrder(EncounterModel __instance, IRunState runState)
    {
        if (__instance is BandAllKillBoss relay)
            relay.InitializeOrder(runState);
    }
}
