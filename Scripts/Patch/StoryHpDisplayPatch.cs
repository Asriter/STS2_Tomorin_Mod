using HarmonyLib;
using Godot;
using MegaCrit.sts2.Core.Nodes.TopBar;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Nodes.Combat;
using STS2_Tomorin_Mod.Vfx;

namespace STS2_Tomorin_Mod.Patch;

[HarmonyPatch(typeof(NHealthBar), nameof(NHealthBar.SetCreature))]
internal static class StoryHpHealthBarRegistrationPatch
{
    private static void Postfix(NHealthBar __instance, Creature creature) => StoryHpDisplay.Register(creature, __instance);
}

/// <summary>保留原生颜色、格挡和死亡显示，只在保命 Power 请求时替换生命数字。</summary>
[HarmonyPatch(typeof(NHealthBar), "RefreshText")]
internal static class StoryHpHealthBarTextPatch
{
    private static void Postfix(Creature ____creature, Label ____hpLabel)
    {
        if (____creature.HpDisplay.ShowsNumbers() && StoryHpDisplay.GetText(____creature) is { } text)
            StoryHpDisplay.SetText(____hpLabel, text);
    }
}

[HarmonyPatch(typeof(NTopBarHp), nameof(NTopBarHp.Initialize))]
internal static class StoryHpTopBarRegistrationPatch
{
    private static void Postfix(NTopBarHp __instance, Player player) => StoryHpDisplay.Register(player.Creature, __instance);
}

[HarmonyPatch(typeof(NTopBarHp), "UpdateHealth")]
internal static class StoryHpTopBarTextPatch
{
    private static void Postfix(Player? ____player, Label ____hpLabel)
    {
        if (____player is not null && StoryHpDisplay.GetText(____player.Creature) is { } text)
            StoryHpDisplay.SetText(____hpLabel, text);
    }
}
