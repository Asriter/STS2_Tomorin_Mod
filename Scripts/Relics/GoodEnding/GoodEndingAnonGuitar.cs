using BaseLib.Utils;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.RelicPools;
using STS2_Tomorin_Mod.CardPools;
using STS2_Tomorin_Mod.Cards;
using STS2_Tomorin_Mod.Powers;

namespace STS2_Tomorin_Mod.Relics;

/// <summary>爱音的先古吉他每个个人回合主动生成一次收藏品，独立于原事件遗物。</summary>
[Pool(typeof(EventRelicPool))]
public sealed class GoodEndingAnonGuitar : GoodEndingRelic
{
    private int _usedOnTurn = -1;
    protected override string OriginalIconName => nameof(AnonGuitar);
    public override CardModel CompanionCard => ModelDb.Card<ShiningLightAhead>();

    /// <summary>获得先古吉他时解除剧情守护，并通过原生命令回复生命上限的一半，再赠送召唤牌。</summary>
    public override async Task AfterObtained()
    {
        if (Owner.Creature.GetPower<StoryLockHpPower>() is { } protection)
            await PowerCmd.Remove(protection);
        if (Owner.Creature.IsAlive)
            await CreatureCmd.Heal(Owner.Creature, Owner.Creature.MaxHp * 0.5m);
        await base.AfterObtained();
    }

    /// <summary>战斗、个人操作阶段与消耗状态均满足时才允许主动使用。</summary>
    public bool CanActivate => !IsCanonical && !HasBeenRemovedFromState && !IsMelted &&
        Owner.Relics.Contains(this) && Owner.Creature.IsAlive && Owner.Creature.CombatState is { } combat &&
        CombatManager.Instance.IsInProgress && !CombatManager.Instance.IsEnding &&
        CombatManager.Instance.IsPartOfPlayerTurn(Owner) && !CombatManager.Instance.IsPlayerReadyToEndTurn(Owner) &&
        Owner.PlayerCombatState is { Phase: PlayerTurnPhase.Play } state && _usedOnTurn != state.TurnNumber;

    /// <summary>新战斗不继承上场同编号回合的使用记录。</summary>
    public override Task BeforeCombatStart()
    {
        _usedOnTurn = -1;
        Status = RelicStatus.Normal;
        return Task.CompletedTask;
    }

    /// <summary>个人回合开始恢复图标；额外回合使用个人 TurnNumber 区分。</summary>
    public override Task BeforeHandDraw(Player player, PlayerChoiceContext ctx, ICombatState combatState)
    {
        if (player == Owner) Status = RelicStatus.Normal;
        return Task.CompletedTask;
    }

    /// <summary>队列执行时再次检查回合，拒绝连点、过期请求及失去遗物后的请求。</summary>
    public async Task<bool> Activate(PlayerChoiceContext ctx, int requestedTurn)
    {
        if (!Owner.Relics.Contains(this) || !CanActivate || Owner.PlayerCombatState!.TurnNumber != requestedTurn)
            return false;
        var choices = ModelDb.CardPool<CollectionsCardPool>().AllCards.ToList();
        if (choices.Count == 0) return false;
        _usedOnTurn = requestedTurn;
        Status = RelicStatus.Disabled;
        var template = Owner.RunState.Rng.CombatCardGeneration.NextItem(choices)!;
        var card = Owner.Creature.CombatState!.CreateCard(template, Owner);
        Flash();
        await CardPileCmd.AddGeneratedCardToCombat(card, PileType.Hand, Owner);
        return true;
    }
}
