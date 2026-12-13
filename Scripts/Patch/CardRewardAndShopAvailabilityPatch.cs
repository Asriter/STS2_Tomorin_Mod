using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Runs;
using STS2_Tomorin_Mod.Cards.Base;
using STS2_Tomorin_Mod.Modifiers;

namespace STS2_Tomorin_Mod.Patch;

internal static class CardRewardAndShopAvailability
{
    internal static IEnumerable<CardModel> Filter(IEnumerable<CardModel> cards)
    {
        return cards.Where(card => card is not BaseCardModel { CanGetInBattleOrShop: false });
    }
}

/// <summary>在奖励抽选稀有度和卡牌前过滤候选池，保留原有卡池与筛选条件。</summary>
[HarmonyPatch(typeof(CardCreationOptions), nameof(CardCreationOptions.GetPossibleCards))]
internal static class CardRewardAvailabilityPatch
{
    [HarmonyPostfix]
    private static void Postfix(Player player, ref IEnumerable<CardModel> __result)
    {
        __result = TomorinRecruitmentModifier.IsActive(player)
            ? TomorinRecruitmentModifier.GetAllowedCards()
            : CardRewardAndShopAvailability.Filter(__result);
    }
}

/// <summary>在商店卡池修正完成后过滤，覆盖按类型、按稀有度抽选以及补货。</summary>
[HarmonyPatch(typeof(Hook), nameof(Hook.ModifyMerchantCardPool))]
internal static class ShopCardAvailabilityPatch
{
    [HarmonyPostfix]
    private static void Postfix(ref IEnumerable<CardModel> __result)
    {
        __result = CardRewardAndShopAvailability.Filter(__result);
    }
}
