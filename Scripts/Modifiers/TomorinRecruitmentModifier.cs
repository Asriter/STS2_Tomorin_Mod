using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Runs;
using STS2_Tomorin_Mod.Cards;
using STS2_Tomorin_Mod.Characters;

namespace STS2_Tomorin_Mod.Modifiers;

public abstract class TomorinRunModifier : ModifierModel, ICustomModel;

public sealed class TomorinRecruitmentModifier : TomorinRunModifier
{
    private const int StartingCardCount = 10;

    protected override string IconPath => ModelDb.Card<Gacha>().PortraitPath;

    internal static bool IsActive(Player player) =>
        player.Character is Tomorin && player.RunState.IsCustomGame &&
        player.RunState.Modifiers.Any(modifier => modifier is TomorinRecruitmentModifier);

    internal static bool IsAllowed(CardModel card) => card is Gacha or BandForever or PayForGame or MayIdea;

    internal static CardModel[] GetAllowedCards() =>
        [ModelDb.Card<Gacha>(), ModelDb.Card<BandForever>(), ModelDb.Card<PayForGame>(), ModelDb.Card<MayIdea>()];

    public override bool ShouldAddToDeck(CardModel card) => !IsActive(card.Owner) || IsAllowed(card);

    public override bool TryModifyCardRewardOptionsLate(
        Player player, List<CardCreationResult> cardRewardOptions, CardCreationOptions creationOptions)
    {
        if (!IsActive(player) || cardRewardOptions.RemoveAll(result => !IsAllowed(result.Card)) == 0)
        {
            return false;
        }

        if (cardRewardOptions.Count == 0)
        {
            cardRewardOptions.Add(new CardCreationResult(player.RunState.CreateCard<Gacha>(player)));
        }

        return true;
    }

    internal static void ApplyStartingDecks(RunState runState)
    {
        if (!runState.IsCustomGame)
        {
            return;
        }

        bool addPoetry = runState.Modifiers.Any(modifier => modifier is TomorinPoetrySafetyNetModifier);
        foreach (Player player in runState.Players.Where(player => player.Character is Tomorin))
        {
            if (IsActive(player))
            {
                foreach (CardModel card in player.Deck.Cards.ToArray())
                {
                    player.Deck.RemoveInternal(card, silent: true);
                    runState.RemoveCard(card);
                }

                for (int i = 0; i < StartingCardCount; i++)
                {
                    player.Deck.AddInternal(runState.CreateCard<Gacha>(player), silent: true);
                }
            }

            if (addPoetry)
            {
                player.Deck.AddInternal(runState.CreateCard<PoetryOrLyrics>(player), silent: true);
            }
        }
    }
}

public sealed class TomorinPoetrySafetyNetModifier : TomorinRunModifier
{
    protected override string IconPath => ModelDb.Card<PoetryOrLyrics>().PortraitPath;
}
