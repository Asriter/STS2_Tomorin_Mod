using System.Reflection;
using System.Reflection.Emit;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using STS2_Tomorin_Mod.Cards.Base;

namespace STS2_Tomorin_Mod.Patch;

[HarmonyPatch]
internal static class ComposeTokenLayoutPatch
{
    [HarmonyTargetMethods]
    private static IEnumerable<MethodBase> TargetMethods() =>
    [
        AccessTools.DeclaredMethod(typeof(NCard), "Reload"),
        AccessTools.DeclaredMethod(typeof(NCard), "UpdatePortrait"),
        AccessTools.DeclaredMethod(typeof(NCard), "ReloadOverlay"),
        AccessTools.DeclaredMethod(typeof(NCard), nameof(NCard.SetPortraitTexture))
    ];

    [HarmonyTranspiler]
    private static IEnumerable<CodeInstruction> Transpiler(
        IEnumerable<CodeInstruction> instructions, MethodBase __originalMethod)
    {
        var code = instructions.ToList();
        MethodInfo rarityGetter = AccessTools.PropertyGetter(typeof(CardModel), nameof(CardModel.Rarity));
        CodeInstruction rarityCall = Enumerable.Range(0, code.Count - 1)
            .Where(i => code[i].Calls(rarityGetter) && code[i + 1].LoadsConstant((long)CardRarity.Ancient))
            .Select(i => code[i])
            .Single();
        rarityCall.opcode = OpCodes.Call;
        rarityCall.operand = AccessTools.DeclaredMethod(typeof(ComposeTokenLayoutPatch), nameof(GetLayoutRarity));

        if (__originalMethod.Name == "UpdatePortrait")
        {
            MethodInfo backgroundGetter = AccessTools.PropertyGetter(typeof(CardModel), nameof(CardModel.AncientTextBg));
            CodeInstruction backgroundCall = code.Single(instruction => instruction.Calls(backgroundGetter));
            backgroundCall.opcode = OpCodes.Call;
            backgroundCall.operand = AccessTools.DeclaredMethod(typeof(ComposeTokenLayoutPatch), nameof(GetAncientTextBackground));
        }

        return code;
    }

    private static CardRarity GetLayoutRarity(CardModel card) =>
        card is IComposeToken ? CardRarity.Ancient : card.Rarity;

    private static Texture2D GetAncientTextBackground(CardModel card)
    {
        if (card.Rarity == CardRarity.Ancient)
        {
            return card.AncientTextBg;
        }

        // 原版 AncientTextBg 只接受 Ancient 稀有度。按卡牌类型直接读取同一资源。
        CardType type = card.Type is CardType.None or CardType.Status or CardType.Curse
            ? CardType.Skill
            : card.Type;
        return ResourceLoader.Load<Texture2D>(ImageHelper.GetImagePath(
            $"atlases/compressed_atlas.sprites/ancient_text_bg_{type.ToString().ToLowerInvariant()}.tres"));
    }
}
