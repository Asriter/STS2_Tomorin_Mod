using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes.Audio;

namespace STS2_Tomorin_Mod.Audio;

/// <summary>Music-only FMOD operations; ambience and bank ownership stay with the game.</summary>
internal static class RunMusicBridge
{
    internal static bool Bypass { get; private set; }
    private static Node? Proxy(NRunMusicController? controller) =>
        controller != null && GodotObject.IsInstanceValid(controller)
            ? Traverse.Create(controller).Field<Node>("_proxy").Value : null;

    internal static bool Ready(NRunMusicController? controller)
        => !NonInteractiveMode.IsActive && Proxy(controller) is { } proxy && GodotObject.IsInstanceValid(proxy);

    internal static void StopNative(NRunMusicController? controller)
    {
        if (Ready(controller)) Proxy(controller)!.Call("stop_music");
    }

    internal static void Restore(NRunMusicController? controller)
    {
        if (!Ready(controller)) return;
        Bypass = true;
        try
        {
            controller!.UpdateMusic(); // Ensure the current act's bank is loaded.
            controller.StopCustomMusic(); // UpdateMusic alone is a no-op for a cached track.
            controller.UpdateTrack();
        }
        finally { Bypass = false; }
    }
}
