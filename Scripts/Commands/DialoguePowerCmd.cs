using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Runs;
using STS2_Tomorin_Mod.Powers.Dialogue;

namespace STS2_Tomorin_Mod.Commands;

/// <summary>通过原生命令链施加一次性剧情；移除后的历史防重由剧情调用方负责。</summary>
public static class DialoguePowerCmd
{
    /// <summary>跳过现有同类能力，不重置计数；返回值可能已经在初始剧情结束后被自动移除。</summary>
    public static async Task<T?> ApplyOnce<T>(PlayerChoiceContext choiceContext, Creature owner,
        Creature? applier = null, CardModel? cardSource = null) where T : BaseTurnDialoguePower
    {
        ArgumentNullException.ThrowIfNull(owner);
        if (!IsSupportedCombat(owner.CombatState))
            return null;
        if (owner.GetPower<T>() is { } existing)
            return existing;
        return await PowerCmd.Apply<T>(choiceContext, owner, 1, applier ?? owner, cardSource, silent: true);
    }

    /// <summary>只允许单人交互战斗启动本地等待，不在联机或非交互模拟中挂起流程。</summary>
    internal static bool IsSupportedCombat(ICombatState? combatState)
    {
        return combatState is not null && combatState.Players.Count == 1 &&
            RunManager.Instance.IsSingleplayerOrFakeMultiplayer && !NonInteractiveMode.IsActive;
    }
}
