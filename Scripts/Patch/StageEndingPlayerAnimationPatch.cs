using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Assets;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Screens.GameOverScreen;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using STS2_Tomorin_Mod.Encounters;
using STS2_Tomorin_Mod.Events;
using STS2_Tomorin_Mod.Stage;

namespace STS2_Tomorin_Mod.Patch;

/// <summary>在原版结算布局中为直面未来和皆杀播放循环待机。</summary>
[HarmonyPatch(typeof(NGameOverScreen), "MoveCreaturesToDifferentLayerAndDisableUi")]
internal static class StageEndingPlayerAnimationPatch
{
    [HarmonyPrefix]
    private static bool Prefix(RunState ____runState, RunHistory ____history, Player ____localPlayer,
        Control ____creatureContainer)
    {
        if (!____history.Win || ____history.WasAbandoned ||
            ____runState.CurrentRoom is not EventRoom { CanonicalEvent: StageEnding })
            return true;

        // 不写入历史的对局仍有本局的地图路线供结算识别。
        var boss = StageVictoryHistory.GetFinalBoss(____history)
            ?? StageVictoryHistory.GetFinalBoss(____runState.Acts.Select(act => act.Id), ____runState.MapPointHistory);
        bool useShadow = boss == ModelDb.GetId<BandAllKillBoss>();
        if (!useShadow && boss != ModelDb.GetId<TrueShadowTomorinBoss>())
            return true;

        AddEndingVisuals(____localPlayer, ____creatureContainer, useShadow);
        return false;
    }

    private static void AddEndingVisuals(Player player, Control container, bool useShadow)
    {
        // 两条路线都是单人事件结局，沿用原版事件结算的单人站位。
        var visuals = useShadow
            ? PreloadManager.Cache.GetScene(BandAllKillBoss.PlayerVisualPath).Instantiate<NCreatureVisuals>()
            : player.Creature.CreateVisuals();
        if (visuals is null)
            return;

        container.AddChildSafely(visuals);
        visuals.Position = container.Size * 0.5f + new Vector2(0, 200);
        visuals.SpineAnimation.SetAnimation(useShadow ? "idle-1" : "idle_loop", loop: true);
    }
}
