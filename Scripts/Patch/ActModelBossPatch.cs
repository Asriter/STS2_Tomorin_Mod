using BaseLib.Config;
using HarmonyLib;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using STS2_Tomorin_Mod.Encounters;

namespace STS2_Tomorin_Mod.Patch;

[HarmonyPatch(typeof(ActModel), "AllBossEncounters", MethodType.Getter)]
public class ActModelBossPatch
{
    [HarmonyPriority(Priority.Last)]
    [HarmonyPostfix]
    private static void Postfix(ActModel __instance, ref IEnumerable<EncounterModel> __result)
    {
        __result = ApplyBossConfig(__instance, __result);
    }

    internal static IEnumerable<EncounterModel> ApplyBossConfig(
        object act, IEnumerable<EncounterModel> originalBosses)
    {
        if (!TomorinModConfig.LoadModBoss)
            return originalBosses;

        EncounterModel[] modBosses = act switch
        {
            Underdocks => [ModelDb.Encounter<AnonBoss>()],
            Overgrowth => [ModelDb.Encounter<TakiBoss>()],
            Hive => [ModelDb.Encounter<SoyoBoss>(), ModelDb.Encounter<RaanaBoss>()],
            Glory => [ModelDb.Encounter<CrychicPhatomBoss>(), ModelDb.Encounter<OblivionisBoss>()],
            _ => []
        };

        if (modBosses.Length == 0)
            return originalBosses;

        // 交由游戏自身的 Boss 选择流程抽取，沿用原有种子和发现顺序规则。
        return TomorinModConfig.RandomLoadModBoss
            ? originalBosses.Concat(modBosses).DistinctBy(boss => boss.Id).ToArray()
            : modBosses;
    }
}
