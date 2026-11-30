using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using static STS2_Tomorin_Mod.Enemy.AllKill.AllKillBossBalance;

namespace STS2_Tomorin_Mod.Powers.EnemyPowers.AllKill;

/// <summary>乐奈按玩家消耗的牌种响应。</summary>
public sealed class AllKillRaanaPower : BasePowerModel
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;
    public override string CustomPackedIconPath => "res://STS2_Tomorin_Mod/images/powers/RaanaInterestPower.png";
    public override string CustomBigIconPath => "res://STS2_Tomorin_Mod/images/powers/big/RaanaInterestPower.png";
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("ExhaustSkillBlock", RaanaExhaustSkillBlock),
        new IntVar("ExhaustAttackVigor", RaanaExhaustAttackVigor)
    ];

    /// <summary>使用当前游戏版本允许生成的原生正式状态，以 ModelId 固定候选次序。</summary>
    public static IReadOnlyList<CardModel> GetStatusCandidates() =>
        ModelDb.CardPool<StatusCardPool>().AllCards
            .Where(card => card.Type == CardType.Status && card.Rarity == CardRarity.Status &&
                card.GetType().Assembly == typeof(StatusCardPool).Assembly && card.CanBeGeneratedInCombat)
            .OrderBy(card => card.Id)
            .ToArray();

    /// <summary>技能、攻击和状态消耗分别兑现格挡、活力或随机状态牌。</summary>
    public override async Task AfterCardExhausted(PlayerChoiceContext choiceContext, CardModel card,
        bool causedByEthereal)
    {
        var player = card.Owner;
        if (!Owner.IsAlive || Owner.CombatState is not { } combat || player.Creature.CombatState != combat)
            return;

        switch (card.Type)
        {
            case CardType.Skill:
                await CreatureCmd.GainBlock(Owner, RaanaExhaustSkillBlock, ValueProp.Unpowered, null);
                break;
            case CardType.Attack:
                await PowerCmd.Apply<VigorPower>(choiceContext, Owner, RaanaExhaustAttackVigor, Owner, null);
                break;
            case CardType.Status:
                if (player.RunState.Rng.CombatCardGeneration.NextItem(GetStatusCandidates()) is { } status)
                    await CardPileCmd.AddGeneratedCardToCombat(combat.CreateCard(status, player), PileType.Discard, null);
                break;
        }
    }
}
