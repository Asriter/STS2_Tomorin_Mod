using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Hooks;
using STS2_Tomorin_Mod.Characters;

namespace STS2_Tomorin_Mod.Patch;

/// <summary>在真实出牌前钩子完成后播放技能动作，覆盖手动、自动与每次重放。</summary>
[HarmonyPatch(typeof(Hook), nameof(Hook.BeforeCardPlayed))]
public static class TomorinSkillAnimationPatch
{
    [HarmonyPostfix]
    private static void AfterBeforeCardPlayed(CardPlay __1, ref Task __result)
    {
        if (__1.Card.Type == CardType.Skill && __1.Card.Owner.Character is Tomorin)
        {
            __result = PlayCastAsync(__result, __1);
        }
    }

    private static async Task PlayCastAsync(Task beforeCardPlayed, CardPlay play)
    {
        await beforeCardPlayed;
        if (play.Card.Owner.Creature.IsAlive)
        {
            await CreatureCmd.TriggerAnim(play.Card.Owner.Creature, "Cast", play.Card.Owner.Character.CastAnimDelay);
        }
    }
}
