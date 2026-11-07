using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Potions;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using STS2_Tomorin_Mod.Powers.Dialogue;

namespace STS2_Tomorin_Mod.Patch;

/// <summary>只在当前战斗真实持有的剧情能力播放期间阻止手动战斗操作入队。</summary>
[HarmonyPatch]
internal static class TurnDialogueInputPatch
{
    /// <summary>每次读取当前战斗节点所持能力，不保存跨能力或跨战斗的静态播放会话。</summary>
    private static bool IsDialoguePlaying()
    {
        var room = NCombatRoom.Instance;
        if (!GodotObject.IsInstanceValid(room) || room!.IsQueuedForDeletion() || !room.IsInsideTree())
            return false;
        foreach (var creatureNode in room.CreatureNodes)
        {
            if (!GodotObject.IsInstanceValid(creatureNode) || creatureNode.IsQueuedForDeletion())
                continue;
            if (creatureNode.Entity.Powers.OfType<BaseTurnDialoguePower>().Any(power => power.IsPlaying))
                return true;
        }
        return false;
    }

    /// <summary>阻止手牌界面启动新的拖牌或快捷键出牌流程。</summary>
    [HarmonyPrefix]
    [HarmonyPatch(typeof(NPlayerHand), "AreCardActionsAllowed")]
    private static bool AreCardActionsAllowedPrefix(ref bool __result)
    {
        if (!IsDialoguePlaying())
            return true;
        __result = false;
        return false;
    }

    /// <summary>在创建手动出牌动作前拒绝请求，防止剧情结束后补执行。</summary>
    [HarmonyPrefix]
    [HarmonyPatch(typeof(CardModel), nameof(CardModel.TryManualPlay), new[] { typeof(Creature) })]
    private static bool TryManualPlayPrefix(ref bool __result)
    {
        if (!IsDialoguePlaying())
            return true;
        __result = false;
        return false;
    }

    /// <summary>在药水动作创建及排队标记设置之前退出，不留下待执行请求。</summary>
    [HarmonyPrefix]
    [HarmonyPatch(typeof(PotionModel), nameof(PotionModel.EnqueueManualUse), new[] { typeof(Creature) })]
    private static bool EnqueueManualUsePrefix()
    {
        return !IsDialoguePlaying();
    }

    /// <summary>在药水界面开始选择目标前返回已完成任务，不启动新的目标选择。</summary>
    [HarmonyPrefix]
    [HarmonyPatch(typeof(NPotionHolder), nameof(NPotionHolder.UsePotion))]
    private static bool UsePotionPrefix(ref Task __result)
    {
        if (!IsDialoguePlaying())
            return true;
        __result = Task.CompletedTask;
        return false;
    }

    /// <summary>阻止结束回合按钮提交动作，但不改变按钮或原版暂停状态。</summary>
    [HarmonyPrefix]
    [HarmonyPatch(typeof(NEndTurnButton), nameof(NEndTurnButton.CallReleaseLogic))]
    private static bool CallReleaseLogicPrefix()
    {
        return !IsDialoguePlaying();
    }

    /// <summary>覆盖原生新手引导的独立结束回合入口，保持同一播放期限制。</summary>
    [HarmonyPrefix]
    [HarmonyPatch(typeof(NEndTurnButton), nameof(NEndTurnButton.SecretEndTurnLogicViaFtue))]
    private static bool SecretEndTurnLogicViaFtuePrefix()
    {
        return !IsDialoguePlaying();
    }
}
