using HarmonyLib;
using MegaCrit.Sts2.Core.Assets;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.TestSupport;
using STS2_Tomorin_Mod.Encounters;

namespace STS2_Tomorin_Mod.Patch;

[HarmonyPatch(typeof(Creature), nameof(Creature.CreateVisuals))]
internal static class AllKillPlayerVisualsPatch
{
    [HarmonyPrefix]
    private static bool CreateShadowVisuals(Creature __instance, ref NCreatureVisuals? __result)
    {
        if (TestMode.IsOn || !BandAllKillBoss.UsesShadowPlayerVisuals(__instance))
            return true;

        __result = PreloadManager.Cache.GetScene(BandAllKillBoss.PlayerVisualPath).Instantiate<NCreatureVisuals>();
        return false;
    }
}
