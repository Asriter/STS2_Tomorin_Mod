using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using static STS2_Tomorin_Mod.Enemy.AllKill.AllKillBossBalance;

namespace STS2_Tomorin_Mod.Powers.EnemyPowers.AllKill;

/// <summary>玩家回合结束时，按该回合打出的攻击牌和技能牌结算。</summary>
public sealed class AllKillRaanaTurnEndPower : BasePowerModel
{
    private int _blockOnNextTurn;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;
    public override string CustomPackedIconPath => "res://STS2_Tomorin_Mod/images/powers/RaanaRisingMoodPower.png";
    public override string CustomBigIconPath => "res://STS2_Tomorin_Mod/images/powers/big/RaanaRisingMoodPower.png";
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("NoAttackVigor", RaanaNoAttackVigor),
        new IntVar("NoSkillBlock", RaanaNoSkillBlock)
    ];

    /// <summary>使用本体已完成出牌记录，包括乐奈接力登场前同一玩家回合里的出牌。</summary>
    public override async Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (side != CombatSide.Player || !Owner.IsAlive || Owner.CombatState is not { } combat ||
            combat.Players.SingleOrDefault() is not { } player || !participants.Contains(player.Creature))
            return;

        var playedTypes = CombatManager.Instance.History.CardPlaysFinished
            .Where(entry => entry.Actor == player.Creature && entry.HappenedThisTurn(combat))
            .Select(entry => entry.CardPlay.Card.Type).ToHashSet();
        if (!playedTypes.Contains(CardType.Skill))
            _blockOnNextTurn += RaanaNoSkillBlock;
        if (!playedTypes.Contains(CardType.Attack))
            await PowerCmd.Apply<VigorPower>(choiceContext, Owner, RaanaNoAttackVigor, Owner, null);
    }

    /// <summary>乐奈下一次实际开始敌方回合且本体清理旧格挡后兑现待发格挡。</summary>
    public override async Task AfterSideTurnStart(CombatSide side, IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (_blockOnNextTurn == 0 || side != Owner.Side || !Owner.IsAlive || !participants.Contains(Owner))
            return;

        int amount = _blockOnNextTurn;
        _blockOnNextTurn = 0;
        await CreatureCmd.GainBlock(Owner, amount, ValueProp.Unpowered, null);
    }
}
