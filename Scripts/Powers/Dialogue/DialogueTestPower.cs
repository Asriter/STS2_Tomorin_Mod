using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using STS2_Tomorin_Mod.Commands;

namespace STS2_Tomorin_Mod.Powers.Dialogue;

/// <summary>施加给敌人的测试入口，在自身回合开始时启动影灯对话。</summary>
public sealed class DialogueTestPower : BasePowerModel
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;
    public override string CustomPackedIconPath =>
        "res://STS2_Tomorin_Mod/images/powers/TomoriFormPower.png";
    public override string? CustomBigIconPath =>
        "res://STS2_Tomorin_Mod/images/powers/big/TomoriFormPower.png";

    /// <summary>等待阵营切换完成，确保对话 turn 0 记录的是敌方回合。</summary>
    public override async Task AfterSideTurnStart(CombatSide side, IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (!Owner.IsEnemy || !Owner.IsAlive || side != CombatSide.Enemy ||
            !ReferenceEquals(combatState, Owner.CombatState) || !participants.Contains(Owner))
            return;

        await DialoguePowerCmd.ApplyOnce<ShadowTomoriDialoguePower>(
            new BlockingPlayerChoiceContext(), Owner, Owner);
    }
}
