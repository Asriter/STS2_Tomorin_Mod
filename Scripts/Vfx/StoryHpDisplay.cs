using System.Reflection;
using System.Runtime.CompilerServices;
using Godot;
using HarmonyLib;
using MegaCrit.sts2.Core.Nodes.TopBar;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.TestSupport;
using STS2_Tomorin_Mod.Powers;

namespace STS2_Tomorin_Mod.Vfx;

/// <summary>按玩家记录弱引用视图，让真实生命不变时也能刷新；不持有场景节点或订阅全局事件。</summary>
public static class StoryHpDisplay
{
    private sealed class Views
    {
        public List<WeakReference<NHealthBar>> HealthBars { get; } = [];
        public List<WeakReference<NTopBarHp>> TopBars { get; } = [];
    }

    private static readonly ConditionalWeakTable<Creature, Views> RegisteredViews = new();
    private static readonly MethodInfo UpdateTopBar = AccessTools.Method(typeof(NTopBarHp), "UpdateHealth");

    public static void Register(Creature creature, NHealthBar view) =>
        RegisteredViews.GetOrCreateValue(creature).HealthBars.Add(new(view));

    public static void Register(Creature creature, NTopBarHp view) =>
        RegisteredViews.GetOrCreateValue(creature).TopBars.Add(new(view));

    public static string? GetText(Creature creature) =>
        creature.GetPower<StoryLockHpPower>()?.GetDisplayedHp() is { } hp ? $"{hp}/{creature.MaxHp}" : null;

    // 项目含本体同名 MegaLabel 源文件；按实际节点类型调用，避免补丁参数绑定到 Mod 内的同名类型。
    public static void SetText(Label label, string text) =>
        AccessTools.Method(label.GetType(), "SetTextAutoSize").Invoke(label, [text]);

    public static void Refresh(Creature creature)
    {
        if (TestMode.IsOn || NonInteractiveMode.IsActive || !RegisteredViews.TryGetValue(creature, out Views? views))
            return;
        views.HealthBars.RemoveAll(reference => !reference.TryGetTarget(out NHealthBar? view) || !GodotObject.IsInstanceValid(view));
        views.TopBars.RemoveAll(reference => !reference.TryGetTarget(out NTopBarHp? view) || !GodotObject.IsInstanceValid(view));
        foreach (var reference in views.HealthBars)
            if (reference.TryGetTarget(out var view) && view.IsInsideTree()) view.RefreshValues();
        foreach (var reference in views.TopBars)
            if (reference.TryGetTarget(out var view) && view.IsInsideTree()) UpdateTopBar.Invoke(view, [0, 0]);
    }
}
