using Godot;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.TestSupport;

namespace STS2_Tomorin_Mod.Commands;

/// <summary>剧情奖励逐项展示，快速和瞬间模式也保留发放后的半秒停顿。</summary>
internal static class StoryRewardPacer
{
    public static async Task AfterGrant()
    {
        if (TestMode.IsOn || NonInteractiveMode.IsActive) return;
        var tree = (SceneTree)Engine.GetMainLoop();
        await tree.ToSignal(tree.CreateTimer(0.5, ignoreTimeScale: true), SceneTreeTimer.SignalName.Timeout);
    }
}
