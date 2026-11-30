using BaseLib.Utils;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History.Entries;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.RelicPools;
using static STS2_Tomorin_Mod.Enemy.AllKill.AllKillBossBalance;

namespace STS2_Tomorin_Mod.Relics.AllKill;

/// <summary>爱音的损坏遗物，减少手牌容量并提高每回合第一张实抽牌的当回合费用。</summary>
[Pool(typeof(EventRelicPool))]
public sealed class BrokenAnonGuitar : BaseRelicModel
{
    private bool _firstDrawPending = true;
    public override RelicRarity Rarity => RelicRarity.Event;
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("HandReduction", BrokenAnonHandReduction),
        new IntVar("FirstDrawCost", BrokenAnonFirstDrawCost)
    ];

    /// <summary>每次持有者开始起始抽牌，重新等待该本体玩家回合的首抽。</summary>
    public override Task BeforeHandDraw(Player player, PlayerChoiceContext choiceContext, ICombatState combatState)
    {
        if (player == Owner)
            _firstDrawPending = true;
        return Task.CompletedTask;
    }

    /// <summary>在首个实际抽牌通知时消耗资格，并用战斗历史识别中途换得遗物前的抽牌。</summary>
    public override Task AfterCardDrawn(PlayerChoiceContext choiceContext, CardModel card, bool fromHandDraw)
    {
        if (!_firstDrawPending || card.Owner != Owner ||
            Owner.Creature.CombatState is not { CurrentSide: CombatSide.Player } combat)
            return Task.CompletedTask;

        _firstDrawPending = false;
        // 本体先记下当前抽牌，再派发 Hook；额外回合也有独立的玩家回合编号。
        bool alreadyDrew = CombatManager.Instance.History.Entries.OfType<CardDrawnEntry>()
            .Where(entry => entry.Actor == Owner.Creature && entry.HappenedThisTurn(combat))
            .Skip(1).Any();
        if (alreadyDrew || (card.Type == CardType.Status && card.Keywords.Contains(CardKeyword.Unplayable)))
            return Task.CompletedTask;

        Flash();
        card.EnergyCost.AddThisTurn(BrokenAnonFirstDrawCost);
        card.InvokeEnergyCostChanged();
        return Task.CompletedTask;
    }
}
