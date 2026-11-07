using MegaCrit.Sts2.Core.ValueProps;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using STS2_Tomorin_Mod.Cards;

namespace STS2_Tomorin_Mod.Powers;

/// <summary>仅追忆系列绕过人工制品；其他 Debuff 保持原版行为。</summary>
public interface ITrueShadowRecollectionPower;

public abstract class TrueShadowPower : BasePowerModel
{
    public override string CustomPackedIconPath => "res://STS2_Tomorin_Mod/images/powers/TomoriFormPower.png";
    public override string? CustomBigIconPath => "res://STS2_Tomorin_Mod/images/powers/big/TomoriFormPower.png";
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Single;
}

public sealed class TrueShadowHandLimitPower : TrueShadowPower
{
    public override PowerStackType StackType => PowerStackType.Counter;
}

public sealed class TrueShadowDrawPower : TrueShadowPower, ITrueShadowRecollectionPower
{
    public override PowerStackType StackType => PowerStackType.Counter;
    
    public override decimal ModifyHandDraw(Player player, decimal count) =>
        player == Owner.Player ? Math.Max(0, count - this.Amount) : count;
}

public sealed class TrueShadowEnergyPower : TrueShadowPower, ITrueShadowRecollectionPower
{
    public override PowerStackType StackType => PowerStackType.Counter;
    public override Task AfterEnergyReset(Player player) =>
        player == Owner.Player ? PlayerCmd.LoseEnergy(Amount, player) : Task.CompletedTask;
}

public sealed class TrueShadowDamagePower : TrueShadowPower, ITrueShadowRecollectionPower
{
    public override PowerStackType StackType => PowerStackType.Counter;
    public override decimal ModifyDamageMultiplicative(Creature? target, decimal amount, ValueProp props,
        Creature? dealer, CardModel? cardSource, CardPlay? cardPlay) => dealer == Owner ? (decimal)MathF.Pow(0.5f, Amount) : 1m;
}

/// <summary>计数发生于整张手牌开始打出时；结束回合等该次 OnPlayWrapper 全部结束。</summary>
public sealed class TrueShadowSevenCardsPower : TrueShadowPower, ITrueShadowRecollectionPower
{
    public int CardsPlayed { get; private set; }
    public bool RegisterHandPlay() => ++CardsPlayed == 7;
    public override Task BeforeHandDraw(Player player, PlayerChoiceContext ctx, ICombatState combatState)
    {
        if (player == Owner.Player) CardsPlayed = 0;
        return Task.CompletedTask;
    }
    public override bool ShouldPlay(CardModel card, AutoPlayType autoPlayType) =>
        card is UtakotobaAncient || card.Owner != Owner.Player || card.Pile?.Type != PileType.Hand || CardsPlayed < 7;
}

public abstract class TrueShadowNextTurnPower : TrueShadowPower, ITrueShadowRecollectionPower
{
    protected bool Active { get; private set; }
    public override Task BeforeSideTurnStart(PlayerChoiceContext ctx, CombatSide side,
        IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        if (side == CombatSide.Player && participants.Contains(Owner)) Active = true;
        return Task.CompletedTask;
    }
    public override Task AfterSideTurnEnd(PlayerChoiceContext ctx, CombatSide side, IEnumerable<Creature> participants) =>
        Active && side == CombatSide.Player && participants.Contains(Owner) ? PowerCmd.Remove(this) : Task.CompletedTask;
}

public sealed class TrueShadowLockedHandPower : TrueShadowPower
{
    public CardModel? LockedCard { get; private set; }
    public CardModel? FreeCard { get; private set; }
    public override Task BeforeHandDraw(Player player, PlayerChoiceContext ctx, ICombatState combatState)
    {
        if (player == Owner.Player)
        {
            FreeCard = LockedCard;
            LockedCard?.EnergyCost.SetThisTurn(0);
            LockedCard = null;
        }
        return Task.CompletedTask;
    }
    public override Task AfterPlayerTurnStart(PlayerChoiceContext ctx, Player player)
    {
        if (player == Owner.Player && player.PlayerCombatState is { } state && state.Hand.Cards.Count > 0)
        {
            LockedCard = player.RunState.Rng.CombatCardSelection.NextItem(state.Hand.Cards);
            LockedCard.GiveSingleTurnRetain();
        }
        return Task.CompletedTask;
    }
    public override bool ShouldPlay(CardModel card, AutoPlayType autoPlayType) => card is UtakotobaAncient || !ReferenceEquals(card, LockedCard);
    public override Task AfterSideTurnEnd(PlayerChoiceContext ctx, CombatSide side, IEnumerable<Creature> participants)
    {
        if (side == CombatSide.Player && participants.Contains(Owner)) FreeCard = null;
        return Task.CompletedTask;
    }
}
