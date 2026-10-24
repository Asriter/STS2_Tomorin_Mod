using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes.Audio;
using MegaCrit.Sts2.Core.Runs;
using STS2_Tomorin_Mod.Audio;

namespace STS2_Tomorin_Mod.Patch;

[HarmonyPatch(typeof(NRunMusicController), nameof(NRunMusicController.SetRunState))]
internal static class CharacterPlaylistBindPatch
{
    [HarmonyPostfix]
    private static void Postfix(NRunMusicController __instance, IRunState runState)
        => CharacterPlaylistSession.BindRun(__instance, runState);
}

[HarmonyPatch(typeof(NRunMusicController), nameof(NRunMusicController._ExitTree))]
internal static class CharacterPlaylistExitPatch
{
    [HarmonyPrefix]
    private static void Prefix(NRunMusicController __instance) => CharacterPlaylistSession.Unbind(__instance);
}

[HarmonyPatch(typeof(RunManager), nameof(RunManager.CleanUp))]
internal static class CharacterPlaylistCleanupPatch
{
    [HarmonyPrefix]
    private static void Prefix() => CharacterPlaylistSession.ResetRun();
}

[HarmonyPatch(typeof(RunManager), nameof(RunManager.OnEnded))]
internal static class CharacterPlaylistEndPatch
{
    [HarmonyPrefix]
    private static void Prefix() => CharacterPlaylistSession.EndRun();
}

[HarmonyPatch(typeof(RunManager), nameof(RunManager.EnterAct))]
internal static class CharacterPlaylistActPatch
{
    [HarmonyPrefix]
    private static void Prefix(int currentActIndex, out CharacterPlaylistSession.ActTransition __state)
        => __state = CharacterPlaylistSession.BeginAct(currentActIndex);

    [HarmonyPostfix]
    private static void Postfix(ref Task __result, CharacterPlaylistSession.ActTransition __state)
        => __result = CharacterPlaylistSession.CompleteAct(__result, __state);
}
