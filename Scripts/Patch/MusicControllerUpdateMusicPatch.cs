using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes.Audio;
using STS2_Tomorin_Mod.Audio;

namespace STS2_Tomorin_Mod.Patch;

[HarmonyPatch(typeof(NRunMusicController), nameof(NRunMusicController.UpdateMusic))]
internal static class MusicControllerUpdateMusicPatch
{
    [HarmonyPostfix]
    private static void Postfix() => CharacterPlaylistSession.Reconcile();
}
