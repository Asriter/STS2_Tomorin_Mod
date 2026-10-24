using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models.Powers;
using STS2_Tomorin_Mod.Powers;

namespace STS2_Tomorin_Mod.Patch;

/// <summary>伤害额度 Buff 存在期间，灾厄不能把持有者选为斩杀目标。</summary>
[HarmonyPatch(typeof(DoomPower), "IsOwnerDoomed")]
internal static class EnemyMaxDamageReceivedDoomEligibilityPatch
{
    [HarmonyPrefix]
    private static bool Prefix(DoomPower __instance, ref bool __result)
    {
        if (!__instance.Owner.HasPower<EnemyMaxDamageReceivedPower>())
            return true;

        __result = false;
        return false;
    }
}

/// <summary>同时保护直接调用 DoomKill 的路径，保留其他目标的原版批量斩杀。</summary>
[HarmonyPatch(typeof(DoomPower), nameof(DoomPower.DoomKill))]
internal static class EnemyMaxDamageReceivedDoomKillPatch
{
    [HarmonyPrefix]
    private static void Prefix(ref IReadOnlyList<Creature> creatures)
    {
        if (creatures.Any(creature => creature.HasPower<EnemyMaxDamageReceivedPower>()))
        {
            creatures = creatures
                .Where(creature => !creature.HasPower<EnemyMaxDamageReceivedPower>())
                .ToArray();
        }
    }
}
