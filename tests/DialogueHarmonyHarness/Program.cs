using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Potions;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Runs;
using STS2_Tomorin_Mod.Patch;
using STS2_Tomorin_Mod.Powers.Dialogue;

/// <summary>在 net9 托管进程中真实安装生产 Harmony 补丁并验证所有入口。</summary>
internal static class Program
{
    private static int _checks;

    /// <summary>依序安装输入和生命周期补丁，失败时返回非零退出码。</summary>
    private static int Main()
    {
        try
        {
            TestInputPatch();
            TestLifecyclePatch();
            Console.WriteLine($"TURN_DIALOGUE_HARMONY_PASS checks={_checks} runtime={Environment.Version}");
            return 0;
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine(exception);
            return 1;
        }
    }

    /// <summary>真实安装输入属性补丁并逐项核对演出阻止及结束后恢复。</summary>
    private static void TestInputPatch()
    {
        const string id = "STS2_Tomorin_Mod.DialogueHarmonyHarness.Input";
        var harmony = new Harmony(id);
        harmony.CreateClassProcessor(typeof(TurnDialogueInputPatch)).Patch();
        try
        {
            var room = new NCombatRoom();
            NCombatRoom.Instance = room;
            var owner = new Creature();
            room.CreatureNodes.Add(new NCreature { Entity = owner });
            var power = new BaseTurnDialoguePower { IsPlaying = true };
            owner.Powers.Add(power);
            var hand = new NPlayerHand();
            var card = new CardModel();
            var potion = new PotionModel();
            var holder = new NPotionHolder();
            var endTurn = new NEndTurnButton();

            int handQueriesBeforeBlock = hand.QueryCount;
            Check(!hand.AreCardActionsAllowed() && hand.QueryCount == handQueriesBeforeBlock, "演出期间手牌许可入口未拦截。");
            int cardEnqueuesBeforeBlock = card.EnqueueCount;
            Check(!card.TryManualPlay(owner) && card.EnqueueCount == cardEnqueuesBeforeBlock, "演出期间手动出牌仍入队。");
            int potionEnqueuesBeforeBlock = potion.EnqueueCount;
            potion.EnqueueManualUse(owner);
            Check(potion.EnqueueCount == potionEnqueuesBeforeBlock, "演出期间药水仍入队。");
            int potionSelectionsBeforeBlock = holder.UseCount;
            holder.UsePotion().GetAwaiter().GetResult();
            Check(holder.UseCount == potionSelectionsBeforeBlock, "演出期间药水界面仍启动目标选择。");
            int endTurnEnqueuesBeforeBlock = endTurn.EnqueueCount;
            endTurn.CallReleaseLogic();
            Check(endTurn.EnqueueCount == endTurnEnqueuesBeforeBlock, "演出期间普通结束回合入口仍提交动作。");
            int secretEndTurnEnqueuesBeforeBlock = endTurn.EnqueueCount;
            endTurn.SecretEndTurnLogicViaFtue();
            Check(endTurn.EnqueueCount == secretEndTurnEnqueuesBeforeBlock, "演出期间引导结束回合入口仍提交动作。");

            power.IsPlaying = false;
            int handQueriesBeforeRelease = hand.QueryCount;
            Check(hand.AreCardActionsAllowed() && hand.QueryCount > handQueriesBeforeRelease, "结束后手牌原方法没有恢复。");
            int cardEnqueuesBeforeRelease = card.EnqueueCount;
            Check(card.TryManualPlay(owner) && card.EnqueueCount > cardEnqueuesBeforeRelease, "结束后出牌原方法没有恢复。");
            int potionEnqueuesBeforeRelease = potion.EnqueueCount;
            potion.EnqueueManualUse(owner);
            int potionSelectionsBeforeRelease = holder.UseCount;
            holder.UsePotion().GetAwaiter().GetResult();
            int endTurnEnqueuesBeforeRelease = endTurn.EnqueueCount;
            endTurn.CallReleaseLogic();
            Check(endTurn.EnqueueCount > endTurnEnqueuesBeforeRelease, "结束后普通结束回合原方法没有恢复。");
            int secretEndTurnEnqueuesBeforeRelease = endTurn.EnqueueCount;
            endTurn.SecretEndTurnLogicViaFtue();
            Check(endTurn.EnqueueCount > secretEndTurnEnqueuesBeforeRelease, "结束后引导结束回合原方法没有恢复。");
            Check(potion.EnqueueCount > potionEnqueuesBeforeRelease, "结束后药水原方法没有恢复。");
            Check(holder.UseCount > potionSelectionsBeforeRelease, "结束后药水界面原方法没有恢复。");
        }
        finally
        {
            harmony.UnpatchAll(id);
        }
    }

    /// <summary>真实安装生命周期补丁并触发保存清理与实例退树两个独立入口。</summary>
    private static void TestLifecyclePatch()
    {
        const string id = "STS2_Tomorin_Mod.DialogueHarmonyHarness.Lifecycle";
        var harmony = new Harmony(id);
        harmony.CreateClassProcessor(typeof(TurnDialogueLifecyclePatch)).Patch();
        try
        {
            var owner = new Creature();
            var cleanupPower = new BaseTurnDialoguePower { IsPlaying = true };
            owner.Powers.Add(cleanupPower);
            var room = new NCombatRoom();
            room.CreatureNodes.Add(new NCreature { Entity = owner });
            NCombatRoom.Instance = room;
            var manager = new RunManager();
            int cleanupCallsBefore = manager.CleanupCount;
            int cleanupCancellationsBefore = cleanupPower.CombatExitCancelCount;
            manager.CleanUp();
            Check(manager.CleanupCount > cleanupCallsBefore && cleanupPower.WasCancelledForCombatExit && !cleanupPower.IsPlaying,
                "保存清理 Prefix 未取消当前房间能力或未运行原方法。");
            Check(cleanupPower.CombatExitCancelCount > cleanupCancellationsBefore, "保存清理路径没有取消剧情能力。");

            var exitOwner = new Creature();
            var exitPower = new BaseTurnDialoguePower { IsPlaying = true };
            exitOwner.Powers.Add(exitPower);
            var exitRoom = new NCombatRoom();
            exitRoom.CreatureNodes.Add(new NCreature { Entity = exitOwner });
            int exitCallsBefore = exitRoom.ExitTreeCount;
            int exitCancellationsBefore = exitPower.CombatExitCancelCount;
            exitRoom._ExitTree();
            Check(exitRoom.ExitTreeCount > exitCallsBefore && exitPower.WasCancelledForCombatExit && !exitPower.IsPlaying,
                "房间退树 Prefix 未取消该房间能力或未运行原方法。");
            Check(exitPower.CombatExitCancelCount > exitCancellationsBefore, "房间退树路径没有取消剧情能力。");
        }
        finally
        {
            harmony.UnpatchAll(id);
        }
    }

    /// <summary>累计入口行为断言并在失败时提供可定位的错误信息。</summary>
    private static void Check(bool condition, string message)
    {
        _checks++;
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
