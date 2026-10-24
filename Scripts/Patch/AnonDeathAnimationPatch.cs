using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Nodes.Combat;
using STS2_Tomorin_Mod.Enemy;

namespace STS2_Tomorin_Mod.Patch;

/// <summary>爱音锁血转阶段与存活逃走不进入原生死亡表现，真正死亡仍沿用原流程。</summary>
[HarmonyPatch(typeof(NCreature), nameof(NCreature.StartDeathAnim))]
public static class AnonDeathAnimationPatch
{
    public static bool ShouldSkipDeathAnimation(Creature creature, bool shouldRemove) =>
        creature.Monster is Anon && (!shouldRemove || !creature.IsDead);

    [HarmonyPrefix]
    private static bool BeforeDeathAnimation(NCreature __instance, bool shouldRemove, ref float __result)
    {
        if (!ShouldSkipDeathAnimation(__instance.Entity, shouldRemove))
        {
            return true;
        }

        // 整体跳过，避免关闭可交互状态、冻结意图或等待并不存在的死亡动作。
        __result = 0f;
        return false;
    }
}
