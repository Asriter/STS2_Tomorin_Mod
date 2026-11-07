using System.Diagnostics;
using Godot;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.TestSupport;

namespace STS2_Tomorin_Mod.Commands;

/// <summary>原生伤害等待计入刀间隔，只补足剩余时间；动画与受击特效无需播放完成。</summary>
public sealed class StorySlashPacer
{
    public const double HitIntervalSeconds = 0.2;
    private long? _lastHitTimestamp;

    public async Task BeforeHit()
    {
        if (TestMode.IsOn || NonInteractiveMode.IsActive) return;
        if (_lastHitTimestamp is { } previous)
        {
            double remaining = HitIntervalSeconds - Stopwatch.GetElapsedTime(previous).TotalSeconds;
            while (remaining > 0)
            {
                var tree = (SceneTree)Engine.GetMainLoop();
                // 剧情节奏不受快速/瞬间模式影响；保持 Godot 主线程等待，不并发伤害任务。
                await tree.ToSignal(tree.CreateTimer(remaining, ignoreTimeScale: true), SceneTreeTimer.SignalName.Timeout);
                // 首帧或长帧可能把创建前的帧时长计入 Timer；以单调时钟复核，避免提前出刀。
                remaining = HitIntervalSeconds - Stopwatch.GetElapsedTime(previous).TotalSeconds;
            }
        }
        _lastHitTimestamp = Stopwatch.GetTimestamp();
    }
}
