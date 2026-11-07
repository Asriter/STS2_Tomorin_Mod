using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Runs;
using STS2_Tomorin_Mod.Powers.Dialogue;

namespace STS2_Tomorin_Mod.Patch;

/// <summary>在原生退出前清理当前战斗的剧情能力，覆盖尚未创建或已关闭遮罩的阶段。</summary>
[HarmonyPatch]
internal static class TurnDialogueLifecyclePatch
{
    /// <summary>保存退出先取消局部等待，再让原版清空战斗和动作队列。</summary>
    [HarmonyPrefix]
    [HarmonyPatch(typeof(RunManager), nameof(RunManager.CleanUp))]
    private static void BeforeRunCleanup()
    {
        CancelOwnedDialogue(NCombatRoom.Instance);
    }

    /// <summary>房间退树时从原实例取得能力，不依赖已经可能失效的全局房间引用。</summary>
    [HarmonyPrefix]
    [HarmonyPatch(typeof(NCombatRoom), nameof(NCombatRoom._ExitTree))]
    private static void BeforeRoomExit(NCombatRoom __instance)
    {
        CancelOwnedDialogue(__instance);
    }

    /// <summary>只清理该房间真实持有的能力，不建立全局会话或等待自己的动作队列。</summary>
    private static void CancelOwnedDialogue(NCombatRoom? room)
    {
        if (!GodotObject.IsInstanceValid(room))
            return;
        var powers = room!.CreatureNodes
            .Where(node => GodotObject.IsInstanceValid(node) && node.Entity is not null)
            .SelectMany(node => node.Entity.Powers)
            .OfType<BaseTurnDialoguePower>()
            .ToArray();
        foreach (var power in powers)
            power.CancelForCombatExit();
    }
}
