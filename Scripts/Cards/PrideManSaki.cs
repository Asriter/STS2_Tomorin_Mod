using BaseLib.Utils;
using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Tomorin_Mod.CardPools;
using STS2_Tomorin_Mod.Cards.Base;

namespace STS2_Tomorin_Mod.Cards;

/// <summary>
/// PrideManSaki
/// 1费 金卡 攻击 常驻消耗 对所有敌人造成5-10点伤害*10次
/// </summary>
[Pool(typeof(TomorinCardPool))]
public class PrideManSaki : BaseCardModel, IComposeToken
{
    private const int HitCount = 10;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new DamageVar(5m, ValueProp.Move)];

    public override IEnumerable<CardKeyword> CanonicalKeywords =>
        [CardKeyword.Exhaust];

    // protected override int CanonicalEnergyCost => IsUpgraded ? 0 : 1;

    protected override IEnumerable<IHoverTip> ExtraHoverTips
    {
        get
        {
            var list = base.ExtraHoverTips.ToList();
            list.AddItem(HoverTipFactory.FromCard<NamelessPaper>());
            return list;
        }
    }

    public PrideManSaki() :
        base(1, CardType.Attack, CardRarity.Token, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target, "cardPlay.Target");
      
        await DamageCmd.Attack(base.DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitCount(HitCount)
            .Execute(choiceContext);
        
        //生成一张无名文稿到弃牌堆
        var newCard = CombatState.CreateCard<NamelessPaper>(Owner);
        if (IsUpgraded)
            CardCmd.Upgrade(newCard);

        await CardPileCmd.AddGeneratedCardToCombat(
            newCard,
            PileType.Discard,
            Owner);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(5m);
    }
}
