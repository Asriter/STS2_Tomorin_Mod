using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes.Audio;
using STS2_Tomorin_Mod.Audio;

namespace STS2_Tomorin_Mod.Patch;

/// <summary>将本体音乐音量变化同步到 Godot 自定义音乐播放器。</summary>
[HarmonyPatch(typeof(NAudioManager), nameof(NAudioManager.SetBgmVol))]
internal static class CustomAudioVolumePatch
{
    [HarmonyPostfix]
    private static void Postfix(float volume)
    {
        CustomAudioController.ApplyBgmVolume(volume);
    }
}
