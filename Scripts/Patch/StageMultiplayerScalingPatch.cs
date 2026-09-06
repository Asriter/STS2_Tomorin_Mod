using HarmonyLib;
using MegaCrit.Sts2.Core.Models.Singleton;
using MegaCrit.Sts2.Core.Runs;

namespace STS2_Tomorin_Mod.Patch;

/// <summary>
/// 舞台第四章复用第三章的多人生命与格挡倍率，仅映射本次缩放调用的章节参数。
/// </summary>
[HarmonyPatch(typeof(MultiplayerScalingModel), nameof(MultiplayerScalingModel.GetMultiplayerScaling))]
internal static class StageMultiplayerScalingPatch
{
    [HarmonyPrefix]
    private static void Prefix(ref int actIndex)
    {
        var runState = RunManager.Instance?.DebugOnlyGetState();
        if (actIndex == 3 &&
            runState?.CurrentActIndex == actIndex &&
            runState.Act is Acts.Stage)
        {
            // 原版仅支持 0～2；继续由原版区分精英与 Boss，保留真实章节索引用于地图与存档。
            actIndex = 2;
        }
    }
}
