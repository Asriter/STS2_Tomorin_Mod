using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Modifiers;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Nodes.Screens.CharacterSelect;
using MegaCrit.Sts2.Core.Nodes.Screens.CustomRun;
using MegaCrit.Sts2.Core.Nodes.Screens.MainMenu;
using MegaCrit.Sts2.Core.Runs;
using STS2_Tomorin_Mod.Characters;
using STS2_Tomorin_Mod.Modifiers;

namespace STS2_Tomorin_Mod.Patch;

// Add these to the custom-run menu and save screen without including them in daily modifier rolls.
[HarmonyPatch(typeof(NCustomRunModifiersList), "GetAllModifiers")]
internal static class TomorinCustomRunModifiersListPatch
{
    private static IEnumerable<ModifierModel> Postfix(IEnumerable<ModifierModel> __result) => __result
        .Append(ModelDb.Modifier<TomorinRecruitmentModifier>().ToMutable())
        .Append(ModelDb.Modifier<TomorinPoetrySafetyNetModifier>().ToMutable());
}

[HarmonyPatch(typeof(ModelDb), nameof(ModelDb.MutuallyExclusiveModifiers), MethodType.Getter)]
internal static class TomorinStartingDeckExclusivityPatch
{
    private static void Postfix(ref IReadOnlyList<IReadOnlySet<ModifierModel>> __result)
    {
        // Sealed Deck requires choosing ten distinct cards from its opening draft.
        __result = __result.Select(group => group.Any(modifier => modifier is SealedDeck)
            ? group.Append(ModelDb.Modifier<TomorinRecruitmentModifier>()).ToHashSet()
            : group).ToArray();
    }
}

[HarmonyPatch(typeof(NCustomRunScreen))]
internal static class TomorinCustomRunCharacterPatch
{
    [HarmonyPostfix]
    [HarmonyPatch(nameof(NCustomRunScreen._Ready))]
    private static void AfterReady(NCustomRunModifiersList ____modifiersList)
    {
        SetVisibility(____modifiersList, visible: false);
    }

    [HarmonyPostfix]
    [HarmonyPatch(nameof(NCustomRunScreen.SelectCharacter))]
    private static void AfterCharacterSelected(NCustomRunScreen __instance,
        NCharacterSelectButton charSelectButton, NCustomRunModifiersList ____modifiersList)
    {
        bool isTomorin = charSelectButton.Character is Tomorin;
        SetVisibility(____modifiersList, isTomorin);
        if (!isTomorin && __instance.Lobby.NetService.Type != NetGameType.Client)
        {
            var selected = ____modifiersList.GetModifiersTickedOn();
            if (selected.RemoveAll(modifier => modifier is TomorinRunModifier) > 0)
            {
                ____modifiersList.SetTickedModifiers(selected);
            }
        }
    }

    private static void SetVisibility(NCustomRunModifiersList list, bool visible)
    {
        foreach (var tickbox in list.GetNode<Control>("ScrollContainer/Mask/Content")
                     .GetChildren().OfType<NRunModifierTickbox>())
        {
            if (tickbox.Modifier is TomorinRunModifier)
            {
                tickbox.Visible = visible;
            }
        }
    }
}

[HarmonyPatch(typeof(RunManager), "InitializeNewRun")]
internal static class TomorinCustomRunStartingDeckPatch
{
    private static void Postfix(RunManager __instance)
    {
        // The recruitment deck replaces all starting cards, including cards added by ascension.
        if (__instance.DebugOnlyGetState() is { } runState)
        {
            TomorinRecruitmentModifier.ApplyStartingDecks(runState);
        }
    }
}
