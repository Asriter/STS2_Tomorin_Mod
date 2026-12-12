using BaseLib.Utils;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using STS2_Tomorin_Mod.CardPools;
using STS2_Tomorin_Mod.Cards.Base;
using STS2_Tomorin_Mod.Commands;
using STS2_Tomorin_Mod.Localization.DynamicVars;

namespace STS2_Tomorin_Mod.Cards;

[Pool(typeof(TomorinCardPool))]
public class YeYouDeng() : BaseCardModel(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new ComposeVar(new Dictionary<CardType, int> { [CardType.Skill] = 2 }, ModelDb.Card<YeYouDengToken>()),
        new CardsVar(4)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        ..base.ExtraHoverTips,
        HoverTipFactory.FromCard<YeYouDengToken>(IsUpgraded),
        HoverTipFactory.FromKeyword(CardKeyword.Retain)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await ComposeCmd.Compose<YeYouDengToken>(choiceContext, Owner, ComposeCost!, this);

        var hand = PileType.Hand.GetPile(Owner);
        var draw = PileType.Draw.GetPile(Owner);
        var discard = PileType.Discard.GetPile(Owner);
        int maxSelections = Math.Min(DynamicVars.Cards.IntValue, CardPile.MaxCardsInHand - hand.Cards.Count);
        maxSelections = Math.Min(maxSelections, draw.Cards.Count + discard.Cards.Count);

        if (maxSelections > 0)
        {
            var candidates = draw.Cards.Concat(discard.Cards)
                .OrderBy(card => card.Rarity)
                .ThenBy(card => card)
                .ToList();
            var prefs = new CardSelectorPrefs(SelectionScreenPrompt, 0, maxSelections);
            var selected = await CardSelectCmd.FromSimpleGrid(choiceContext, candidates, Owner, prefs);

            foreach (var card in selected)
            {
                await CardPileCmd.Add(card, hand);
                if (card.Pile == hand)
                    card.AddKeyword(CardKeyword.Retain);
            }
        }

        PlayerCmd.EndTurn(Owner, canBackOut: false);
    }

    protected override void OnUpgrade() => EnergyCost.UpgradeBy(1);
}
