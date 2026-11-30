using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using STS2_Tomorin_Mod.Cards.Base;
using static STS2_Tomorin_Mod.Enemy.AllKill.AllKillBossBalance;

namespace STS2_Tomorin_Mod.Cards.Status;

/// <summary>聚焦未打出的战斗牌变为孤立，保留在手中时减少回合起始抽牌。</summary>
[Pool(typeof(StatusCardPool))]
public sealed class Isolated() : BaseCardModel(-1, CardType.Status, CardRarity.Status, TargetType.None, false)
{
    public override bool CanBeGeneratedInCombat => false;
    public override bool CanGetInBattleOrShop => false;
    public override int MaxUpgradeLevel => 0;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Unplayable, CardKeyword.Retain];
    public override string PortraitPath => "res://STS2_Tomorin_Mod/images/card_portraits/TrueShadowCannotSing.png";
    public override string CustomPortraitPath => "res://STS2_Tomorin_Mod/images/card_portraits/big/TrueShadowCannotSing.png";
    public override string BetaPortraitPath => PortraitPath;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new IntVar("DrawReduction", IsolatedDrawReduction)];

    /// <summary>每张实际在手的孤立各减一次抽牌，结果最低为零。</summary>
    public override decimal ModifyHandDrawLate(Player player, decimal count) =>
        player == Owner && Pile?.Type == PileType.Hand ? Math.Max(0, count - IsolatedDrawReduction) : count;

    /// <summary>自身完成消耗后，以战斗选牌随机流弃掉一张其他手牌。</summary>
    public override async Task AfterCardExhausted(PlayerChoiceContext choiceContext, CardModel card,
        bool causedByEthereal)
    {
        if (card != this || Owner.PlayerCombatState?.Hand is not { } hand)
            return;

        var selected = Owner.RunState.Rng.CombatCardSelection.NextItem(hand.Cards.Where(other => other != this));
        if (selected != null)
            await CardCmd.Discard(choiceContext, selected);
    }
}
