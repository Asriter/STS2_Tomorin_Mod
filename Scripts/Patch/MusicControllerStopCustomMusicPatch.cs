using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes.Audio;
using STS2_Tomorin_Mod.Audio;

namespace STS2_Tomorin_Mod.Patch;

[HarmonyPatch(typeof(NRunMusicController), "StopCustomMusic")]
public class MusicControllerStopCustomMusicPatch
{
    [HarmonyPrefix]
    private static bool Prefix() => RunMusicBridge.Bypass
        || CustomAudioController.Owner != CustomAudioController.BgmOwner.CharacterPlaylist;

    [HarmonyPostfix]
    private static void Postfix()
    {
        CharacterPlaylistSession.CustomMusicStopped();
    }
}
