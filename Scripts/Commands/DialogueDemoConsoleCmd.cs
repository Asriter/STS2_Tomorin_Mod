using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.DevConsole;
using MegaCrit.Sts2.Core.DevConsole.ConsoleCommands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Nodes.Debug;
using STS2_Tomorin_Mod.Powers.Dialogue;

namespace STS2_Tomorin_Mod.Commands;

/// <summary>通过原生命令扫描提供本地演示入口，不修改正式敌人或战斗初始化流程。</summary>
public sealed class DialogueDemoConsoleCmd : AbstractConsoleCmd
{
    public override string CmdName => "tomorin_dialogue";
    public override string Args => "";
    public override string Description => "演示双方初始对话及首次阵营交换后的敌人台词；点击逐句快进。";
    public override bool IsNetworked => false;
    public override bool DebugOnly => false;

    /// <summary>确认单人战斗可用后收起控制台，并把原生施加等待交给控制台任务链。</summary>
    public override CmdResult Process(Player? issuingPlayer, string[] args)
    {
        if (args.Length != 0)
            return new CmdResult(false, "用法：tomorin_dialogue");
        if (!CombatManager.Instance.IsInProgress)
            return new CmdResult(false, "请先进入单人战斗。");
        var combat = CombatManager.Instance.DebugOnlyGetState();
        if (!DialoguePowerCmd.IsSupportedCombat(combat))
            return new CmdResult(false, "演示仅支持单人交互战斗。");
        var owner = combat.Creatures.FirstOrDefault(creature => creature.IsEnemy && creature.IsAlive);
        if (owner is null)
            return new CmdResult(false, "当前没有可用的敌人。");
        if (NDevConsole.IsConsoleVisible)
            NDevConsole.Instance.HideConsole();
        return new CmdResult(
            DialoguePowerCmd.ApplyOnce<DemoTurnDialoguePower>(new BlockingPlayerChoiceContext(), owner),
            true, "开始播放演示对话。");
    }
}
