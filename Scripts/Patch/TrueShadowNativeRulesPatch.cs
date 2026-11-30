using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using STS2_Tomorin_Mod.Powers;
using STS2_Tomorin_Mod.Cards;
using STS2_Tomorin_Mod.Enemy;
using STS2_Tomorin_Mod.Enemy.AllKill;
using STS2_Tomorin_Mod.Relics.AllKill;

namespace STS2_Tomorin_Mod.Patch;

/// <summary>包括 X 牌在内，解锁牌整回合零费；不改变其原费用或覆盖其他费用修饰。</summary>
[HarmonyPatch]
public static class TrueShadowUnlockedCostPatch
{
    public static IEnumerable<MethodBase> TargetMethods() =>
    [AccessTools.Method(typeof(CardEnergyCost), nameof(CardEnergyCost.GetAmountToSpend)),
     AccessTools.Method(typeof(CardEnergyCost), nameof(CardEnergyCost.GetWithModifiers))];
    public static void Postfix(CardModel ____card, ref int __result)
    {
        if (____card.IsMutable && ____card.Owner?.Creature.GetPower<TrueShadowLockedHandPower>() is { } power &&
            ReferenceEquals(power.FreeCard, ____card)) __result = 0;
    }
}

[HarmonyPatch(typeof(ArtifactPower), nameof(ArtifactPower.TryModifyPowerAmountReceived))]
public static class TrueShadowArtifactPatch
{
    public static bool Prefix(PowerModel canonicalPower, decimal amount, ref decimal modifiedAmount, ref bool __result)
    {
        if (canonicalPower is not ITrueShadowRecollectionPower) return true;
        modifiedAmount = amount;
        __result = false;
        return false;
    }
}

/// <summary>
/// 给本体 Add/Draw 容量检查补入玩家，应用真影灯和损坏爱音吉他的减值。
/// 保留原 getter（兼容其他 mod 的容量设置）、原版满手回退和抽牌循环。
/// </summary>
[HarmonyPatch]
public static class TrueShadowNativeHandCapacityPatch
{
    public static IEnumerable<MethodBase> TargetMethods()
    {
        foreach (MethodInfo method in typeof(CardPileCmd).GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static))
        {
            if (method.Name == "CheckIfDrawIsPossibleAndShowThoughtBubbleIfNot") yield return method;
            if (method.Name != "DrawInternal" && !(method.Name == "Add" &&
                method.GetParameters().Length == 6 && method.GetParameters()[1].ParameterType == typeof(CardPile))) continue;
            Type? machine = method.GetCustomAttribute<AsyncStateMachineAttribute>()?.StateMachineType;
            if (machine is null) throw new InvalidOperationException("本体卡牌容量入口缺少异步状态机。");
            yield return AccessTools.Method(machine, "MoveNext");
        }
    }

    /// <summary>依次应用两项减值，并保留零、终曲和队友锁的容量下限。</summary>
    public static int ApplyReduction(int nativeCapacity, Player? player)
    {
        int reduction = player?.Creature.GetPower<TrueShadowHandLimitPower>()?.Amount ?? 0;
        if (player?.Relics?.Any(relic => relic is BrokenAnonGuitar) == true)
            reduction += AllKillBossBalance.BrokenAnonHandReduction;
        return Math.Max(Math.Max(nativeCapacity - reduction,
            player?.Creature.GetPower<GoodEndingCompanionTurnLockPower>()?.MinimumHandCapacity ?? 0),
            FinaleHandCapacity(player));
    }

    // 终曲期间预留一张终结牌的位置；已有终结牌时只保持现有手牌，不额外扩展抽牌空间。
    private static int FinaleHandCapacity(Player? player) =>
        player?.Creature.CombatState?.Enemies.Any(enemy => enemy.Monster is TrueShadowTomorin { IsAwaitingFinale: true }) == true &&
        player.PlayerCombatState is { } state
            ? state.Hand.Cards.Count + (state.Hand.Cards.Any(card => card is UtakotobaAncient) ? 0 : 1) : 0;

    public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, MethodBase __originalMethod)
    {
        MethodInfo getter = AccessTools.PropertyGetter(typeof(CardPile), nameof(CardPile.MaxCardsInHand));
        FieldInfo? ownerField = null;
        if (__originalMethod.Name == "MoveNext")
        {
            FieldInfo[] fields = __originalMethod.DeclaringType!.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            ownerField = fields.SingleOrDefault(field => field.FieldType == typeof(Player)) ??
                         fields.Single(field => field.FieldType == typeof(CardModel));
        }
        int patched = 0;
        foreach (CodeInstruction instruction in instructions)
        {
            yield return instruction;
            if (!instruction.Calls(getter)) continue;
            patched++;
            yield return new CodeInstruction(OpCodes.Ldarg_0);
            if (ownerField is not null)
            {
                yield return new CodeInstruction(OpCodes.Ldfld, ownerField);
                if (ownerField.FieldType == typeof(CardModel))
                    yield return new CodeInstruction(OpCodes.Callvirt, AccessTools.PropertyGetter(typeof(CardModel), nameof(CardModel.Owner)));
            }
            yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(TrueShadowNativeHandCapacityPatch), nameof(ApplyReduction)));
        }
        if (patched == 0) throw new InvalidOperationException($"本体容量检查结构已变化：{__originalMethod}");
    }
}

/// <summary>在 wrapper 入口识别真实手牌来源，只计一次；第七张的重放及附带效果全部完成后再结束回合。</summary>
[HarmonyPatch(typeof(CardModel), nameof(CardModel.OnPlayWrapper))]
public static class TrueShadowSevenCardsPatch
{
    public static void Prefix(CardModel __instance, out Player? __state)
    {
        __state = null;
        if (__instance.Pile?.Type == PileType.Hand &&
            __instance.Owner.Creature.GetPower<TrueShadowSevenCardsPower>() is { } power && power.RegisterHandPlay())
            __state = __instance.Owner;
    }
    public static void Postfix(ref Task __result, Player? __state)
    {
        if (__state is not null) __result = EndAfter(__result, __state);
    }
    private static async Task EndAfter(Task play, Player player)
    {
        await play;
        if (player.Creature.IsAlive && player.Creature.CombatState?.Enemies.Any(
                enemy => enemy.IsAlive && enemy.Monster is TrueShadowTomorin { IsAwaitingFinale: true }) != true)
            PlayerCmd.EndTurn(player, false);
    }
}
