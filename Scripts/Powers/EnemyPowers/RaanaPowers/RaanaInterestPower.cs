using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using STS2_Tomorin_Mod.Cards.Collections;
using STS2_Tomorin_Mod.Enemy;

namespace STS2_Tomorin_Mod.Powers;

public class RaanaInterestPower : BasePowerModel
{
    // 开场以 1 层表示零兴趣。分支招式结算后将层数归零，由游戏移除此能力。
    internal const int InitialAmount = 1;
    private const int MidThresholdPerPlayer = 18;
    private const int HighThresholdPerPlayer = 30;
    private const int DefaultPlayGain = 1;
    private const int UncommonPlayGain = 2;
    private const int RarePlayGain = 5;
    private const int ExhaustGain = 1;
    private const int ParfaitExhaustChange = -2;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    private int PlayerCount => IsMutable ? Math.Max(1, Owner?.CombatState?.Players.Count ?? 1) : 1;
    public int CurrentInterest => Math.Max(0, Amount - InitialAmount);
    public int MidThreshold => MidThresholdPerPlayer * PlayerCount;
    public int HighThreshold => HighThresholdPerPlayer * PlayerCount;

    public override int DisplayAmount
    {
        get
        {
            int interest = CurrentInterest;
            int midThreshold = MidThreshold;
            return interest < midThreshold ? midThreshold - interest : Math.Max(0, HighThreshold - interest);
        }
    }

    public override LocString Description
    {
        get
        {
            var description = base.Description;
            DynamicVars.AddTo(description);
            return description;
        }
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar(nameof(CurrentInterest), 0),
        new IntVar(nameof(MidThreshold), MidThresholdPerPlayer),
        new IntVar(nameof(HighThreshold), HighThresholdPerPlayer),
        new IntVar(nameof(DefaultPlayGain), DefaultPlayGain),
        new IntVar(nameof(UncommonPlayGain), UncommonPlayGain),
        new IntVar(nameof(RarePlayGain), RarePlayGain),
        new IntVar(nameof(ExhaustGain), ExhaustGain),
        new IntVar(nameof(ParfaitExhaustChange), ParfaitExhaustChange)
    ];

    protected override void AfterCloned()
    {
        base.AfterCloned();
        DisplayAmountChanged += SyncInterestDescription;
    }

    private void SyncInterestDescription()
    {
        DynamicVars[nameof(CurrentInterest)].BaseValue = CurrentInterest;
        DynamicVars[nameof(MidThreshold)].BaseValue = MidThreshold;
        DynamicVars[nameof(HighThreshold)].BaseValue = HighThreshold;
    }

    public async Task ModifyInterest(PlayerChoiceContext choiceContext, int delta, CardModel? source)
    {
        var nextAmount = Math.Max(0, Amount + delta);
        var actualDelta = nextAmount - Amount;
        if (actualDelta != 0)
        {
            Flash();
            await PowerCmd.ModifyAmount(choiceContext, this, actualDelta, Owner, source, false);
        }

        if (Owner.Monster is Raana raana)
        {
            raana.RefreshInterestMoveStateIfNeeded();
        }
    }

    public async Task ClearInterest(PlayerChoiceContext choiceContext)
    {
        await ModifyInterest(choiceContext, -Amount, null);
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Card.Owner?.Creature?.Side == CombatSide.Player)
        {
            await ModifyInterest(choiceContext, InterestForPlayedCard(cardPlay.Card), cardPlay.Card);
        }
    }

    public override async Task AfterCardExhausted(PlayerChoiceContext choiceContext, CardModel card, bool causedByEthereal)
    {
        if (card.Owner?.Creature?.Side == CombatSide.Player)
        {
            await ModifyInterest(choiceContext, card is LeftoverBuffet ? ParfaitExhaustChange : ExhaustGain, card);
        }
    }

    private static int InterestForPlayedCard(CardModel card)
    {
        return card.Rarity switch
        {
            CardRarity.Uncommon => UncommonPlayGain,
            CardRarity.Rare => RarePlayGain,
            _ => DefaultPlayGain
        };
    }
}
