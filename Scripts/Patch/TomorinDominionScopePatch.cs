using HarmonyLib;
using MegaCrit.Sts2.Core.Models.Dread;
using MegaCrit.Sts2.Core.Runs;
using STS2_Tomorin_Mod.Dread;

namespace STS2_Tomorin_Mod.Patch;

[HarmonyPatch(typeof(RunState), nameof(RunState.SetDominion))]
internal static class TomorinDominionScopePatch
{
    private static void Prefix(RunState __instance, ref DominionModel? dominion)
    {
        // Stage can reuse these bosses after the first three acts, including on save reload.
        if (__instance.CurrentActIndex >= 3 && dominion is TomorinDominion)
            dominion = null;
    }
}
