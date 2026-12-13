using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Runs;
using STS2_Tomorin_Mod.Modifiers;

namespace STS2_Tomorin_Mod.Patch;

[HarmonyPatch(typeof(CardFactory), nameof(CardFactory.CreateForReward),
    typeof(Player), typeof(int), typeof(CardCreationOptions))]
internal static class TomorinRecruitmentRewardCountPatch
{
    private static void Prefix(Player player, ref int cardCount)
    {
        if (TomorinRecruitmentModifier.IsActive(player))
        {
            cardCount = Math.Min(cardCount, TomorinRecruitmentModifier.GetAllowedCards().Length);
        }
    }
}

[HarmonyPatch]
internal static class TomorinRecruitmentMerchantPatch
{
    private static IEnumerable<MethodBase> TargetMethods() => AccessTools.GetDeclaredMethods(typeof(CardFactory))
        .Where(method => method.Name == nameof(CardFactory.CreateForMerchant));

    private static bool Prefix(Player player, IEnumerable<CardModel> blacklist, ref CardCreationResult __result)
    {
        if (!TomorinRecruitmentModifier.IsActive(player))
        {
            return true;
        }

        // The fixed shop layout has attack and colorless slots and more slots than eligible cards.
        var allowed = TomorinRecruitmentModifier.GetAllowedCards();
        var unstocked = allowed.Except(blacklist).ToArray();
        var candidates = unstocked.Length > 0 ? unstocked : allowed;
        var model = candidates[player.PlayerRng.Shops.NextInt(candidates.Length)];
        __result = new CardCreationResult(player.RunState.CreateCard(model, player));
        return false;
    }
}

[HarmonyPatch(typeof(CardTransformation), nameof(CardTransformation.GetReplacement))]
internal static class TomorinRecruitmentTransformationPatch
{
    private static bool Prefix(in CardTransformation __instance, Rng? rng, ref CardModel? __result)
    {
        CardModel original = __instance.Original;
        if (original.Pile?.Type != PileType.Deck || !TomorinRecruitmentModifier.IsActive(original.Owner))
        {
            return true;
        }

        if (__instance.Replacement is { } replacement && TomorinRecruitmentModifier.IsAllowed(replacement))
        {
            return true;
        }

        var allowed = TomorinRecruitmentModifier.GetAllowedCards();
        var preferred = __instance.ReplacementOptions?.Intersect(allowed).Where(card => card.Id != original.Id).ToArray();
        __result = CardFactory.CreateRandomCardForTransform(original,
            preferred is { Length: > 0 } ? preferred : allowed, false, rng ?? original.Owner.PlayerRng.Rewards);
        return false;
    }
}
