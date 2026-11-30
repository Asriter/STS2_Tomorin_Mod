using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Runs.History;

namespace STS2_Tomorin_Mod.Events;

/// <summary>
/// 第四幕第一个固定问号房：依次发放金币、稀有卡牌奖励和随机遗物。
/// </summary>
public sealed class StageSupplyEvent : CustomEventModel
{
    private const string GoldPage = "GOLD";
    private const string RareCardPage = "RARE_CARD";
    private const string RelicPage = "RELIC";

    /// <summary>暂时复用原占位事件的肖像，等待舞台补给专属美术。</summary>
    public override string CustomInitialPortraitPath =>
        "res://STS2_Tomorin_Mod/images/events/StageSupply.png";

    /// <summary>多人游戏中每名玩家独立领取三层奖励。</summary>
    public override bool IsShared => false;

    /// <summary>本事件仅由第四幕固定路线直接指定，不加入任何随机事件池。</summary>
    public override bool IsAllowed(IRunState runState) => false;

    /// <summary>初始页直接显示金币补给说明，而非引擎默认查找的 INITIAL 页。</summary>
    public override LocString InitialDescription => PageDescription(GoldPage);

    /// <summary>从发放 100 金币的第一页开始。</summary>
    protected override IReadOnlyList<EventOption> GenerateInitialOptions() =>
        [CreateOption(ClaimGold, GoldPage, nameof(ClaimGold))];

    private async Task ClaimGold()
    {
        if (Owner == null)
        {
            return;
        }

        await PlayerCmd.GainGold(100m, Owner, false);
        SetEventState(
            PageDescription(RareCardPage),
            [CreateOption(ClaimRareCard, RareCardPage, nameof(ClaimRareCard))]);
    }

    private async Task ClaimRareCard()
    {
        if (Owner == null)
        {
            return;
        }
        
        //获取卡牌
        var options = new CardCreationOptions(
            [Owner.Character.CardPool],
            CardCreationSource.Other,
            CardRarityOddsType.Uniform,
            card => card.Rarity == CardRarity.Rare);
        

        List<CardModel> cards = CardFactory.CreateForReward(Owner, 3, options).Select<CardCreationResult, CardModel>((Func<CardCreationResult, CardModel>) (r => r.Card)).ToList<CardModel>();
        
        CardModel? chosenCard = await CardSelectCmd.FromChooseACardScreen(
            new BlockingPlayerChoiceContext(),
            cards,
            Owner,
            canSkip: true);
        if (chosenCard != null)
            CardCmd.PreviewCardPileAdd(await CardPileCmd.Add(chosenCard, PileType.Deck));
        foreach (CardModel card in cards)
        {
            if (card != chosenCard)
                Owner.RunState.CurrentMapPointHistoryEntry?.GetEntry(Owner.NetId).CardChoices.Add(new CardChoiceHistoryEntry(card, false));
        }

        SetEventState(
            PageDescription(RelicPage),
            [CreateOption(ClaimRelic, RelicPage, nameof(ClaimRelic))]);
    }

    private async Task ClaimRelic()
    {
        if (Owner == null)
        {
            return;
        }

        RelicModel relic = RelicFactory.PullNextRelicFromFront(Owner, Rng).ToMutable();
        await RelicCmd.Obtain(relic, Owner);
        SetEventFinished(PageDescription(RelicPage));
    }

    private EventOption CreateOption(Func<Task> onChosen, string pageKey, string optionKey) =>
        new(this, onChosen, $"{Id.Entry}.pages.{pageKey}.options.{optionKey}");
}
