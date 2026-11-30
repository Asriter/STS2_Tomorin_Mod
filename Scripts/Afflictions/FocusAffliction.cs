using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using STS2_Tomorin_Mod.Afflictions.Base;
using STS2_Tomorin_Mod.Cards.Status;
using STS2_Tomorin_Mod.Powers.EnemyPowers.AllKill;
using static STS2_Tomorin_Mod.Enemy.AllKill.AllKillBossBalance;

namespace STS2_Tomorin_Mod.Afflictions;

/// <summary>通过本体牌上附着显示聚焦，并由战斗牌自身完成打出与回合末结算。</summary>
public sealed class FocusAffliction : BaseAfflictionModel
{
    private bool _appliedByCommand;
    public override bool HasExtraCardText => true;

    /// <summary>只允许给手中的战斗副本施加，遵循原生单槽限制。</summary>
    public override bool CanAfflict(CardModel card) =>
        card.Pile?.Type == PileType.Hand && base.CanAfflict(card);

    /// <summary>标记本体附着命令正式选中的牌。</summary>
    public override void AfterApplied() => _appliedByCommand = true;

    /// <summary>原生复制暂时带上附着，但新复制牌未被爱音选中。</summary>
    protected override void AfterCloned()
    {
        base.AfterCloned();
        _appliedByCommand = false;
    }

    /// <summary>原生复制进入牌堆后清除继承的聚焦，保留原牌的附着。</summary>
    public override Task AfterCardChangedPiles(CardModel card, PileType oldPileType, AbstractModel? clonedBy)
    {
        if (!_appliedByCommand && HasCard && card == Card)
            CardCmd.ClearAffliction(card);
        return Task.CompletedTask;
    }

    /// <summary>牌完整打出后清除聚焦，扣剩余能量并移动抽牌堆顶。</summary>
    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (!_appliedByCommand || !HasCard || cardPlay.Card != Card)
            return;

        var card = Card;
        var player = card.Owner;
        CardCmd.ClearAffliction(card);
        if (player.PlayerCombatState is { Energy: > 0 } state)
            await PlayerCmd.LoseEnergy(Math.Min(FocusEnergyLoss, state.Energy), player);
        await AllKillAnonPower.MoveDrawTopToDiscard(player, FocusMill);
    }

    /// <summary>在原生弃置手牌前，从所在战斗牌堆将未打出的牌换为孤立。</summary>
    public override async Task BeforeFlush(PlayerChoiceContext choiceContext, Player player)
    {
        if (!_appliedByCommand || !HasCard ||
            Card.Pile?.Type is not (PileType.Hand or PileType.Draw or PileType.Discard or PileType.Exhaust) ||
            Card.Owner != player)
            return;

        var card = Card;
        CardCmd.ClearAffliction(card);
        await CardCmd.TransformTo<Isolated>(card);
    }
}
