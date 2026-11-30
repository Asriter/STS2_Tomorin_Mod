using System.Reflection.Emit;
using HarmonyLib;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Runs;
using STS2_Tomorin_Mod.Encounters;

namespace STS2_Tomorin_Mod.Patch;

/// <summary>允许在皆杀房间入场失败后放弃，结算时仅跳过尚未生成的敌人发现。</summary>
[HarmonyPatch(typeof(RunManager), nameof(RunManager.OnEnded))]
internal static class AllKillAbandonRecoveryPatch
{
    [HarmonyTranspiler]
    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        var monsters = AccessTools.PropertyGetter(typeof(EncounterModel), nameof(EncounterModel.MonstersWithSlots));
        var read = AccessTools.Method(typeof(AllKillAbandonRecoveryPatch), nameof(GetMonstersForDiscovery));
        foreach (var instruction in instructions)
        {
            if (!instruction.Calls(monsters))
            {
                yield return instruction;
                continue;
            }

            yield return new CodeInstruction(OpCodes.Ldarg_0).MoveLabelsFrom(instruction).MoveBlocksFrom(instruction);
            yield return new CodeInstruction(OpCodes.Call, read);
        }
    }

    private static IReadOnlyList<(MonsterModel, string?)> GetMonstersForDiscovery(
        EncounterModel encounter, RunManager runManager) =>
        runManager.IsAbandoned && encounter is BandAllKillBoss && !encounter.HaveMonstersBeenGenerated
            ? []
            : encounter.MonstersWithSlots;
}
