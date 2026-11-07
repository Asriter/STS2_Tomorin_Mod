using HarmonyLib;
using MegaCrit.Sts2.Core.Rooms;
using STS2_Tomorin_Mod.Events;

namespace STS2_Tomorin_Mod.Patch;

/// <summary>让原版胜利 UI、进度和房间生命周期识别第四层电影结局。</summary>
[HarmonyPatch(typeof(AbstractRoom), nameof(AbstractRoom.IsVictoryRoom), MethodType.Getter)]
internal static class StageEndingVictoryRoomPatch
{
    [HarmonyPostfix]
    private static void Postfix(AbstractRoom __instance, ref bool __result)
    {
        if (__instance is EventRoom { CanonicalEvent: StageEnding })
            __result = true;
    }
}
