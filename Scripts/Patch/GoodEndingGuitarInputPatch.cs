using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Relics;
using MegaCrit.Sts2.Core.Nodes.Screens.Capstones;
using MegaCrit.Sts2.Core.Nodes.Screens.Overlays;
using MegaCrit.Sts2.Core.Runs;
using STS2_Tomorin_Mod.GameActions;
using STS2_Tomorin_Mod.Relics;
using STS2_Tomorin_Mod.Powers.Dialogue;

namespace STS2_Tomorin_Mod.Patch;

/// <summary>仅为先古爱音吉他的背包图标接入右键；不修改原事件遗物或其他遗物输入。</summary>
[HarmonyPatch(typeof(NClickableControl), nameof(NClickableControl._GuiInput))]
internal static class GoodEndingGuitarInputPatch
{
    /// <summary>沿用 Temari 耳机交互：右键按下提交，松开消费；左键保留原生遗物详情。</summary>
    [HarmonyPrefix]
    private static bool Prefix(NClickableControl __instance, InputEvent inputEvent)
    {
        if (__instance is not NRelicInventoryHolder holder ||
            inputEvent is not InputEventMouseButton { ButtonIndex: MouseButton.Right } mouse ||
            holder.Relic?.Model is not GoodEndingAnonGuitar relic) return true;
        if (mouse.Pressed && holder.IsEnabled && holder.IsVisibleInTree()) TryActivate(relic);
        holder.AcceptEvent();
        return false;
    }

    /// <summary>界面锁仅控制本地输入；同步端的效果不读取各端可能不同的界面状态。</summary>
    private static void TryActivate(GoodEndingAnonGuitar relic)
    {
        if (relic.IsCanonical || !LocalContext.IsMe(relic.Owner) || !relic.CanActivate ||
            CombatManager.Instance.PlayerActionsDisabled ||
            relic.Owner.Creature.CombatState!.Creatures.SelectMany(creature => creature.Powers)
                .OfType<BaseTurnDialoguePower>().Any(power => power.IsPlaying) ||
            RunManager.Instance.ActionExecutor.CurrentlyRunningAction is not null ||
            NOverlayStack.Instance?.ScreenCount > 0 || NCapstoneContainer.Instance?.InUse == true ||
            NPlayerHand.Instance?.IsInCardSelection == true || NPlayerHand.Instance?.InCardPlay == true ||
            NPlayerHand.Instance?.PeekButton.IsPeeking == true || NTargetManager.Instance?.IsInSelection == true) return;
        var player = relic.Owner;
        RunManager.Instance.ActionQueueSynchronizer.RequestEnqueue(new ActivateGoodEndingGuitarAction(player,
            player.Relics.ToList().IndexOf(relic), player.PlayerCombatState!.TurnNumber));
    }
}
